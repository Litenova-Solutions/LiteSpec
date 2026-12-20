using System.Text.Json;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one Marten store configuration per aggregate the records declare.</summary>
public sealed class MartenConfigurationsSyncTests
{
    /// <summary>One aggregate renders as an internal sealed store configuration registering its document alias, identity, optimistic concurrency, and unique index.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AggregateRendersAsAMartenStoreConfiguration()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.copy",
                "lending",
                "Copy",
                "Library.Lending.Domain.Copies",
                HasIdentity: true,
                "Id",
                Indexes: [new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: true, TenantScoped: false, Order: "", Refusal: "lending.copy-already-registered")]),
            "Library.Lending");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("using Marten;", text);
        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.Copies;", text);
        Assert.Contains("/// <implements>aggregate/lending.copy#persistence</implements>", text);
        Assert.Contains("internal sealed class CopyStoreConfiguration", text);
        Assert.DoesNotContain("partial class CopyStoreConfiguration", text);
        Assert.Contains("internal static void Configure(StoreOptions options)", text);
        Assert.Contains("var mapping = options.Schema.For<Copy>();", text);
        Assert.Contains("mapping.DatabaseSchemaName(\"lending\");", text);
        Assert.Contains("mapping.DocumentAlias(\"copies\");", text);
        Assert.Contains("mapping.Identity(entity => entity.Id!);", text);
        Assert.Contains("mapping.UseOptimisticConcurrency(true);", text);
        Assert.Contains("mapping.UniqueIndex(entity => entity.ShelfLabel);", text);
        Assert.Contains("internal const string ShelfLabelConflictRefusal = \"lending.copy-already-registered\";", text);
        Assert.DoesNotContain("MultiTenanted", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>A tenant-scoped index in row-level tenancy renders a composite JSONB index over the tenant field, never session multi-tenancy, and the same configuration renders identically twice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TenantScopedIndexRendersRowLevelCompositeIndexDeterministically()
    {
        var configuration = new MartenConfigurationsRenderer.MartenConfiguration(
            "aggregate/lending.loan",
            "lending",
            "Loan",
            "Library.Lending.Domain.Loans",
            HasIdentity: true,
            "Id",
            Indexes: [new SyncPlan.IndexEntry("reader-loan", ["ReaderId"], Unique: false, TenantScoped: true, Order: "", Refusal: "")]);

        var first = MartenConfigurationsRenderer.RenderDotnet(configuration, "Library.Lending");
        var second = MartenConfigurationsRenderer.RenderDotnet(configuration, "Library.Lending");

        Assert.Equal(first, second);
        Assert.Contains("mapping.Index(new Expression<Func<Loan, object>>[] { entity => entity.TenantId, entity => entity.ReaderId });", first);
        Assert.DoesNotContain("mapping.Index([", first);
        Assert.Contains("using System.Linq.Expressions;", first);
        Assert.Contains("mapping.DocumentAlias(\"loans\");", first);
        Assert.DoesNotContain("MultiTenanted", first);
        Assert.DoesNotContain("TenantingStyle", first);
        Assert.DoesNotContain("DuplicateField", first);
    }

    /// <summary>A declared descending order renders the sort order on a secondary index and on a unique index, which keeps its uniqueness through the computed index.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DeclaredOrderRendersSortOrder()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.loan",
                "lending",
                "Loan",
                "Library.Lending.Domain.Loans",
                HasIdentity: true,
                "Id",
                Indexes:
                [
                    new SyncPlan.IndexEntry("checked-out", ["CheckedOutAt"], Unique: false, TenantScoped: false, Order: "desc", Refusal: ""),
                    new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: true, TenantScoped: false, Order: "descending", Refusal: "lending.loan-already-registered"),
                ]),
            "Library.Lending");

        Assert.Contains("mapping.Index(entity => entity.CheckedOutAt, index => index.SortOrder = Weasel.Postgresql.Tables.SortOrder.Desc);", text);
        Assert.Contains("mapping.Index(entity => entity.ShelfLabel, index => { index.IsUnique = true; index.SortOrder = Weasel.Postgresql.Tables.SortOrder.Desc; });", text);
        Assert.DoesNotContain("using System.Linq.Expressions;", text);
    }

    /// <summary>Every composite computed index form renders a typed expression array over the document type and imports the expressions namespace, never a collection expression over one expression.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CompositeIndexesRenderTypedExpressionArrays()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.loan",
                "lending",
                "Loan",
                "Library.Lending.Domain.Loans",
                HasIdentity: true,
                "Id",
                Indexes:
                [
                    new SyncPlan.IndexEntry("tenant-organizer", ["TenantId", "OrganizerId"], Unique: false, TenantScoped: false, Order: "", Refusal: ""),
                    new SyncPlan.IndexEntry("reader-checked-out", ["ReaderId", "CheckedOutAt"], Unique: false, TenantScoped: false, Order: "desc", Refusal: ""),
                    new SyncPlan.IndexEntry("shelf-label-tenant", ["ShelfLabel"], Unique: true, TenantScoped: true, Order: "desc", Refusal: "lending.loan-already-registered"),
                ]),
            "Library.Lending");

        Assert.Contains("using System.Linq.Expressions;", text);
        Assert.Contains("mapping.Index(new Expression<Func<Loan, object>>[] { entity => entity.TenantId, entity => entity.OrganizerId });", text);
        Assert.Contains("mapping.Index(new Expression<Func<Loan, object>>[] { entity => entity.ReaderId, entity => entity.CheckedOutAt }, index => index.SortOrder = Weasel.Postgresql.Tables.SortOrder.Desc);", text);
        Assert.Contains("mapping.Index(new Expression<Func<Loan, object>>[] { entity => entity.TenantId, entity => entity.ShelfLabel }, index => { index.IsUnique = true; index.SortOrder = Weasel.Postgresql.Tables.SortOrder.Desc; });", text);
        Assert.DoesNotContain("mapping.Index([", text);
    }

    /// <summary>A composite index on a summary document renders its typed expression array over the summary type inside the projection registration.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SummaryCompositeIndexRendersTypedExpressionArrayOverSummaryType()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "read-model/lending.loan-summary",
                "lending",
                "LoanSummary",
                "Library.Lending.ReadModels.Loans",
                HasIdentity: true,
                "Id",
                Indexes: [new SyncPlan.IndexEntry("tenant-organizer", ["OrganizerId"], Unique: false, TenantScoped: true, Order: "", Refusal: "")]),
            "Library.Lending");

        Assert.Contains("using System.Linq.Expressions;", text);
        Assert.Contains("mapping.Index(new Expression<Func<LoanSummary, object>>[] { entity => entity.TenantId, entity => entity.OrganizerId });", text);
        Assert.DoesNotContain("mapping.Index([", text);
    }

    /// <summary>A unique composite index without a declared order keeps the parameter list form, and with only single-field indexes present no expressions using is emitted.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UniqueCompositeIndexWithoutOrderOmitsExpressionsUsing()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.copy",
                "lending",
                "Copy",
                "Library.Lending.Domain.Copies",
                HasIdentity: true,
                "Id",
                Indexes:
                [
                    new SyncPlan.IndexEntry("shelf-label-tenant", ["ShelfLabel"], Unique: true, TenantScoped: true, Order: "", Refusal: "lending.copy-already-registered"),
                    new SyncPlan.IndexEntry("checked-out", ["CheckedOutAt"], Unique: false, TenantScoped: false, Order: "", Refusal: ""),
                ]),
            "Library.Lending");

        Assert.Contains("mapping.UniqueIndex(entity => entity.TenantId, entity => entity.ShelfLabel);", text);
        Assert.Contains("mapping.Index(entity => entity.CheckedOutAt);", text);
        Assert.DoesNotContain("using System.Linq.Expressions;", text);
        Assert.DoesNotContain("Expression<Func", text);
    }

    /// <summary>The identity mapping carries the null-forgiving operator on the identity property, so a nullable identity property returns no possible-null-reference warning, and a configuration without identity registers none.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IdentityMappingCarriesNullForgivingOperator()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.loan",
                "lending",
                "Loan",
                "Library.Lending.Domain.Loans",
                HasIdentity: true,
                "LoanId",
                Indexes: []),
            "Library.Lending");

        Assert.Contains("mapping.Identity(entity => entity.LoanId!);", text);
        Assert.DoesNotContain("mapping.Identity(entity => entity.LoanId);", text);
        Assert.DoesNotContain("using System.Linq.Expressions;", text);

        var withoutIdentity = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "read-model/lending.loan-overview",
                "lending",
                "LoanOverview",
                "Library.Lending.ReadModels.Loans",
                HasIdentity: false,
                "Id",
                Indexes: []),
            "Library.Lending");

        Assert.DoesNotContain(".Identity(", withoutIdentity);
    }

    /// <summary>The sync plan collects one store configuration file per aggregate under Infrastructure Persistence.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneStoreConfigurationPerAggregate()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "marten-configurations"));

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "Copies", "CopyStoreConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("internal sealed class CopyStoreConfiguration", file.Content);
        Assert.Contains("mapping.DocumentAlias(\"copies\");", file.Content);
        Assert.Contains("/// <implements>aggregate/lending.copy#persistence</implements>", file.Content);
    }

    /// <summary>One aggregate record with the given identifier and module folder.</summary>
    /// <param name="id">The aggregate record identifier.</param>
    /// <param name="module">The module folder name, or null outside a module folder.</param>
    /// <returns>The aggregate record.</returns>
    private static Record AggregateRecord(string id, string? module) => new()
    {
        Type = RecordTypes.Aggregate,
        Id = id,
        Title = id,
        Module = module,
        Raw = JsonElement.Parse("{}"),
    };
}
