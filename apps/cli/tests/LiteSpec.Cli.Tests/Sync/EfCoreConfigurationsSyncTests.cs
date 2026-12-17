using System.Text.Json;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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

    /// <summary>A hybrid-sqlite aggregate renders the platform hybrid mapping with indexed scalar columns, no inline Guid converter, and no CLR Version property mapping, keeping the state code converter with its comparer.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HybridAggregateRendersHybridMappingWithoutInlineGuidConverters()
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
                Indexes: [new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: true, TenantScoped: false, Order: "by shelf label, newest first", Refusal: "lending.copy-already-registered")],
                Dialect: EfCoreDialect.HybridSqlite),
            "Library.Lending");

        Assert.Contains("using Library.Platform.Persistence;", text);
        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\");", text);
        Assert.Contains("builder.IgnoreUnmappedProperties();", text);
        Assert.DoesNotContain("builder.ToTable", text);
        Assert.DoesNotContain("ValueConverter<CopyId, Guid>", text, StringComparison.Ordinal);
        Assert.DoesNotContain("guid == Guid.Empty", text, StringComparison.Ordinal);
        Assert.Contains("builder.Property(entity => entity.Id)", text);
        Assert.Contains(".HasColumnName(\"id\");", text);
        Assert.Contains("builder.Property(entity => entity.ShelfLabel)", text);
        Assert.Contains(".HasColumnName(\"shelf_label\");", text);
        Assert.Contains("code => CopyState.FromCode(code),", text);
        Assert.Contains("StateComparer);", text);
        Assert.DoesNotContain("entity.Version", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HasColumnType(\"integer\")", text, StringComparison.Ordinal);
        Assert.DoesNotContain("IsConcurrencyToken", text, StringComparison.Ordinal);
        Assert.Contains("builder.Metadata.SetAnnotation(\"LiteSpec.IndexOrder:shelf-label\", \"by shelf label, newest first\");", text);
        Assert.Contains("builder.HasIndex(entity => entity.ShelfLabel)", text);
        Assert.Contains("internal const string ShelfLabelConflictRefusal = \"lending.copy-already-registered\";", text);
    }

    /// <summary>The relational dialect renders no hybrid mapping, keeps the inline typed identifier converter, and keeps the CLR Version concurrency token.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RelationalAggregateRendersNoHybridMapping()
    {
        var text = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "aggregate/lending.copy",
                "Copy",
                "Library.Lending.Domain.Copies",
                "CopyId",
                "Library.Lending.Domain.Copies.Identifiers",
                "Id",
                StateType: null,
                IsStoredAggregate: true,
                Properties: [],
                Indexes: []),
            "Library.Lending");

        Assert.DoesNotContain("MapHybridAggregate", text, StringComparison.Ordinal);
        Assert.DoesNotContain("IgnoreUnmappedProperties", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HasColumnType(\"integer\")", text, StringComparison.Ordinal);
        Assert.Contains("builder.ToTable(\"copies\");", text);
        Assert.Contains("new ValueConverter<CopyId, Guid>(", text);
        Assert.Contains("builder.Property(entity => entity.Version)", text);
        Assert.Contains(".IsConcurrencyToken()", text);
        Assert.Contains(".ValueGeneratedNever();", text);
    }

    /// <summary>A tuple-keyed read model renders a key over its composite key struct with a string converter that joins and parses every component.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TupleKeyedReadModelRendersCompositeKeyConverter()
    {
        var text = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "read-model/lending.loan-summary",
                "LoanSummary",
                "Library.Lending.ReadModels.LoanSummaries",
                IdentifierType: null,
                IdentifierNamespace: null,
                "Id",
                StateType: null,
                IsStoredAggregate: false,
                Properties:
                [
                    new("branch-id", "BranchId", "aggregate/lending.branch"),
                    new("loan-id", "LoanId", "aggregate/lending.loan"),
                ],
                Indexes: [],
                KeyType: "LoanSummaryKey",
                KeyFields:
                [
                    new("branch-id", "BranchId", "aggregate/lending.branch"),
                    new("loan-id", "LoanId", "aggregate/lending.loan"),
                ]),
            "Library.Lending");

        Assert.Contains("using System.Text.Json;", text);
        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.ReadModelMappings.LoanSummaries;", text);
        Assert.Contains("builder.HasKey(entity => entity.Id);", text);
        Assert.Contains("new ValueConverter<LoanSummaryKey, string>(", text);
        Assert.Contains("key => FormatKey(key),", text);
        Assert.Contains("stored => ParseKey(stored)))", text);
        Assert.Contains("JsonSerializer.Serialize(new[] { key.BranchId.Value.ToString(), key.LoanId.Value.ToString() });", text);
        Assert.Contains("BranchId.From(Guid.Parse(parts[0])),", text);
        Assert.Contains("LoanId.From(Guid.Parse(parts[1])));", text);
        Assert.Contains(".ValueGeneratedNever();", text);
        Assert.DoesNotContain("MapHybridAggregate", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Split('|')", text, StringComparison.Ordinal);
    }

    /// <summary>A tuple key with text and integer components renders invariant text conversion for the integer component.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TupleKeyWithTextAndIntegerPartsRendersInvariantText()
    {
        var text = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "read-model/lending.branch-registry",
                "BranchRegistry",
                "Library.Lending.ReadModels.BranchRegistries",
                IdentifierType: null,
                IdentifierNamespace: null,
                "Id",
                StateType: null,
                IsStoredAggregate: false,
                Properties:
                [
                    new("region", "string"),
                    new("founding-year", "int"),
                ],
                Indexes: [],
                KeyType: "BranchRegistryKey",
                KeyFields:
                [
                    new("region", "string"),
                    new("founding-year", "int"),
                ]),
            "Library.Lending");

        Assert.Contains("using System.Globalization;", text);
        Assert.Contains("using System.Text.Json;", text);
        Assert.Contains("JsonSerializer.Serialize(new[] { key.Region, key.FoundingYear.ToString(CultureInfo.InvariantCulture) });", text);
        Assert.Contains("int.Parse(parts[1], CultureInfo.InvariantCulture)", text);
        Assert.DoesNotContain("Guid.Parse", text, StringComparison.Ordinal);
    }

    /// <summary>The sync plan collects a hybrid configuration and the product DbContext wiring when the target selects the hybrid dialect and names a DbContext.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsHybridConfigurationAndProductDbContext()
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
              persistenceDialect: hybrid-sqlite
              dbContext: LibraryDbContext
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        Assert.Equal(2, plan.Files.Count);
        var configuration = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("CopyConfiguration.generated.cs", StringComparison.Ordinal));
        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\");", configuration.Content);
        Assert.DoesNotContain("ValueConverter<CopyId, Guid>", configuration.Content, StringComparison.Ordinal);
        var dbContext = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LibraryDbContext.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Library.Lending", "Infrastructure", "Persistence", "LibraryDbContext.generated.cs"),
            dbContext.AbsolutePath);
        Assert.Contains("namespace Library.Platform.Persistence;", dbContext.Content);
        Assert.Contains("public partial class LibraryDbContext", dbContext.Content);
        Assert.Contains("public DbSet<Copy> Copies => Set<Copy>();", dbContext.Content);
        Assert.Contains("modelBuilder.ApplyConfiguration(new CopyConfiguration());", dbContext.Content);
        Assert.Contains("OnModelCreatingDetails(modelBuilder);", dbContext.Content);
        Assert.Contains("partial void OnModelCreatingDetails(ModelBuilder modelBuilder);", dbContext.Content);
    }

    /// <summary>The sync plan collects a tuple-keyed read model configuration with the composite key converter the record keyedBy tuple determines.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsTupleKeyedReadModelConfiguration()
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
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-summary",
            Path.Combine(temp.Path, "loan-summary.yaml"),
            """
            {"title": "Loan Summary",
             "keyedBy": "(BranchId, LoanId)",
             "fields": [
               {"name": "branch-id", "type": "id", "identifies": "aggregate/lending.branch"},
               {"name": "loan-id", "type": "id", "identifies": "aggregate/lending.loan"},
               {"name": "balance", "type": "money"}]}
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), readModel);

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "ReadModelMappings", "LoanSummaries", "LoanSummaryConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.ReadModelMappings.LoanSummaries;", file.Content);
        Assert.Contains("builder.HasKey(entity => entity.Id);", file.Content);
        Assert.Contains("new ValueConverter<LoanSummaryKey, string>(", file.Content);
        Assert.Contains("BranchId.From(Guid.Parse(parts[0])),", file.Content);
    }

    /// <summary>An indexed closed-set, Money, and value-wrapper column on a hybrid-sqlite aggregate emit their converters and comparer.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HybridIndexedClosedSetMoneyAndValueWrapperEmitConverters()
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
              persistenceDialect: hybrid-sqlite
            """);
        var parsed = TestModel.Record(
            "aggregate",
            "aggregate/lending.copy",
            Path.Combine(temp.Path, "copy.yaml"),
            """
            {"title": "Copy",
             "parts": [
               {"name": "payment-method", "choices": ["card", "bank-transfer"]},
               {"name": "shelf-label"}],
             "data": [
               {"name": "fine-amount", "meaning": "Late fine", "classification": "internal", "type": "money"}],
             "states": [{"name": "Available", "meaning": "On shelf."}],
             "indexes": [
               {"name": "by-method", "fields": ["payment-method"]},
               {"name": "by-shelf", "fields": ["shelf-label"]},
               {"name": "by-fine", "fields": ["fine-amount"]}]}
            """);
        var aggregate = new Record
        {
            Type = parsed.Type,
            Id = parsed.Id,
            Title = parsed.Title,
            Module = "lending",
            File = parsed.File,
            Line = parsed.Line,
            Raw = parsed.Raw,
        };
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("using Library.Lending.Domain.Copies.Values;", file.Content);
        Assert.Contains("using Microsoft.EntityFrameworkCore.ChangeTracking;", file.Content);
        Assert.Contains("using Microsoft.EntityFrameworkCore.Storage.ValueConversion;", file.Content);
        Assert.Contains("private static readonly ValueComparer<PaymentMethod> PaymentMethodComparer = new(", file.Content);
        Assert.Contains("value => PaymentMethod.FromCode(value.Code));", file.Content);
        Assert.Contains(".HasColumnName(\"payment_method\")", file.Content);
        Assert.Contains("code => PaymentMethod.FromCode(code),", file.Content);
        Assert.Contains("PaymentMethodComparer);", file.Content);
        Assert.Contains(".HasColumnName(\"shelf_label\")", file.Content);
        Assert.Contains("wrapper => wrapper.Value,", file.Content);
        Assert.Contains("value => ShelfLabel.Create(value));", file.Content);
        Assert.Contains(".HasColumnName(\"fine_amount\")", file.Content);
        Assert.Contains(".HasConversion(new MoneyValueConverter());", file.Content);
    }

    /// <summary>A read model under hybrid-sqlite falls back to relational table mapping with inline typed identifier converters.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HybridSqliteReadModelFallsBackToRelationalWithInlineGuidConverters()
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
              persistenceDialect: hybrid-sqlite
            """);
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.copy-overview",
            Path.Combine(temp.Path, "copy-overview.yaml"),
            """
            {"title": "Copy Overview",
             "keyedBy": "aggregate/lending.copy",
             "fields": [
               {"name": "branch-id", "type": "id", "identifies": "aggregate/lending.branch"}]}
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), readModel);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "ReadModelMappings", "CopyOverviews", "CopyOverviewConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.ReadModelMappings.CopyOverviews;", file.Content);
        Assert.DoesNotContain("MapHybridAggregate", file.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("IgnoreUnmappedProperties", file.Content, StringComparison.Ordinal);
        Assert.Contains("builder.ToTable(\"copy_overviews\");", file.Content);
        Assert.Contains("new ValueConverter<CopyId, Guid>(", file.Content);
        Assert.Contains("new ValueConverter<BranchId, Guid>(", file.Content);
    }

    /// <summary>A stateless hybrid-sqlite aggregate emits hybrid mapping without a state comparer, state property mapping, or CLR Version property mapping.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void StatelessHybridAggregateRendersWithoutStateComparer()
    {
        var text = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "aggregate/lending.copy",
                "Copy",
                "Library.Lending.Domain.Copies",
                "CopyId",
                "Library.Lending.Domain.Copies.Identifiers",
                "Id",
                StateType: null,
                IsStoredAggregate: true,
                Properties: [],
                Indexes: [],
                Dialect: EfCoreDialect.HybridSqlite),
            "Library.Lending");

        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\");", text);
        Assert.Contains("builder.IgnoreUnmappedProperties();", text);
        Assert.DoesNotContain("entity.Version", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HasColumnType(\"integer\")", text, StringComparison.Ordinal);
        Assert.DoesNotContain("IsConcurrencyToken", text, StringComparison.Ordinal);
        Assert.DoesNotContain("StateComparer", text, StringComparison.Ordinal);
        Assert.DoesNotContain("entity.State", text, StringComparison.Ordinal);
    }

    /// <summary>Multiple ordered indexes on one entity write distinct per-index order annotations instead of overwriting one shared key.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MultipleOrderedIndexesWriteSeparateOrderAnnotations()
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
                Indexes:
                [
                    new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: false, TenantScoped: false, Order: "ascending by label", Refusal: ""),
                    new SyncPlan.IndexEntry("acquired-at", ["AcquiredAt"], Unique: false, TenantScoped: false, Order: "newest first", Refusal: ""),
                ],
                Dialect: EfCoreDialect.HybridSqlite),
            "Library.Lending");

        Assert.Contains("builder.Metadata.SetAnnotation(\"LiteSpec.IndexOrder:shelf-label\", \"ascending by label\");", text);
        Assert.Contains("builder.Metadata.SetAnnotation(\"LiteSpec.IndexOrder:acquired-at\", \"newest first\");", text);
    }

    /// <summary>A single-component tuple-keyed read model keys by its composite key struct and formats string components safely for values containing pipes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SingleComponentTupleKeyAndPipeValuesUseJsonConverter()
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
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.shelf-summary",
            Path.Combine(temp.Path, "shelf-summary.yaml"),
            """
            {"title": "Shelf Summary",
             "keyedBy": "(Region)",
             "fields": [
               {"name": "region", "type": "text"}]}
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), readModel);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("builder.HasKey(entity => entity.Id);", file.Content);
        Assert.Contains("new ValueConverter<ShelfSummaryKey, string>(", file.Content);
        Assert.Contains("JsonSerializer.Serialize(new[] { key.Region });", file.Content);
        Assert.Contains("return new ShelfSummaryKey(", file.Content);
        Assert.Contains("parts[0]);", file.Content);
        Assert.DoesNotContain("Split('|')", file.Content, StringComparison.Ordinal);

        var serialized = JsonSerializer.Serialize(new[] { "east|wing", "shelf|2" });
        var roundTripped = JsonSerializer.Deserialize<string[]>(serialized);
        Assert.NotNull(roundTripped);
        Assert.Equal(["east|wing", "shelf|2"], roundTripped);
    }

    /// <summary>A Marten persistence dialect on an efcore-configurations target reports a clean sync plan error instead of throwing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenDialectOnEfCoreConfigurationsTargetProducesPlanError()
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
              persistenceDialect: marten-standard
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model);

        var error = Assert.Single(plan.Errors);
        Assert.Contains("marten-standard", error);
        Assert.Empty(plan.Files);
    }

    /// <summary>An aggregate whose singular and plural PascalCase names are identical qualifies its entity type in the generated configuration so C# does not hit CS0118 against the enclosing namespace.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PluralNamedAggregateQualifiesEntityTypeToAvoidNamespaceCollision()
    {
        var hybridText = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "aggregate/spending.expense-settings",
                "ExpenseSettings",
                "Claimwick.Spending.Domain.ExpenseSettings",
                "ExpenseSettingsId",
                "Claimwick.Spending.Domain.ExpenseSettings.Identifiers",
                "Id",
                StateType: null,
                IsStoredAggregate: true,
                Properties: [],
                Indexes: [],
                Dialect: EfCoreDialect.HybridSqlite),
            "Claimwick.Spending");

        Assert.Contains("namespace Claimwick.Spending.Infrastructure.Persistence.ExpenseSettings;", hybridText);
        Assert.Contains(
            "internal sealed partial class ExpenseSettingsConfiguration : IEntityTypeConfiguration<Claimwick.Spending.Domain.ExpenseSettings.ExpenseSettings>",
            hybridText);
        Assert.Contains(
            "public void Configure(EntityTypeBuilder<Claimwick.Spending.Domain.ExpenseSettings.ExpenseSettings> builder)",
            hybridText);
        Assert.Contains(
            "builder.MapHybridAggregate<Claimwick.Spending.Domain.ExpenseSettings.ExpenseSettings>(\"expense_settings\");",
            hybridText);
        Assert.Contains(
            "partial void ConfigureDetails(EntityTypeBuilder<Claimwick.Spending.Domain.ExpenseSettings.ExpenseSettings> builder);",
            hybridText);
        Assert.DoesNotContain("entity.Version", hybridText, StringComparison.Ordinal);

        var relationalText = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "aggregate/lending.series",
                "Series",
                "Library.Lending.Domain.Series",
                "SeriesId",
                "Library.Lending.Domain.Series.Identifiers",
                "Id",
                StateType: null,
                IsStoredAggregate: true,
                Properties: [],
                Indexes: [],
                Dialect: EfCoreDialect.Relational),
            "Library.Lending");

        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.Series;", relationalText);
        Assert.Contains(
            "internal sealed partial class SeriesConfiguration : IEntityTypeConfiguration<Library.Lending.Domain.Series.Series>",
            relationalText);
        Assert.Contains("builder.Property(entity => entity.Version)", relationalText);
    }

    /// <summary>Generated hybrid-sqlite configurations for plural-named aggregates without a CLR Version property compile with zero errors or warnings (no CS0118 and no missing Version property).</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HybridPluralNamedAggregateCompilesCleanlyWithoutVersionOrCs0118()
    {
        var generated = EfCoreConfigurationsRenderer.RenderDotnet(
            new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                "aggregate/spending.expense-settings",
                "ExpenseSettings",
                "Claimwick.Spending.Domain.ExpenseSettings",
                "ExpenseSettingsId",
                "Claimwick.Spending.Domain.ExpenseSettings.Identifiers",
                "Id",
                StateType: null,
                IsStoredAggregate: true,
                Properties: [],
                Indexes: [],
                Dialect: EfCoreDialect.HybridSqlite),
            "Claimwick.Spending");

        const string stubs = """
            #nullable enable
            using System;
            using System.Linq.Expressions;

            namespace Microsoft.EntityFrameworkCore
            {
                public interface IEntityTypeConfiguration<TEntity> where TEntity : class
                {
                    void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity> builder);
                }
            }

            namespace Microsoft.EntityFrameworkCore.Metadata.Builders
            {
                public sealed class EntityTypeBuilder<TEntity> where TEntity : class
                {
                    public IMutableEntityType Metadata { get; } = new MutableEntityType();

                    public PropertyBuilder<TProperty> Property<TProperty>(Expression<Func<TEntity, TProperty>> propertyExpression) => new();
                }

                public sealed class PropertyBuilder<TProperty>
                {
                    public PropertyBuilder<TProperty> HasColumnName(string name) => this;
                }

                public interface IMutableEntityType
                {
                    void SetAnnotation(string name, object? value);
                }

                internal sealed class MutableEntityType : IMutableEntityType
                {
                    public void SetAnnotation(string name, object? value) { }
                }
            }

            namespace Claimwick.Platform.Persistence
            {
                using Microsoft.EntityFrameworkCore.Metadata.Builders;

                public static class HybridAggregateExtensions
                {
                    public static EntityTypeBuilder<TEntity> MapHybridAggregate<TEntity>(this EntityTypeBuilder<TEntity> builder, string table)
                        where TEntity : class => builder;

                    public static EntityTypeBuilder<TEntity> IgnoreUnmappedProperties<TEntity>(this EntityTypeBuilder<TEntity> builder)
                        where TEntity : class => builder;
                }
            }

            namespace Claimwick.Spending.Domain.ExpenseSettings.Identifiers
            {
                public readonly record struct ExpenseSettingsId(Guid Value);
            }

            namespace Claimwick.Spending.Domain.ExpenseSettings
            {
                using Claimwick.Spending.Domain.ExpenseSettings.Identifiers;

                // Deliberately omits CLR Version property because hybrid-sqlite owns the shadow version concurrency token.
                public sealed class ExpenseSettings
                {
                    public ExpenseSettingsId Id { get; init; }
                }
            }
            """;

        var trees = new[]
        {
            CSharpSyntaxTree.ParseText(stubs, cancellationToken: TestContext.Current.CancellationToken),
            CSharpSyntaxTree.ParseText(generated, cancellationToken: TestContext.Current.CancellationToken),
        };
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
            "EfCoreConfigurationProbe",
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));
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
