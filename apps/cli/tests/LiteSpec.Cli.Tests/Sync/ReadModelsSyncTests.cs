using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one flat read-model document per read-model record.</summary>
public sealed class ReadModelsSyncTests
{
    /// <summary>A read model keyed by an aggregate renders as a public sealed class carrying its declared fields, with no repeated identity parameter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelRendersAsAFlatSealedClassWithItsDeclaredFields()
    {
        var text = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.reimbursed-loan",
                "reimbursed-loan",
                "Loans reimbursed to their readers.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("amount", "Money"),
                ],
                KeyType: "LoanId",
                KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
                KeyFields: []),
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("using Library.Lending.Domain.Loans.Identifiers;", text);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", text);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan</implements>", text);
        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.Contains(
            "    public ReimbursedLoan(\n"
            + "        LoanId loanId,\n"
            + "        Money amount)\n"
            + "    {\n"
            + "        LoanId = loanId;\n"
            + "        Amount = amount;\n"
            + "    }",
            text);
        Assert.Contains("/// <param name=\"loanId\">The loan id.</param>", text);
        Assert.Contains("/// <summary>The amount.</summary>\n    public Money Amount { get; init; }", text);
        Assert.Contains("    public LoanId LoanId { get; init; }", text);
        Assert.DoesNotContain("sealed record ReimbursedLoan", text);
        Assert.DoesNotContain("record struct ReimbursedLoanKey", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>A read model keyed by a tuple renders its composite key struct into its own file, beside the document class, deterministically.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TupleKeyedReadModelRendersACompositeKeyDeterministically()
    {
        var model = new ReadModelsRenderer.ReadModel(
            "read-model/lending.shelf-count",
            "shelf-count",
            "Copies counted per shelf.",
            [
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
                new DomainEventsRenderer.DomainEventField("copyCount", "int"),
            ],
            KeyType: null,
            KeyNamespace: null,
            KeyFields:
            [
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
            ]);

        var first = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ShelfCounts");
        var second = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ShelfCounts");
        var keyFirst = ReadModelsRenderer.RenderKeyDotnet(model, "Library.Lending.ReadModels.ShelfCounts");
        var keySecond = ReadModelsRenderer.RenderKeyDotnet(model, "Library.Lending.ReadModels.ShelfCounts");

        Assert.Equal(first, second);
        Assert.Equal(keyFirst, keySecond);
        Assert.DoesNotContain("record struct ShelfCountKey(", first);
        Assert.Contains("public readonly record struct ShelfCountKey(", keyFirst);
        Assert.Contains("    string ShelfLabel);", keyFirst);
        Assert.Contains("/// <param name=\"ShelfLabel\">The shelf label.</param>", keyFirst);
        Assert.Contains("/// <implements>read-model/lending.shelf-count#key</implements>", keyFirst);
        Assert.DoesNotContain("sealed record ShelfCount(", keyFirst);
        Assert.Contains("public sealed class ShelfCount\n{", first);
        Assert.Contains("        ShelfCountKey id,", first);
        Assert.Contains("/// <param name=\"id\">The composite key of the shelf-count read model.</param>", first);
        Assert.Contains("    public ShelfCountKey Id { get; init; }", first);
        Assert.Contains("    public string ShelfLabel { get; init; }", first);
        Assert.Contains("    public int CopyCount { get; init; }", first);
        Assert.DoesNotContain("sealed record ShelfCount(", first);
    }

    /// <summary>A read model whose record states no summary renders a composed summary sentence, never its bare record identifier.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelWithoutSummaryComposesASummarySentence()
    {
        var text = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.reimbursed-loan",
                "reimbursed-loan",
                "",
                [
                    new DomainEventsRenderer.DomainEventField("amount", "Money"),
                ],
                KeyType: null,
                KeyNamespace: null,
                KeyFields: []),
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("/// <summary>One reimbursed loan read model.</summary>", text);
        Assert.DoesNotContain("/// <summary>read-model/lending.reimbursed-loan</summary>", text);
    }

    /// <summary>An EF Core class-style read model with no fields renders an explicit parameterless constructor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreClassStyleEmptyReadModelRendersAParameterlessConstructor()
    {
        var text = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.shelf-note",
                "shelf-note",
                "Notes left on a shelf.",
                [],
                KeyType: null,
                KeyNamespace: null,
                KeyFields: [],
                RequiresVersion: false,
                UseClassStyle: true),
            "Library.Lending.ReadModels.ShelfNotes");

        Assert.Contains("internal sealed class ShelfNote\n{", text);
        Assert.Contains("    /// <summary>Creates a new <see cref=\"ShelfNote\"/>.</summary>\n    internal ShelfNote()\n    {\n    }", text);
    }

    /// <summary>A standalone nested row whose record states no summary renders a composed summary sentence, never its bare type name.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NestedRowWithoutSummaryComposesASummarySentence()
    {
        var model = new ReadModelsRenderer.ReadModel(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "Loans reimbursed to their readers.",
            [
                new DomainEventsRenderer.DomainEventField("amount", "Money"),
            ],
            KeyType: null,
            KeyNamespace: null,
            KeyFields: []);
        var nested = new ReadModelsRenderer.NestedFieldRecord(
            "ReimbursedLoanLineRow",
            "",
            [
                new DomainEventsRenderer.DomainEventField("label", "string"),
            ]);
        var text = ReadModelsRenderer.RenderNestedFieldDotnet(
            model,
            nested,
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("/// <summary>One line row entry carried by ReimbursedLoan.</summary>", text);
        Assert.DoesNotContain("/// <summary>ReimbursedLoanLineRow</summary>", text);
        Assert.DoesNotContain("/// <summary>ReimbursedLoanLineRow.</summary>", text);
    }

    /// <summary>The sync plan collects one document file per read-model record under the module ReadModels folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneFilePerReadModel()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models"));

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoan.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", file.Content);
        Assert.Contains("public sealed class ReimbursedLoan\n{", file.Content);
        Assert.Contains("/// <param name=\"amount\">The reimbursed amount.</param>", file.Content);
        Assert.Contains("public Money Amount { get; init; }", file.Content);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan</implements>", file.Content);
    }

    /// <summary>A hand-written non-partial read model under the document file name suppresses the generated document and records the suppression on the audit sink.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenReadModelSuppressesTheGeneratedDocument()
    {
        using var temp = SuppressionModel(out var folder);
        WriteHandReadModel(folder, "ReimbursedLoan.cs", "internal sealed record ReimbursedLoan(LoanId LoanId);");
        var model = SuppressionFixtureModel(temp);
        var audit = new List<SyncPlan.SyncAuditEntry>();

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(audit, entry => entry.Status == "suppressed");
        Assert.Equal("read-models", suppressed.Kind);
        Assert.Equal("read-model/lending.reimbursed-loan", suppressed.RecordId);
        Assert.Equal("file-name", suppressed.Trigger);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoan.cs").Replace('\\', '/'),
            suppressed.SuppressorPath ?? "");
    }

    /// <summary>A hand-written non-partial read model in another file of the folder suppresses the generated document, and a bypassed build renders it anyway.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonPartialReadModelInAnotherFileSuppressesAndBypassRenders()
    {
        using var temp = SuppressionModel(out var folder);
        WriteHandReadModel(folder, "ShelfNotes.cs", "internal sealed record ReimbursedLoan(LoanId LoanId);");
        var model = SuppressionFixtureModel(temp);
        var audit = new List<SyncPlan.SyncAuditEntry>();

        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models", AuditSink: audit));

        Assert.Empty(suppressed.Errors);
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        Assert.Equal("non-partial-type", Assert.Single(audit, entry => entry.Status == "suppressed").Trigger);

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models", BypassSuppression: true));

        Assert.Single(bypassed.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written partial companion declaring the read-model type suppresses the generated document and records the suppression on the audit sink, and a bypassed build renders it anyway.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialReadModelCompanionSuppressesTheGeneratedDocument()
    {
        using var temp = SuppressionModel(out var folder);
        WriteHandReadModel(folder, "ReimbursedLoan.cs", "internal sealed partial record ReimbursedLoan { }");
        var model = SuppressionFixtureModel(temp);
        var audit = new List<SyncPlan.SyncAuditEntry>();

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(audit, entry => entry.Status == "suppressed");
        Assert.Equal("read-models", suppressed.Kind);
        Assert.Equal("read-model/lending.reimbursed-loan", suppressed.RecordId);
        Assert.Equal("partial-companion", suppressed.Trigger);

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models", BypassSuppression: true));

        Assert.Single(bypassed.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>Declares SQLite with EF Core as the fixture .NET persistence choice, so EF Core shapes are convention-derived.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void DeclareEfCore(string root)
    {
        var file = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(file);
        const string modules = "    modules: apps/api/src/Modules/Library.Lending\n";

        Assert.Contains(modules, text);
        File.WriteAllText(file, text.Replace(
            modules,
            modules + "    persistence:\n      provider: sqlite\n      orm: efcore\n",
            StringComparison.Ordinal));
    }

    /// <summary>Declares PostgreSQL with EF Core as the fixture .NET persistence choice.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void DeclarePostgreSqlEfCore(string root)
    {
        var file = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(file);
        const string modules = "    modules: apps/api/src/Modules/Library.Lending\n";

        Assert.Contains(modules, text);
        File.WriteAllText(file, text.Replace(
            modules,
            modules + "    persistence:\n      provider: postgresql\n      orm: efcore\n",
            StringComparison.Ordinal));
    }

    /// <summary>Prepares the small fixture and returns its read-model folder.</summary>
    /// <param name="folder">The folder the generated read-model document lands in.</param>
    /// <returns>The prepared fixture.</returns>
    static TempFolder SuppressionModel(out string folder)
    {
        var temp = ModelFixture.Prepare("small");
        folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "ReadModels", "ReimbursedLoans");

        return temp;
    }

    /// <summary>Builds the model holding the one reimbursed-loan read model of the suppression fixture.</summary>
    /// <param name="temp">The prepared fixture.</param>
    /// <returns>The built model.</returns>
    static ProjectModel SuppressionFixtureModel(TempFolder temp)
    {
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        return TestModel.Model(TestModel.Config(temp.Path), record);
    }

    /// <summary>Writes one hand-written read-model file into the target folder.</summary>
    /// <param name="folder">The folder the generated document lands in.</param>
    /// <param name="fileName">The hand-written file name.</param>
    /// <param name="typeText">The type declaration text.</param>
    static void WriteHandReadModel(string folder, string fileName, string typeText)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, fileName),
            "namespace Library.Lending.ReadModels.ReimbursedLoans;\n\n" + typeText + "\n");
    }

    /// <summary>A read model whose dialect requires a Version renders it as the last parameter; without the requirement no Version appears.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelRendersAVersionPropertyOnlyWhenTheDialectRequiresIt()
    {
        var withVersion = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.reimbursed-loan",
                "reimbursed-loan",
                "Loans reimbursed to their readers.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("amount", "Money"),
                ],
                KeyType: "LoanId",
                KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
                KeyFields: [],
                RequiresVersion: true),
            "Library.Lending.ReadModels.ReimbursedLoans");
        var withoutVersion = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.reimbursed-loan",
                "reimbursed-loan",
                "Loans reimbursed to their readers.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("amount", "Money"),
                ],
                KeyType: "LoanId",
                KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
                KeyFields: []),
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("public sealed class ReimbursedLoan\n{", withVersion);
        Assert.Contains("        int version)", withVersion);
        Assert.Contains("    public int Version { get; init; }", withVersion);
        Assert.DoesNotContain("sealed record ReimbursedLoan", withVersion);
        Assert.DoesNotContain("Version", withoutVersion);
    }

    /// <summary>The EF Core class style renders a sealed class with a constructor and private-set properties, never a positional record.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreClassStyleRendersASealedClassWithPrivateSetters()
    {
        var text = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.reimbursed-loan",
                "reimbursed-loan",
                "Loans reimbursed to their readers.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("amount", "Money"),
                ],
                KeyType: "LoanId",
                KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
                KeyFields: [],
                RequiresVersion: true,
                UseClassStyle: true),
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.DoesNotContain("partial class ReimbursedLoan", text);
        Assert.Contains("public ReimbursedLoan(\n        LoanId loanId,\n        Money amount,\n        int version)", text);
        Assert.Contains("    public void ApplyUpdate(\n        LoanId loanId,\n        Money amount,\n        int version)", text);
        Assert.Contains("        LoanId = loanId;", text);
        Assert.Contains("    public LoanId LoanId { get; private set; }", text);
        Assert.Contains("    public Money Amount { get; private set; }", text);
        Assert.Contains("    public int Version { get; private set; }", text);
        Assert.Contains("/// <param name=\"amount\">The amount.</param>", text);
        Assert.Contains("/// <summary>The amount.</summary>\n    public Money Amount { get; private set; }", text);
        Assert.DoesNotContain("of the reimbursed-loan.", text);
        Assert.DoesNotContain("record ReimbursedLoan(", text);
        Assert.DoesNotContain('\r', text);
    }

    /// <summary>The sync plan renders the EF Core class style with Version under the closed sqlite and EF Core binding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanUnderEfCoreRendersTheClassStyleWithVersion()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclareEfCore(temp.Path);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/lending.loan-reimbursed#amount", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models"));

        var file = Assert.Single(plan.Files);
        Assert.Contains("public sealed class ReimbursedLoan", file.Content);
        Assert.Contains("public int Version { get; private set; }", file.Content);
        Assert.Contains("/// <param name=\"amount\">The reimbursed amount.</param>", file.Content);
        Assert.DoesNotContain("record ReimbursedLoan(", file.Content);
    }

    /// <summary>A Marten projector renders one sealed IEventHandler enricher per source event: latest and sum and count updates, an erasure, a removal, and creation on first sighting.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorRendersEventHandlersForFromAccumulateErasedByAndRemovedBy()
    {
        var projector = new ReadModelProjectorsRenderer.ReadModelProjector(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "lending",
            "Loans reimbursed to their readers.",
            Parameters:
            [
                new ReadModelProjectorsRenderer.ProjectorParameter("LoanId", "LoanId"),
                new ReadModelProjectorsRenderer.ProjectorParameter("Money", "Amount"),
                new ReadModelProjectorsRenderer.ProjectorParameter("int", "NoteCount"),
                new ReadModelProjectorsRenderer.ProjectorParameter("string", "ReaderNote"),
            ],
            HasSyntheticId: false,
            HasSyntheticVersion: false,
            Fields:
            [
                new ReadModelProjectorsRenderer.FieldProjection(
                    "loanId", "LoanId", "LoanId",
                    "domain-event/lending.loan-reimbursed", "loanId", "latest", null),
                new ReadModelProjectorsRenderer.FieldProjection(
                    "amount", "Amount", "Money",
                    "domain-event/lending.loan-reimbursed", "amount", "sum", null),
                new ReadModelProjectorsRenderer.FieldProjection(
                    "noteCount", "NoteCount", "int",
                    "domain-event/lending.loan-reimbursed", "noteCount", "count", null),
                new ReadModelProjectorsRenderer.FieldProjection(
                    "readerNote", "ReaderNote", "string",
                    "domain-event/lending.loan-reimbursed", "readerNote", "latest",
                    "module-event/lending.reader-note-erased"),
            ],
            RemovedByEventIds: ["domain-event/lending.loan-voided"],
            Events:
            [
                new ReadModelProjectorsRenderer.EventHandlerSpec(
                    "domain-event/lending.loan-reimbursed",
                    "LoanReimbursedDomainEvent",
                    "Library.Lending.Domain.Loans.Events",
                    "ProjectReimbursedLoanOnLoanReimbursedEventHandler",
                    "@event.LoanId"),
                new ReadModelProjectorsRenderer.EventHandlerSpec(
                    "module-event/lending.reader-note-erased",
                    "ReaderNoteErasedModuleEvent",
                    "Library.Lending.Contracts.Loans.Events",
                    "ProjectReimbursedLoanOnReaderNoteErasedEventHandler",
                    "@event.LoanId"),
                new ReadModelProjectorsRenderer.EventHandlerSpec(
                    "domain-event/lending.loan-voided",
                    "LoanVoidedDomainEvent",
                    "Library.Lending.Domain.Loans.Events",
                    "ProjectReimbursedLoanOnLoanVoidedEventHandler",
                    "@event.LoanId"),
            ],
            UseEfCore: false,
            UseClassStyle: false);
        var handlerTexts = projector.Events
            .Select(handler => ReadModelProjectorsRenderer.RenderHandlerDotnet(
                projector,
                handler,
                "Library.Lending.ReadModels.ReimbursedLoans"))
            .ToList();
        var text = string.Join("\n", handlerTexts);

        Assert.Equal(3, handlerTexts.Count);
        Assert.All(handlerTexts, handlerText => Assert.Equal(1, handlerText.Split("internal sealed class").Length - 1));
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("using LiteBus.Events.Abstractions;", text);
        Assert.Contains("using Marten;", text);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#projection</implements>", text);
        Assert.Contains(
            "internal sealed class ProjectReimbursedLoanOnLoanReimbursedEventHandler : IEventHandler<LoanReimbursedDomainEvent>, IEnrichedProjection",
            text);
        Assert.Contains("public async Task HandleAsync(LoanReimbursedDomainEvent @event, CancellationToken cancellationToken)", text);
        Assert.Contains("var id = @event.LoanId;", text);
        Assert.Contains("var reimbursedLoan = await _session.LoadAsync<ReimbursedLoan>(id, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("reimbursedLoan = new ReimbursedLoan(@event.LoanId, @event.Amount, 1, @event.ReaderNote);", text);
        Assert.Contains("_session.Store(reimbursedLoan);", text);
        Assert.Contains("await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("var applyLatest = ShouldApplyLatest(@event, reimbursedLoan, sourceVersion);", text);
        Assert.DoesNotContain("GuardRedelivery", text);
        Assert.Contains("reimbursedLoan = new ReimbursedLoan(applyLatest ? @event.LoanId : reimbursedLoan.LoanId, new Money(reimbursedLoan.Amount.Amount + @event.Amount.Amount, reimbursedLoan.Amount.Currency), reimbursedLoan.NoteCount + 1, applyLatest ? @event.ReaderNote : reimbursedLoan.ReaderNote);", text);
        Assert.Contains("reimbursedLoan = new ReimbursedLoan(reimbursedLoan.LoanId, reimbursedLoan.Amount, reimbursedLoan.NoteCount, default);", text);
        Assert.Contains("internal sealed class ProjectReimbursedLoanOnReaderNoteErasedEventHandler : IEventHandler<ReaderNoteErasedModuleEvent>, IEnrichedProjection", text);
        Assert.Contains("_session.Delete(reimbursedLoan);", text);
        Assert.DoesNotContain("RecordAppliedEvent", text);
        Assert.DoesNotContain("partial void", text);
        Assert.DoesNotContain("mt_doc_", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>An EF Core class-style projector loads by FindAsync and stores updates as replacement rows attached as modified, stepping Version.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreProjectorReplacesClassRowsAndStepsVersion()
    {
        var projector = new ReadModelProjectorsRenderer.ReadModelProjector(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "lending",
            "Loans reimbursed to their readers.",
            Parameters:
            [
                new ReadModelProjectorsRenderer.ProjectorParameter("LoanId", "Id"),
                new ReadModelProjectorsRenderer.ProjectorParameter("Money", "Amount"),
                new ReadModelProjectorsRenderer.ProjectorParameter("int", "Version"),
            ],
            HasSyntheticId: true,
            HasSyntheticVersion: true,
            Fields:
            [
                new ReadModelProjectorsRenderer.FieldProjection(
                    "amount", "Amount", "Money",
                    "domain-event/lending.loan-reimbursed", "amount", "latest", null),
            ],
            RemovedByEventIds: [],
            Events:
            [
                new ReadModelProjectorsRenderer.EventHandlerSpec(
                    "domain-event/lending.loan-reimbursed",
                    "LoanReimbursedDomainEvent",
                    "Library.Lending.Domain.Loans.Events",
                    "ProjectReimbursedLoanOnLoanReimbursedEventHandler",
                    "@event.LoanId"),
            ],
            UseEfCore: true,
            UseClassStyle: true,
            DbContextType: "LendingDbContext",
            DbContextNamespace: "Library.Lending.Infrastructure.Persistence");
        var text = ReadModelProjectorsRenderer.RenderHandlerDotnet(
            projector,
            projector.Events[0],
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("using Microsoft.EntityFrameworkCore;", text);
        Assert.Contains("internal sealed class ProjectReimbursedLoanOnLoanReimbursedEventHandler : IEventHandler<LoanReimbursedDomainEvent>, IEnrichedProjection", text);
        Assert.Contains("private readonly LendingDbContext _dbContext;", text);
        Assert.Contains("var reimbursedLoan = await _dbContext.Set<ReimbursedLoan>().FindAsync(new object[] { id }, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("reimbursedLoan = new ReimbursedLoan(id, @event.Amount, 1);", text);
        Assert.Contains("_dbContext.Set<ReimbursedLoan>().Add(reimbursedLoan);", text);
        Assert.Contains("reimbursedLoan.ApplyUpdate(applyLatest ? @event.Amount : reimbursedLoan.Amount, reimbursedLoan.Version + 1);", text);
        Assert.Contains("await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);", text);
        Assert.DoesNotContain(".Attach(", text);
        Assert.DoesNotContain("EntityState.Modified", text);
    }

    /// <summary>A PostgreSQL EF Core projector guards the creation insert: a unique-violation <c>23505</c> detaches the conflicting entry, reloads the existing row, and applies the update once.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PostgreSqlEfCoreProjectorHandlesUniqueInsertRaceIdempotently()
    {
        var projector = EfCoreProjector("postgresql");
        var text = ReadModelProjectorsRenderer.RenderHandlerDotnet(
            projector,
            projector.Events[0],
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("using Npgsql;", text);
        Assert.Contains("private readonly LibraryDbContext _dbContext;", text);
        Assert.Contains("using Library.Platform.Persistence;", text);
        Assert.Contains(
            "catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: \"23505\" })",
            text);
        Assert.Contains("_dbContext.Entry(reimbursedLoan).State = EntityState.Detached;", text);
        Assert.Contains(
            "reimbursedLoan = await _dbContext.Set<ReimbursedLoan>().FindAsync(new object[] { id }, cancellationToken).ConfigureAwait(false);",
            text);
        Assert.Equal(2, text.Split("ApplyUpdate(", StringSplitOptions.None).Length - 1);

        var detachIndex = text.IndexOf("EntityState.Detached", StringComparison.Ordinal);
        var reloadIndex = text.IndexOf(
            "reimbursedLoan = await _dbContext.Set<ReimbursedLoan>().FindAsync",
            detachIndex,
            StringComparison.Ordinal);

        Assert.True(detachIndex >= 0 && reloadIndex > detachIndex);
    }

    /// <summary>A PostgreSQL EF Core projector whose handler updates a <c>latest</c> field declares the race-fallback flag as <c>applyLatestOnConflict</c> inside the catch block, so it never collides with the outer <c>applyLatest</c> declaration in the update scope.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PostgreSqlEfCoreProjectorWithLatestFieldDeclaresApplyLatestOnConflictInCatchBlock()
    {
        var projector = EfCoreProjector("postgresql");
        var text = ReadModelProjectorsRenderer.RenderHandlerDotnet(
            projector,
            projector.Events[0],
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Equal(1, text.Split("var applyLatest = ShouldApplyLatest", StringSplitOptions.None).Length - 1);
        Assert.Equal(1, text.Split("var applyLatestOnConflict = ShouldApplyLatest(@event, reimbursedLoan, sourceVersion);", StringSplitOptions.None).Length - 1);

        var catchIndex = text.IndexOf("catch (DbUpdateException", StringComparison.Ordinal);
        var conflictIndex = text.IndexOf("var applyLatestOnConflict = ShouldApplyLatest", StringComparison.Ordinal);
        var conflictUseIndex = text.IndexOf("applyLatestOnConflict ? @event.Amount", StringComparison.Ordinal);

        Assert.True(catchIndex >= 0 && conflictIndex > catchIndex, "The conflict flag is declared inside the catch block.");
        Assert.True(conflictUseIndex > conflictIndex, "The conflict update reads the conflict flag, not the outer flag.");

        var catchSegment = text[catchIndex..(conflictUseIndex + 100)];

        Assert.DoesNotContain("var applyLatest = ShouldApplyLatest", catchSegment, StringComparison.Ordinal);
        Assert.Contains("ApplyUpdate(applyLatestOnConflict ? @event.Amount", catchSegment, StringComparison.Ordinal);
    }

    /// <summary>A SQLite EF Core projector keeps the clean creation insert and never references Npgsql.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SqliteEfCoreProjectorKeepsCleanInsertPathWithoutNpgsql()
    {
        var projector = EfCoreProjector("sqlite");
        var text = ReadModelProjectorsRenderer.RenderHandlerDotnet(
            projector,
            projector.Events[0],
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("private readonly LibraryDbContext _dbContext;", text);
        Assert.Contains(
            "_dbContext.Set<ReimbursedLoan>().Add(reimbursedLoan);\n            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);",
            text);
        Assert.DoesNotContain("Npgsql", text);
        Assert.DoesNotContain("PostgresException", text);
        Assert.DoesNotContain("23505", text);
        Assert.DoesNotContain("EntityState.Detached", text);
        Assert.DoesNotContain("catch (DbUpdateException", text);
    }

    /// <summary>Builds the EF Core class-style projector of the reimbursed-loan read model under one persistence provider, injecting the single product DbContext.</summary>
    /// <param name="provider">The persistence provider, <c>postgresql</c> or <c>sqlite</c>.</param>
    /// <returns>The projector specification.</returns>
    static ReadModelProjectorsRenderer.ReadModelProjector EfCoreProjector(string provider) => new(
        "read-model/lending.reimbursed-loan",
        "reimbursed-loan",
        "lending",
        "Loans reimbursed to their readers.",
        Parameters:
        [
            new ReadModelProjectorsRenderer.ProjectorParameter("LoanId", "Id"),
            new ReadModelProjectorsRenderer.ProjectorParameter("Money", "Amount"),
            new ReadModelProjectorsRenderer.ProjectorParameter("int", "Version"),
        ],
        HasSyntheticId: true,
        HasSyntheticVersion: true,
        Fields:
        [
            new ReadModelProjectorsRenderer.FieldProjection(
                "amount", "Amount", "Money",
                "domain-event/lending.loan-reimbursed", "amount", "latest", null),
        ],
        RemovedByEventIds: [],
        Events:
        [
            new ReadModelProjectorsRenderer.EventHandlerSpec(
                "domain-event/lending.loan-reimbursed",
                "LoanReimbursedDomainEvent",
                "Library.Lending.Domain.Loans.Events",
                "ProjectReimbursedLoanOnLoanReimbursedEventHandler",
                "@event.LoanId"),
        ],
        UseEfCore: true,
        UseClassStyle: true,
        DbContextType: "LibraryDbContext",
        DbContextNamespace: "Library.Platform.Persistence",
        Persistence: new PersistenceResolution(Provider: provider, Orm: "efcore"));

    /// <summary>The sync plan under PostgreSQL EF Core injects the single product DbContext into the projector and renders the unique-insert race handling.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanUnderPostgreSqlEfCoreInjectsTheSingleProductDbContextAndHandlesTheUniqueRace()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclarePostgreSqlEfCore(temp.Path);
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.reimbursed#loanId", "classification": "public"}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/loan.reimbursed#amount", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("private readonly LibraryDbContext _dbContext;", file.Content);
        Assert.Contains("using Library.Platform.Persistence;", file.Content);
        Assert.Contains("using Npgsql;", file.Content);
        Assert.Contains(
            "catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: \"23505\" })",
            file.Content);
        Assert.Contains("EntityState.Detached", file.Content);
        Assert.DoesNotContain("LendingDbContext", file.Content);
    }

    /// <summary>The sync plan collects one projector file per handler under Projections, resolving the key from the source domain event and summing Money amounts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneProjectorPerReadModel()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.reimbursed#loanId", "classification": "public"}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/loan.reimbursed#amount", "accumulate": "sum", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "Projections", "ProjectReimbursedLoanOnLoanReimbursedEventHandler.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", file.Content);
        Assert.Contains("ProjectReimbursedLoanOnLoanReimbursedEventHandler : IEventHandler<LoanReimbursedDomainEvent>, IEnrichedProjection", file.Content);
        Assert.Contains("var id = @event.LoanId;", file.Content);
        Assert.Contains("new Money(reimbursedLoan.Amount.Amount + @event.Amount.Amount, reimbursedLoan.Amount.Currency)", file.Content);
        Assert.Contains("reimbursedLoan = new ReimbursedLoan(", file.Content);
    }

    /// <summary>An unknown accumulate value fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsAnUnknownAccumulateValue()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/lending.loan-reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/lending.loan-reimbursed#amount", "accumulate": "average", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("accumulates by 'average'", StringComparison.Ordinal));
    }

    /// <summary>A from mapping naming an event outside the model fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsAnUnknownSourceEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "module-event/lending.ghost#loanId", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("names no module event", StringComparison.Ordinal));
    }

    /// <summary>A Marten cross-module reader renders its Contracts interface with FindById and the indexed lookup, and an implementation querying the session instead of raw storage tables.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CrossModuleReaderRendersAContractsInterfaceAndAMartenImplementation()
    {
        var reader = new CrossModuleReadersRenderer.CrossModuleReader(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "lending",
            "Loans reimbursed to their readers.",
            "LoanId",
            "Library.Lending.Domain.Loans.Identifiers",
            Fields:
            [
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
            ],
            IndexMethods:
            [
                new CrossModuleReadersRenderer.ReaderIndexMethod(
                    "FindByShelfLabelAsync", "string", "shelfLabel", "ShelfLabel"),
            ],
            UseEfCore: false,
            DbContextType: null,
            DbContextNamespace: null,
            ReadModelNamespace: "Library.Lending.ReadModels.ReimbursedLoans");
        var iface = CrossModuleReadersRenderer.RenderInterfaceDotnet(
            reader,
            "Library.Lending.Contracts.ReimbursedLoans");
        var impl = CrossModuleReadersRenderer.RenderImplementationDotnet(
            reader,
            "Library.Lending.Infrastructure.Readers.ReimbursedLoans");

        Assert.Contains("namespace Library.Lending.Contracts.ReimbursedLoans;", iface);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#reader</implements>", iface);
        Assert.Contains("public interface IReimbursedLoanReader", iface);
        Assert.Contains("Task<ReimbursedLoan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken = default);", iface);
        Assert.Contains("Task<IReadOnlyList<ReimbursedLoan>> FindByShelfLabelAsync(string shelfLabel, CancellationToken cancellationToken = default);", iface);
        Assert.Contains("namespace Library.Lending.Infrastructure.Readers.ReimbursedLoans;", impl);
        Assert.Contains("internal sealed class MartenReimbursedLoanReader : IReimbursedLoanReader", impl);
        Assert.Contains("return await _session.LoadAsync<ReimbursedLoan>(id, cancellationToken).ConfigureAwait(false);", impl);
        Assert.Contains(".Where(document => document.ShelfLabel == shelfLabel)", impl);
        Assert.DoesNotContain("mt_doc_", iface);
        Assert.DoesNotContain("mt_doc_", impl);
        Assert.DoesNotContain('\r', iface);
        Assert.DoesNotContain('\r', impl);

        var tupleReader = new CrossModuleReadersRenderer.CrossModuleReader(
            "read-model/lending.shelf-count",
            "shelf-count",
            "lending",
            "Copies counted per shelf.",
            "ShelfCountKey",
            null,
            Fields:
            [
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
                new DomainEventsRenderer.DomainEventField("copyCount", "int"),
            ],
            IndexMethods: [],
            UseEfCore: false,
            DbContextType: null,
            DbContextNamespace: null,
            ReadModelNamespace: "Library.Lending.ReadModels.ShelfCounts");
        var tupleInterface = CrossModuleReadersRenderer.RenderInterfaceDotnet(
            tupleReader,
            "Library.Lending.Contracts.ShelfCounts");

        Assert.Contains("public interface IShelfCountReader", tupleInterface);
        Assert.Contains("Task<ShelfCount?> FindByIdAsync(ShelfCountKey id, CancellationToken cancellationToken = default);", tupleInterface);
    }

    /// <summary>An EF Core cross-module reader implementation queries the DbContext with FindAsync and a no-tracking LINQ lookup.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CrossModuleReaderRendersAnEfCoreImplementation()
    {
        var reader = new CrossModuleReadersRenderer.CrossModuleReader(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "lending",
            "Loans reimbursed to their readers.",
            "LoanId",
            "Library.Lending.Domain.Loans.Identifiers",
            Fields:
            [
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
            ],
            IndexMethods:
            [
                new CrossModuleReadersRenderer.ReaderIndexMethod(
                    "FindByShelfLabelAsync", "string", "shelfLabel", "ShelfLabel"),
            ],
            UseEfCore: true,
            DbContextType: "LendingDbContext",
            DbContextNamespace: "Library.Lending.Infrastructure.Persistence",
            ReadModelNamespace: "Library.Lending.ReadModels.ReimbursedLoans");
        var impl = CrossModuleReadersRenderer.RenderImplementationDotnet(
            reader,
            "Library.Lending.Infrastructure.Readers.ReimbursedLoans");

        Assert.Contains("using Microsoft.EntityFrameworkCore;", impl);
        Assert.Contains("internal sealed class EfCoreReimbursedLoanReader : IReimbursedLoanReader", impl);
        Assert.Contains("private readonly LendingDbContext _dbContext;", impl);
        Assert.Contains("return await _dbContext.Set<ReimbursedLoan>()", impl);
        Assert.Contains(".AsNoTracking()", impl);
        Assert.Contains(".FirstOrDefaultAsync(document => document.Id == id, cancellationToken)", impl);
        Assert.DoesNotContain(".FindAsync(", impl);
        Assert.Contains(".Where(document => document.ShelfLabel == shelfLabel)", impl);
        Assert.DoesNotContain("_session", impl);
    }

    /// <summary>The sync plan collects the reader interface under Contracts and the implementation under Infrastructure for one read model, with its single-field index lookup.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsReaderFilesForOneReadModel()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}, {"name": "shelfLabel", "meaning": "The shelf label.", "type": "text", "required": true, "from": "domain-event/lending.loan-reimbursed#shelfLabel", "classification": "public"}], "indexes": [{"name": "by-shelf-label", "fields": ["shelfLabel"], "unique": false, "tenantScoped": false}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cross-module-readers"));

        Assert.Empty(plan.Errors);
        Assert.Equal(2, plan.Files.Count);
        var iface = plan.Files.Single(file => file.AbsolutePath.EndsWith("IReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var impl = plan.Files.Single(file => file.AbsolutePath.EndsWith("MartenReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Contracts", "ReimbursedLoans", "IReimbursedLoanReader.generated.cs"),
            iface.AbsolutePath);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Readers", "ReimbursedLoans", "MartenReimbursedLoanReader.generated.cs"),
            impl.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Contracts.ReimbursedLoans;", iface.Content);
        Assert.Contains("FindByShelfLabelAsync(string shelfLabel, CancellationToken cancellationToken = default);", iface.Content);
        Assert.Contains("namespace Library.Lending.Infrastructure.Readers.ReimbursedLoans;", impl.Content);
    }

    /// <summary>A read model naming no key fails the reader sync with an error and writes no files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReaderSyncRejectsAReadModelWithoutAKey()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "fields": [{"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/lending.loan-reimbursed#amount", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cross-module-readers"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("names no aggregate or tuple key", StringComparison.Ordinal));
    }

    /// <summary>A from mapping without a #field separator fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsMalformedFromWithoutHashField()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/loan.reimbursed", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("names no published field after '#' separator", StringComparison.Ordinal));
    }

    /// <summary>A from mapping naming a field absent on the resolved event fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsFromNamingFieldAbsentOnEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "missingNote", "meaning": "A field absent from the event.", "type": "text", "required": true, "from": "domain-event/loan.reimbursed#missingNote", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("does not publish", StringComparison.Ordinal));
    }

    /// <summary>A domain event from another module fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsForeignModuleDomainEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        var foreignEvent = TestModel.Record(
            "domain-event",
            "domain-event/invoice.paid",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "billing", "aggregates", "invoices", "invoice-paid.yaml"),
            """{"title": "Invoice paid", "summary": "An invoice was paid.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The paid amount.", "type": "money", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/invoice.paid#amount", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), foreignEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("belongs to module 'billing', not 'lending'", StringComparison.Ordinal));
    }

    /// <summary>An inbound integration event fails the projector sync; an outbound integration event succeeds and extracts MessageId.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncAcceptsOutboundAndRejectsInboundIntegrationEvents()
    {
        using var inboundTemp = ModelFixture.Prepare("small");
        var inboundEvent = TestModel.Record(
            "integration-event",
            "integration-event/loan-settled",
            Path.Combine(inboundTemp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-settled.yaml"),
            """{"title": "Loan settled", "summary": "A settled loan.", "direction": "receive", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The settled amount.", "type": "money", "required": true}]}""");
        var inboundReadModel = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(inboundTemp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "integration-event/loan-settled#amount", "classification": "public"}]}""");
        var inboundPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(inboundTemp.Path), inboundEvent, inboundReadModel), new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(inboundPlan.Files);
        Assert.Contains(inboundPlan.Errors, error => error.Contains("only outbound integration events (direction: send)", StringComparison.Ordinal));

        using var outboundTemp = ModelFixture.Prepare("small");
        var outboundEvent = TestModel.Record(
            "integration-event",
            "integration-event/loan-settled",
            Path.Combine(outboundTemp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-settled.yaml"),
            """{"title": "Loan settled", "summary": "A settled loan.", "direction": "send", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The settled amount.", "type": "money", "required": true}]}""");
        var outboundReadModel = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(outboundTemp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "integration-event/loan-settled#amount", "classification": "public"}]}""");
        var outboundPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(outboundTemp.Path), outboundEvent, outboundReadModel), new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(outboundPlan.Errors);
        var file = Assert.Single(outboundPlan.Files);
        Assert.Contains("@event.MessageId.ToString(\"D\")", file.Content);
    }

    /// <summary>Summing a non-numeric field fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsSumOverNonNumericField()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "note", "meaning": "A note.", "type": "text", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "note", "meaning": "A note.", "type": "text", "required": true, "from": "domain-event/loan.reimbursed#note", "accumulate": "sum", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("cannot be added", StringComparison.Ordinal));
    }

    /// <summary>The sync plan collects projectors covering erasedBy, removedBy, tuple keys, and key-carrying field population on secondary events.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsProjectorsForRemovedByErasedByTupleKeysAndKeyPopulation()
    {
        using var temp = ModelFixture.Prepare("small");
        var createdEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.recorded",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-recorded.yaml"),
            """{"title": "Loan recorded", "summary": "A loan was recorded.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true}, {"name": "sourceVersion", "meaning": "The stream version.", "type": "integer", "required": true}]}""");
        var notedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.noted",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-noted.yaml"),
            """{"title": "Loan noted", "summary": "A note was added.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "noteCount", "meaning": "Note increment.", "type": "integer", "required": true}, {"name": "eventId", "meaning": "Unique event id.", "type": "text", "required": true}]}""");
        var erasedEvent = TestModel.Record(
            "module-event",
            "module-event/lending.reader-erased",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "module-events", "reader-erased.yaml"),
            """{"title": "Reader erased", "summary": "Personal reader details erased.", "translates": "domain-event/loan.recorded", "fields": ["loanId"]}""");
        var voidedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.voided",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-voided.yaml"),
            """{"title": "Loan voided", "summary": "A loan was voided.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var aggregateKeyed = TestModel.Record(
            "read-model",
            "read-model/lending.loan-ledger",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-ledger", "loan-ledger.yaml"),
            """{"title": "Loan ledger", "summary": "Tracks loan notes.", "keyedBy": "aggregate/lending.loan", "removedBy": ["domain-event/loan.voided"], "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.recorded#loanId", "classification": "public"}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true, "from": "domain-event/loan.recorded#readerName", "classification": "personal", "erasedBy": "module-event/lending.reader-erased"}, {"name": "noteCount", "meaning": "Total notes.", "type": "integer", "required": true, "from": "domain-event/loan.noted#noteCount", "accumulate": "count", "classification": "public"}]}""");
        var shelfEvent = TestModel.Record(
            "module-event",
            "module-event/catalog.copy-shelved",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "catalog", "aggregates", "copies", "module-events", "copy-shelved.yaml"),
            """{"title": "Copy shelved", "summary": "A copy was shelved.", "fields": [{"name": "branchId", "meaning": "The branch.", "type": "id", "identifies": "aggregate/catalog.branch", "required": true}, {"name": "shelfLabel", "meaning": "The shelf.", "type": "text", "required": true}, {"name": "copyCount", "meaning": "Copy delta.", "type": "integer", "required": true}]}""");
        var shelfRecountedEvent = TestModel.Record(
            "module-event",
            "module-event/catalog.shelf-recounted",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "catalog", "aggregates", "copies", "module-events", "shelf-recounted.yaml"),
            """{"title": "Shelf recounted", "summary": "Copies were recounted.", "fields": [{"name": "branchId", "meaning": "The branch.", "type": "id", "identifies": "aggregate/catalog.branch", "required": true}, {"name": "shelfLabel", "meaning": "The shelf.", "type": "text", "required": true}, {"name": "copyCount", "meaning": "Copy delta.", "type": "integer", "required": true}]}""");
        var tupleKeyed = TestModel.Record(
            "read-model",
            "read-model/lending.shelf-summary",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "shelf-summary", "shelf-summary.yaml"),
            """{"title": "Shelf summary", "summary": "Copies per branch and shelf.", "keyedBy": "(branchId, shelfLabel)", "fields": [{"name": "branchId", "meaning": "The branch.", "type": "id", "identifies": "aggregate/catalog.branch", "required": true, "from": "module-event/catalog.copy-shelved#branchId", "classification": "public"}, {"name": "shelfLabel", "meaning": "The shelf.", "type": "text", "required": true, "from": "module-event/catalog.copy-shelved#shelfLabel", "classification": "public"}, {"name": "copyCount", "meaning": "Copy count.", "type": "integer", "required": true, "from": "module-event/catalog.shelf-recounted#copyCount", "accumulate": "sum", "classification": "public"}]}""");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            createdEvent,
            notedEvent,
            erasedEvent,
            voidedEvent,
            aggregateKeyed,
            shelfEvent,
            shelfRecountedEvent,
            tupleKeyed);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        Assert.Equal(6, plan.Files.Count);
        Assert.All(plan.Files, file => Assert.Contains(
            Path.Combine("Projections", "Project"),
            file.AbsolutePath));
        var ledgerFiles = plan.Files
            .Where(file => file.AbsolutePath.Contains("LoanLedgers", StringComparison.Ordinal))
            .ToList();
        var shelfFiles = plan.Files
            .Where(file => file.AbsolutePath.Contains("ShelfSummar", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(4, ledgerFiles.Count);
        Assert.Equal(2, shelfFiles.Count);
        Assert.Contains(ledgerFiles, file => file.Content.Contains("loanLedger = new LoanLedger(id, default!, 1);", StringComparison.Ordinal));
        Assert.Contains(ledgerFiles, file => file.Content.Contains("@event.EventId;", StringComparison.Ordinal));
        Assert.Contains(ledgerFiles, file => file.Content.Contains("@event.SourceVersion;", StringComparison.Ordinal));
        Assert.Contains(ledgerFiles, file => file.Content.Contains("loanLedger = new LoanLedger(loanLedger.LoanId, default, loanLedger.NoteCount);", StringComparison.Ordinal));
        Assert.Contains(ledgerFiles, file => file.Content.Contains("_session.Delete(loanLedger);", StringComparison.Ordinal));
        Assert.Contains(ledgerFiles, file => file.Content.Contains("await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);", StringComparison.Ordinal));
        Assert.Contains(shelfFiles, file => file.Content.Contains("var id = new ShelfSummaryKey(@event.BranchId, @event.ShelfLabel);", StringComparison.Ordinal));
        Assert.Contains(shelfFiles, file => file.Content.Contains("shelfSummary = new ShelfSummary(id, id.BranchId, id.ShelfLabel, @event.CopyCount);", StringComparison.Ordinal));
        Assert.Contains(shelfFiles, file => file.Content.Contains("shelfSummary = new ShelfSummary(shelfSummary.Id, shelfSummary.BranchId, shelfSummary.ShelfLabel, shelfSummary.CopyCount + @event.CopyCount);", StringComparison.Ordinal));
    }

    /// <summary>The sync plan collects EF Core cross-module reader files and uses ApplyUpdate in EF Core projectors through Collect.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsEfCoreReaderAndProjectorThroughCollect()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "shelfLabel", "meaning": "The shelf label.", "type": "text", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.reimbursed#loanId", "classification": "public"}, {"name": "shelfLabel", "meaning": "The shelf label.", "type": "text", "required": true, "from": "domain-event/loan.reimbursed#shelfLabel", "classification": "public"}], "indexes": [{"name": "by-shelf-label", "fields": ["shelfLabel"], "unique": false, "tenantScoped": false}]}""");
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);
        var plan = SyncPlan.Build(model);
        var efReader = plan.Files.Single(file => file.AbsolutePath.EndsWith("EfCoreReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var projector = plan.Files.Single(file => file.AbsolutePath.EndsWith("ProjectReimbursedLoanOnLoanReimbursedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class EfCoreReimbursedLoanReader : IReimbursedLoanReader", efReader.Content);
        Assert.Contains(".AsNoTracking()", efReader.Content);
        Assert.Contains(".Where(document => document.ShelfLabel == shelfLabel)", efReader.Content);
        Assert.Contains("reimbursedLoan.ApplyUpdate(", projector.Content);
        Assert.DoesNotContain(".Attach(", projector.Content);
    }

    /// <summary>A single-field index naming no declared field fails cross-module reader sync with an error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReaderSyncRejectsSingleFieldIndexNamingUndeclaredField()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}], "indexes": [{"name": "by-missing", "fields": ["missingField"], "unique": false, "tenantScoped": false}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cross-module-readers"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("names field 'missingField', which the read model does not declare", StringComparison.Ordinal));
    }

    /// <summary>A tuple key naming an undeclared field fails read-model sync with an error instead of defaulting to Guid.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelSyncRejectsTupleKeyNamingUndeclaredField()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.shelf-count",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "shelf-count", "shelf-count.yaml"),
            """{"title": "Shelf count", "summary": "Copies counted per shelf.", "keyedBy": "(shelfLabel, missingKeyPart)", "fields": [{"name": "shelfLabel", "meaning": "The shelf.", "type": "text", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("is keyed by 'missingKeyPart', which the read model does not declare in fields", StringComparison.Ordinal));
    }

    /// <summary>When a module has a separate .Contracts project, the read-model DTO lives in .Contracts beside its reader interface and all generated files import the referenced typed-ID namespaces.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SeparateContractsProjectPlacesReadModelDtoInContractsAndImportsTypedIds()
    {
        using var temp = ModelFixture.Prepare("small");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts"));

        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "readerAccountId", "meaning": "The reader account.", "type": "id", "identifies": "aggregate/billing.account", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.reimbursed#loanId", "classification": "public"}, {"name": "readerAccountId", "meaning": "The reader account.", "type": "id", "identifies": "aggregate/billing.account", "required": true, "from": "domain-event/loan.reimbursed#readerAccountId", "classification": "public"}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/loan.reimbursed#amount", "classification": "public"}], "indexes": [{"name": "by-reader-account", "fields": ["readerAccountId"], "unique": false, "tenantScoped": false}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model);

        var dto = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        var iface = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("IReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var impl = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("MartenReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var projector = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ProjectReimbursedLoanOnLoanReimbursedEventHandler.generated.cs", StringComparison.Ordinal));

        Assert.EndsWith(
            Path.Combine("Library.Lending.Contracts", "ReimbursedLoans", "ReimbursedLoan.generated.cs"),
            dto.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Contracts.ReimbursedLoans;", dto.Content);
        Assert.Contains("using Library.Kernel.Values;", dto.Content);
        Assert.Contains("using Library.Lending.Contracts;", dto.Content);
        Assert.Contains("using Library.Billing.Domain.Accounts.Identifiers;", dto.Content);
        Assert.Contains("public sealed class ReimbursedLoan\n{", dto.Content);
        Assert.DoesNotContain("sealed record ReimbursedLoan", dto.Content);

        Assert.EndsWith(
            Path.Combine("Library.Lending.Contracts", "ReimbursedLoans", "IReimbursedLoanReader.generated.cs"),
            iface.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Contracts.ReimbursedLoans;", iface.Content);
        Assert.Contains("using Library.Kernel.Values;", iface.Content);
        Assert.Contains("using Library.Lending.Contracts;", iface.Content);
        Assert.Contains("using Library.Billing.Domain.Accounts.Identifiers;", iface.Content);
        Assert.DoesNotContain("using Library.Lending.ReadModels.ReimbursedLoans;", iface.Content);
        Assert.DoesNotContain("using Library.Lending.Contracts.Loans.Identifiers;", iface.Content);

        Assert.Contains("using Library.Lending.Contracts.ReimbursedLoans;", impl.Content);
        Assert.Contains("using Library.Kernel.Values;", impl.Content);
        Assert.Contains("using Library.Lending.Contracts;", impl.Content);
        Assert.Contains("using Library.Billing.Domain.Accounts.Identifiers;", impl.Content);
        Assert.DoesNotContain("using Library.Lending.ReadModels.ReimbursedLoans;", impl.Content);

        Assert.EndsWith(
            Path.Combine("Library.Lending", "ReadModels", "ReimbursedLoans", "Projections", "ProjectReimbursedLoanOnLoanReimbursedEventHandler.generated.cs"),
            projector.AbsolutePath);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", projector.Content);
        Assert.Contains("using Library.Lending.Contracts.ReimbursedLoans;", projector.Content);
        Assert.Contains("using Library.Kernel.Values;", projector.Content);
        Assert.Contains("using Library.Lending.Contracts;", projector.Content);
        Assert.Contains("using Library.Billing.Domain.Accounts.Identifiers;", projector.Content);
    }

    /// <summary>Read models emitted into a separate .Contracts project render public visibility for document classes, composite keys, and EF Core classes with public constructors and ApplyUpdate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SeparateContractsProjectEmitsPublicReadModelClassAndCompositeKey()
    {
        using var temp = ModelFixture.Prepare("small");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts"));

        var tupleRecord = TestModel.Record(
            "read-model",
            "read-model/lending.shelf-count",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "shelf-count", "shelf-count.yaml"),
            """{"title": "Shelf count", "summary": "Copies counted per shelf.", "keyedBy": "(shelfLabel)", "fields": [{"name": "shelfLabel", "meaning": "The shelf.", "type": "text", "required": true}, {"name": "copyCount", "meaning": "The copy count.", "type": "integer", "required": true}]}""");
        var martenPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), tupleRecord), new SyncPlan.SyncBuildOptions(FilterKind: "read-models"));

        Assert.Equal(2, martenPlan.Files.Count);
        var martenDto = Assert.Single(martenPlan.Files, file => file.AbsolutePath.EndsWith("ShelfCount.generated.cs", StringComparison.Ordinal));
        var martenKey = Assert.Single(martenPlan.Files, file => file.AbsolutePath.EndsWith("ShelfCountKey.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith(Path.Combine("Library.Lending.Contracts", "ShelfCounts", "ShelfCount.generated.cs"), martenDto.AbsolutePath);
        Assert.EndsWith(Path.Combine("Library.Lending.Contracts", "ShelfCounts", "ShelfCountKey.generated.cs"), martenKey.AbsolutePath);
        Assert.Contains("public readonly record struct ShelfCountKey(", martenKey.Content);
        Assert.Contains("public sealed class ShelfCount\n{", martenDto.Content);
        Assert.Contains("public int CopyCount { get; init; }", martenDto.Content);
        Assert.Contains("/// <implements>read-model/lending.shelf-count#key</implements>", martenKey.Content);
        Assert.DoesNotContain("internal readonly record struct", martenKey.Content);
        Assert.DoesNotContain("internal sealed class ShelfCount", martenDto.Content);
        Assert.DoesNotContain("sealed record ShelfCount", martenDto.Content);
        Assert.DoesNotContain("record struct ShelfCountKey(", martenDto.Content);

        var efCoreTarget = new LiteSpec.Cli.Model.Configuration.SyncTarget(
            "read-models",
            "dotnet",
            "apps/api/src/Modules/Library.{Module}",
            "Library.{Module}",
            PersistenceDialect: "efcore");
        var efCoreModel = new ReadModelsRenderer.ReadModel(
            "read-model/lending.shelf-count",
            "shelf-count",
            "Copies counted per shelf.",
            [
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
                new DomainEventsRenderer.DomainEventField("copyCount", "int"),
            ],
            KeyType: null,
            KeyNamespace: null,
            KeyFields: [new DomainEventsRenderer.DomainEventField("shelfLabel", "string")],
            RequiresVersion: true,
            UseClassStyle: true);
        var efCoreProjectModel = TestModel.Model(TestModel.Config(temp.Path), tupleRecord);
        var efCoreClass = ReadModelsRenderer.RenderDotnet(
            efCoreModel,
            "Library.Lending.Contracts.ShelfCounts",
            efCoreProjectModel,
            efCoreTarget,
            isPublic: true);
        var efCoreKey = ReadModelsRenderer.RenderKeyDotnet(
            efCoreModel,
            "Library.Lending.Contracts.ShelfCounts",
            efCoreProjectModel,
            efCoreTarget,
            isPublic: true);

        Assert.Contains("public readonly record struct ShelfCountKey(", efCoreKey);
        Assert.DoesNotContain("record struct ShelfCountKey(", efCoreClass);
        Assert.Contains("public sealed class ShelfCount\n{", efCoreClass);
        Assert.Contains("    public ShelfCount(", efCoreClass);
        Assert.Contains("    public void ApplyUpdate(", efCoreClass);
        Assert.DoesNotContain("internal sealed class", efCoreClass);
        Assert.DoesNotContain("internal ShelfCount(", efCoreClass);
        Assert.DoesNotContain("internal void ApplyUpdate(", efCoreClass);
    }

    /// <summary>
    ///     When domain events are hand-written under custom class names or folders with
    ///     <c>&lt;implements&gt;domain-event/...&lt;/implements&gt;</c>, the generated read-model
    ///     projector subscribes to those hand-written domain events for <c>from</c>, <c>accumulate</c>,
    ///     <c>erasedBy</c>, and <c>removedBy</c>.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSubscribesToHandWrittenDomainEventUnderCustomNameOrFolder()
    {
        using var temp = ModelFixture.Prepare("small");

        var moduleRoot = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var singularEventsDir = Path.Combine(moduleRoot, "Domain", "Loan", "Events");
        var pluralEventsDir = Path.Combine(moduleRoot, "Domain", "Loans", "Events");
        Directory.CreateDirectory(singularEventsDir);
        Directory.CreateDirectory(pluralEventsDir);

        File.WriteAllText(
            Path.Combine(singularEventsDir, "LoanRecordedCustomEvent.cs"),
            """
            namespace Library.Lending.Domain.Loan.Events;

            /// <summary>A loan was recorded.</summary>
            /// <implements>domain-event/loan.recorded</implements>
            public sealed record LoanRecordedCustomEvent(string LoanId, string ReaderName);
            """);
        File.WriteAllText(
            Path.Combine(pluralEventsDir, "NoteAddedEvent.cs"),
            """
            namespace Library.Lending.Domain.Loans.Events;

            /// <summary>A note was added.</summary>
            /// <implements>domain-event/loan.noted</implements>
            public sealed record NoteAddedEvent(string LoanId, int NoteCount);
            """);
        File.WriteAllText(
            Path.Combine(singularEventsDir, "LoanRedactedEvent.cs"),
            """
            namespace Library.Lending.Domain.Loan.Events;

            /// <summary>Reader details were erased.</summary>
            /// <implements>domain-event/loan.redacted</implements>
            public sealed record LoanRedactedEvent(string LoanId);
            """);
        File.WriteAllText(
            Path.Combine(pluralEventsDir, "VoidedLoanEvent.cs"),
            """
            namespace Library.Lending.Domain.Loans.Events;

            /// <summary>A loan was voided.</summary>
            /// <implements>domain-event/loan.voided</implements>
            public sealed record VoidedLoanEvent(string LoanId);
            """);

        var recordedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.recorded",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-recorded.yaml"),
            """{"title": "Loan recorded", "summary": "A loan was recorded.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true}]}""");
        var notedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.noted",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-noted.yaml"),
            """{"title": "Loan noted", "summary": "A note was added.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "noteCount", "meaning": "Note increment.", "type": "integer", "required": true}]}""");
        var redactedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.redacted",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-redacted.yaml"),
            """{"title": "Loan redacted", "summary": "Reader details were erased.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var voidedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.voided",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-voided.yaml"),
            """{"title": "Loan voided", "summary": "A loan was voided.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-ledger",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-ledger", "loan-ledger.yaml"),
            """{"title": "Loan ledger", "summary": "Tracks loan notes.", "keyedBy": "aggregate/lending.loan", "removedBy": ["domain-event/loan.voided"], "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.recorded#loanId", "classification": "public"}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true, "from": "domain-event/loan.recorded#readerName", "classification": "personal", "erasedBy": "domain-event/loan.redacted"}, {"name": "noteCount", "meaning": "Total notes.", "type": "integer", "required": true, "from": "domain-event/loan.noted#noteCount", "accumulate": "count", "classification": "public"}]}""");

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            recordedEvent,
            notedEvent,
            redactedEvent,
            voidedEvent,
            readModel);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("DomainEvent.generated.cs", StringComparison.Ordinal));
        Assert.Equal(4, plan.Files.Count);
        Assert.All(plan.Files, file => Assert.Contains("Projections", file.AbsolutePath));
        var projector = string.Join("\n", plan.Files.Select(file => file.Content));
        Assert.Contains("using Library.Lending.Domain.Loan.Events;", projector);
        Assert.Contains("using Library.Lending.Domain.Loans.Events;", projector);
        Assert.Contains("IEventHandler<LoanRecordedCustomEvent>", projector);
        Assert.Contains("IEventHandler<NoteAddedEvent>", projector);
        Assert.Contains("IEventHandler<LoanRedactedEvent>", projector);
        Assert.Contains("IEventHandler<VoidedLoanEvent>", projector);
        Assert.Contains("HandleAsync(LoanRecordedCustomEvent @event, CancellationToken cancellationToken)", projector);
        Assert.Contains("HandleAsync(NoteAddedEvent @event, CancellationToken cancellationToken)", projector);
        Assert.Contains("HandleAsync(LoanRedactedEvent @event, CancellationToken cancellationToken)", projector);
        Assert.Contains("HandleAsync(VoidedLoanEvent @event, CancellationToken cancellationToken)", projector);
        Assert.DoesNotContain("LoanRecordedDomainEvent", projector);
        Assert.DoesNotContain("LoanNotedDomainEvent", projector);
        Assert.DoesNotContain("LoanRedactedDomainEvent", projector);
        Assert.DoesNotContain("LoanVoidedDomainEvent", projector);
    }

    /// <summary>A hand-written projection in <c>Projections/</c> handling one source event suppresses only that event's generated handler file; the handlers of the remaining events still generate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenProjectionSuppressesOnlyTheHandlerItHandles()
    {
        using var temp = ModelFixture.Prepare("small");
        var projectionsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "ReadModels", "LoanLedgers", "Projections");
        Directory.CreateDirectory(projectionsDir);
        File.WriteAllText(
            Path.Combine(projectionsDir, "LoanLedgerOnRecordedProjection.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Events.Abstractions;
            using Library.Lending.Domain.Loans.Events;

            namespace Library.Lending.ReadModels.LoanLedgers.Projections;

            internal sealed class LoanLedgerOnRecordedProjection : IEventHandler<LoanRecordedDomainEvent>
            {
                public Task HandleAsync(LoanRecordedDomainEvent @event, CancellationToken cancellationToken) => Task.CompletedTask;
            }
            """);

        var recordedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.recorded",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-recorded.yaml"),
            """{"title": "Loan recorded", "summary": "A loan was recorded.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true}]}""");
        var notedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.noted",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-noted.yaml"),
            """{"title": "Loan noted", "summary": "A note was added.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "noteCount", "meaning": "Note increment.", "type": "integer", "required": true}]}""");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-ledger",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-ledger", "loan-ledger.yaml"),
            """{"title": "Loan ledger", "summary": "Tracks loan notes.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.recorded#loanId", "classification": "public"}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true, "from": "domain-event/loan.recorded#readerName", "classification": "personal"}, {"name": "noteCount", "meaning": "Total notes.", "type": "integer", "required": true, "from": "domain-event/loan.noted#noteCount", "accumulate": "count", "classification": "public"}]}""");

        var model = TestModel.Model(TestModel.Config(temp.Path), recordedEvent, notedEvent, readModel);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ProjectLoanLedgerOnLoanRecordedEventHandler.generated.cs", StringComparison.Ordinal));
        var noted = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Projections", "ProjectLoanLedgerOnLoanNotedEventHandler.generated.cs"),
            noted.AbsolutePath);
    }

    /// <summary>A hand-written projector file handling one source event suppresses only that event's generated handler file; the handlers of the remaining events still generate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenProjectorFileSuppressesOnlyTheHandlerItHandles()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "ReadModels", "LoanLedgers");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "LoanLedgerProjector.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Events.Abstractions;
            using Library.Lending.Domain.Loans.Events;

            namespace Library.Lending.ReadModels.LoanLedgers;

            internal sealed class LoanLedgerProjector : IEventHandler<LoanRecordedDomainEvent>
            {
                public Task HandleAsync(LoanRecordedDomainEvent @event, CancellationToken cancellationToken) => Task.CompletedTask;
            }
            """);

        var recordedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.recorded",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-recorded.yaml"),
            """{"title": "Loan recorded", "summary": "A loan was recorded.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true}]}""");
        var notedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.noted",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-noted.yaml"),
            """{"title": "Loan noted", "summary": "A note was added.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "noteCount", "meaning": "Note increment.", "type": "integer", "required": true}]}""");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-ledger",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-ledger", "loan-ledger.yaml"),
            """{"title": "Loan ledger", "summary": "Tracks loan notes.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.recorded#loanId", "classification": "public"}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true, "from": "domain-event/loan.recorded#readerName", "classification": "personal"}, {"name": "noteCount", "meaning": "Total notes.", "type": "integer", "required": true, "from": "domain-event/loan.noted#noteCount", "accumulate": "count", "classification": "public"}]}""");

        var model = TestModel.Model(TestModel.Config(temp.Path), recordedEvent, notedEvent, readModel);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ProjectLoanLedgerOnLoanRecordedEventHandler.generated.cs", StringComparison.Ordinal));
        var noted = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Projections", "ProjectLoanLedgerOnLoanNotedEventHandler.generated.cs"),
            noted.AbsolutePath);
    }

    /// <summary>A read model keyed by an aggregate with an object field, a nested object field, and a list of rows renders the document with standalone nested type names and no nested type inside it, and each nested row renders as its own standalone sealed class file content.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NestedFieldsRenderAsStandaloneClassFiles()
    {
        var model = NestedModel();
        var text = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ReimbursedLoans");
        var nested = ReadModelsRenderer.NestedRecordsOf(model);

        Assert.Equal(
            ["ReimbursedLoanAddress", "ReimbursedLoanAddressGeo", "ReimbursedLoanLineRow"],
            nested.Select(record => record.StandaloneName).ToArray());
        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.Contains("        ReimbursedLoanAddress address,", text);
        Assert.Contains("        IReadOnlyList<ReimbursedLoanLineRow> lines)", text);
        Assert.DoesNotContain("ReimbursedLoan.Address", text);
        Assert.DoesNotContain("ReimbursedLoan.LineRow", text);
        Assert.DoesNotContain("sealed record", text);

        var address = ReadModelsRenderer.RenderNestedFieldDotnet(
            model,
            nested[0],
            "Library.Lending.ReadModels.ReimbursedLoans");
        var geo = ReadModelsRenderer.RenderNestedFieldDotnet(
            model,
            nested[1],
            "Library.Lending.ReadModels.ReimbursedLoans");
        var lineRow = ReadModelsRenderer.RenderNestedFieldDotnet(
            model,
            nested[2],
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", address);
        Assert.Contains("/// <summary>The address the loan was reimbursed at.</summary>", address);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#row</implements>", address);
        Assert.Contains("public sealed class ReimbursedLoanAddress\n{", address);
        Assert.Contains("        ReimbursedLoanAddressGeo geo)", address);
        Assert.Contains("/// <param name=\"street\">The street.</param>", address);
        Assert.Contains("    public string Street { get; init; }", address);
        Assert.Contains("    public ReimbursedLoanAddressGeo Geo { get; init; }", address);
        Assert.DoesNotContain("sealed record", address);
        Assert.Contains("/// <summary>Where the address sits.</summary>", geo);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#row</implements>", geo);
        Assert.Contains("public sealed class ReimbursedLoanAddressGeo\n{", geo);
        Assert.Contains("    public decimal Latitude { get; init; }", geo);
        Assert.Contains("    public decimal Longitude { get; init; }", geo);
        Assert.DoesNotContain("sealed record", geo);
        Assert.Contains("/// <summary>One line entry carried by ReimbursedLoan.</summary>", lineRow);
        Assert.DoesNotContain("LineRow of ReimbursedLoan.", lineRow);
        Assert.Contains("using Library.Kernel.Values;", lineRow);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#row</implements>", lineRow);
        Assert.Contains("public sealed class ReimbursedLoanLineRow\n{", lineRow);
        Assert.Contains("    public string Label { get; init; }", lineRow);
        Assert.Contains("    public Money Price { get; init; }", lineRow);
        Assert.DoesNotContain("sealed record", lineRow);
    }

    /// <summary>The EF Core class style renders document properties with standalone nested type names and no nested type inside the class, while the nested rows still render as standalone sealed classes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreClassStyleNestedFieldsRenderAsStandaloneClasses()
    {
        var model = NestedModel(useClassStyle: true);
        var text = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ReimbursedLoans");
        var nested = ReadModelsRenderer.NestedRecordsOf(model);
        var address = ReadModelsRenderer.RenderNestedFieldDotnet(
            model,
            nested[0],
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.Contains("        ReimbursedLoanAddress address,\n", text);
        Assert.Contains("        IReadOnlyList<ReimbursedLoanLineRow> lines,\n", text);
        Assert.Contains("    public ReimbursedLoanAddress Address { get; private set; }", text);
        Assert.Contains("    public IReadOnlyList<ReimbursedLoanLineRow> Lines { get; private set; }", text);
        Assert.DoesNotContain("ReimbursedLoan.Address", text);
        Assert.DoesNotContain("ReimbursedLoan.LineRow", text);
        Assert.DoesNotContain("sealed record", text);
        Assert.Contains("public sealed class ReimbursedLoanAddress\n{", address);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#row</implements>", address);
        Assert.DoesNotContain("sealed record", address);
    }

    /// <summary>The document and its standalone nested records together compile with no errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void StandaloneNestedRecordsCompileWithTheDocument()
    {
        var model = NestedModel();
        var sources = new List<string>
        {
            ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ReimbursedLoans"),
            """
            namespace Library.Lending.Domain.Loans.Identifiers
            {
                /// <summary>A loan identifier stub for the compilation probe.</summary>
                public readonly record struct LoanId(string Value);
            }

            namespace Library.Kernel.Values
            {
                /// <summary>A money stub for the compilation probe.</summary>
                public readonly record struct Money(decimal Amount, string Currency);
            }
            """,
        };

        sources.AddRange(ReadModelsRenderer.NestedRecordsOf(model).Select(nested =>
            ReadModelsRenderer.RenderNestedFieldDotnet(model, nested, "Library.Lending.ReadModels.ReimbursedLoans")));

        var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source)).ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            "ReadModelsNestedProbe",
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        Assert.Empty(compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    /// <summary>The sync plan collects the document file and one standalone file per nested record, recursively, in the same read-model folder and namespace.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsStandaloneNestedRecordFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "address", "meaning": "The address the loan was reimbursed at.", "type": "object", "required": true, "fields": [{"name": "street", "meaning": "The street.", "type": "text", "required": true}, {"name": "geo", "meaning": "Where the address sits.", "type": "object", "required": true, "fields": [{"name": "latitude", "meaning": "The latitude.", "type": "decimal", "required": true}, {"name": "longitude", "meaning": "The longitude.", "type": "decimal", "required": true}]}]}, {"name": "lines", "meaning": "The reimbursed lines.", "type": "list", "required": true, "items": {"fields": [{"name": "label", "meaning": "The line label.", "type": "text", "required": true}, {"name": "price", "meaning": "The line price.", "type": "money", "required": true}]}}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models"));

        Assert.Empty(plan.Errors);
        Assert.Equal(4, plan.Files.Count);
        var document = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        var address = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoanAddress.generated.cs", StringComparison.Ordinal));
        var geo = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoanAddressGeo.generated.cs", StringComparison.Ordinal));
        var lineRow = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoanLineRow.generated.cs", StringComparison.Ordinal));

        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoanAddress.generated.cs"),
            address.AbsolutePath);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoanAddressGeo.generated.cs"),
            geo.AbsolutePath);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoanLineRow.generated.cs"),
            lineRow.AbsolutePath);
        Assert.Contains("        ReimbursedLoanAddress address,", document.Content);
        Assert.Contains("        IReadOnlyList<ReimbursedLoanLineRow> lines)", document.Content);
        Assert.DoesNotContain("ReimbursedLoan.Address", document.Content);
        Assert.DoesNotContain("ReimbursedLoan.LineRow", document.Content);
        Assert.DoesNotContain("sealed record", document.Content);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", address.Content);
        Assert.Contains("        ReimbursedLoanAddressGeo geo)", address.Content);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#row</implements>", address.Content);
        Assert.Contains("/// <param name=\"street\">The street.</param>", address.Content);
        Assert.Contains("    public string Street { get; init; }", address.Content);
        Assert.DoesNotContain("sealed record", address.Content);
        Assert.Contains("public sealed class ReimbursedLoanAddressGeo\n{", geo.Content);
        Assert.Contains("    public decimal Latitude { get; init; }", geo.Content);
        Assert.DoesNotContain("sealed record", geo.Content);
        Assert.Contains("public sealed class ReimbursedLoanLineRow\n{", lineRow.Content);
        Assert.Contains("using Library.Kernel.Values;", lineRow.Content);
        Assert.Contains("    public Money Price { get; init; }", lineRow.Content);
        Assert.Contains("/// <param name=\"price\">The line price.</param>", lineRow.Content);
    }

    /// <summary>A hand-written standalone nested record suppresses only its own generated file; the document and the remaining nested records still generate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenNestedRecordSuppressesOnlyItsStandaloneFile()
    {
        using var temp = SuppressionModel(out var folder);
        WriteHandReadModel(folder, "ReimbursedLoanAddress.cs", "internal sealed record ReimbursedLoanAddress(string Street);");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "address", "meaning": "The address the loan was reimbursed at.", "type": "object", "required": true, "fields": [{"name": "street", "meaning": "The street.", "type": "text", "required": true}]}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);
        var audit = new List<SyncPlan.SyncAuditEntry>();

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-models", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoanAddress.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(audit, entry => entry.Status == "suppressed");
        Assert.Equal("read-models", suppressed.Kind);
        Assert.Equal("read-model/lending.reimbursed-loan", suppressed.RecordId);
        Assert.Equal("file-name", suppressed.Trigger);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoanAddress.generated.cs").Replace('\\', '/'),
            suppressed.TargetPath);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoanAddress.cs").Replace('\\', '/'),
            suppressed.SuppressorPath ?? "");
    }

    /// <summary>An EF Core projector resolves its own module's IEnrichedProjection namespace instead of importing a foreign module's internal persistence namespace.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreProjectorDoesNotImportForeignModuleInternalEnrichedProjectionNamespace()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclareEfCore(temp.Path);

        var foreignPersistence = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing", "Infrastructure", "Persistence");
        Directory.CreateDirectory(foreignPersistence);
        File.WriteAllText(
            Path.Combine(foreignPersistence, "IEnrichedProjection.cs"),
            "namespace Library.Billing.Infrastructure.Persistence;\ninternal interface IEnrichedProjection { }\n");

        var ownPersistence = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Persistence");
        Directory.CreateDirectory(ownPersistence);
        File.WriteAllText(
            Path.Combine(ownPersistence, "IEnrichedProjection.cs"),
            "namespace Library.Lending.Infrastructure.Persistence;\ninternal interface IEnrichedProjection { }\n");

        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.reimbursed#loanId", "classification": "public"}]}""");

        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));
        var projector = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ProjectReimbursedLoanOnLoanReimbursedEventHandler.generated.cs", StringComparison.Ordinal));

        Assert.Contains("using Library.Platform.Persistence;", projector.Content);
        Assert.DoesNotContain("using Library.Billing.Infrastructure.Persistence;", projector.Content);
    }

    /// <summary>A hand-written IStatefulProjection in Projections/ handling the domain event suppresses generating a duplicate event handler for the matching module event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenStatefulProjectionSuppressesDuplicateGeneratedEventHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclareEfCore(temp.Path);

        var projectionsFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "ReadModels", "ReimbursedLoans", "Projections");
        Directory.CreateDirectory(projectionsFolder);
        File.WriteAllText(
            Path.Combine(projectionsFolder, "ReimbursedLoanOnLoanReimbursedProjection.cs"),
            """
            namespace Library.Lending.ReadModels.ReimbursedLoans.Projections;
            internal sealed class ReimbursedLoanOnLoanReimbursedProjection : IStatefulProjection<ReimbursedLoan, LoanId, LoanReimbursedDomainEvent>
            {
            }
            """);

        var moduleEvent = TestModel.Record(
            "module-event",
            "module-event/lending.loan-reimbursed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "events", "loan-reimbursed.yaml"),
            """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "module-event/lending.loan-reimbursed#loanId", "classification": "public"}]}""");

        var model = TestModel.Model(TestModel.Config(temp.Path), moduleEvent, record);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ProjectReimbursedLoanOnLoanReimbursedEventHandler.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>Builds the keyed reimbursed-loan read model carrying an object field with a nested object field and a list of multi-field rows, in the shapes the record fields produce.</summary>
    /// <param name="useClassStyle">Whether the document renders in EF Core class style.</param>
    /// <returns>The read model.</returns>
    static ReadModelsRenderer.ReadModel NestedModel(bool useClassStyle = false) =>
        new ReadModelsRenderer.ReadModel(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "Loans reimbursed to their readers.",
            [
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField(
                    "address",
                    "ReimbursedLoan.Address",
                    null,
                    [
                        new DomainEventsRenderer.DomainEventField("street", "string"),
                        new DomainEventsRenderer.DomainEventField(
                            "geo",
                            "Address.Geo",
                            null,
                            [
                                new DomainEventsRenderer.DomainEventField("latitude", "decimal"),
                                new DomainEventsRenderer.DomainEventField("longitude", "decimal"),
                            ],
                            "Geo",
                            "Where the address sits."),
                    ],
                    "Address",
                    "The address the loan was reimbursed at."),
                new DomainEventsRenderer.DomainEventField(
                    "lines",
                    "IReadOnlyList<ReimbursedLoan.LineRow>",
                    null,
                    [
                        new DomainEventsRenderer.DomainEventField("label", "string"),
                        new DomainEventsRenderer.DomainEventField("price", "Money"),
                    ],
                    "LineRow"),
            ],
            KeyType: "LoanId",
            KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
            KeyFields: [],
            RequiresVersion: useClassStyle,
            UseClassStyle: useClassStyle);
}
