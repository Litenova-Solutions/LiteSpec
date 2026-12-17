using System.Text.Json;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one Marten store configuration per aggregate the records declare, or one per module in the module-store dialect.</summary>
public sealed class MartenConfigurationsSyncTests
{
    /// <summary>One aggregate renders as an internal sealed partial store configuration registering its document alias, identity, optimistic concurrency, and unique index.</summary>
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
        Assert.Contains("internal sealed partial class CopyStoreConfiguration", text);
        Assert.Contains("internal static void Configure(StoreOptions options)", text);
        Assert.Contains("var mapping = options.Schema.For<Copy>();", text);
        Assert.Contains("mapping.DatabaseSchemaName(\"lending\");", text);
        Assert.Contains("mapping.DocumentAlias(\"copies\");", text);
        Assert.Contains("mapping.Identity(entity => entity.Id);", text);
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
        Assert.Contains("mapping.Index([entity => entity.TenantId, entity => entity.ReaderId]);", first);
        Assert.Contains("mapping.DocumentAlias(\"loans\");", first);
        Assert.DoesNotContain("MultiTenanted", first);
        Assert.DoesNotContain("TenantingStyle", first);
        Assert.DoesNotContain("DuplicateField", first);
    }

    /// <summary>Explicit session tenancy renders MultiTenanted and a per-tenant unique index, with no composite tenant field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SessionTenancyRendersMultiTenantedPerTenantUniqueIndex()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.loan",
                "lending",
                "Loan",
                "Library.Lending.Domain.Loans",
                HasIdentity: true,
                "Id",
                Indexes: [new SyncPlan.IndexEntry("reader-loan", ["ReaderId"], Unique: true, TenantScoped: true, Order: "", Refusal: "lending.loan-already-registered")],
                Tenancy: MartenTenancyMode.Session),
            "Library.Lending");

        Assert.Contains("mapping.MultiTenanted();", text);
        Assert.Contains("mapping.UniqueIndex(Marten.Schema.UniqueIndexType.Computed, \"reader_loan\", Marten.Schema.Indexing.Unique.TenancyScope.PerTenant, entity => entity.ReaderId);", text);
        Assert.DoesNotContain("entity.TenantId", text);
    }

    /// <summary>The duplicate-field strategy renders duplicated fields for a secondary index instead of a JSONB computed index, and schemaPerModule false leaves the store default schema.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DuplicateFieldStrategyRendersDuplicatedFieldsWithoutModuleSchema()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.loan",
                "lending",
                "Loan",
                "Library.Lending.Domain.Loans",
                HasIdentity: true,
                "Id",
                Indexes: [new SyncPlan.IndexEntry("reader-loan", ["ReaderId"], Unique: false, TenantScoped: false, Order: "", Refusal: "")],
                IndexStrategy: MartenIndexStrategy.DuplicateField,
                SchemaPerModule: false),
            "Library.Lending");

        Assert.Contains("mapping.Duplicate(entity => entity.ReaderId);", text);
        Assert.DoesNotContain("mapping.Index(", text);
        Assert.DoesNotContain("DatabaseSchemaName", text);
        Assert.Contains("mapping.DocumentAlias(\"loans\");", text);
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
    }

    /// <summary>The module-store dialect renders one per-module configuration implementing IStoreConfiguration over IModuleDocumentStore, with global IAggregateRootEvents optimistic concurrency and no per-document concurrency call.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleStoreRendersOnePerModuleConfiguration()
    {
        var text = MartenConfigurationsRenderer.RenderModuleStoreDotnet(
        [
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.copy",
                "lending",
                "Copy",
                "Library.Lending.Domain.Copies",
                HasIdentity: true,
                "Id",
                Indexes: [new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: true, TenantScoped: false, Order: "", Refusal: "lending.copy-already-registered")]),
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.loan",
                "lending",
                "Loan",
                "Library.Lending.Domain.Loans",
                HasIdentity: true,
                "Id",
                Indexes: [new SyncPlan.IndexEntry("reader-loan", ["ReaderId"], Unique: false, TenantScoped: true, Order: "", Refusal: "")]),
        ],
            "Library.Lending");

        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence;", text);
        Assert.Contains("internal sealed partial class LendingStoreConfiguration : IStoreConfiguration", text);
        Assert.Contains("/// <implements>module/lending#context</implements>", text);
        Assert.Contains("/// <implements>aggregate/lending.copy#persistence</implements>", text);
        Assert.Contains("/// <implements>aggregate/lending.loan#persistence</implements>", text);
        Assert.Contains("public void Configure(IModuleDocumentStore store)", text);
        Assert.Contains("store.Configure(options =>", text);
        Assert.Contains("options.Policies.ForAllDocuments(mapping =>", text);
        Assert.Contains("if (typeof(IAggregateRootEvents).IsAssignableFrom(mapping.DocumentType))", text);
        Assert.Contains("mapping.UseOptimisticConcurrency = true;", text);
        Assert.Contains("var copyMapping = options.Schema.For<Copy>();", text);
        Assert.Contains("copyMapping.DocumentAlias(\"copies\");", text);
        Assert.Contains("loanMapping.DocumentAlias(\"loans\");", text);
        Assert.Contains("loanMapping.Index([entity => entity.TenantId, entity => entity.ReaderId]);", text);
        Assert.Contains("internal const string ShelfLabelConflictRefusal = \"lending.copy-already-registered\";", text);
        Assert.DoesNotContain("mapping.UseOptimisticConcurrency(true);", text);
        Assert.DoesNotContain("MultiTenanted", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>A module-store configuration with no document configuration refuses to render.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleStoreWithoutDocumentsRefusesToRender()
    {
        Assert.Throws<ArgumentException>(() => MartenConfigurationsRenderer.RenderModuleStoreDotnet([], "Library.Lending"));
    }

    /// <summary>The sync plan collects one store configuration file per aggregate under Infrastructure Persistence.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneStoreConfigurationPerAggregate()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: marten-configurations
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "Copies", "CopyStoreConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("internal sealed partial class CopyStoreConfiguration", file.Content);
        Assert.Contains("mapping.DocumentAlias(\"copies\");", file.Content);
        Assert.Contains("/// <implements>aggregate/lending.copy#persistence</implements>", file.Content);
    }

    /// <summary>The sync plan collects one module store configuration file per module in the module-store dialect, not one file per aggregate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneModuleStoreConfigurationPerModule()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: marten-configurations
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
              persistenceDialect: marten-module-store
            """);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            AggregateRecord("aggregate/lending.copy", "lending"),
            AggregateRecord("aggregate/lending.loan", "lending"));

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "LendingStoreConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("internal sealed partial class LendingStoreConfiguration : IStoreConfiguration", file.Content);
        Assert.Contains("public void Configure(IModuleDocumentStore store)", file.Content);
        Assert.Contains("copyMapping.DocumentAlias(\"copies\");", file.Content);
        Assert.Contains("loanMapping.DocumentAlias(\"loans\");", file.Content);
    }

    /// <summary>An EF Core dialect, invalid tenancy mode, or invalid index strategy on a Marten configurations target reports a sync plan error rather than crashing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void InvalidMartenTargetOptionsReportPlanErrors()
    {
        foreach (var option in new[]
        {
            "persistenceDialect: hybrid-sqlite",
            "persistenceDialect: relational",
            "martenTenancy: shared",
            "indexStrategy: btree",
        })
        {
            using var temp = ModelFixture.Prepare("small");
            File.AppendAllText(
                Path.Combine(temp.Path, ".litespec", "project.yaml"),
                $$"""
                sync:
                - kind: marten-configurations
                  stack: dotnet
                  path: apps/api/src/Modules/Library.{Module}
                  namespace: Library.{Module}
                  {{option}}
                """);
            var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

            var plan = SyncPlan.Build(model);

            Assert.Empty(plan.Files);
            Assert.Single(plan.Errors);
        }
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
