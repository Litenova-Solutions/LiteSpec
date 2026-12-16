using System.Text.Json;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one EF Core entity configuration per aggregate the records declare.</summary>
public sealed class EfCoreConfigurationsSyncTests
{
    /// <summary>One aggregate renders as an internal sealed partial configuration with the typed identifier converter, the state discriminator, the version token, and its unique index.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AggregateRendersAsAnEfCoreConfiguration()
    {
        var text = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "aggregate/lending.copy",
                "Copy",
                "Library.Lending.Domain.Copies",
                "CopyId",
                "Library.Lending.Domain.Copies.Identifiers",
                "Id",
                "CopyState",
                IsStoredAggregate: true,
                Properties: [],
                Indexes: [new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: true, TenantScoped: false, Order: "", Refusal: "lending.copy-already-registered")]),
            "Library.Lending");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("using Microsoft.EntityFrameworkCore;", text);
        Assert.Contains("using Library.Lending.Domain.Copies.Identifiers;", text);
        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.Copies;", text);
        Assert.Contains("/// <implements>aggregate/lending.copy#persistence</implements>", text);
        Assert.Contains("internal sealed partial class CopyConfiguration : IEntityTypeConfiguration<Copy>", text);
        Assert.Contains("builder.ToTable(\"copies\");", text);
        Assert.Contains("builder.HasKey(entity => entity.Id);", text);
        Assert.Contains("new ValueConverter<CopyId, Guid>(", text);
        Assert.Contains("guid == Guid.Empty ? default : CopyId.From(guid)", text);
        Assert.Contains("code => CopyState.FromCode(code),", text);
        Assert.Contains("builder.Property(entity => entity.Version)", text);
        Assert.Contains(".IsConcurrencyToken()", text);
        Assert.Contains(".ValueGeneratedNever()", text);
        Assert.DoesNotContain("ValueGeneratedOnAddOrUpdate", text, StringComparison.Ordinal);
        Assert.Contains("partial void ConfigureDetails(EntityTypeBuilder<Copy> builder);", text);
        Assert.Contains("builder.HasIndex(entity => entity.ShelfLabel)", text);
        Assert.Contains(".IsUnique()", text);
        Assert.Contains(".HasDatabaseName(\"uq_shelf_label\");", text);
        Assert.Contains("internal const string ShelfLabelConflictRefusal = \"lending.copy-already-registered\";", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>The same configuration renders the same text byte for byte on a second render.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderingIsDeterministic()
    {
        var configuration = new EfCoreConfigurationsRenderer.EfCoreConfiguration(
            "aggregate/lending.loan",
            "Loan",
            "Library.Lending.Domain.Loans",
            "LoanId",
            "Library.Lending.Domain.Loans.Identifiers",
            "Id",
            StateType: null,
            IsStoredAggregate: true,
            Properties: [],
            Indexes: []);

        var first = EfCoreConfigurationsRenderer.RenderDotnet(configuration, "Library.Lending");
        var second = EfCoreConfigurationsRenderer.RenderDotnet(configuration, "Library.Lending");

        Assert.Equal(first, second);
        Assert.DoesNotContain("FromCode", first);
    }

    /// <summary>The sync plan collects one configuration file per aggregate under Infrastructure Persistence.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneConfigurationPerAggregate()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: efcore-configurations
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "Copies", "CopyConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("internal sealed partial class CopyConfiguration : IEntityTypeConfiguration<Copy>", file.Content);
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
