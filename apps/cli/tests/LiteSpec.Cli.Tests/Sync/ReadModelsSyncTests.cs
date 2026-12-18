using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one flat read-model document per read-model record.</summary>
public sealed class ReadModelsSyncTests
{
    /// <summary>A read model keyed by an aggregate renders as an internal sealed partial record carrying its declared fields, with no repeated identity parameter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelRendersAsAFlatRecordWithItsDeclaredFields()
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
        Assert.Contains(
            "internal sealed partial record ReimbursedLoan(\n"
            + "    LoanId LoanId,\n"
            + "    Money Amount);\n",
            text);
        Assert.DoesNotContain("record struct ReimbursedLoanKey", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith(");\n", text);
    }

    /// <summary>A read model keyed by a tuple renders its composite key struct before the document record, deterministically.</summary>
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

        Assert.Equal(first, second);
        Assert.Contains("internal readonly record struct ShelfCountKey(", first);
        Assert.Contains("    string ShelfLabel);", first);
        Assert.Contains(
            "internal sealed partial record ShelfCount(\n"
            + "    ShelfCountKey Id,\n"
            + "    string ShelfLabel,\n"
            + "    int CopyCount);\n",
            first);
    }

    /// <summary>The sync plan collects one document file per read-model record under the module ReadModels folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneFilePerReadModel()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-models
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoan.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", file.Content);
        Assert.Contains("internal sealed partial record ReimbursedLoan(", file.Content);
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

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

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

        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.Empty(suppressed.Errors);
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        Assert.Equal("non-partial-type", Assert.Single(audit, entry => entry.Status == "suppressed").Trigger);

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));

        Assert.Single(bypassed.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written partial companion stands beside the generated document, which still renders.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialReadModelCompanionStillRendersTheGeneratedDocument()
    {
        using var temp = SuppressionModel(out var folder);
        WriteHandReadModel(folder, "ReimbursedLoan.cs", "internal sealed partial record ReimbursedLoan { }");
        var model = SuppressionFixtureModel(temp);
        var audit = new List<SyncPlan.SyncAuditEntry>();

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(audit, entry => entry.Status == "suppressed");
    }

    /// <summary>Prepares the small fixture with the read-models sync target and returns its read-model folder.</summary>
    /// <param name="folder">The folder the generated read-model document lands in.</param>
    /// <returns>The prepared fixture.</returns>
    static TempFolder SuppressionModel(out string folder)
    {
        var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-models
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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
    public void ReadModelRendersAVersionParameterOnlyWhenTheDialectRequiresIt()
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

        Assert.Contains(
            "internal sealed partial record ReimbursedLoan(\n"
            + "    LoanId LoanId,\n"
            + "    Money Amount,\n"
            + "    int Version);\n",
            withVersion);
        Assert.DoesNotContain("int Version", withoutVersion);
    }

    /// <summary>The EF Core class style renders a sealed partial class with a constructor and private-set properties, never a positional record.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreClassStyleRendersASealedPartialClassWithPrivateSetters()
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

        Assert.Contains("internal sealed partial class ReimbursedLoan\n{", text);
        Assert.Contains("internal ReimbursedLoan(\n        LoanId loanId,\n        Money amount,\n        int version)", text);
        Assert.Contains("    internal void ApplyUpdate(\n        LoanId loanId,\n        Money amount,\n        int version)", text);
        Assert.Contains("        LoanId = loanId;", text);
        Assert.Contains("    public LoanId LoanId { get; private set; }", text);
        Assert.Contains("    public Money Amount { get; private set; }", text);
        Assert.Contains("    public int Version { get; private set; }", text);
        Assert.DoesNotContain("record ReimbursedLoan(", text);
        Assert.DoesNotContain('\r', text);
    }

    /// <summary>The sync plan renders the EF Core class style with Version when the read-models target states a relational dialect.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanWithARelationalDialectRendersTheClassStyleWithVersion()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-models
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: relational
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/lending.loan-reimbursed#amount", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.Contains("internal sealed partial class ReimbursedLoan", file.Content);
        Assert.Contains("public int Version { get; private set; }", file.Content);
        Assert.DoesNotContain("record ReimbursedLoan(", file.Content);
    }

    /// <summary>A Marten projector renders one partial IEventHandler per source event: latest and sum and count updates, an erasure, a removal, and creation on first sighting.</summary>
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
        var text = ReadModelProjectorsRenderer.RenderDotnet(
            projector,
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("using LiteBus.Events.Abstractions;", text);
        Assert.Contains("using Marten;", text);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#projection</implements>", text);
        Assert.Contains(
            "internal sealed partial class ProjectReimbursedLoanOnLoanReimbursedEventHandler : IEventHandler<LoanReimbursedDomainEvent>",
            text);
        Assert.Contains("public async Task HandleAsync(LoanReimbursedDomainEvent @event, CancellationToken cancellationToken)", text);
        Assert.Contains("var id = @event.LoanId;", text);
        Assert.Contains("var reimbursedLoan = await _session.LoadAsync<ReimbursedLoan>(id, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("reimbursedLoan = new ReimbursedLoan(@event.LoanId, @event.Amount, 1, @event.ReaderNote);", text);
        Assert.Contains("_session.Store(reimbursedLoan);", text);
        Assert.Contains("await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("var applyLatest = ShouldApplyLatest(@event, reimbursedLoan, sourceVersion);", text);
        Assert.Contains("GuardRedelivery(@event, reimbursedLoan, eventIdentity, sourceVersion, ref shouldSkip);", text);
        Assert.Contains("Amount = new Money(reimbursedLoan.Amount.Amount + @event.Amount.Amount, reimbursedLoan.Amount.Currency)", text);
        Assert.Contains("NoteCount = reimbursedLoan.NoteCount + 1", text);
        Assert.Contains("ReaderNote = default", text);
        Assert.Contains("internal sealed partial class ProjectReimbursedLoanOnReaderNoteErasedEventHandler : IEventHandler<ReaderNoteErasedModuleEvent>", text);
        Assert.Contains("_session.Delete(reimbursedLoan);", text);
        Assert.Contains("RecordAppliedEvent(@event, reimbursedLoan, eventIdentity, sourceVersion);", text);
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
        var text = ReadModelProjectorsRenderer.RenderDotnet(
            projector,
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("using Microsoft.EntityFrameworkCore;", text);
        Assert.Contains("private readonly LendingDbContext _dbContext;", text);
        Assert.Contains("var reimbursedLoan = await _dbContext.Set<ReimbursedLoan>().FindAsync(new object[] { id }, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("reimbursedLoan = new ReimbursedLoan(id, @event.Amount, 1);", text);
        Assert.Contains("_dbContext.Set<ReimbursedLoan>().Add(reimbursedLoan);", text);
        Assert.Contains("reimbursedLoan.ApplyUpdate(applyLatest ? @event.Amount : reimbursedLoan.Amount, reimbursedLoan.Version + 1);", text);
        Assert.Contains("await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);", text);
        Assert.DoesNotContain(".Attach(", text);
        Assert.DoesNotContain("EntityState.Modified", text);
    }

    /// <summary>The sync plan collects one projector file per read model, resolving the key from the source domain event and summing Money amounts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneProjectorPerReadModel()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoanProjector.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", file.Content);
        Assert.Contains("ProjectReimbursedLoanOnLoanReimbursedEventHandler : IEventHandler<LoanReimbursedDomainEvent>", file.Content);
        Assert.Contains("var id = @event.LoanId;", file.Content);
        Assert.Contains("Amount = new Money(reimbursedLoan.Amount.Amount + @event.Amount.Amount, reimbursedLoan.Amount.Currency)", file.Content);
    }

    /// <summary>An unknown accumulate value fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsAnUnknownAccumulateValue()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("accumulates by 'average'", StringComparison.Ordinal));
    }

    /// <summary>A from mapping naming an event outside the model fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsAnUnknownSourceEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "module-event/lending.ghost#loanId", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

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
        Assert.Contains("internal sealed partial class MartenReimbursedLoanReader : IReimbursedLoanReader", impl);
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
        Assert.Contains("internal sealed partial class EfCoreReimbursedLoanReader : IReimbursedLoanReader", impl);
        Assert.Contains("private readonly LendingDbContext _dbContext;", impl);
        Assert.Contains("return await _dbContext.Set<ReimbursedLoan>().FindAsync(new object[] { id }, cancellationToken).ConfigureAwait(false);", impl);
        Assert.Contains(".AsNoTracking()", impl);
        Assert.Contains(".Where(document => document.ShelfLabel == shelfLabel)", impl);
        Assert.DoesNotContain("_session", impl);
    }

    /// <summary>The sync plan collects the reader interface under Contracts and the implementation under Infrastructure for one read model, with its single-field index lookup.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsReaderFilesForOneReadModel()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: cross-module-readers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}, {"name": "shelfLabel", "meaning": "The shelf label.", "type": "text", "required": true, "from": "domain-event/lending.loan-reimbursed#shelfLabel", "classification": "public"}], "indexes": [{"name": "by-shelf-label", "fields": ["shelfLabel"], "unique": false, "tenantScoped": false}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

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
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: cross-module-readers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "fields": [{"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true, "from": "domain-event/lending.loan-reimbursed#amount", "classification": "public"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("names no aggregate or tuple key", StringComparison.Ordinal));
    }

    /// <summary>A from mapping without a #field separator fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsMalformedFromWithoutHashField()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("names no published field after '#' separator", StringComparison.Ordinal));
    }

    /// <summary>A from mapping naming a field absent on the resolved event fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsFromNamingFieldAbsentOnEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("does not publish", StringComparison.Ordinal));
    }

    /// <summary>A domain event from another module fails the projector sync with an error and writes no file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncRejectsForeignModuleDomainEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("belongs to module 'billing', not 'lending'", StringComparison.Ordinal));
    }

    /// <summary>An inbound integration event fails the projector sync; an outbound integration event succeeds and extracts MessageId.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorSyncAcceptsOutboundAndRejectsInboundIntegrationEvents()
    {
        using var inboundTemp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(inboundTemp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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
        var inboundPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(inboundTemp.Path), inboundEvent, inboundReadModel));

        Assert.Empty(inboundPlan.Files);
        Assert.Contains(inboundPlan.Errors, error => error.Contains("only outbound integration events (direction: send)", StringComparison.Ordinal));

        using var outboundTemp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(outboundTemp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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
        var outboundPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(outboundTemp.Path), outboundEvent, outboundReadModel));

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
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("cannot be added", StringComparison.Ordinal));
    }

    /// <summary>Unsupported persistenceDialect values report sync errors for both read-model-projectors and cross-module-readers.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnsupportedPersistenceDialectFailsBothProjectorsAndCrossModuleReaders()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: cosmos-db
            - kind: cross-module-readers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: cosmos-db
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("Sync target 'read-model-projectors' does not support persistenceDialect 'cosmos-db'", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("Sync target 'cross-module-readers' does not support persistenceDialect 'cosmos-db'", StringComparison.Ordinal));
    }

    /// <summary>The sync plan collects projectors covering erasedBy, removedBy, tuple keys, and key-carrying field population on secondary events.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsProjectorsForRemovedByErasedByTupleKeysAndKeyPopulation()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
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

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        Assert.Equal(2, plan.Files.Count);
        var ledgerFile = plan.Files.Single(file => file.AbsolutePath.EndsWith("LoanLedgerProjector.generated.cs", StringComparison.Ordinal));
        var shelfFile = plan.Files.Single(file => file.AbsolutePath.EndsWith("ShelfSummaryProjector.generated.cs", StringComparison.Ordinal));

        Assert.Contains("loanLedger = new LoanLedger(id, default, 1);", ledgerFile.Content);
        Assert.Contains("string? eventIdentity = @event.EventId;", ledgerFile.Content);
        Assert.Contains("long? sourceVersion = @event.SourceVersion;", ledgerFile.Content);
        Assert.Contains("ReaderName = default", ledgerFile.Content);
        Assert.Contains("_session.Delete(loanLedger);", ledgerFile.Content);
        Assert.Contains("await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);", ledgerFile.Content);
        Assert.Contains("var id = new ShelfSummaryKey(@event.BranchId, @event.ShelfLabel);", shelfFile.Content);
        Assert.Contains("shelfSummary = new ShelfSummary(id, id.BranchId, id.ShelfLabel, @event.CopyCount);", shelfFile.Content);
        Assert.Contains("CopyCount = shelfSummary.CopyCount + @event.CopyCount", shelfFile.Content);
    }

    /// <summary>The sync plan collects EF Core cross-module reader files and uses ApplyUpdate in EF Core projectors through Collect.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsEfCoreReaderAndProjectorThroughCollect()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: cross-module-readers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: relational
              dbContext: Library.Lending.Infrastructure.Persistence.LendingDbContext
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: relational
              dbContext: Library.Lending.Infrastructure.Persistence.LendingDbContext
            """);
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
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        Assert.Equal(3, plan.Files.Count);
        var efReader = plan.Files.Single(file => file.AbsolutePath.EndsWith("EfCoreReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var projector = plan.Files.Single(file => file.AbsolutePath.EndsWith("ReimbursedLoanProjector.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed partial class EfCoreReimbursedLoanReader : IReimbursedLoanReader", efReader.Content);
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
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: cross-module-readers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}], "indexes": [{"name": "by-missing", "fields": ["missingField"], "unique": false, "tenantScoped": false}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("names field 'missingField', which the read model does not declare", StringComparison.Ordinal));
    }

    /// <summary>A tuple key naming an undeclared field fails read-model sync with an error instead of defaulting to Guid.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelSyncRejectsTupleKeyNamingUndeclaredField()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-models
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.shelf-count",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "shelf-count", "shelf-count.yaml"),
            """{"title": "Shelf count", "summary": "Copies counted per shelf.", "keyedBy": "(shelfLabel, missingKeyPart)", "fields": [{"name": "shelfLabel", "meaning": "The shelf.", "type": "text", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("is keyed by 'missingKeyPart', which the read model does not declare in fields", StringComparison.Ordinal));
    }

    /// <summary>When a module has a separate .Contracts project, the read-model DTO lives in .Contracts beside its reader interface and all generated files import Contracts and referenced typed-ID namespaces.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SeparateContractsProjectPlacesReadModelDtoInContractsAndImportsTypedIds()
    {
        using var temp = ModelFixture.Prepare("small");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts"));
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              placement: contracts
            - kind: read-models
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: cross-module-readers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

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

        Assert.Empty(plan.Errors);
        var dto = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoan.generated.cs", StringComparison.Ordinal));
        var iface = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("IReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var impl = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("MartenReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var projector = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ReimbursedLoanProjector.generated.cs", StringComparison.Ordinal));

        Assert.EndsWith(
            Path.Combine("Library.Lending.Contracts", "ReimbursedLoans", "ReimbursedLoan.generated.cs"),
            dto.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Contracts.ReimbursedLoans;", dto.Content);
        Assert.Contains("using Library.Kernel.Values;", dto.Content);
        Assert.Contains("using Library.Lending.Contracts.Loans.Identifiers;", dto.Content);
        Assert.Contains("using Library.Billing.Contracts.Accounts.Identifiers;", dto.Content);

        Assert.EndsWith(
            Path.Combine("Library.Lending.Contracts", "ReimbursedLoans", "IReimbursedLoanReader.generated.cs"),
            iface.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Contracts.ReimbursedLoans;", iface.Content);
        Assert.Contains("using Library.Kernel.Values;", iface.Content);
        Assert.Contains("using Library.Lending.Contracts.Loans.Identifiers;", iface.Content);
        Assert.Contains("using Library.Billing.Contracts.Accounts.Identifiers;", iface.Content);
        Assert.DoesNotContain("using Library.Lending.ReadModels.ReimbursedLoans;", iface.Content);
        Assert.DoesNotContain("using Library.Lending.Domain.Loans.Identifiers;", iface.Content);

        Assert.Contains("using Library.Lending.Contracts.ReimbursedLoans;", impl.Content);
        Assert.Contains("using Library.Kernel.Values;", impl.Content);
        Assert.Contains("using Library.Lending.Contracts.Loans.Identifiers;", impl.Content);
        Assert.Contains("using Library.Billing.Contracts.Accounts.Identifiers;", impl.Content);
        Assert.DoesNotContain("using Library.Lending.ReadModels.ReimbursedLoans;", impl.Content);

        Assert.EndsWith(
            Path.Combine("Library.Lending", "ReadModels", "ReimbursedLoans", "ReimbursedLoanProjector.generated.cs"),
            projector.AbsolutePath);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", projector.Content);
        Assert.Contains("using Library.Lending.Contracts.ReimbursedLoans;", projector.Content);
        Assert.Contains("using Library.Kernel.Values;", projector.Content);
        Assert.Contains("using Library.Lending.Contracts.Loans.Identifiers;", projector.Content);
        Assert.Contains("using Library.Billing.Contracts.Accounts.Identifiers;", projector.Content);
    }

    /// <summary>Read models emitted into a separate .Contracts project render public visibility for records, composite keys, and EF Core classes with public constructors and ApplyUpdate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SeparateContractsProjectEmitsPublicReadModelRecordClassAndCompositeKey()
    {
        using var temp = ModelFixture.Prepare("small");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts"));
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-models
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var tupleRecord = TestModel.Record(
            "read-model",
            "read-model/lending.shelf-count",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "shelf-count", "shelf-count.yaml"),
            """{"title": "Shelf count", "summary": "Copies counted per shelf.", "keyedBy": "(shelfLabel)", "fields": [{"name": "shelfLabel", "meaning": "The shelf.", "type": "text", "required": true}, {"name": "copyCount", "meaning": "The copy count.", "type": "integer", "required": true}]}""");
        var martenPlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), tupleRecord));

        var martenDto = Assert.Single(martenPlan.Files);
        Assert.EndsWith(Path.Combine("Library.Lending.Contracts", "ShelfCounts", "ShelfCount.generated.cs"), martenDto.AbsolutePath);
        Assert.Contains("public readonly record struct ShelfCountKey(", martenDto.Content);
        Assert.Contains("public sealed partial record ShelfCount(", martenDto.Content);
        Assert.DoesNotContain("internal readonly record struct", martenDto.Content);
        Assert.DoesNotContain("internal sealed partial record", martenDto.Content);

        var efCoreTarget = new LiteSpec.Cli.Model.Configuration.SyncTarget(
            "read-models",
            "dotnet",
            "apps/api/src/Modules/Library.{Module}",
            "Library.{Module}",
            PersistenceDialect: "relational");
        var efCoreClass = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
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
                UseClassStyle: true),
            "Library.Lending.Contracts.ShelfCounts",
            TestModel.Model(TestModel.Config(temp.Path), tupleRecord),
            efCoreTarget,
            isPublic: true);

        Assert.Contains("public readonly record struct ShelfCountKey(", efCoreClass);
        Assert.Contains("public sealed partial class ShelfCount\n{", efCoreClass);
        Assert.Contains("    public ShelfCount(", efCoreClass);
        Assert.Contains("    public void ApplyUpdate(", efCoreClass);
        Assert.DoesNotContain("internal sealed partial class", efCoreClass);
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
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: domain-events
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: read-model-projectors
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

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
        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("DomainEvent.generated.cs", StringComparison.Ordinal));
        var projector = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanLedgerProjector.generated.cs", StringComparison.Ordinal)).Content;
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
}
