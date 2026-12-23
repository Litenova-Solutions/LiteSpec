using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves generated cross-module readers resolve the single product DbContext, query without tracking, batch-load by ids, look up composite indexes in declared field order, and clamp declared reader paging.</summary>
public sealed class CrossModuleReadersSyncTests
{
    /// <summary>An EF Core reader built through the sync plan injects the single product DbContext (never a per-module one), loads by id with tracking disabled, and batch-loads keys into a dictionary keyed by identity.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreReaderUsesProductDbContextNoTrackingFindByIdAndBatchedFindByIds()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = ReadModelRecord("""{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}, {"name": "shelfLabel", "meaning": "The shelf label.", "type": "text", "required": true, "from": "domain-event/lending.loan-reimbursed#shelfLabel", "classification": "public"}], "indexes": [{"name": "by-shelf-label", "fields": ["shelfLabel"], "unique": false, "tenantScoped": false}]}""", temp.Path);
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cross-module-readers"));

        Assert.Empty(plan.Errors);
        var iface = plan.Files.Single(file => file.AbsolutePath.EndsWith("IReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var impl = plan.Files.Single(file => file.AbsolutePath.EndsWith("EfCoreReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("private readonly LibraryDbContext _dbContext;", impl.Content);
        Assert.Contains("using Library.Platform.Persistence;", impl.Content);
        Assert.DoesNotContain("LendingDbContext", impl.Content);
        Assert.DoesNotContain("FindAsync", impl.Content);
        Assert.Contains(".AsNoTracking()", impl.Content);
        Assert.Contains(".FirstOrDefaultAsync(document => document.LoanId == id, cancellationToken)", impl.Content);
        Assert.Contains("Task<IReadOnlyDictionary<LoanId, ReimbursedLoan>> FindByIdsAsync(IReadOnlyList<LoanId> ids, CancellationToken cancellationToken = default);", iface.Content);
        Assert.Contains("if (ids.Count == 0) return new Dictionary<LoanId, ReimbursedLoan>();", impl.Content);
        Assert.Contains(".Where(document => ids.Contains(document.LoanId))", impl.Content);
        Assert.Contains("return rows.ToDictionary(document => document.LoanId);", impl.Content);
    }

    /// <summary>A Marten reader batch-loads typed keys through LoadManyAsync over their values and short-circuits an empty key list without touching the session.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenReaderBatchLoadsTypedKeysAndShortCircuitsEmptyIds()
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
            IndexMethods: [],
            UseEfCore: false,
            DbContextType: null,
            DbContextNamespace: null,
            ReadModelNamespace: "Library.Lending.ReadModels.ReimbursedLoans");
        var iface = CrossModuleReadersRenderer.RenderInterfaceDotnet(reader, "Library.Lending.Contracts.ReimbursedLoans");
        var impl = CrossModuleReadersRenderer.RenderImplementationDotnet(reader, "Library.Lending.Infrastructure.Readers.ReimbursedLoans");

        Assert.Contains("Task<IReadOnlyDictionary<LoanId, ReimbursedLoan>> FindByIdsAsync(IReadOnlyList<LoanId> ids, CancellationToken cancellationToken = default);", iface);
        Assert.Contains("if (ids.Count == 0) return new Dictionary<LoanId, ReimbursedLoan>();", impl);
        Assert.Contains("await _session.LoadManyAsync<ReimbursedLoan>(cancellationToken, ids.Select(id => id.Value).ToArray()).ConfigureAwait(false);", impl);
        Assert.Contains("return rows.ToDictionary(document => document.Id);", impl);
    }

    /// <summary>A two-field composite index offers a lookup taking both fields in declared index order and filtering on both, instead of being dropped.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MultiFieldIndexOffersCompositeLookupInDeclaredFieldOrder()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = ReadModelRecord("""{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}, {"name": "shelfLabel", "meaning": "The shelf label.", "type": "text", "required": true, "from": "domain-event/lending.loan-reimbursed#shelfLabel", "classification": "public"}], "indexes": [{"name": "by-shelf-and-loan", "fields": ["shelfLabel", "loanId"], "unique": false, "tenantScoped": false}]}""", temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cross-module-readers"));

        Assert.Empty(plan.Errors);
        var iface = plan.Files.Single(file => file.AbsolutePath.EndsWith("IReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var impl = plan.Files.Single(file => file.AbsolutePath.EndsWith("MartenReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("Task<IReadOnlyList<ReimbursedLoan>> FindByShelfLabelAndLoanIdAsync(string shelfLabel, LoanId loanId, CancellationToken cancellationToken = default);", iface.Content);
        Assert.Contains(".Where(document => document.ShelfLabel == shelfLabel && document.LoanId == loanId)", impl.Content);
    }

    /// <summary>A read model declaring readerPaging offers an optional limit on its list lookups, clamped between one and the declared maximum with the declared default, and takes that many rows.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DeclaredReaderPagingAddsClampedOptionalLimitToListLookups()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = ReadModelRecord("""{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "readerPaging": {"defaultLimit": 25, "maxLimit": 100}, "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}, {"name": "shelfLabel", "meaning": "The shelf label.", "type": "text", "required": true, "from": "domain-event/lending.loan-reimbursed#shelfLabel", "classification": "public"}], "indexes": [{"name": "by-shelf-label", "fields": ["shelfLabel"], "unique": false, "tenantScoped": false}]}""", temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cross-module-readers"));

        Assert.Empty(plan.Errors);
        var iface = plan.Files.Single(file => file.AbsolutePath.EndsWith("IReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        var impl = plan.Files.Single(file => file.AbsolutePath.EndsWith("MartenReimbursedLoanReader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("FindByShelfLabelAsync(string shelfLabel, int? limit = null, CancellationToken cancellationToken = default);", iface.Content);
        Assert.Contains("var take = Math.Clamp(limit ?? 25, 1, 100);", impl.Content);
        Assert.Contains(".Take(take)", impl.Content);
        Assert.Contains("Task<IReadOnlyDictionary<LoanId, ReimbursedLoan>> FindByIdsAsync(IReadOnlyList<LoanId> ids, CancellationToken cancellationToken = default);", iface.Content);
    }

    /// <summary>A malformed readerPaging block (a non-positive default) fails reader sync with an error and writes no reader.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MalformedReaderPagingFailsReaderSync()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = ReadModelRecord("""{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "readerPaging": {"defaultLimit": 0, "maxLimit": 100}, "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/lending.loan-reimbursed#loanId", "classification": "public"}]}""", temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cross-module-readers"));

        Assert.Empty(plan.Files);
        Assert.Contains(plan.Errors, error => error.Contains("readerPaging", StringComparison.Ordinal));
    }

    /// <summary>Builds one reimbursed-loan read-model record under the lending module of the prepared fixture.</summary>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The read-model record.</returns>
    private static LiteSpec.Cli.Model.Records.Record ReadModelRecord(string json, string root) =>
        TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            json);

    /// <summary>Declares the closed sqlite and EF Core persistence binding in the prepared fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeclareEfCore(string root)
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
}
