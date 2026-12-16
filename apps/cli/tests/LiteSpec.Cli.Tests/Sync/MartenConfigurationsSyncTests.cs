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
    /// <summary>One aggregate renders as an internal sealed partial store configuration registering its document, identity, optimistic concurrency, and unique index.</summary>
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
        Assert.Contains("mapping.Identity(entity => entity.Id);", text);
        Assert.Contains("mapping.UseOptimisticConcurrency(true);", text);
        Assert.Contains("mapping.UniqueIndex(entity => entity.ShelfLabel);", text);
        Assert.Contains("internal const string ShelfLabelConflictRefusal = \"lending.copy-already-registered\";", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>A tenant-scoped index renders the multi-tenanted style, and the same configuration renders identically twice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TenantScopedIndexRendersMultiTenantedStyleDeterministically()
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
        Assert.Contains("mapping.TenantingStyle(Marten.Schema.TenantingStyle.MultiTenanted);", first);
        Assert.Contains("mapping.DuplicateField(entity => entity.ReaderId);", first);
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
