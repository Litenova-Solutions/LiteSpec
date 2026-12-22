using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests for the seven high-automation ceiling sync targets, path validations, orphan deletion, and clock options.</summary>
public sealed class CeilingSyncWiringTests
{
    /// <summary>All ceiling sync kinds are derived automatically from the project configuration with zero dialect knobs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "All ceiling sync kinds are derived automatically with zero dialect knobs")]
    public void AllSevenCeilingSyncKindsValidateAndLoadOptions()
    {
        using var temp = ModelFixture.Prepare("small");
        var platformDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform");
        Directory.CreateDirectory(platformDir);
        File.WriteAllText(Path.Combine(platformDir, "Library.Platform.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        AddSvelteStack(temp.Path);

        var config = ConsumerConfig.Load(temp.Path);
        var plan = SyncPlan.Build(ModelBuilder.Build(config));

        Assert.DoesNotContain(plan.Errors, err => err.Contains("is unknown", StringComparison.Ordinal)
            || err.Contains("does not support stack", StringComparison.Ordinal)
            || err.Contains("{screen}", StringComparison.Ordinal)
            || err.Contains("src/", StringComparison.Ordinal)
            || err.Contains("names no namespace", StringComparison.Ordinal));
        Assert.Contains(config.Sync, t => t.Kind == "command-handlers" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "query-handlers" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "external-systems" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "notifications" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "context-loaders" && t.Stack == "dotnet");
        Assert.Contains(config.Sync, t => t.Kind == "screen-data-slices" && t.Stack == "svelte");
        Assert.Contains(config.Sync, t => t.Kind == "screen-forms" && t.Stack == "svelte");
        Assert.Contains(config.Sync, t => t.Kind == "screen-shells" && t.Stack == "svelte");
    }

    /// <summary>Missing {screen} placeholders on screen-data-slices/screen-forms and screen-shells outside src/ produce clear sync errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Invalid ceiling target paths produce clear validation errors")]
    public void InvalidCeilingTargetPathsAndStacksReportErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        var platformDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform");
        Directory.CreateDirectory(platformDir);
        File.WriteAllText(Path.Combine(platformDir, "Library.Platform.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        var config = ConsumerConfig.Load(temp.Path);

        Assert.False(SyncPlan.ValidateCeilingTarget(config, new SyncTarget("screen-data-slices", "svelte", "apps/web/src/lib/screens", "", ""), out var sliceErr));
        Assert.Contains("{screen}", sliceErr);
        Assert.False(SyncPlan.ValidateCeilingTarget(config, new SyncTarget("screen-forms", "svelte", "apps/web/src/lib/forms", "", ""), out var formErr));
        Assert.Contains("{screen}", formErr);
        Assert.False(SyncPlan.ValidateCeilingTarget(config, new SyncTarget("screen-shells", "svelte", "packages/ui/components", "", ""), out var shellErr));
        Assert.Contains("src/", shellErr);
    }

    /// <summary>Orphaned generated frontend slice files and screen shells are scheduled for deletion while hand-authored files stay untouched.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Orphan generated frontend slices and shells are deleted while hand-authored files stay")]
    public void OrphanGeneratedFrontendSlicesAndShellsAreDeleted()
    {
        using var temp = ModelFixture.Prepare("small");
        var platformDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform");
        Directory.CreateDirectory(platformDir);
        File.WriteAllText(Path.Combine(platformDir, "Library.Platform.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        AddSvelteStack(temp.Path);

        var sliceDir = Path.Combine(temp.Path, "apps", "web", "src", "lib", "screens", "loan-list");
        var shellDir = Path.Combine(temp.Path, "apps", "web", "src", "lib", "screens", "{screen}");
        Directory.CreateDirectory(sliceDir);
        Directory.CreateDirectory(shellDir);

        var orphanQueries = Path.Combine(sliceDir, "queries.generated.ts");
        var orphanForms = Path.Combine(sliceDir, "forms.generated.svelte.ts");
        var handSlice = Path.Combine(sliceDir, "custom-helpers.ts");
        var orphanShell = Path.Combine(shellDir, "ListScreenShell.generated.svelte");
        var handShell = Path.Combine(shellDir, "CustomHeader.svelte");

        File.WriteAllText(orphanQueries, "// stale");
        File.WriteAllText(orphanForms, "// stale");
        File.WriteAllText(handSlice, "// hand authored");
        File.WriteAllText(orphanShell, "<!-- stale -->");
        File.WriteAllText(handShell, "<!-- hand authored -->");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)));

        Assert.Contains(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(orphanQueries));
        Assert.Contains(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(orphanForms));
        Assert.Contains(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(orphanShell));
        Assert.DoesNotContain(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(handSlice));
        Assert.DoesNotContain(plan.Deletions, del => del.AbsolutePath == Path.GetFullPath(handShell));
    }

    /// <summary>ClockAbstractionOf always resolves TimeProvider, whatever legacy clock name the caller passes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ClockAbstractionOf always resolves TimeProvider")]
    public void ClockAbstractionOfResolvesAllThreeClocks()
    {
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf(null));
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf("time-provider"));
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf("execution-context"));
        Assert.Equal(("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()"), SyncPlan.ClockAbstractionOf("handled-clock"));
    }

    /// <summary>Factory ownership SyncTarget options, new sync kinds, and SyncBuildOptions filters parse and apply cleanly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Factory ownership SyncTarget options, new kinds, and SyncBuildOptions parse cleanly")]
    public void FactoryOwnershipSyncOptionsAndNewKindsParseCleanly()
    {
        using var temp = ModelFixture.Prepare("small");
        var platformDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform");
        Directory.CreateDirectory(platformDir);
        File.WriteAllText(Path.Combine(platformDir, "Library.Platform.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n");
        SyncCommandTests.ReplaceFrontends(temp.Path);
        AddSvelteStack(temp.Path);
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: command-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              notFoundException: UnknownRecordDomainException
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              actingAccountInterface: IActingAccount
              actingAccountClaimInput: actingAccountId
            - kind: marten-repositories
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              baseClass: Library.Platform.Persistence.Marten.MartenDocumentRepository
              collectorInterface: Library.Platform.Persistence.IChangedAggregateCollector
              classPrefix: ""
              emitBaseTypes: false
              loadRequiredStyle: factory-with-id
              emitStoreAll: true
            - kind: webapi-transport
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              requestSuffix: RequestModel
              responseSuffix: ResponseModel
              sessionIdConversion: from-method
              nullableSession: true
              returnStyle: ok-only
            - kind: screen-shells
              stack: svelte
              path: apps/web/src/lib/components/blocks
              floorplanImport: "@library/ui/floorplans"
            - kind: withheld-tests
              stack: dotnet
              path: .litespec/proof/withheld/Library.Withheld.Tests/Generated
              namespace: Library.Withheld.Tests.Generated
            - kind: stored-contracts
              stack: dotnet
              path: apps/api/tools/Library.StoredContractHarness/Generated
              namespace: Library.StoredContractHarness.Generated
            """);

        var config = ConsumerConfig.Load(temp.Path);
        var model = ModelBuilder.Build(config);
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "command-handlers", AuditSink: audit));

        Assert.DoesNotContain(plan.Errors, err => err.Contains("is unknown", StringComparison.Ordinal));
        Assert.Contains(config.Sync, t => t.Kind == "command-handlers");
        Assert.Contains(config.Sync, t => t.Kind == "use-case-messages");
        Assert.Contains(config.Sync, t => t.Kind == "marten-repositories");
        Assert.Contains(config.Sync, t => t.Kind == "webapi-transport");
        Assert.Contains(config.Sync, t => t.Kind == "screen-shells");
        Assert.Contains(config.Sync, t => t.Kind == "withheld-tests");
        Assert.Contains(config.Sync, t => t.Kind == "stored-contracts");
    }

    /// <summary>Nested field types at every depth hoist to standalone sealed classes at one indentation with explicit constructors, documented init properties, a composed summary fallback, holder-qualified references rewritten to the hoisted names, and the payload trace mark, so the emitted text declares zero nested types.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Deeper nested field types hoist to sealed classes with marks and zero nested types")]
    public void DeeperNestedFieldTypesHoistToSealedClassesWithMarks()
    {
        var geo = new DomainEventsRenderer.DomainEventField(
            "geo",
            "Address.Geo",
            NestedFields: [new DomainEventsRenderer.DomainEventField("latitude", "decimal", Meaning: "The latitude.")],
            NestedTypeName: "Geo");
        var address = new DomainEventsRenderer.DomainEventField(
            "address",
            "Borrower.Address",
            NestedFields:
            [
                new DomainEventsRenderer.DomainEventField("city", "string", Meaning: "The city."),
                geo,
            ],
            NestedTypeName: "Address");
        var linesRow = new DomainEventsRenderer.DomainEventField(
            "lines",
            "IReadOnlyList<Borrower.LineRow>",
            NestedFields:
            [
                new DomainEventsRenderer.DomainEventField("note", "string", Meaning: "The line note."),
                new DomainEventsRenderer.DomainEventField("quantity", "int", Meaning: "The line quantity."),
            ],
            NestedTypeName: "LineRow",
            Meaning: "The lines of the loan.");
        var borrower = new DomainEventsRenderer.DomainEventField(
            "borrower",
            "LoanBorrowedDomainEvent.Borrower",
            NestedFields:
            [
                new DomainEventsRenderer.DomainEventField("readerId", "string", Meaning: "The reader id."),
                address,
                linesRow,
            ],
            NestedTypeName: "Borrower",
            Meaning: "The borrower who took the copy.");

        var emitted = new List<string>();
        SyncPlan.AddNestedFieldRecords(
            emitted,
            [borrower],
            "",
            "LoanBorrowedDomainEvent",
            "internal",
            emitJsonAttributes: false,
            recordId: "domain-event/loan.loan-borrowed",
            traceFacet: "payload");
        var text = string.Join("\n", emitted);

        Assert.Contains("/// <summary>The borrower who took the copy.</summary>", text);
        Assert.Contains("/// <summary>One address entry carried by Borrower.</summary>", text);
        Assert.Contains("/// <summary>One geo entry carried by Address.</summary>", text);
        Assert.Equal(4, CountOf(text, "/// <implements>domain-event/loan.loan-borrowed#payload</implements>"));
        Assert.Contains("internal sealed class Borrower\n{", text);
        Assert.Contains("internal sealed class Address\n{", text);
        Assert.Contains("internal sealed class Geo\n{", text);
        Assert.Contains("internal sealed class LineRow\n{", text);
        Assert.Contains(
            "    public Borrower(\n"
            + "        string readerId,\n"
            + "        Address address,\n"
            + "        IReadOnlyList<LineRow> lines)\n"
            + "    {\n"
            + "        ReaderId = readerId;\n"
            + "        Address = address;\n"
            + "        Lines = lines;\n"
            + "    }",
            text);
        Assert.Contains("/// <param name=\"address\">The address.</param>", text);
        Assert.Contains("public Address Address { get; init; }", text);
        Assert.Contains("public IReadOnlyList<LineRow> Lines { get; init; }", text);
        Assert.Contains("public Geo Geo { get; init; }", text);
        Assert.Contains("public decimal Latitude { get; init; }", text);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Borrower.Address", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Address.Geo", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Borrower.LineRow", text, StringComparison.Ordinal);

        var tree = CSharpSyntaxTree.ParseText("namespace Claimwick.Test;\n" + text, cancellationToken: TestContext.Current.CancellationToken);
        var declarations = tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<TypeDeclarationSyntax>().ToList();
        Assert.Equal(4, declarations.Count);
        Assert.All(declarations, declaration => Assert.IsNotType<RecordDeclarationSyntax>(declaration));
        Assert.All(declarations, declaration => Assert.IsNotType<TypeDeclarationSyntax>(declaration.Parent, exactMatch: false));
    }

    /// <summary>JSON attributes land on the properties of a hoisted sealed class, never on record parameters, and no trace mark renders when the caller states no record.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hoisted nested types carry JSON attributes on properties and no mark without a record")]
    public void HoistedNestedTypesCarryJsonAttributesOnProperties()
    {
        var borrower = new DomainEventsRenderer.DomainEventField(
            "borrower",
            "LoanBorrowedDomainEvent.Borrower",
            NestedFields: [new DomainEventsRenderer.DomainEventField("readerId", "string", Meaning: "The reader id.")],
            NestedTypeName: "Borrower",
            Meaning: "The borrower who took the copy.");

        var emitted = new List<string>();
        SyncPlan.AddNestedFieldRecords(emitted, [borrower], "", "LoanBorrowedDomainEvent", "internal", emitJsonAttributes: true);
        var text = string.Join("\n", emitted);

        Assert.Contains("internal sealed class Borrower\n{", text);
        Assert.Contains("    [JsonPropertyName(\"readerId\")]", text);
        Assert.Contains("    [JsonInclude]", text);
        Assert.Contains("    public string ReaderId { get; init; }", text);
        Assert.DoesNotContain("[property:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<implements>", text, StringComparison.Ordinal);
    }

    /// <summary>An empty nested field type renders as a sealed class with a parameterless constructor, and a scalar field beside it renders no type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Empty nested field types render parameterless sealed classes and scalar fields render none")]
    public void EmptyNestedFieldTypesRenderParameterlessSealedClasses()
    {
        var receipt = new DomainEventsRenderer.DomainEventField(
            "receipt",
            "LoanBorrowedDomainEvent.Receipt",
            NestedFields: [],
            NestedTypeName: "Receipt",
            Meaning: "The receipt of the loan.");

        var emitted = new List<string>();
        SyncPlan.AddNestedFieldRecords(
            emitted,
            [new DomainEventsRenderer.DomainEventField("loanId", "string", Meaning: "The loan id."), receipt],
            "",
            "LoanBorrowedDomainEvent",
            "internal",
            recordId: "domain-event/loan.loan-borrowed",
            traceFacet: "payload");
        var text = string.Join("\n", emitted);

        Assert.Contains("/// <implements>domain-event/loan.loan-borrowed#payload</implements>", text);
        Assert.Contains(
            "internal sealed class Receipt\n"
            + "{\n"
            + "    /// <summary>Creates a new <see cref=\"Receipt\"/>.</summary>\n"
            + "    public Receipt()\n"
            + "    {\n"
            + "    }\n"
            + "}",
            text);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sealed class LoanId", text, StringComparison.Ordinal);
    }

    /// <summary>Counts the non-overlapping occurrences of a marker in emitted text.</summary>
    /// <param name="text">The emitted text.</param>
    /// <param name="marker">The marker text.</param>
    /// <returns>The occurrence count.</returns>
    private static int CountOf(string text, string marker)
    {
        var count = 0;
        var index = 0;

        while ((index = text.IndexOf(marker, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += marker.Length;
        }

        return count;
    }

    /// <summary>Adds the svelte stack to the fixture project declaration so target derivation yields the frontend sync kinds.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void AddSvelteStack(string root)
    {
        var projectFile = Path.Combine(root, ".litespec", "project.yaml");
        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace("stacks:\n- dotnet", "stacks:\n- dotnet\n- svelte", StringComparison.Ordinal));
    }
}
