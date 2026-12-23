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
    /// <summary>One aggregate renders as an internal sealed configuration with the platform hybrid mapping, the state discriminator, and its unique index.</summary>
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
        Assert.Contains("internal sealed class CopyConfiguration : IEntityTypeConfiguration<Copy>", text);
        Assert.DoesNotContain("partial class CopyConfiguration", text);
        Assert.DoesNotContain("partial void ConfigureDetails", text);
        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\");", text);
        Assert.Contains("builder.IgnoreUnmappedProperties();", text);
        Assert.DoesNotContain("builder.ToTable", text);
        Assert.DoesNotContain("new ValueConverter<CopyId, Guid>(", text);
        Assert.DoesNotContain("guid == Guid.Empty", text, StringComparison.Ordinal);
        Assert.Contains("builder.Property(entity => entity.Id)", text);
        Assert.Contains(".HasColumnName(\"id\");", text);
        Assert.Contains("code => CopyState.FromCode(code),", text);
        Assert.DoesNotContain("entity.Version", text, StringComparison.Ordinal);
        Assert.Contains("builder.Property<uint>(\"Version\").IsConcurrencyToken();", text);
        Assert.DoesNotContain("\"xmin\"", text, StringComparison.Ordinal);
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
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "Copies", "CopyConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("internal sealed class CopyConfiguration : IEntityTypeConfiguration<Copy>", file.Content);
        Assert.Contains("/// <implements>aggregate/lending.copy#persistence</implements>", file.Content);
    }

    /// <summary>An aggregate whose <c>State</c> property declares a custom lifecycle state type renders its configuration over that declared type and imports the namespace holding it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AggregateWithCustomStatePropertyTypeRendersConfigurationOverDeclaredStateType()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclareEfCore(temp.Path);
        var customStatePath = Path.Combine(
            temp.Path,
            "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Copies", "Copy.CustomState.cs");
        File.WriteAllText(
            customStatePath,
            """
            namespace Library.Lending.Domain.Copies
            {
                public sealed partial class Copy
                {
                    public CustomLifecycleState State { get; private set; } = new CustomLifecycleState();
                }
            }

            namespace Library.Lending.Domain.Copies.Values
            {
                public sealed class CustomLifecycleState
                {
                    public string Code => "custom";

                    public static CustomLifecycleState FromCode(string code) => new CustomLifecycleState();
                }
            }
            """);
        var parsed = TestModel.Record(
            "aggregate",
            "aggregate/lending.copy",
            Path.Combine(temp.Path, "copy.yaml"),
            """{"title": "Copy", "summary": "A copy.", "states": [{"name": "available", "meaning": "Available."}], "transitions": []}""");
        var record = new Record
        {
            Type = parsed.Type,
            Id = parsed.Id,
            Title = parsed.Title,
            Module = "lending",
            File = parsed.File,
            Line = parsed.Line,
            Raw = parsed.Raw,
        };
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

        Assert.Empty(plan.Errors);

        var file = Assert.Single(plan.Files);
        Assert.Contains("using Library.Lending.Domain.Copies.Values;", file.Content);
        Assert.Contains("ValueComparer<CustomLifecycleState>", file.Content);
        Assert.Contains("state => CustomLifecycleState.FromCode(state.Code)", file.Content);
        Assert.Contains("code => CustomLifecycleState.FromCode(code),", file.Content);
        Assert.DoesNotContain("ValueComparer<CopyState>", file.Content);
    }

    /// <summary>An aggregate renders the platform hybrid mapping with indexed scalar columns, no inline Guid converter, and no CLR Version property mapping, keeping the state code converter with its comparer.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AggregateRendersHybridMappingWithoutInlineGuidConverters()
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
                Indexes: [new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: true, TenantScoped: false, Order: "by shelf label, newest first", Refusal: "lending.copy-already-registered")]),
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
        Assert.DoesNotContain("\n\n\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("entity.Version", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HasColumnType(\"integer\")", text, StringComparison.Ordinal);
        Assert.Contains("builder.Property<uint>(\"Version\").IsConcurrencyToken();", text);
        Assert.DoesNotContain("\"xmin\"", text, StringComparison.Ordinal);
        Assert.Contains("builder.Metadata.SetAnnotation(\"LiteSpec.IndexOrder:shelf-label\", \"by shelf label, newest first\");", text);
        Assert.Contains("builder.HasIndex(entity => entity.ShelfLabel)", text);
        Assert.Contains("internal const string ShelfLabelConflictRefusal = \"lending.copy-already-registered\";", text);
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

    /// <summary>The sync plan collects the hybrid configuration of one aggregate under the closed sqlite and EF Core binding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsHybridConfiguration()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

        Assert.Empty(plan.Errors);
        var configuration = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("CopyConfiguration.generated.cs", StringComparison.Ordinal));
        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\");", configuration.Content);
        Assert.Contains("builder.Property<uint>(\"Version\").IsConcurrencyToken();", configuration.Content);
        Assert.DoesNotContain("\"xmin\"", configuration.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("ValueConverter<CopyId, Guid>", configuration.Content, StringComparison.Ordinal);
    }

    /// <summary>The sync plan collects a tuple-keyed read model configuration with the composite key converter the record keyedBy tuple determines.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsTupleKeyedReadModelConfiguration()
    {
        using var temp = ModelFixture.Prepare("small");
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
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), readModel);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Infrastructure", "Persistence", "ReadModelMappings", "LoanSummaries", "LoanSummaryConfiguration.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.ReadModelMappings.LoanSummaries;", file.Content);
        Assert.Contains("builder.HasKey(entity => entity.Id);", file.Content);
        Assert.Contains("new ValueConverter<LoanSummaryKey, string>(", file.Content);
        Assert.Contains("BranchId.From(Guid.Parse(parts[0])),", file.Content);
    }

    /// <summary>An indexed closed-set, Money, and value-wrapper column on an aggregate emit their converters and comparer.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IndexedClosedSetMoneyAndValueWrapperEmitConverters()
    {
        using var temp = ModelFixture.Prepare("small");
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
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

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

    /// <summary>A read model renders table mapping with inline typed identifier converters under the closed EF Core binding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelRendersTableMappingWithInlineGuidConverters()
    {
        using var temp = ModelFixture.Prepare("small");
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
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), readModel);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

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

    /// <summary>A stateless aggregate emits hybrid mapping without a state comparer, state property mapping, or CLR Version property mapping.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void StatelessAggregateRendersWithoutStateComparer()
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

        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\");", text);
        Assert.Contains("builder.IgnoreUnmappedProperties();", text);
        Assert.DoesNotContain("entity.Version", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HasColumnType(\"integer\")", text, StringComparison.Ordinal);
        Assert.Contains("builder.Property<uint>(\"Version\").IsConcurrencyToken();", text);
        Assert.DoesNotContain("\"xmin\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("StateComparer", text, StringComparison.Ordinal);
        Assert.DoesNotContain("entity.State", text, StringComparison.Ordinal);
    }

    /// <summary>A stateful aggregate with no following comparer or refusal member separates the state comparer from the Configure method by exactly one blank line.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void StatefulAggregateSeparatesStateComparerFromConfigureByOneBlankLine()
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
                Indexes: []),
            "Library.Lending");

        Assert.Contains("state => CopyState.FromCode(state.Code));\n\n    /// <inheritdoc />", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\n\n\n", text, StringComparison.Ordinal);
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
                ]),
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
        DeclareEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), readModel);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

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
                Indexes: []),
            "Claimwick.Spending");

        Assert.Contains("namespace Claimwick.Spending.Infrastructure.Persistence.ExpenseSettings;", hybridText);
        Assert.Contains(
            "internal sealed class ExpenseSettingsConfiguration : IEntityTypeConfiguration<Claimwick.Spending.Domain.ExpenseSettings.ExpenseSettings>",
            hybridText);
        Assert.Contains(
            "public void Configure(EntityTypeBuilder<Claimwick.Spending.Domain.ExpenseSettings.ExpenseSettings> builder)",
            hybridText);
        Assert.Contains(
            "builder.MapHybridAggregate<Claimwick.Spending.Domain.ExpenseSettings.ExpenseSettings>(\"expense_settings\");",
            hybridText);
        Assert.DoesNotContain("partial void ConfigureDetails", hybridText);
        Assert.DoesNotContain("entity.Version", hybridText, StringComparison.Ordinal);

        var seriesText = EfCoreConfigurationsRenderer.RenderDotnet(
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
                Indexes: []),
            "Library.Lending");

        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.Series;", seriesText);
        Assert.Contains(
            "internal sealed class SeriesConfiguration : IEntityTypeConfiguration<Library.Lending.Domain.Series.Series>",
            seriesText);
        Assert.Contains("builder.MapHybridAggregate<Library.Lending.Domain.Series.Series>(\"series\");", seriesText);
        Assert.DoesNotContain("entity.Version", seriesText, StringComparison.Ordinal);
    }

    /// <summary>Generated configurations for plural-named aggregates without a CLR Version property compile with zero errors or warnings (no CS0118 and no missing Version property).</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PluralNamedAggregateCompilesCleanlyWithoutVersionOrCs0118()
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
                Indexes: []),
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

                    public PropertyBuilder<TProperty> Property<TProperty>(string propertyName) => new();
                }

                public sealed class PropertyBuilder<TProperty>
                {
                    public PropertyBuilder<TProperty> HasColumnName(string name) => this;

                    public PropertyBuilder<TProperty> HasColumnType(string columnType) => this;

                    public PropertyBuilder<TProperty> IsConcurrencyToken() => this;

                    public PropertyBuilder<TProperty> ValueGeneratedNever() => this;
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

                // Deliberately omits CLR Version property because the hybrid mapping owns the shadow version concurrency token.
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

    /// <summary>A PostgreSQL aggregate renders the three-argument hybrid mapping with the module schema and jsonb payload, the explicit xmin token, the tenant scalar column, and the tenant-composite unique index in descending order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PostgreSqlAggregateRendersSchemaJsonbXminAndTenantCompositeIndex()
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
                Indexes: [new SyncPlan.IndexEntry("shelf-label", ["ShelfLabel"], Unique: true, TenantScoped: true, Order: "descending", Refusal: "lending.copy-already-registered")]),
            "Library.Lending",
            persistence: new PersistenceResolution("postgresql", "efcore"));

        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\", \"lending\", \"jsonb\");", text);
        Assert.Contains("builder.IgnoreUnmappedProperties();", text);
        Assert.Contains("builder.Property(entity => entity.TenantId)", text);
        Assert.Contains(".HasColumnName(\"tenant_id\");", text);
        Assert.Contains("builder.Property<uint>(\"xmin\")", text);
        Assert.Contains(".HasColumnName(\"xmin\")", text);
        Assert.Contains(".HasColumnType(\"xid\")", text);
        Assert.Contains(".IsConcurrencyToken()", text);
        Assert.Contains(".ValueGeneratedNever();", text);
        Assert.DoesNotContain("builder.Property<uint>(\"Version\")", text, StringComparison.Ordinal);
        Assert.Contains("builder.HasIndex(entity => new { entity.TenantId, entity.ShelfLabel })", text);
        Assert.Contains(".IsUnique()", text);
        Assert.Contains(".IsDescending()", text);
        Assert.Contains(".HasDatabaseName(\"uq_shelf_label\");", text);
    }

    /// <summary>A SQLite aggregate renders the single-argument hybrid mapping with the shadow Version token and no xmin token.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SqliteAggregateRendersSingleArgumentHybridMappingWithVersionToken()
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
            "Library.Lending",
            persistence: new PersistenceResolution("sqlite", "efcore"));

        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\");", text);
        Assert.Contains("builder.Property<uint>(\"Version\").IsConcurrencyToken();", text);
        Assert.DoesNotContain("\"xmin\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"jsonb\"", text, StringComparison.Ordinal);
    }

    /// <summary>A PostgreSQL read model renders a schema-qualified table mapping, and a SQLite read model keeps the single-argument table mapping; neither carries a concurrency token.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelTableMappingQualifiesSchemaOnlyOnPostgreSql()
    {
        EfCoreConfigurationsRenderer.EfCoreConfiguration Configuration() => new(
            "read-model/lending.copy-overview",
            "CopyOverview",
            "Library.Lending.ReadModels.CopyOverviews",
            "CopyId",
            "Library.Lending.Domain.Copies.Identifiers",
            "Id",
            StateType: null,
            IsStoredAggregate: false,
            Properties: [new("branch-id", "BranchId", "aggregate/lending.branch")],
            Indexes: []);

        var postgreSql = EfCoreConfigurationsRenderer.RenderDotnet(
            Configuration(),
            "Library.Lending",
            persistence: new PersistenceResolution("postgresql", "efcore"));
        Assert.Contains("builder.ToTable(\"copy_overviews\", \"lending\");", postgreSql);
        Assert.DoesNotContain("IsConcurrencyToken", postgreSql, StringComparison.Ordinal);

        var sqlite = EfCoreConfigurationsRenderer.RenderDotnet(
            Configuration(),
            "Library.Lending",
            persistence: new PersistenceResolution("sqlite", "efcore"));
        Assert.Contains("builder.ToTable(\"copy_overviews\");", sqlite);
        Assert.DoesNotContain("\"copy_overviews\", \"lending\"", sqlite, StringComparison.Ordinal);
        Assert.DoesNotContain("IsConcurrencyToken", sqlite, StringComparison.Ordinal);
    }

    /// <summary>The sync plan collects the PostgreSQL hybrid configuration with schema, jsonb payload, xmin token, tenant column, and tenant-composite unique index.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsPostgreSqlHybridConfiguration()
    {
        using var temp = ModelFixture.Prepare("small");
        var parsed = TestModel.Record(
            "aggregate",
            "aggregate/lending.copy",
            Path.Combine(temp.Path, "copy.yaml"),
            """
            {"title": "Copy",
             "parts": [{"name": "shelf-label"}],
             "indexes": [
               {"name": "shelf-label", "fields": ["shelf-label"], "unique": true, "tenantScoped": true, "order": "descending", "refusal": "lending.copy-already-registered"}]}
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
        DeclarePostgreSqlEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files, entry => entry.AbsolutePath.EndsWith("CopyConfiguration.generated.cs", StringComparison.Ordinal));
        Assert.Contains("builder.MapHybridAggregate<Copy>(\"copies\", \"lending\", \"jsonb\");", file.Content);
        Assert.Contains("builder.Property(entity => entity.TenantId)", file.Content);
        Assert.Contains(".HasColumnName(\"tenant_id\");", file.Content);
        Assert.Contains("builder.Property<uint>(\"xmin\")", file.Content);
        Assert.Contains(".HasColumnType(\"xid\")", file.Content);
        Assert.Contains("builder.HasIndex(entity => new { entity.TenantId, entity.ShelfLabel })", file.Content);
        Assert.Contains(".IsDescending()", file.Content);
        Assert.Contains(".HasDatabaseName(\"uq_shelf_label\");", file.Content);
    }

    /// <summary>The sync plan collects a PostgreSQL read model configuration with a schema-qualified table mapping.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsPostgreSqlReadModelConfiguration()
    {
        using var temp = ModelFixture.Prepare("small");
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
        DeclarePostgreSqlEfCore(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), readModel);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("builder.ToTable(\"copy_overviews\", \"lending\");", file.Content);
    }

    /// <summary>The sync plan collects no EF Core configuration under the PostgreSQL Marten binding, which resolves cleanly outside the EF Core ORM.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsNoEfCoreConfigurationUnderMarten()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(TestModel.Config(temp.Path), AggregateRecord("aggregate/lending.copy", "lending"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "efcore-configurations"));

        Assert.Empty(plan.Files);
    }

    /// <summary>Declares SQLite with EF Core as the fixture .NET persistence choice, so EF Core configurations are convention-derived targets.</summary>
    /// <param name="root">The prepared fixture folder.</param>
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

    /// <summary>Declares PostgreSQL with EF Core as the fixture .NET persistence choice, so EF Core configurations are convention-derived targets.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void DeclarePostgreSqlEfCore(string root)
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
