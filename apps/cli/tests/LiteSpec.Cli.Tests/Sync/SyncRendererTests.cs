using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves each sync renderer writes the record facts in its language.</summary>
public sealed class SyncRendererTests
{
    /// <summary>Refusal codes render as a C# class with one documented constant per refusal, sorted by code.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RefusalCodesRenderAsADocumentedConstantClass()
    {
        var entries = new List<RefusalEntry>
        {
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "loans"),
        };

        var text = RefusalCodesRenderer.RenderDotnet("lending", entries, "Library.Lending");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.DoesNotContain("litespec generate", text);
        Assert.Contains("namespace Library.Lending;", text);
        Assert.Contains("public static class LendingRefusalCodes", text);
        Assert.Contains("public const string CopyNotAvailable = \"lending.copy-not-available\";", text);
        Assert.Contains("/// <summary>The copy is on loan.</summary>", text);
        Assert.True(
            text.IndexOf("CopyNotAvailable", StringComparison.Ordinal) < text.IndexOf("LoanNotActive", StringComparison.Ordinal),
            "Refusals order by code.");
    }

    /// <summary>Two refusal codes that map to one PascalCase identifier render two differently named constants, never a duplicate member.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RefusalCodesDeduplicateCollidingConstantNames()
    {
        var entries = new List<RefusalEntry>
        {
            new("lending", "lending.loan_not_active", "The loan is not active.", "refusals.yaml", "loans"),
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
        };

        var text = RefusalCodesRenderer.RenderDotnet("lending", entries, "Library.Lending");

        Assert.Contains("public const string LoanNotActive = \"lending.loan-not-active\";", text);
        Assert.Contains("public const string LoanNotActive2 = \"lending.loan_not_active\";", text);
        Assert.Equal("LoanNotActive", RefusalCodesRenderer.ConstNamesOf(entries)["lending.loan-not-active"]);
        Assert.Equal("LoanNotActive2", RefusalCodesRenderer.ConstNamesOf(entries)["lending.loan_not_active"]);
    }

    /// <summary>Refusal codes render as TypeScript with a const array of codes and their union type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RefusalCodesRenderAsATypeScriptArray()
    {
        var entries = new List<RefusalEntry>
        {
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "loans"),
        };

        var text = RefusalCodesRenderer.RenderTypeScript(entries);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("\"lending.copy-not-available\",", text);
        Assert.Contains("export type RefusalCode = (typeof refusals)[number];", text);
        Assert.True(
            text.IndexOf("lending.copy-not-available", StringComparison.Ordinal) < text.IndexOf("lending.loan-not-active", StringComparison.Ordinal),
            "Refusals order by code.");
    }

    /// <summary>Permissions render as a C# class with one documented constant per permission id, sorted by id.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PermissionsRenderAsADocumentedConstantClass()
    {
        using var temp = TestCli.Temp("sync");
        var read = TestModel.Record(
            "permission", "permission/borrow-copy", Path.Combine(temp.Path, "permissions.yaml"),
            """{"meaning": "Borrow an available copy.", "grantedTo": ["role/reader"]}""");
        var manage = TestModel.Record(
            "permission", "permission/manage-copies", Path.Combine(temp.Path, "permissions.yaml"),
            """{"meaning": "Register and retire copies.", "grantedTo": ["role/librarian"]}""");

        var text = PermissionsRenderer.RenderDotnet("lending", [manage, read], "Library.Lending");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("public static class LendingPermissions", text);
        Assert.Contains("public const string BorrowCopy = \"permission/borrow-copy\";", text);
        Assert.Contains("/// <summary>Borrow an available copy.</summary>", text);
        Assert.True(
            text.IndexOf("BorrowCopy", StringComparison.Ordinal) < text.IndexOf("ManageCopies", StringComparison.Ordinal),
            "Permissions order by id.");
    }

    /// <summary>Permissions render as TypeScript with the ids and their union type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PermissionsRenderAsTypeScript()
    {
        using var temp = TestCli.Temp("sync");
        var read = TestModel.Record(
            "permission", "permission/borrow-copy", Path.Combine(temp.Path, "permissions.yaml"),
            """{"meaning": "Borrow an available copy.", "grantedTo": ["role/reader"]}""");

        var text = PermissionsRenderer.RenderTypeScript([("lending", read)]);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("LendingBorrowCopy: \"permission/borrow-copy\",", text);
        Assert.Contains("export type PermissionId = (typeof permissions)[keyof typeof permissions];", text);
    }

    /// <summary>Screen capabilities render as TypeScript with one entry per route holding its permissions.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CapabilitiesRenderRoutesToPermissions()
    {
        var screens = new List<CapabilitiesRenderer.ScreenCapability>
        {
            new("/returns", []),
            new("/loans", ["permission/borrow-copy", "permission/read-loans"]),
        };

        var text = CapabilitiesRenderer.RenderTypeScript(screens);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("import type { PermissionId } from \"./permissions\";", text);
        Assert.Contains("export const screenCapabilities: Record<string, readonly PermissionId[]> = {", text);
        Assert.Contains("\"/loans\": [\"permission/borrow-copy\", \"permission/read-loans\"],", text);
        Assert.Contains("\"/returns\": [],", text);
        Assert.True(
            text.IndexOf("/loans", StringComparison.Ordinal) < text.IndexOf("/returns", StringComparison.Ordinal),
            "Routes order alphabetically.");
    }

    /// <summary>Event decisions render as a C# table with one constant per event holding its outcome word, and an identifier dictionary.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EventDecisionsRenderAsATable()
    {
        var events = new List<EventDecisionsRenderer.EventDecision>
        {
            new("domain-event/loan.loan-borrowed", "loan", "loan-borrowed", DomainEventOutcome.Ignored),
            new("domain-event/loan.loan-returned", "loan", "loan-returned", DomainEventOutcome.Consumed),
            new("domain-event/loan.loan-overdue", "loan", "loan-overdue", DomainEventOutcome.Missing),
        };

        var text = EventDecisionsRenderer.RenderDotnet("lending", events, "Library.Lending");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("public static class LendingEventDecisions", text);
        Assert.Contains("public const string LoanLoanBorrowed = \"ignored\";", text);
        Assert.Contains("public const string LoanLoanReturned = \"consumed\";", text);
        Assert.Contains("public const string LoanLoanOverdue = \"missing\";", text);
        Assert.Contains("[\"domain-event/loan.loan-returned\"] = LoanLoanReturned,", text);
        Assert.Contains("IReadOnlyDictionary<string, string> Decisions", text);
        Assert.DoesNotContain("translated", text, StringComparison.Ordinal);
        Assert.DoesNotContain("undecided", text, StringComparison.Ordinal);
    }

    /// <summary>The shared derivation reads the ignored flag first, then consumers, and reports neither as missing.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void EventDecisionOutcomesDeriveFromTheIgnoredFlagAndConsumers()
    {
        Assert.Equal(DomainEventOutcome.Ignored, DomainEventOutcomes.FromRecord(ignored: true, consumed: false));
        Assert.Equal(DomainEventOutcome.Ignored, DomainEventOutcomes.FromRecord(ignored: true, consumed: true));
        Assert.Equal(DomainEventOutcome.Consumed, DomainEventOutcomes.FromRecord(ignored: false, consumed: true));
        Assert.Equal(DomainEventOutcome.Missing, DomainEventOutcomes.FromRecord(ignored: false, consumed: false));

        Assert.Equal("ignored", DomainEventOutcomes.Value(DomainEventOutcome.Ignored));
        Assert.Equal("consumed", DomainEventOutcomes.Value(DomainEventOutcome.Consumed));
        Assert.Equal("missing", DomainEventOutcomes.Value(DomainEventOutcome.Missing));
    }

    /// <summary>Each library domain event renders the outcome the outbox decision check derives from its record.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedLibraryDecisionsEqualTheCheckDerivation()
    {
        using var prepared = PrepareLibrary();
        var model = ModelBuilder.Build(ConsumerConfig.Load(prepared.Path));
        var consumers = RecordEntries.DomainEventConsumers(model);
        var plan = SyncPlan.Build(model);
        var file = Assert.Single(
            plan.Files,
            candidate => candidate.AbsolutePath.EndsWith(Path.Combine("Infrastructure", "Messaging", "LendingEventDecisions.generated.cs"), StringComparison.Ordinal));
        var values = DecisionValues(file.Content);
        var events = model.Records
            .Where(record => record.Type == RecordTypes.DomainEvent && !record.Derived)
            .ToList();

        Assert.NotEmpty(events);
        Assert.Equal(events.Count, values.Count);

        foreach (var record in events)
        {
            var consumed = consumers.TryGetValue(record.Id, out var named) && named.Count > 0;
            var expected = DomainEventOutcomes.Value(DomainEventOutcomes.FromRecord(record.Flag(RecordFields.Ignored), consumed));

            Assert.True(values.TryGetValue(record.Id, out var rendered), $"The table holds no decision for '{record.Id}'.");
            Assert.Equal(expected, rendered);
        }

        Assert.Equal("ignored", values["domain-event/copy.copy-registered"]);
        Assert.Equal("ignored", values["domain-event/copy.copy-retired"]);
        Assert.Equal("ignored", values["domain-event/hold.hold-canceled"]);
        Assert.Equal("ignored", values["domain-event/hold.hold-placed"]);
        Assert.Equal("consumed", values["domain-event/loan.loan-borrowed"]);
        Assert.Equal("ignored", values["domain-event/loan.loan-extended"]);
        Assert.Equal("ignored", values["domain-event/loan.loan-returned"]);
    }

    /// <summary>
    ///     The library screen contracts carry the facts their records state: the detail of one loan reads
    ///     the read query's scalar fields, and its form takes the caller inputs of its command with the
    ///     route-bound loan identity filled from the address.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedLibraryScreenFactsAndFormsFollowTheRecords()
    {
        using var prepared = PrepareLibrary();
        var model = ModelBuilder.Build(ConsumerConfig.Load(prepared.Path));
        var plan = SyncPlan.Build(model);
        var file = Assert.Single(
            plan.Files,
            candidate => candidate.AbsolutePath.EndsWith("screen-contracts.generated.ts", StringComparison.Ordinal));
        var text = file.Content;

        var record = ScreenBlock(text, "screen/library-app.loan");
        Assert.Contains("      read: \"use-case/lending.read-loan\",\n      identity: \"loan\",\n", record);
        Assert.Contains(
            "        { name: \"loan\", kind: \"id\" },\n        { name: \"copy\", kind: \"id\" },\n        { name: \"reader\", kind: \"text\" },\n        { name: \"dueDate\", kind: \"date\" },\n",
            record);
        Assert.DoesNotContain("list-loans", record);

        var extend = ScreenBlock(text, "screen/library-app.loan-extend");
        Assert.Contains("      command: \"use-case/lending.extend-loan\",\n", extend);
        Assert.Contains(
            "        { name: \"loanId\", kind: \"id\", required: true, identifies: \"aggregate/lending.loan\", fromRoute: \"loanId\" },\n"
            + "        { name: \"days\", kind: \"integer\", required: true },\n",
            extend);
        Assert.DoesNotContain("name: \"readerId\"", extend);

        Assert.DoesNotContain("form: {", ScreenBlock(text, "screen/library-app.loan"));
    }

    /// <summary>
    ///     The library settings, report and workbench contracts follow their records: the settings screen has a section for each
    ///     command in record order; the report reads its list query, not the read of one loan, and its exports hold the
    ///     offered commands only; the workbench reads one loan and decides with each command it offers, not with its list.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedLibrarySettingsReportAndWorkbenchFollowTheRecords()
    {
        using var prepared = PrepareLibrary();
        var model = ModelBuilder.Build(ConsumerConfig.Load(prepared.Path));
        var text = Assert.Single(
            SyncPlan.Build(model).Files,
            candidate => candidate.AbsolutePath.EndsWith("screen-contracts.generated.ts", StringComparison.Ordinal)).Content;

        var settings = ScreenBlock(text, "screen/library-app.settings");
        Assert.True(
            settings.IndexOf("use-case/lending.extend-loan", StringComparison.Ordinal)
                < settings.IndexOf("use-case/lending.return-copy", StringComparison.Ordinal),
            "The settings sections render in record order.");
        Assert.Contains("{ name: \"days\", kind: \"integer\", required: true },", settings);
        Assert.Contains("{ name: \"loanId\", kind: \"id\", required: true, identifies: \"aggregate/lending.loan\" },", settings);

        var report = ScreenBlock(text, "screen/library-app.loan-report");
        Assert.Contains("      query: \"use-case/lending.list-loans\",\n", report);
        Assert.Contains("      parameters: [] as const,\n", report);
        Assert.Contains("{ name: \"loan\", kind: \"id\" },", report);
        Assert.Contains("{ name: \"copy\", kind: \"id\" },", report);
        Assert.Contains("{ name: \"reader\", kind: \"text\" },", report);
        Assert.Contains("{ name: \"dueDate\", kind: \"date\" },", report);
        Assert.Contains("      exports: [] as const,\n", report);
        Assert.DoesNotContain("use-case/lending.read-loan\"", report);

        var workbench = ScreenBlock(text, "screen/library-app.loan-review");
        Assert.Contains("      read: \"use-case/lending.read-loan\",\n      identity: \"loanId\",\n", workbench);
        Assert.Contains(
            "          command: \"use-case/lending.extend-loan\",\n"
            + "          fields: [\n"
            + "            { name: \"loanId\", kind: \"id\", required: true, identifies: \"aggregate/lending.loan\", fromRoute: \"loanId\" },\n",
            workbench);
        Assert.True(
            workbench.IndexOf("use-case/lending.extend-loan", StringComparison.Ordinal)
                < workbench.IndexOf("use-case/lending.return-copy", StringComparison.Ordinal),
            "The decisions render in record order.");
        Assert.DoesNotContain("command: \"use-case/lending.list-loans\"", workbench);
    }

    /// <summary>The library wizard renders its one command as its form, from the record that places the hold.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedLibraryWizardRendersItsCommandAsAForm()
    {
        var model = ModelBuilder.Build(ConsumerConfig.Load(TestCli.Fixture("Model/large")));
        var text = Assert.Single(
            SyncPlan.Build(model).Files,
            candidate => candidate.AbsolutePath.EndsWith("screen-contracts.generated.ts", StringComparison.Ordinal)).Content;

        Assert.Contains("    form: {\n      command: \"use-case/lending.place-hold\",\n", ScreenBlock(text, "screen/library-app.place-hold"));
    }

    /// <summary>Prepares the large fixture copy with the extra screens these tests render.</summary>
    /// <returns>The temp folder holding the prepared fixture; the caller deletes it.</returns>
    static TempFolder PrepareLibrary()
    {
        var temp = ModelFixture.Prepare("large");
        WriteScreen(temp.Path, "library-app.loan-extend", "Extend Loan", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"]);
        WriteScreen(temp.Path, "library-app.settings", "Library Settings", "/settings", "settings", ["use-case/lending.extend-loan", "use-case/lending.return-copy"]);
        WriteScreen(temp.Path, "library-app.loan-report", "Loan Report", "/loan-report", "report", ["use-case/lending.list-loans"]);
        WriteScreen(temp.Path, "library-app.loan-review", "Loan Review", "/loans/{loanId}/review", "workbench", ["use-case/lending.read-loan", "use-case/lending.extend-loan", "use-case/lending.return-copy"]);
        return temp;
    }

    /// <summary>Writes one screen record into the library app entry point of a prepared fixture copy.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The screen name after the prefix, such as library-app.loan-extend.</param>
    /// <param name="title">The screen title.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="offers">The offered use-case identifiers, in record order.</param>
    static void WriteScreen(string root, string name, string title, string route, string archetype, string[] offers)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        var yaml = "type: screen\n"
            + $"id: screen/{name}\n"
            + $"title: {title}\n"
            + $"summary: {title} screen written by the test.\n"
            + $"route: {route}\n"
            + "offers:\n"
            + string.Concat(offers.Select(offer => $"- {offer}\n"))
            + $"job: The reader uses the {title} screen.\n"
            + $"archetype: {archetype}\n"
            + "states:\n"
            + "- name: loading\n"
            + "  shows: The facts show as placeholders while they load.\n"
            + "- name: error\n"
            + "  shows: The page says the facts are unavailable and offers to try again.\n";
        File.WriteAllText(Path.Combine(folder, $"{name}.yaml"), yaml);
    }

    /// <summary>The text of one screen's object in the generated contracts, from its key to its closing line.</summary>
    /// <param name="text">The generated contracts file.</param>
    /// <param name="screenId">The screen record id.</param>
    /// <returns>The screen's block.</returns>
    private static string ScreenBlock(string text, string screenId)
    {
        var start = text.IndexOf($"  \"{screenId}\": {{", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The contracts hold no screen '{screenId}'.");
        var end = text.IndexOf("\n  },\n", start, StringComparison.Ordinal);
        return text[start..end];
    }

    /// <summary>Closed sets render as nested C# classes with sanitized constant names.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ClosedSetsRenderAsNestedClasses()
    {
        var sets = new List<ClosedSetsRenderer.ClosedSet>
        {
            new("rule-table/lending.loan-kind", "loan-kind", ["standard", "reference-only", "48-hour"]),
        };

        var text = ClosedSetsRenderer.RenderDotnet("lending", sets, "Library.Lending");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("public static class LendingClosedSets", text);
        Assert.Contains("public static class LoanKind", text);
        Assert.Contains("public const string Standard = \"standard\";", text);
        Assert.Contains("public const string ReferenceOnly = \"reference-only\";", text);
        Assert.Contains("public const string _48Hour = \"48-hour\";", text);
    }

    /// <summary>A closed-set value with no word reads as Value, and a repeated name takes a numeric suffix.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ClosedSetNamesStayValidAndUnique()
    {
        Assert.Equal("Value", SyncNaming.SanitizeConstName("---"));

        var taken = new HashSet<string>(StringComparer.Ordinal);

        Assert.Equal("AB", SyncNaming.UniqueName("AB", taken));
        Assert.Equal("AB2", SyncNaming.UniqueName("AB", taken));
    }

    /// <summary>Module placeholders resolve both spellings, and literals escape quotes and backslashes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NamingResolvesPlaceholdersAndEscapesLiterals()
    {
        Assert.Equal("Library.Lending", SyncNaming.ResolveModule("Library.{Module}", "lending"));
        Assert.Equal("apps/lending", SyncNaming.ResolveModule("apps/{module}", "lending"));
        Assert.Equal("say \\\"hi\\\" \\\\ ok", SyncNaming.EscapeLiteral("say \"hi\" \\ ok"));
        Assert.Equal("a &amp; &lt;b&gt;", SyncNaming.EscapeXml("a & <b>"));
    }

    /// <summary>Refusal wiring renders a refusal map pointing at the refusal constants, message contracts render in identifier order, and module wiring delegates to both focused classes without duplicating their tables.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleWiringRendersRefusalMapAndMessageContracts()
    {
        var entries = new List<RefusalEntry>
        {
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "loans"),
        };
        var uses = new List<ModuleWiringRenderer.WiredUseCase>
        {
            new("use-case/lending.list-loans", "query"),
            new("use-case/lending.borrow-copy", "command"),
        };
        var services = new ModuleWiringRenderer.GeneratedServices([], [], [], []);

        var refusalText = ModuleWiringRenderer.RenderRefusalWiringDotnet("lending", entries, "Library.Lending", services);
        var contractsText = ModuleWiringRenderer.RenderMessageContractsDotnet("lending", uses, "Library.Lending");
        var moduleText = ModuleWiringRenderer.RenderModuleWiringDotnet("lending", "Library.Lending", services);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", refusalText);
        Assert.Contains("namespace Library.Lending;", refusalText);
        Assert.Contains("public static class LendingRefusalWiring", refusalText);
        Assert.Contains("[\"lending.copy-not-available\"] = LendingRefusalCodes.CopyNotAvailable,", refusalText);
        Assert.Contains("[\"lending.loan-not-active\"] = LendingRefusalCodes.LoanNotActive,", refusalText);
        Assert.Contains("public static void AddLendingRefusalMap(System.Collections.Generic.IDictionary<string, string> registry)", refusalText);
        Assert.True(
            refusalText.IndexOf("CopyNotAvailable", StringComparison.Ordinal) < refusalText.IndexOf("LoanNotActive", StringComparison.Ordinal),
            "Refusals order by code.");

        Assert.Contains("public static class LendingMessageContracts", contractsText);
        Assert.Contains("new LendingMessageContract(\"use-case/lending.borrow-copy\", \"command\"),", contractsText);
        Assert.Contains("new LendingMessageContract(\"use-case/lending.list-loans\", \"query\"),", contractsText);
        Assert.Contains("public static IServiceCollection AddLendingMessageContracts(this IServiceCollection services)", contractsText);
        Assert.True(
            contractsText.IndexOf("use-case/lending.borrow-copy", StringComparison.Ordinal) < contractsText.IndexOf("use-case/lending.list-loans", StringComparison.Ordinal),
            "Contracts order by identifier.");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", moduleText);
        Assert.Contains("using Microsoft.Extensions.DependencyInjection;", moduleText);
        Assert.Contains("namespace Library.Lending;", moduleText);
        Assert.Contains("public static class LendingModuleWiring", moduleText);
        Assert.Contains("LendingRefusalWiring.ContributeGeneratedRefusals(messaging.Refusals);", moduleText);
        Assert.Contains("LendingRecurringJobWiring.AddRecurringJobs(commands);", moduleText);
        Assert.Contains("liteBus.AddOutbox(LendingOutboxWiring.ConfigureGeneratedOutbox);", moduleText);
        Assert.Contains("LendingMessageContracts.AddLendingMessageContracts(services);", moduleText);
        Assert.DoesNotContain("[\"lending.copy-not-available\"] =", moduleText);
        Assert.DoesNotContain("new LendingMessageContract(", moduleText);
        Assert.DoesNotContain("LendingRefusalCodes.", moduleText);
    }

    /// <summary>Refusal wiring, message contracts, and module wiring render empty tables when a module states no refusal and no use case.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleWiringRendersEmptyTables()
    {
        var services = new ModuleWiringRenderer.GeneratedServices([], [], [], []);
        var refusalText = ModuleWiringRenderer.RenderRefusalWiringDotnet("lending", [], "Library.Lending", services);
        var contractsText = ModuleWiringRenderer.RenderMessageContractsDotnet("lending", [], "Library.Lending");
        var moduleText = ModuleWiringRenderer.RenderModuleWiringDotnet("lending", "Library.Lending", services);

        Assert.Contains("public static class LendingRefusalWiring", refusalText);
        Assert.Contains("public static class LendingMessageContracts", contractsText);
        Assert.Contains("public static class LendingModuleWiring", moduleText);
        Assert.Contains("RefusalMap", refusalText);
        Assert.Contains("MessageContracts", contractsText);
        Assert.DoesNotContain("LendingRefusalCodes.", refusalText);
        Assert.DoesNotContain("new LendingMessageContract(", contractsText);
        Assert.DoesNotContain("LendingRefusalCodes.", moduleText);
        Assert.DoesNotContain("new LendingMessageContract(", moduleText);
    }

    /// <summary>A GET operation renders its route identities and query inputs as separate FromRoute and FromQuery records, binds them with AsParameters, constrains the typed route parameter to guid, and declares summary, description, authorization and endpoint metadata on the mapped route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GetOperationRendersRouteAndQueryStringBindings()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.read-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Read Loan", "summary": "Reads one loan.", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans/{loanId}"}, "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "loanId", "meaning": "The loan to read.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller"}, {"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var route = WebApiTransportRenderer.RenderRouteDotnet(record, "ReadLoan", "Library.Lending.WebApi.Loans.ReadLoan.Requests", "Library.{Module}");
        var queryString = WebApiTransportRenderer.RenderQueryStringDotnet(record, "ReadLoan", "Library.Lending.WebApi.Loans.ReadLoan.Requests", "Library.{Module}");
        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "ReadLoan", "Library.Lending.WebApi.Loans.ReadLoan",
            "Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs",
            "Library.Lending.WebApi.Loans.ReadLoan.Requests",
            "Library.Lending.WebApi.Loans.ReadLoan.Responses",
            "Library.{Module}", model);

        Assert.Contains("public sealed record ReadLoanRoute(", route);
        Assert.Contains("[FromRoute] LoanId LoanId", route);
        Assert.Contains("/// <implements>use-case/lending.read-loan#route</implements>", route);
        Assert.Contains("using Microsoft.AspNetCore.Mvc;", route);
        Assert.DoesNotContain("[FromQuery", route);
        Assert.Contains("public sealed record ReadLoanQueryString(", queryString);
        Assert.Contains("[FromQuery(Name = \"status\")] string? Status", queryString);
        Assert.Contains("/// <implements>use-case/lending.read-loan#query-string</implements>", queryString);
        Assert.DoesNotContain("[FromRoute]", queryString);
        Assert.Contains("[AsParameters] ReadLoanRoute route", endpoint);
        Assert.Contains("[AsParameters] ReadLoanQueryString query", endpoint);
        Assert.Contains("group.MapGet(\"/api/lending/loans/{loanId:guid}\", HandleAsync)", endpoint);
        Assert.Contains(".WithSummary(\"Reads one loan.\")", endpoint);
        Assert.Contains(".WithDescription(\"Reads one loan.\")", endpoint);
        Assert.Contains(".RequireAuthorization(\"permission/read-loans\")", endpoint);
        Assert.Contains(".WithMetadata(new LiteSpecEndpointMetadata(\"use-case/lending.read-loan\", \"query\", [\"permission/read-loans\"], [], []))", endpoint);
        Assert.Contains("new ReadLoanQuery(route.LoanId, query.Status)", endpoint);
        Assert.Contains("Task<Ok<ReadLoanResponse>>", endpoint);
        Assert.DoesNotContain("ReadLoanRequest request", endpoint);
    }

    /// <summary>A POST operation keeps its JSON body request and its separate route parameters, with no AsParameters query binding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PostOperationKeepsBodyRequestAndSeparateRouteParameters()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "http": {"method": "POST", "route": "/api/lending/loans/{copyId}"}, "access": {"grant": "permission/borrow-copy", "tenant": "own"}, "inputs": [{"name": "copyId", "meaning": "The copy to borrow.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}, {"name": "note", "meaning": "A note on the borrowing.", "type": "text", "required": false, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The loan that was made.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "BorrowCopy", "Library.Lending.WebApi.Loans.BorrowCopy",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Outputs",
            "Library.Lending.WebApi.Loans.BorrowCopy.Requests",
            "Library.Lending.WebApi.Loans.BorrowCopy.Responses",
            "Library.{Module}", model);

        Assert.Contains("BorrowCopyRequest request", endpoint);
        Assert.Contains("CopyId copyId", endpoint);
        Assert.Contains("\"/api/lending/loans/{copyId:guid}\"", endpoint);
        Assert.Contains("new BorrowCopyCommand(copyId, request.Note)", endpoint);
        Assert.DoesNotContain("[AsParameters]", endpoint);
        Assert.DoesNotContain("QueryString", endpoint);
        Assert.DoesNotContain("query.Note", endpoint);
    }

    /// <summary>A declared refusal with a stated status renders ProducesProblem for that status, a Results union return type, and the refusal code in the endpoint metadata; an anonymous grant with no stated status renders neither authorization nor problem declarations.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DeclaredRefusalStatusRendersProducesProblemAndResultsUnion()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Records(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans"}, "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The listed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}, "results": [{"outcome": "refusal", "meaning": "The loan is already returned.", "refusal": "refusal/lending.loan-not-active"}]}""")[0];
        var model = TestModel.Model(TestModel.Config(temp.Path), record);
        model.RefusalSets.Add(new RefusalEntry("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans") { Status = 404 });

        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Inputs",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Outputs",
            "Library.Lending.WebApi.Loans.ListLoans.Requests",
            "Library.Lending.WebApi.Loans.ListLoans.Responses",
            "Library.{Module}", model);

        Assert.Contains(".ProducesProblem(StatusCodes.Status404NotFound)", endpoint);
        Assert.Contains("Task<Results<Ok<ListLoansResponse>, ProblemHttpResult>>", endpoint);
        Assert.Contains("[new LiteSpecRefusal(\"lending.loan-not-active\", 404, \"not-found\")]", endpoint);

        var anonymous = TestModel.Record(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans"}, "access": {"grant": "anonymous", "tenant": "own"}, "inputs": [{"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The listed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");
        var bareModel = TestModel.Model(TestModel.Config(temp.Path), anonymous);

        var bare = WebApiTransportRenderer.RenderEndpointDotnet(
            anonymous, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Inputs",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Outputs",
            "Library.Lending.WebApi.Loans.ListLoans.Requests",
            "Library.Lending.WebApi.Loans.ListLoans.Responses",
            "Library.{Module}", bareModel);

        Assert.Contains(".AllowAnonymous()", bare);
        Assert.DoesNotContain(".RequireAuthorization(", bare);
        Assert.DoesNotContain(".ProducesProblem(", bare);
        Assert.Contains("Task<Ok<ListLoansResponse>>", bare);
    }

    /// <summary>The created template of a 201 answer substitutes each placeholder from the matching response field; without a template the location is the route pattern literal.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CreatedTemplateSubstitutesResponseFieldsInLocation()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.register-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Register Loan", "kind": "command", "http": {"method": "POST", "route": "/api/lending/loans", "created": "/api/lending/loans/{loanId}"}, "inputs": [{"name": "note", "meaning": "A note on the loan.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The registered loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "RegisterLoan", "Library.Lending.WebApi.Loans.RegisterLoan",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Outputs",
            "Library.Lending.WebApi.Loans.RegisterLoan.Requests",
            "Library.Lending.WebApi.Loans.RegisterLoan.Responses",
            "Library.{Module}", model);

        Assert.Contains("TypedResults.Created($\"/api/lending/loans/{result.LoanId}\"", endpoint);
        Assert.Contains("Task<Created<RegisterLoanResponse>>", endpoint);

        var plain = TestModel.Record(
            "use-case", "use-case/lending.register-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Register Loan", "kind": "command", "http": {"method": "POST", "route": "/api/lending/loans"}, "inputs": [{"name": "note", "meaning": "A note on the loan.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The registered loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        var plainEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            plain, "RegisterLoan", "Library.Lending.WebApi.Loans.RegisterLoan",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Outputs",
            "Library.Lending.WebApi.Loans.RegisterLoan.Requests",
            "Library.Lending.WebApi.Loans.RegisterLoan.Responses",
            "Library.{Module}", TestModel.Model(TestModel.Config(temp.Path), plain));

        Assert.Contains("TypedResults.Created(\"/api/lending/loans\",", plainEndpoint);
        Assert.DoesNotContain("{result.LoanId}", plainEndpoint);
    }

    /// <summary>The created template of a 201 answer substitutes mixed route, request and response placeholders into an interpolated location expression.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CreatedTemplateSubstitutesMixedRouteAndResponseFieldsInLocation()
    {
        using var temp = TestCli.Temp("sync");
        var postWithRoute = TestModel.Record(
            "use-case", "use-case/lending.register-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Register Loan", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies/{copyId}/loans", "created": "/api/lending/copies/{copyId}/loans/{loanId}"}, "inputs": [{"name": "copyId", "meaning": "The copy to register the loan on.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}, {"name": "note", "meaning": "A note on the loan.", "type": "text", "required": false, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The registered loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        var postRouteEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            postWithRoute, "RegisterLoan", "Library.Lending.WebApi.Loans.RegisterLoan",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Outputs",
            "Library.Lending.WebApi.Loans.RegisterLoan.Requests",
            "Library.Lending.WebApi.Loans.RegisterLoan.Responses",
            "Library.{Module}", TestModel.Model(TestModel.Config(temp.Path), postWithRoute));

        Assert.Contains("TypedResults.Created($\"/api/lending/copies/{copyId}/loans/{result.LoanId}\"", postRouteEndpoint);

        var postWithRequestInput = TestModel.Record(
            "use-case", "use-case/lending.register-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Register Loan", "kind": "command", "http": {"method": "POST", "route": "/api/lending/loans", "created": "/api/lending/shelves/{shelf}/loans/{loanId}"}, "inputs": [{"name": "shelf", "meaning": "The shelf code.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The registered loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        var postRequestEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            postWithRequestInput, "RegisterLoan", "Library.Lending.WebApi.Loans.RegisterLoan",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Outputs",
            "Library.Lending.WebApi.Loans.RegisterLoan.Requests",
            "Library.Lending.WebApi.Loans.RegisterLoan.Responses",
            "Library.{Module}", TestModel.Model(TestModel.Config(temp.Path), postWithRequestInput));

        Assert.Contains("TypedResults.Created($\"/api/lending/shelves/{request.Shelf}/loans/{result.LoanId}\"", postRequestEndpoint);

        var bodylessWithRoute = TestModel.Record(
            "use-case", "use-case/lending.register-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Register Loan", "kind": "command", "http": {"method": "DELETE", "route": "/api/lending/copies/{copyId}/loans", "created": "/api/lending/copies/{copyId}/loans/{loanId}"}, "inputs": [{"name": "copyId", "meaning": "The copy to register the loan on.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The registered loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        var bodylessEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            bodylessWithRoute, "RegisterLoan", "Library.Lending.WebApi.Loans.RegisterLoan",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.RegisterLoan.Outputs",
            "Library.Lending.WebApi.Loans.RegisterLoan.Requests",
            "Library.Lending.WebApi.Loans.RegisterLoan.Responses",
            "Library.{Module}", TestModel.Model(TestModel.Config(temp.Path), bodylessWithRoute));

        Assert.Contains("TypedResults.Created($\"/api/lending/copies/{route.CopyId}/loans/{result.LoanId}\"", bodylessEndpoint);
    }

    /// <summary>An endpoint maps through Map only and binds a verified-claim input through the verified session the model conventions select, whatever persistence dialect the five-property sync target states.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EndpointBindsVerifiedSessionAndMapsThroughMap()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.borrow-copy", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Borrow Copy", "kind": "command", "http": {"method": "POST", "route": "/api/lending/loans"}, "inputs": [{"name": "readerId", "meaning": "The signed-in reader borrowing the copy.", "type": "id", "identifies": "actor/reader", "required": false, "origin": "verified-claim", "verifiedBy": "entry-point/library-app"}], "outputs": [{"name": "loanId", "meaning": "The loan that was made.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);
        var target = new SyncTarget(
            "webapi-transport", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "marten");

        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "BorrowCopy", "Library.Lending.WebApi.Loans.BorrowCopy",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Outputs",
            "Library.Lending.WebApi.Loans.BorrowCopy.Requests",
            "Library.Lending.WebApi.Loans.BorrowCopy.Responses",
            "Library.{Module}", model, target);

        Assert.Contains("VerifiedSession session", endpoint);
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", endpoint);
        Assert.Contains("session.ReaderId", endpoint);
        Assert.DoesNotContain("MapEndpoint", endpoint);
        Assert.DoesNotContain("VerifiedWorkspace", endpoint);

        var fallback = new SyncTarget(
            "webapi-transport", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "efcore");
        var fallbackEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "BorrowCopy", "Library.Lending.WebApi.Loans.BorrowCopy",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Outputs",
            "Library.Lending.WebApi.Loans.BorrowCopy.Requests",
            "Library.Lending.WebApi.Loans.BorrowCopy.Responses",
            "Library.{Module}", model, fallback);

        Assert.Contains("VerifiedSession session", fallbackEndpoint);
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", fallbackEndpoint);
        Assert.DoesNotContain("MapEndpoint", fallbackEndpoint);
    }

    /// <summary>A void endpoint with no outputs emits <c>NoContent</c> (not <c>NoContentHttpResult</c>) in both direct and <c>Results</c> union signatures.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VoidCommandRendersNoContentResultType()
    {
        using var temp = TestCli.Temp("sync");
        var plain = TestModel.Record(
            "use-case", "use-case/lending.retire-copy", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Retire Copy", "kind": "command", "http": {"method": "DELETE", "route": "/api/lending/copies/{copyId}"}, "inputs": [{"name": "copyId", "meaning": "The copy to retire.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": []}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), plain);

        var plainEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            plain, "RetireCopy", "Library.Lending.WebApi.Copies.RetireCopy",
            "Library.Lending.Application.UseCases.Copies.RetireCopy.Inputs",
            "Library.Lending.Application.UseCases.Copies.RetireCopy.Outputs",
            "Library.Lending.WebApi.Copies.RetireCopy.Requests",
            "Library.Lending.WebApi.Copies.RetireCopy.Responses",
            "Library.{Module}", model);

        Assert.Contains("private static async Task<NoContent> HandleAsync(", plainEndpoint);
        Assert.Contains("return TypedResults.NoContent();", plainEndpoint);
        Assert.DoesNotContain("NoContentHttpResult", plainEndpoint);

        var withRefusal = TestModel.Records(
            "use-case", "use-case/lending.retire-copy", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Retire Copy", "kind": "command", "http": {"method": "DELETE", "route": "/api/lending/copies/{copyId}"}, "inputs": [{"name": "copyId", "meaning": "The copy to retire.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": [], "results": [{"outcome": "refusal", "meaning": "The copy is on loan.", "refusal": "refusal/lending.copy-on-loan"}]}""")[0];
        var refusalModel = TestModel.Model(TestModel.Config(temp.Path), withRefusal);
        refusalModel.RefusalSets.Add(new RefusalEntry("lending", "lending.copy-on-loan", "The copy is on loan.", "refusals.yaml", "copies") { Status = 409 });

        var refusalEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            withRefusal, "RetireCopy", "Library.Lending.WebApi.Copies.RetireCopy",
            "Library.Lending.Application.UseCases.Copies.RetireCopy.Inputs",
            "Library.Lending.Application.UseCases.Copies.RetireCopy.Outputs",
            "Library.Lending.WebApi.Copies.RetireCopy.Requests",
            "Library.Lending.WebApi.Copies.RetireCopy.Responses",
            "Library.{Module}", refusalModel);

        Assert.Contains("private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(", refusalEndpoint);
        Assert.DoesNotContain("NoContentHttpResult", refusalEndpoint);
    }

    /// <summary>JoinPascalNames deduplicates overlapping word seams and leading acronyms, and AppendSuffixOnce guards trailing duplicates.</summary>
    /// <param name="left">The left PascalCase name.</param>
    /// <param name="right">The right PascalCase name.</param>
    /// <param name="expected">The expected joined name.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("BankStatement", "StatementAlreadyImported", "BankStatementAlreadyImported")]
    [InlineData("SourceDocument", "DocumentClosed", "SourceDocumentClosed")]
    [InlineData("FinancialYear", "YearClosed", "FinancialYearClosed")]
    [InlineData("FixedAsset", "AssetDisposed", "FixedAssetDisposed")]
    [InlineData("AgentConnection", "ConnectionEnded", "AgentConnectionEnded")]
    [InlineData("VatReturn", "ReturnRecorded", "VatReturnRecorded")]
    [InlineData("IcpDeclaration", "IcpRecorded", "IcpDeclarationRecorded")]
    [InlineData("Loan", "LoanBorrowed", "LoanBorrowed")]
    [InlineData("Books", "BooksWithheldData", "BooksWithheldData")]
    public void JoinPascalNamesDeduplicatesSeams(string left, string right, string expected)
    {
        Assert.Equal(expected, SyncNaming.JoinPascalNames(left, right));
    }

    /// <summary>AppendSuffixOnce prevents doubled suffixes while appending absent ones.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AppendSuffixOncePreventsDoubledSuffixes()
    {
        Assert.Equal("OpenItemRow", SyncNaming.AppendSuffixOnce("OpenItemRow", "Row"));
        Assert.Equal("KeptLineRow", SyncNaming.AppendSuffixOnce("KeptLine", "Row"));
    }

    /// <summary>IndefiniteArticle selects a or an by opening sound, including acronyms.</summary>
    /// <param name="phrase">The noun phrase following the article.</param>
    /// <param name="expected">The expected indefinite article.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("entry", "an")]
    [InlineData("invoice", "an")]
    [InlineData("ID", "an")]
    [InlineData("ICP", "an")]
    [InlineData("URL", "a")]
    [InlineData("statement", "a")]
    [InlineData("user", "a")]
    [InlineData("hour", "an")]
    public void IndefiniteArticleMatchesOpeningSound(string phrase, string expected)
    {
        Assert.Equal(expected, SyncNaming.IndefiniteArticle(phrase));
    }

    /// <summary>FileHeaderLines emits the unified unspaced auto-generated header and nullable directive.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FileHeaderLinesMatchesUnifiedHeader()
    {
        Assert.Equal(
            [SyncNaming.HeaderLine, "// <auto-generated/>", "#nullable enable", ""],
            SyncNaming.FileHeaderLines());
    }

    /// <summary>TrimUsings removes unused BCL namespaces while retaining referenced BCL and project namespaces.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TrimUsingsPrunesUnusedBclNamespaces()
    {
        var trimmed = SyncNaming.TrimUsings(
            ["System", "System.Collections.Generic", "System.Linq", "Library.Kernel.Values", "Library.Lending"],
            "public sealed class Copy { public Guid Id { get; init; } public Money Price { get; init; } }",
            "Library.Lending");

        Assert.Equal(["Library.Kernel.Values", "System"], trimmed);
    }

    /// <summary>RenderDataClass emits a sealed class with an explicit constructor, documented parameters, init properties, and trace marks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderDataClassEmitsCanonicalSealedClass()
    {
        var lines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            "LoanBorrowedDomainEventItemRow",
            "One borrowed item row.",
            [SyncNaming.ImplementsLine("domain-event/lending.loan-borrowed", "payload")],
            [
                new SyncNaming.DataClassProperty("CopyId", "copyId", "CopyId", "The borrowed copy identity."),
                new SyncNaming.DataClassProperty("LineIndex", "lineIndex", "int", "The line position."),
            ]));
        var text = SyncNaming.JoinLines(lines);

        Assert.Contains("/// <implements>domain-event/lending.loan-borrowed#payload</implements>", text);
        Assert.Contains("internal sealed class LoanBorrowedDomainEventItemRow", text);
        Assert.Contains("public LoanBorrowedDomainEventItemRow(", text);
        Assert.Contains("/// <param name=\"copyId\">The borrowed copy identity.</param>", text);
        Assert.Contains("public CopyId CopyId { get; init; }", text);
        Assert.Contains("public int LineIndex { get; init; }", text);
    }

    /// <summary>Reads the rendered decision word by event id from the dictionary entries of a synced table.</summary>
    /// <param name="text">The synced table text.</param>
    /// <returns>The decision word by event identifier.</returns>
    static Dictionary<string, string> DecisionValues(string text)
    {
        var constants = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();

            if (trimmed.StartsWith("public const string ", StringComparison.Ordinal)
                && trimmed.EndsWith(';'))
            {
                var rest = trimmed["public const string ".Length..^1].Split(" = ");
                constants[rest[0]] = rest[1].Trim('"');
            }
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();

            if (trimmed.StartsWith("[\"", StringComparison.Ordinal) && trimmed.EndsWith(','))
            {
                var id = trimmed[2..trimmed.IndexOf("\"]", StringComparison.Ordinal)];
                var constant = trimmed[(trimmed.IndexOf("] = ", StringComparison.Ordinal) + 4)..^1];

                Assert.True(constants.TryGetValue(constant, out var value), $"The table holds no constant '{constant}'.");
                values[id] = value;
            }
        }

        return values;
    }
}
