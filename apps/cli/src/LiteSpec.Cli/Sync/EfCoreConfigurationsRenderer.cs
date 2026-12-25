using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the EF Core entity configuration of every aggregate and read model the
///     records declare: one internal sealed non-partial configuration per stored type
///     under the closed EF Core bindings (sqlite and postgresql). Each aggregate maps
///     through the platform hybrid aggregate mapping: a shadow payload beside indexed
///     scalar columns, unmapped properties ignored, an explicit shadow Version
///     concurrency token on SQLite or the explicit PostgreSQL xmin token, and no
///     inline identifier converters, because the platform typed identifier
///     convention owns those conversions. Each read model instead
///     carries a table mapping with its typed identifier or composite key converter,
///     the Money converter of every Money property, its declared indexes, the tenant
///     filter metadata of a tenant-scoped index, and one conflict refusal constant
///     per unique index.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class EfCoreConfigurationsRenderer
{
    /// <summary>The persistence mapping kind of an indexed scalar column on a hybrid aggregate.</summary>
    public enum HybridIndexedColumnKind
    {
        /// <summary>A plain scalar or typed-identifier column mapped by convention.</summary>
        Scalar,

        /// <summary>A closed-set record hierarchy mapped through <c>Code</c>, <c>FromCode</c>, and a <c>ValueComparer</c>.</summary>
        ClosedSet,

        /// <summary>A <c>Money</c> value object mapped through <c>MoneyValueConverter</c>.</summary>
        Money,

        /// <summary>A single-value Domain wrapper mapped through <c>Value</c> and <c>Create</c>.</summary>
        ValueWrapper,
    }

    /// <summary>Type metadata for one aggregate part or data field when mapped as a hybrid scalar column.</summary>
    /// <param name="PropertyName">The PascalCase C# property name on the aggregate root.</param>
    /// <param name="CSharpType">The C# type name of the property, such as PaymentMethod, Money, or ShelfLabel.</param>
    /// <param name="NamespaceName">The namespace holding the type when a using directive is required, or null.</param>
    /// <param name="Kind">How the hybrid scalar column converts between the Domain type and the database scalar.</param>
    public sealed record HybridIndexedColumn(
        string PropertyName,
        string CSharpType,
        string? NamespaceName,
        HybridIndexedColumnKind Kind);

    /// <summary>One EF Core entity configuration the records determine for an aggregate or a read model.</summary>
    /// <param name="RecordId">The aggregate or read-model identifier the configuration configures.</param>
    /// <param name="EntityType">The stored entity type name, such as Expense.</param>
    /// <param name="EntityNamespace">The namespace the entity type lives in.</param>
    /// <param name="IdentifierType">The typed identifier type of the entity key, or null when the entity carries no single identifier property.</param>
    /// <param name="IdentifierNamespace">The namespace the typed identifier lives in, or null when no using directive names it.</param>
    /// <param name="IdentityProperty">The name of the property carrying the typed identifier.</param>
    /// <param name="StateType">The abstract lifecycle state type of an aggregate, or null for a read model.</param>
    /// <param name="IsStoredAggregate">Whether the entity is an aggregate root, so its version is the optimistic concurrency token.</param>
    /// <param name="Properties">The typed properties a read model declares, in record order; empty for an aggregate.</param>
    /// <param name="Indexes">The index entries the record declares, in declaration order.</param>
    /// <param name="KeyType">The composite key struct type of a tuple-keyed read model, such as LoanSummaryKey, or null when the entity carries no tuple key.</param>
    /// <param name="KeyFields">The key struct components of a tuple-keyed read model, in declaration order, or null when the entity carries no tuple key.</param>
    /// <param name="HybridColumns">Optional typed column metadata for indexed aggregate parts and data fields.</param>
    /// <param name="SchemaName">The snake_case module schema a PostgreSQL mapping qualifies the table with, or null to derive it from the configuration namespace.</param>
    /// <param name="TenantProperty">The tenant column property of the entity, or null when the entity carries no tenant column.</param>
    /// <param name="StateTypeNamespace">The namespace holding the state type when it differs from the entity States namespace, or null to import the entity States namespace.</param>
    public sealed record EfCoreConfiguration(
        string RecordId,
        string EntityType,
        string EntityNamespace,
        string? IdentifierType,
        string? IdentifierNamespace,
        string IdentityProperty,
        string? StateType,
        bool IsStoredAggregate,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Properties,
        IReadOnlyList<SyncPlan.IndexEntry> Indexes,
        string? KeyType = null,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? KeyFields = null,
        IReadOnlyList<HybridIndexedColumn>? HybridColumns = null,
        string? SchemaName = null,
        string? TenantProperty = null,
        string? StateTypeNamespace = null);

    /// <summary>
    ///     Renders one entity configuration as C#: an internal sealed non-partial class
    ///     implementing <c>IEntityTypeConfiguration</c> of the entity. An aggregate
    ///     calls the platform hybrid aggregate mapping, ignores unmapped properties,
    ///     and denormalizes the key and indexed fields as scalar columns. A read
    ///     model instead names its table in snake_case, keys the entity with its
    ///     typed identifier converter or, for a tuple-keyed read model, with its
    ///     composite key struct converter, and maps every declared property with its
    ///     converter. Both mappings add the state discriminator of an aggregate and
    ///     map every declared index by its database name.
    /// </summary>
    /// <param name="configuration">The entity, its converters and its declared indexes.</param>
    /// <param name="namespace">The C# namespace of the module the configuration belongs to.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier Contracts placement.</param>
    /// <param name="target">Optional sync target resolving typed identifier placement.</param>
    /// <param name="persistence">Optional validated persistence binding; null resolves the project model against the target, or reads as the sqlite binding outside a project.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(EfCoreConfiguration configuration, string @namespace, ProjectModel? projectModel = null, SyncTarget? target = null, PersistenceResolution? persistence = null)
    {
        var resolved = persistence
            ?? (projectModel is not null ? PersistenceResolution.Resolve(projectModel, target) : null)
            ?? new PersistenceResolution("sqlite", "efcore");
        var kebab = Naming.Kebab(configuration.EntityType);
        var pluralNamespace = Naming.PluralPascal(kebab);
        var table = Naming.Snake(Naming.Plural(kebab));
        var root = @namespace.Split('.')[0];
        var usings = UsingsOf(configuration, root, projectModel, target);
        var configurationNamespace = configuration.IsStoredAggregate
            ? $"{@namespace}.Infrastructure.Persistence.{pluralNamespace}"
            : $"{@namespace}.Infrastructure.Persistence.ReadModelMappings.{pluralNamespace}";
        var entityTypeReference = EntityTypeReferenceOf(configuration, configurationNamespace);
        var lines = new List<string>
        {
            $"namespace {configurationNamespace};",
            "",
            $"/// <summary>The generated EF Core configuration of the {SyncNaming.EscapeXml(kebab)} ({SyncNaming.EscapeXml(configuration.RecordId)}).</summary>",
            SyncNaming.ImplementsLine(configuration.RecordId, "persistence"),
            $"internal sealed class {configuration.EntityType}Configuration : IEntityTypeConfiguration<{entityTypeReference}>",
            "{",
        };

        var hybrid = IsHybridAggregate(configuration);
        var hybridClosedSets = hybrid ? IndexedHybridClosedSetsOf(configuration) : [];

        if (configuration.StateType is not null)
        {
            lines.Add($"    private static readonly ValueComparer<{configuration.StateType}> StateComparer = new(");
            lines.Add("        (left, right) => left == null ? right == null : left.Equals(right),");
            lines.Add("        state => state.Code.GetHashCode(StringComparison.Ordinal),");
            lines.Add($"        state => {configuration.StateType}.FromCode(state.Code));");
        }

        var taken = new HashSet<string>(StringComparer.Ordinal);

        if (configuration.StateType is not null)
        {
            taken.Add("StateComparer");
        }

        var closedSetComparers = new Dictionary<string, string>(StringComparer.Ordinal);
        var first = configuration.StateType is null;

        foreach (var column in hybridClosedSets)
        {
            if (!first)
            {
                lines.Add("");
            }

            first = false;
            var comparerName = SyncNaming.UniqueName(column.PropertyName + "Comparer", taken);
            closedSetComparers[column.PropertyName] = comparerName;
            lines.Add($"    private static readonly ValueComparer<{column.CSharpType}> {comparerName} = new(");
            lines.Add("        (left, right) => left == null ? right == null : left.Equals(right),");
            lines.Add("        value => value.Code.GetHashCode(StringComparison.Ordinal),");
            lines.Add($"        value => {column.CSharpType}.FromCode(value.Code));");
        }

        foreach (var index in configuration.Indexes.Where(index => index.Unique && index.Refusal.Length > 0).OrderBy(index => index.Name, StringComparer.Ordinal))
        {
            if (!first)
            {
                lines.Add("");
            }

            first = false;
            var constant = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(index.Name) + "ConflictRefusal", taken);

            lines.Add($"    /// <summary>The refusal a repeated value of the {SyncNaming.EscapeXml(Naming.Kebab(index.Name))} unique index answers.</summary>");
            lines.Add($"    internal const string {constant} = \"{SyncNaming.EscapeLiteral(index.Refusal)}\";");
        }

        if (!first)
        {
            lines.Add("");
        }

        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public void Configure(EntityTypeBuilder<{entityTypeReference}> builder)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(builder);");

        if (hybrid)
        {
            if (resolved.IsPostgreSql)
            {
                lines.Add($"        builder.MapHybridAggregate<{entityTypeReference}>(\"{SyncNaming.EscapeLiteral(table)}\", \"{SyncNaming.EscapeLiteral(SchemaOf(configuration, @namespace))}\", \"jsonb\");");
            }
            else
            {
                lines.Add($"        builder.MapHybridAggregate<{entityTypeReference}>(\"{SyncNaming.EscapeLiteral(table)}\");");
            }

            lines.Add("        builder.IgnoreUnmappedProperties();");
            AddHybridScalarColumnsOf(lines, configuration, closedSetComparers);
            AddConcurrencyTokenOf(lines, resolved);
        }
        else
        {
            if (resolved.IsPostgreSql)
            {
                lines.Add($"        builder.ToTable(\"{SyncNaming.EscapeLiteral(table)}\", \"{SyncNaming.EscapeLiteral(SchemaOf(configuration, @namespace))}\");");
            }
            else
            {
                lines.Add($"        builder.ToTable(\"{SyncNaming.EscapeLiteral(table)}\");");
            }

            AddKeyOf(lines, configuration);
            AddPropertiesOf(lines, configuration);
        }

        AddStateAndVersionOf(lines, configuration);
        AddIndexesOf(lines, configuration);
        lines.Add("    }");

        if (!hybrid && IsTupleKeyed(configuration))
        {
            AddTupleKeyHelpers(lines, configuration);
        }
        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), configurationNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>The C# type reference for the configured entity inside its configuration namespace: qualified when the simple type name matches an enclosing namespace segment so C# does not resolve it as a namespace (CS0118).</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <param name="configurationNamespace">The full C# namespace of the generated configuration class.</param>
    /// <returns>The simple or namespace-qualified entity type name.</returns>
    private static string EntityTypeReferenceOf(EfCoreConfiguration configuration, string configurationNamespace)
    {
        if (string.IsNullOrEmpty(configuration.EntityNamespace))
        {
            return configuration.EntityType;
        }

        foreach (var segment in configurationNamespace.Split('.'))
        {
            if (string.Equals(segment, configuration.EntityType, StringComparison.Ordinal))
            {
                return $"{configuration.EntityNamespace}.{configuration.EntityType}";
            }
        }

        return configuration.EntityType;
    }

    /// <summary>The snake_case module schema a PostgreSQL mapping qualifies the table with: the declared schema name, or the module segment of the configuration namespace in snake_case.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <param name="namespace">The C# namespace of the module the configuration belongs to.</param>
    /// <returns>The snake_case schema name.</returns>
    private static string SchemaOf(EfCoreConfiguration configuration, string @namespace)
    {
        if (!string.IsNullOrWhiteSpace(configuration.SchemaName))
        {
            return configuration.SchemaName;
        }

        var segments = @namespace.Split('.');
        return Naming.Snake(segments.Length > 1 ? segments[1] : segments[0]);
    }

    /// <summary>The tenant column property of one entity: the declared tenant property, or, for a tenant-scoped index, TenantId on a stored aggregate and the declared TenantId field of a read model.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <returns>The tenant property name, or null when the entity carries no tenant column.</returns>
    private static string? TenantPropertyOf(EfCoreConfiguration configuration)
    {
        if (!string.IsNullOrWhiteSpace(configuration.TenantProperty))
        {
            return configuration.TenantProperty;
        }

        if (!configuration.Indexes.Any(index => index.TenantScoped))
        {
            return null;
        }

        if (configuration.IsStoredAggregate)
        {
            return "TenantId";
        }

        return configuration.Properties
            .Select(field => SyncNaming.SanitizeConstName(field.Name))
            .FirstOrDefault(property => string.Equals(property, "TenantId", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Adds the optimistic concurrency token of a hybrid aggregate: the explicit PostgreSQL xmin token, or the shadow Version token on SQLite.</summary>
    /// <param name="lines">The output lines to append the concurrency token mapping to.</param>
    /// <param name="persistence">The validated persistence binding.</param>
    private static void AddConcurrencyTokenOf(List<string> lines, PersistenceResolution persistence)
    {
        if (persistence.IsPostgreSql)
        {
            lines.Add("        builder.Property<uint>(\"xmin\")");
            lines.Add("            .HasColumnName(\"xmin\")");
            lines.Add("            .HasColumnType(\"xid\")");
            lines.Add("            .IsConcurrencyToken()");
            lines.Add("            .ValueGeneratedNever();");
            return;
        }

        lines.Add("        builder.Property<uint>(\"Version\").IsConcurrencyToken();");
    }

    /// <summary>Whether an index order states descending rows: the order text names a descending order, or reads newest or latest first.</summary>
    /// <param name="order">The index order text the record declares.</param>
    /// <returns>True when the order is descending.</returns>
    private static bool IsDescendingOrder(string order)
    {
        var normalized = order.Trim().ToLowerInvariant();
        return normalized.Contains("desc", StringComparison.Ordinal)
            || normalized.Contains("newest first", StringComparison.Ordinal)
            || normalized.Contains("latest first", StringComparison.Ordinal);
    }

    /// <summary>Whether the entity maps as a hybrid aggregate: under the closed EF Core bindings every stored aggregate root does.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <returns>True when the hybrid aggregate mapping applies.</returns>
    private static bool IsHybridAggregate(EfCoreConfiguration configuration) =>
        configuration.IsStoredAggregate;

    /// <summary>Whether the entity is a tuple-keyed read model: it carries a composite key struct type with at least one component.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <returns>True when the tuple key mapping applies.</returns>
    private static bool IsTupleKeyed(EfCoreConfiguration configuration) =>
        configuration.KeyType is not null && configuration.KeyFields is { Count: >= 1 };

    /// <summary>Adds the key mapping of one entity: the composite key struct converter of a tuple-keyed read model, the typed identifier converter of a single identifier key, or a plain key over one declared key field.</summary>
    /// <param name="lines">The output lines to append the key mapping to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    private static void AddKeyOf(List<string> lines, EfCoreConfiguration configuration)
    {
        if (IsTupleKeyed(configuration))
        {
            lines.Add($"        builder.HasKey(entity => entity.{configuration.IdentityProperty});");
            lines.Add($"        builder.Property(entity => entity.{configuration.IdentityProperty})");
            lines.Add($"            .HasConversion(new ValueConverter<{configuration.KeyType}, string>(");
            lines.Add("                key => FormatKey(key),");
            lines.Add("                stored => ParseKey(stored)))");
            lines.Add("            .ValueGeneratedNever();");
            return;
        }

        if (configuration.IdentifierType is not null)
        {
            lines.Add($"        builder.HasKey(entity => entity.{configuration.IdentityProperty});");
            lines.Add($"        builder.Property(entity => entity.{configuration.IdentityProperty})");
            lines.Add($"            .HasConversion(new ValueConverter<{configuration.IdentifierType}, Guid>(");
            lines.Add("                id => id.Value,");
            lines.Add($"                guid => guid == Guid.Empty ? default : {configuration.IdentifierType}.From(guid)))");
            lines.Add("            .ValueGeneratedNever();");
            return;
        }

        if (configuration.KeyFields is { Count: 1 } single)
        {
            lines.Add($"        builder.HasKey(entity => entity.{SyncNaming.SanitizeConstName(single[0].Name)});");
        }
    }

    /// <summary>Adds the private JSON formatting and parsing helpers for a tuple-keyed read model so component values containing delimiters round-trip safely.</summary>
    /// <param name="lines">The output lines to append the helper methods to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    private static void AddTupleKeyHelpers(List<string> lines, EfCoreConfiguration configuration)
    {
        var keyFields = configuration.KeyFields!;
        var keyFieldTaken = new HashSet<string>(StringComparer.Ordinal);
        var parts = new List<string>(keyFields.Count);

        foreach (var field in keyFields)
        {
            var propertyName = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), keyFieldTaken);
            parts.Add(KeyPartToString(field, "key." + propertyName));
        }

        lines.Add("");
        lines.Add($"    private static string FormatKey({configuration.KeyType} key) =>");
        lines.Add($"        JsonSerializer.Serialize(new[] {{ {string.Join(", ", parts)} }});");
        lines.Add("");
        lines.Add($"    private static {configuration.KeyType} ParseKey(string stored)");
        lines.Add("    {");
        lines.Add("        var parts = JsonSerializer.Deserialize<string[]>(stored);");
        lines.Add("");
        lines.Add($"        if (parts is not {{ Length: >= {keyFields.Count} }})");
        lines.Add("        {");
        lines.Add("            throw new InvalidOperationException($\"The stored composite key '{stored}' is invalid.\");");
        lines.Add("        }");
        lines.Add("");
        lines.Add($"        return new {configuration.KeyType}(");

        for (var index = 0; index < keyFields.Count; index++)
        {
            var comma = index + 1 < keyFields.Count ? "," : ");";
            lines.Add($"            {KeyPartFromString(keyFields[index], $"parts[{index}]")}{comma}");
        }

        lines.Add("    }");
    }

    /// <summary>The indexed closed-set columns of a hybrid aggregate in declaration order, excluding the aggregate's own <c>State</c> property.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <returns>The indexed closed-set column descriptors.</returns>
    private static List<HybridIndexedColumn> IndexedHybridClosedSetsOf(EfCoreConfiguration configuration)
    {
        var result = new List<HybridIndexedColumn>();
        var taken = new HashSet<string>(StringComparer.Ordinal) { configuration.IdentityProperty };

        foreach (var field in configuration.Indexes.SelectMany(index => index.Fields))
        {
            var property = SyncNaming.SanitizeConstName(field);

            if (!taken.Add(property))
            {
                continue;
            }

            if (property == "State" && configuration.StateType is not null)
            {
                continue;
            }

            if (ResolveHybridColumn(configuration, property) is { Kind: HybridIndexedColumnKind.ClosedSet } column)
            {
                result.Add(column);
            }
        }

        return result;
    }

    /// <summary>The hybrid column metadata for a given PascalCase property name, from <see cref="EfCoreConfiguration.HybridColumns" /> or a <c>Money</c> entry in <see cref="EfCoreConfiguration.Properties" />.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <param name="propertyName">The PascalCase property name.</param>
    /// <returns>The column metadata, or null for a plain scalar column.</returns>
    private static HybridIndexedColumn? ResolveHybridColumn(EfCoreConfiguration configuration, string propertyName)
    {
        if (configuration.HybridColumns is { } columns)
        {
            var match = columns.FirstOrDefault(column => string.Equals(column.PropertyName, propertyName, StringComparison.Ordinal));

            if (match is not null)
            {
                return match;
            }
        }

        var propertyMatch = configuration.Properties.FirstOrDefault(field =>
            string.Equals(SyncNaming.SanitizeConstName(field.Name), propertyName, StringComparison.Ordinal));

        if (propertyMatch is not null && HoldsType(propertyMatch.CSharpType, "Money"))
        {
            return new HybridIndexedColumn(propertyName, "Money", null, HybridIndexedColumnKind.Money);
        }

        return null;
    }

    /// <summary>Adds the indexed scalar columns of a hybrid aggregate: the identity column first, then one column per indexed field, each named in snake_case and carrying any closed-set, Money, or value-wrapper converter, so queries filter on columns while the payload carries the remaining properties.</summary>
    /// <param name="lines">The output lines to append the scalar column mappings to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <param name="closedSetComparers">The generated comparer field name per indexed closed-set property.</param>
    private static void AddHybridScalarColumnsOf(
        List<string> lines,
        EfCoreConfiguration configuration,
        Dictionary<string, string> closedSetComparers)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal) { configuration.IdentityProperty };

        lines.Add($"        builder.Property(entity => entity.{configuration.IdentityProperty})");
        lines.Add($"            .HasColumnName(\"{SyncNaming.EscapeLiteral(Naming.Snake(configuration.IdentityProperty))}\");");

        var scalarFields = new List<string>();

        if (TenantPropertyOf(configuration) is { } tenantProperty)
        {
            scalarFields.Add(tenantProperty);
        }

        scalarFields.AddRange(configuration.Indexes.SelectMany(index => index.Fields));

        foreach (var field in scalarFields)
        {
            var property = SyncNaming.SanitizeConstName(field);

            if (!taken.Add(property))
            {
                continue;
            }

            lines.Add($"        builder.Property(entity => entity.{property})");
            var columnName = SyncNaming.EscapeLiteral(Naming.Snake(property));
            var resolved = ResolveHybridColumn(configuration, property);

            switch (resolved?.Kind)
            {
                case HybridIndexedColumnKind.ClosedSet when closedSetComparers.TryGetValue(property, out var comparer):
                    lines.Add($"            .HasColumnName(\"{columnName}\")");
                    lines.Add("            .HasConversion(");
                    lines.Add("                value => value.Code,");
                    lines.Add($"                code => {resolved.CSharpType}.FromCode(code),");
                    lines.Add($"                {comparer});");
                    break;
                case HybridIndexedColumnKind.Money:
                    lines.Add($"            .HasColumnName(\"{columnName}\")");
                    lines.Add("            .HasConversion(new MoneyValueConverter());");
                    break;
                case HybridIndexedColumnKind.ValueWrapper:
                    lines.Add($"            .HasColumnName(\"{columnName}\")");
                    lines.Add("            .HasConversion(");
                    lines.Add("                wrapper => wrapper.Value,");
                    lines.Add($"                value => {resolved.CSharpType}.Create(value));");
                    break;
                default:
                    lines.Add($"            .HasColumnName(\"{columnName}\");");
                    break;
            }
        }
    }

    /// <summary>The stored text form of one tuple key component: the GUID value of a typed identifier, invariant text for numbers and dates, and the value itself for text.</summary>
    /// <param name="field">The key component field.</param>
    /// <param name="accessor">The key component access expression, such as <c>key.BranchId</c>.</param>
    /// <returns>The stored text expression.</returns>
    private static string KeyPartToString(DomainEventsRenderer.DomainEventField field, string accessor)
    {
        if (IsTypedIdentifier(field))
        {
            return accessor + ".Value.ToString()";
        }

        if (string.Equals(field.CSharpType.TrimEnd('?'), "string", StringComparison.Ordinal))
        {
            return accessor;
        }

        if (HoldsType(field.CSharpType, "DateTimeOffset"))
        {
            return accessor + ".UtcTicks.ToString(CultureInfo.InvariantCulture)";
        }

        if (HoldsType(field.CSharpType, "DateOnly"))
        {
            return accessor + ".DayNumber.ToString(CultureInfo.InvariantCulture)";
        }

        if (HoldsType(field.CSharpType, "Int32") || HoldsType(field.CSharpType, "Int64")
            || HoldsType(field.CSharpType, "Decimal")
            || field.CSharpType.TrimEnd('?') is "int" or "long" or "decimal")
        {
            return accessor + ".ToString(CultureInfo.InvariantCulture)";
        }

        return accessor + ".ToString()";
    }

    /// <summary>The parsed value of one tuple key component read back from its stored text part.</summary>
    /// <param name="field">The key component field.</param>
    /// <param name="part">The expression yielding the stored string part.</param>
    /// <returns>The parsing expression.</returns>
    private static string KeyPartFromString(DomainEventsRenderer.DomainEventField field, string part)
    {

        if (IsTypedIdentifier(field))
        {
            return $"{field.CSharpType}.From(Guid.Parse({part}))";
        }

        if (string.Equals(field.CSharpType.TrimEnd('?'), "string", StringComparison.Ordinal))
        {
            return part;
        }

        if (HoldsType(field.CSharpType, "Guid"))
        {
            return $"Guid.Parse({part})";
        }

        if (HoldsType(field.CSharpType, "DateTimeOffset"))
        {
            return $"new DateTimeOffset(long.Parse({part}, CultureInfo.InvariantCulture), TimeSpan.Zero)";
        }

        if (HoldsType(field.CSharpType, "DateOnly"))
        {
            return $"DateOnly.FromDayNumber(int.Parse({part}, CultureInfo.InvariantCulture))";
        }

        if (HoldsType(field.CSharpType, "Boolean") || field.CSharpType.TrimEnd('?') == "bool")
        {
            return $"bool.Parse({part})";
        }

        if (field.CSharpType.TrimEnd('?') is "int" or "Int32")
        {
            return $"int.Parse({part}, CultureInfo.InvariantCulture)";
        }

        if (field.CSharpType.TrimEnd('?') is "long" or "Int64")
        {
            return $"long.Parse({part}, CultureInfo.InvariantCulture)";
        }

        if (field.CSharpType.TrimEnd('?') is "decimal" or "Decimal")
        {
            return $"decimal.Parse({part}, NumberStyles.Number, CultureInfo.InvariantCulture)";
        }

        return $"({field.CSharpType})Convert.ChangeType({part}, typeof({field.CSharpType}), CultureInfo.InvariantCulture)";
    }

    /// <summary>Whether one tuple key component reads or writes invariant culture text, so the configuration needs the globalization using directive.</summary>
    /// <param name="field">The key component field.</param>
    /// <returns>True when the component writes culture-sensitive text.</returns>
    private static bool KeyPartNeedsCulture(DomainEventsRenderer.DomainEventField field) =>
        !IsTypedIdentifier(field)
        && !string.Equals(field.CSharpType.TrimEnd('?'), "string", StringComparison.Ordinal)
        && !HoldsType(field.CSharpType, "Guid")
        && !HoldsType(field.CSharpType, "Boolean")
        && field.CSharpType.TrimEnd('?') != "bool";

    /// <summary>Adds the property mapping of every declared read-model property: the Money converter for a Money property, the typed identifier converter for an identifier property, and a plain property mapping for every other property.</summary>
    /// <param name="lines">The output lines to append the property mappings to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    private static void AddPropertiesOf(List<string> lines, EfCoreConfiguration configuration)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal) { configuration.IdentityProperty };

        foreach (var field in configuration.Properties)
        {
            if (configuration.IdentifierType is not null
                && string.Equals(SyncNaming.SanitizeConstName(field.Name), configuration.IdentityProperty, StringComparison.Ordinal))
            {
                continue;
            }

            var property = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);

            if (HoldsType(field.CSharpType, "Money"))
            {
                lines.Add($"        builder.Property(entity => entity.{property})");
                lines.Add("            .HasConversion(new MoneyValueConverter());");
            }
            else if (IsTypedIdentifier(field))
            {
                lines.Add($"        builder.Property(entity => entity.{property})");
                lines.Add($"            .HasConversion(new ValueConverter<{field.CSharpType}, Guid>(");
                lines.Add("                id => id.Value,");
                lines.Add($"                guid => guid == Guid.Empty ? default : {field.CSharpType}.From(guid)));");
            }
            else
            {
                lines.Add($"        builder.Property(entity => entity.{property});");
            }
        }
    }

    /// <summary>Adds the state discriminator of an aggregate: the closed-set code converter with its value comparer. The concurrency token is mapped by the hybrid branch, beside the scalar columns.</summary>
    /// <param name="lines">The output lines to append the mappings to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    private static void AddStateAndVersionOf(List<string> lines, EfCoreConfiguration configuration)
    {
        if (configuration.StateType is not null)
        {
            lines.Add("        builder.Property(entity => entity.State)");
            lines.Add("            .HasConversion(");
            lines.Add("                state => state.Code,");
            lines.Add($"                code => {configuration.StateType}.FromCode(code),");
            lines.Add("                StateComparer);");
        }
    }

    /// <summary>Adds one index mapping per declared index, in declaration order: the indexed properties composite over the tenant column first when the index is tenant-scoped and the tenant column is known, uniqueness when declared, descending sort order when declared, the database name, the declared row order as index metadata when stated, and the tenant filter metadata when the index is tenant-scoped.</summary>
    /// <param name="lines">The output lines to append the index mappings to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    private static void AddIndexesOf(List<string> lines, EfCoreConfiguration configuration)
    {
        var tenantProperty = TenantPropertyOf(configuration);

        foreach (var index in configuration.Indexes)
        {
            var fields = index.Fields.Select(field => "entity." + SyncNaming.SanitizeConstName(field)).ToList();

            if (index.TenantScoped && tenantProperty is not null
                && !index.Fields.Any(field => string.Equals(SyncNaming.SanitizeConstName(field), tenantProperty, StringComparison.OrdinalIgnoreCase)))
            {
                fields.Insert(0, "entity." + tenantProperty);
            }

            var selector = fields.Count == 1 ? fields[0] : "new { " + string.Join(", ", fields) + " }";
            var databaseName = (index.Unique ? "uq_" : "ix_") + Naming.Snake(index.Name.Length > 0 ? index.Name : string.Join("_", index.Fields));

            lines.Add($"        builder.HasIndex(entity => {selector})");

            if (index.Unique)
            {
                lines.Add("            .IsUnique()");
            }

            if (IsDescendingOrder(index.Order))
            {
                lines.Add("            .IsDescending()");
            }

            lines.Add($"            .HasDatabaseName(\"{SyncNaming.EscapeLiteral(databaseName)}\");");

            if (index.Order.Length > 0)
            {
                lines.Add($"        builder.Metadata.SetAnnotation(\"LiteSpec.IndexOrder:{SyncNaming.EscapeLiteral(index.Name)}\", \"{SyncNaming.EscapeLiteral(index.Order)}\");");
            }

            if (index.TenantScoped)
            {
                lines.Add($"        builder.Metadata.SetAnnotation(\"LiteSpec.TenantScopedIndex\", \"{SyncNaming.EscapeLiteral(Naming.Snake(index.Name))}\");");
            }
        }
    }

    /// <summary>Whether a field renders as a typed identifier with a GUID value and a From factory.</summary>
    /// <param name="field">The typed field under test.</param>
    /// <returns>True when the field identifies an aggregate and renders as its typed identifier.</returns>
    private static bool IsTypedIdentifier(DomainEventsRenderer.DomainEventField field) =>
        field.Identifies is { } identifies
        && identifies.StartsWith("aggregate/", StringComparison.Ordinal)
        && field.CSharpType.EndsWith("Id", StringComparison.Ordinal);

    /// <summary>Whether a rendered field type writes the given simple type name.</summary>
    /// <param name="typeText">The rendered C# type text.</param>
    /// <param name="simpleName">The simple type name to find.</param>
    /// <returns>True when the type text holds the name as one word.</returns>
    private static bool HoldsType(string typeText, string simpleName)
    {
        foreach (var part in typeText.Split(['<', '>', '[', ']', ' ', '.'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == simpleName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The using namespaces one entity configuration needs, in sorted order: the framework namespaces its mappings write, the entity and identifier folders, the state folder of an aggregate, the Kernel Values of a Money property, the platform persistence folder of the hybrid mapping and the Money converter, and the globalization namespace of a tuple key converter that writes invariant text.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <param name="root">The root segment of the module namespace, naming the Kernel and the Platform.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier Contracts placement.</param>
    /// <param name="target">Optional sync target resolving typed identifier placement.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static List<string> UsingsOf(EfCoreConfiguration configuration, string root, ProjectModel? projectModel = null, SyncTarget? target = null)
    {
        var hybrid = IsHybridAggregate(configuration);
        var tupleKeyed = !hybrid && IsTupleKeyed(configuration);
        var hybridClosedSets = hybrid ? IndexedHybridClosedSetsOf(configuration) : [];
        var hybridIndexedColumns = hybrid ? IndexedHybridColumnsOf(configuration) : [];
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            configuration.EntityNamespace,
            "Microsoft.EntityFrameworkCore",
            "Microsoft.EntityFrameworkCore.Metadata.Builders",
        };

        if (configuration.StateType is not null || hybridClosedSets.Count > 0)
        {
            usings.Add("Microsoft.EntityFrameworkCore.ChangeTracking");
        }

        if (configuration.StateType is not null
            || hybridClosedSets.Count > 0
            || (!IsHybridAggregate(configuration) && (configuration.IdentifierType is not null
                || tupleKeyed
                || configuration.Properties.Any(IsTypedIdentifier))))
        {
            usings.Add("Microsoft.EntityFrameworkCore.Storage.ValueConversion");
        }

        if (hybrid)
        {
            usings.Add(root + ".Platform.Persistence");
        }

        foreach (var column in hybridIndexedColumns)
        {
            if (column.Kind is HybridIndexedColumnKind.ClosedSet or HybridIndexedColumnKind.ValueWrapper
                && column.NamespaceName is { Length: > 0 } columnNamespace)
            {
                usings.Add(columnNamespace);
            }
        }

        if (tupleKeyed)
        {
            usings.Add("System.Text.Json");

            if (configuration.KeyFields!.Any(KeyPartNeedsCulture))
            {
                usings.Add("System.Globalization");
            }

            usings.UnionWith(projectModel is not null && target is not null
                ? SyncPlan.FieldUsingsOf(configuration.KeyFields!, configuration.EntityNamespace, projectModel, target)
                : SyncPlan.FieldUsingsOf(configuration.KeyFields!, configuration.EntityNamespace));
        }

        usings.Add("System");

        if (configuration.IdentifierType is not null)
        {
            if (configuration.IdentifierNamespace is { Length: > 0 } identifierNamespace)
            {
                usings.Add(identifierNamespace);
            }
        }

        if (configuration.StateType is not null)
        {
            usings.Add(configuration.StateTypeNamespace is { Length: > 0 } stateNamespace
                ? stateNamespace
                : configuration.EntityNamespace + ".States");
        }

        if (configuration.Properties.Any(field => HoldsType(field.CSharpType, "Money")))
        {
            usings.Add(root + ".Platform.Persistence");
        }

        usings.UnionWith(projectModel is not null && target is not null
            ? SyncPlan.FieldUsingsOf(configuration.Properties, configuration.EntityNamespace, projectModel, target)
            : SyncPlan.FieldUsingsOf(configuration.Properties, configuration.EntityNamespace));

        return [.. usings];
    }

    /// <summary>Every indexed hybrid column with non-scalar converter metadata, in index declaration order.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <returns>The resolved hybrid column descriptors.</returns>
    private static List<HybridIndexedColumn> IndexedHybridColumnsOf(EfCoreConfiguration configuration)
    {
        var result = new List<HybridIndexedColumn>();
        var taken = new HashSet<string>(StringComparer.Ordinal) { configuration.IdentityProperty };

        foreach (var field in configuration.Indexes.SelectMany(index => index.Fields))
        {
            var property = SyncNaming.SanitizeConstName(field);

            if (!taken.Add(property))
            {
                continue;
            }

            if (ResolveHybridColumn(configuration, property) is { Kind: not HybridIndexedColumnKind.Scalar } column)
            {
                result.Add(column);
            }
        }

        return result;
    }
}

/// <summary>The EF Core configuration part of the sync plan: collects one generated configuration file per aggregate and read model.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated EF Core entity configuration files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectEfCoreConfigurations(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        var persistence = PersistenceResolution.Resolve(model, target);

        if (!persistence.IsEfCore)
        {
            return;
        }

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is not null)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module!;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var plural = Naming.PluralPascal(name);
            var pascal = SyncNaming.ModulePascal(name);
            var entityNamespace = moduleNamespace + ".Domain." + plural;
            var hasState = record.Objects(RecordFields.States).Any(entry => EntryText(entry, RecordFields.Name).Length > 0);
            var (stateType, stateTypeNamespace) = hasState
                ? ResolveStateTypeOf(model, target, module, plural, pascal, entityNamespace)
                : (null, null);
            var hybridColumns = HybridColumnsOf(record, entityNamespace, moduleNamespace.Split('.')[0]);
            var aggregateIndexes = IndexesOf(record);
            var configuration = new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                record.Id,
                pascal,
                entityNamespace,
                pascal + "Id",
                TypedIdNamespaceOf(model, target, module, name),
                "Id",
                stateType,
                true,
                [],
                aggregateIndexes,
                HybridColumns: hybridColumns,
                SchemaName: Naming.Snake(module),
                TenantProperty: TenantPropertyOf(record, aggregateIndexes, model.Config.TenancyTenantTerm),
                StateTypeNamespace: stateTypeNamespace);
            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Infrastructure",
                "Persistence",
                plural);

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{pascal}Configuration.generated.cs"),
                EfCoreConfigurationsRenderer.RenderDotnet(configuration, moduleNamespace, model, target, persistence)));
        }

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.ReadModel && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var plural = Naming.PluralPascal(name);
            var pascal = SyncNaming.ModulePascal(name);
            var readModelFields = DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), pascal);
            string? identifierType = null;
            string? identifierNamespace = null;
            string? keyType = null;
            var keyFields = new List<DomainEventsRenderer.DomainEventField>();
            var identityProperty = "Id";
            var keyedBy = record.Field(RecordFields.KeyedBy)?.Trim();

            if (keyedBy is not null
                && keyedBy.StartsWith("aggregate/", StringComparison.Ordinal)
                && Identifiers.TrySplit(keyedBy, out _, out var keyHome, out var keyName)
                && keyName.Length > 0)
            {
                identifierType = SyncNaming.ModulePascal(keyName) + "Id";
                var keyModule = keyHome is { Length: > 0 } ? keyHome : module;
                identifierNamespace = TypedIdNamespaceOf(model, target, keyModule, keyName);
                identityProperty = readModelFields.Where(field => string.Equals(field.CSharpType, identifierType, StringComparison.Ordinal))
                    .Select(field => SyncNaming.SanitizeConstName(field.Name))
                    .FirstOrDefault() ?? "Id";
            }
            else if (keyedBy is { Length: > 2 } && keyedBy.StartsWith('(') && keyedBy.EndsWith(')'))
            {
                foreach (var part in keyedBy[1..^1].Split(','))
                {
                    var partName = part.Trim();

                    if (partName.Length == 0)
                    {
                        continue;
                    }

                    var matched = readModelFields.FirstOrDefault(field =>
                        string.Equals(field.Name, partName, StringComparison.Ordinal)
                        || string.Equals(SyncNaming.SanitizeConstName(field.Name), SyncNaming.SanitizeConstName(partName), StringComparison.Ordinal));

                    if (matched is null)
                    {
                        throw new InvalidOperationException(
                            $"Read model '{record.Id}' is keyed by '{partName}', which the read model does not declare in fields.");
                    }

                    keyFields.Add(matched);
                }

                if (keyFields.Count >= 1)
                {
                    keyType = pascal + "Key";
                }
            }

            var (_, readModelNamespace, _, _) = ReadModelHomeOf(model, target, module, name);
            var configuredTenant = SyncNaming.TenantIdentifierNameOf(model.Config.TenancyTenantTerm);
            var tenantProperty = readModelFields
                .Select(field => SyncNaming.SanitizeConstName(field.Name))
                .FirstOrDefault(property =>
                    (configuredTenant is not null && string.Equals(property, configuredTenant, StringComparison.OrdinalIgnoreCase))
                    || string.Equals(property, "TenantId", StringComparison.OrdinalIgnoreCase));
            var readModelIndexes = IndexesOf(record)
                .Select(index => index.TenantScoped && tenantProperty is null ? index with { TenantScoped = false } : index)
                .ToList();
            var configuration = new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                record.Id,
                pascal,
                readModelNamespace,
                identifierType,
                identifierNamespace,
                identityProperty,
                null,
                false,
                readModelFields,
                readModelIndexes,
                keyType,
                keyFields,
                SchemaName: Naming.Snake(module),
                TenantProperty: tenantProperty);
            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Infrastructure",
                "Persistence",
                "ReadModelMappings",
                plural);

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{pascal}Configuration.generated.cs"),
                EfCoreConfigurationsRenderer.RenderDotnet(configuration, moduleNamespace, model, target, persistence)));
        }
    }

    /// <summary>The lifecycle state type an aggregate's <c>State</c> property declares in its Domain folder, with the namespace holding that type when it differs from the entity States namespace; the conventional <c>{Aggregate}State</c> name only when no <c>State</c> property declaration is found in source.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="plural">The aggregate plural folder name in PascalCase.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="entityNamespace">The Domain namespace of the aggregate root.</param>
    /// <returns>The state type simple name and its namespace, or null namespace to import the entity States namespace.</returns>
    private static (string TypeName, string? NamespaceName) ResolveStateTypeOf(
        ProjectModel model,
        SyncTarget target,
        string module,
        string plural,
        string pascal,
        string entityNamespace)
    {
        var fallback = (pascal + "State", (string?)null);
        var domainFolder = Path.Combine(ResolveDotnetFolder(model.Config.Root, target, module), "Domain", plural);
        var declaredTypeText = FindStatePropertyTypeOnDisk(domainFolder, pascal)
            ?? FindStatePropertyTypeInTrees(model, pascal);

        if (declaredTypeText is null)
        {
            return fallback;
        }

        var normalized = declaredTypeText.Trim().TrimEnd('?').Replace(" ", "", StringComparison.Ordinal);

        if (normalized.StartsWith("global::", StringComparison.Ordinal))
        {
            normalized = normalized["global::".Length..];
        }

        if (normalized.Length == 0 || normalized.Contains('<') || normalized.Contains('['))
        {
            return fallback;
        }

        var dot = normalized.LastIndexOf('.');
        string simpleName;
        string? namespaceName;

        if (dot > 0)
        {
            simpleName = normalized[(dot + 1)..];
            namespaceName = normalized[..dot];

            if (simpleName.Length == 0
                || string.Equals(namespaceName, entityNamespace + ".States", StringComparison.Ordinal))
            {
                namespaceName = null;
            }
        }
        else
        {
            simpleName = normalized;
            namespaceName = FindDeclaredTypeNamespaceOnDisk(domainFolder, simpleName)
                ?? PlatformTypeLocator.ResolveAnyTypeNamespace(model, simpleName);

            if (namespaceName is not null
                && (string.Equals(namespaceName, entityNamespace + ".States", StringComparison.Ordinal)
                    || string.Equals(namespaceName, entityNamespace, StringComparison.Ordinal)))
            {
                namespaceName = string.Equals(namespaceName, entityNamespace, StringComparison.Ordinal)
                    ? entityNamespace
                    : null;
            }
        }

        return simpleName.Length == 0 ? fallback : (simpleName, namespaceName);
    }

    /// <summary>The declared type text of the <c>State</c> property (or record parameter) of one aggregate type across the Domain folder files, hand-written files before generated files, each in path order; or null when no file declares one.</summary>
    /// <param name="domainFolder">The aggregate Domain folder.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <returns>The declared <c>State</c> type text, or null.</returns>
    private static string? FindStatePropertyTypeOnDisk(string domainFolder, string pascal)
    {
        if (!Directory.Exists(domainFolder))
        {
            return null;
        }

        List<string> files;

        try
        {
            files = Directory.EnumerateFiles(domainFolder, "*.cs", SearchOption.AllDirectories).ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var ordered = files
            .Where(file => !Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.Ordinal)
            .Concat(files
                .Where(file => Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => file, StringComparer.Ordinal));

        foreach (var file in ordered)
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (StatePropertyTypeOf(CSharpSyntaxTree.ParseText(text).GetRoot(), pascal) is { } declared)
            {
                return declared;
            }
        }

        return null;
    }

    /// <summary>The declared type text of the <c>State</c> property (or record parameter) of one aggregate type across the model's loaded source trees, in path order; or null when no tree declares one.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <returns>The declared <c>State</c> type text, or null.</returns>
    private static string? FindStatePropertyTypeInTrees(ProjectModel model, string pascal)
    {
        if (model.SourceTrees is null)
        {
            return null;
        }

        var stateTypes = SyncPlan.Memoize(
            "efcore-configurations-state-types",
            () => BuildStateTypeIndex(model));

        return stateTypes.TryGetValue(pascal, out var declared) ? declared : null;
    }

    /// <summary>The <c>State</c> type text of every top-level type across the model's source trees, first declaration in path order wins, computed once per build pass instead of once per aggregate.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The type name to declared <c>State</c> type text map.</returns>
    private static Dictionary<string, string> BuildStateTypeIndex(ProjectModel model)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);

        if (model.SourceTrees is null)
        {
            return map;
        }

        foreach (var (_, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                if (StateTextOfDeclaration(declaration) is { } declared)
                {
                    map.TryAdd(declaration.Identifier.ValueText, declared);
                }
            }
        }

        return map;
    }

    /// <summary>The declared type text of the <c>State</c> property or record parameter of the named top-level type in one syntax root, or null when the type declares no <c>State</c> member.</summary>
    /// <param name="root">The syntax root to inspect.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <returns>The declared <c>State</c> type text, or null.</returns>
    private static string? StatePropertyTypeOf(SyntaxNode root, string pascal)
    {
        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !string.Equals(declaration.Identifier.ValueText, pascal, StringComparison.Ordinal))
            {
                continue;
            }

            if (StateTextOfDeclaration(declaration) is { } declared)
            {
                return declared;
            }
        }

        return null;
    }

    /// <summary>The declared type text of the <c>State</c> record parameter or property of one type declaration, or null when the declaration carries no <c>State</c> member.</summary>
    /// <param name="declaration">The type declaration to inspect.</param>
    /// <returns>The <c>State</c> type text, or null.</returns>
    private static string? StateTextOfDeclaration(TypeDeclarationSyntax declaration)
    {
        if (declaration.ParameterList is { Parameters: var parameters })
        {
            foreach (var parameter in parameters)
            {
                if (string.Equals(parameter.Identifier.ValueText, "State", StringComparison.Ordinal)
                    && parameter.Type is not null)
                {
                    return parameter.Type.ToString();
                }
            }
        }

        foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (string.Equals(property.Identifier.ValueText, "State", StringComparison.Ordinal))
            {
                return property.Type.ToString();
            }
        }

        return null;
    }

    /// <summary>The namespace the named top-level type declares in under the Domain folder files, in path order; or null when no file declares it inside a namespace.</summary>
    /// <param name="domainFolder">The aggregate Domain folder.</param>
    /// <param name="simpleName">The simple type name to locate.</param>
    /// <returns>The declared namespace, or null.</returns>
    private static string? FindDeclaredTypeNamespaceOnDisk(string domainFolder, string simpleName)
    {
        if (!Directory.Exists(domainFolder))
        {
            return null;
        }

        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(domainFolder, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (!text.Contains(simpleName, StringComparison.Ordinal))
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();

            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, simpleName, StringComparison.Ordinal))
                {
                    continue;
                }

                var parts = declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .Select(space => space.Name.ToString())
                    .Reverse()
                    .Where(part => part.Length > 0)
                    .ToList();

                if (parts.Count > 0)
                {
                    return string.Join('.', parts);
                }
            }
        }

        return null;
    }

    /// <summary>The tenant column property an aggregate record declares: its tenant part or data field, TenantId for a tenant-scoped index or an explicitly tenant data scope, or null when the aggregate carries no tenant column.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <param name="indexes">The declared index entries of the aggregate.</param>
    /// <param name="tenancyTenantTerm">Optional configured <c>tenancy.tenant</c> term (for example <c>term/organizer</c>).</param>
    /// <returns>The tenant property name, or null.</returns>
    private static string? TenantPropertyOf(Record record, IReadOnlyList<IndexEntry> indexes, string? tenancyTenantTerm = null)
    {
        var configuredTenant = SyncNaming.TenantIdentifierNameOf(tenancyTenantTerm);

        foreach (var entry in record.Objects(RecordFields.Parts).Concat(record.Objects("data")))
        {
            var property = SyncNaming.SanitizeConstName(EntryText(entry, RecordFields.Name));

            if ((configuredTenant is not null && string.Equals(property, configuredTenant, StringComparison.OrdinalIgnoreCase))
                || string.Equals(property, "TenantId", StringComparison.OrdinalIgnoreCase))
            {
                return property;
            }
        }

        if (indexes.Any(index => index.TenantScoped)
            || string.Equals(record.Field(RecordFields.DataScope), "tenant", StringComparison.OrdinalIgnoreCase))
        {
            return configuredTenant ?? "TenantId";
        }

        return null;
    }

    /// <summary>Collects the closed-set, Money, and value-wrapper column metadata declared on an aggregate's <c>parts</c> and <c>data</c> entries.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <param name="entityNamespace">The Domain namespace of the aggregate root.</param>
    /// <param name="root">The product root namespace segment.</param>
    /// <returns>The resolved hybrid column descriptors.</returns>
    private static List<EfCoreConfigurationsRenderer.HybridIndexedColumn> HybridColumnsOf(
        Record record,
        string entityNamespace,
        string root)
    {
        var columns = new List<EfCoreConfigurationsRenderer.HybridIndexedColumn>();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var valuesNamespace = entityNamespace + ".Values";

        foreach (var part in record.Objects(RecordFields.Parts))
        {
            var written = EntryText(part, RecordFields.Name);

            if (written.Length == 0)
            {
                continue;
            }

            var propertyName = SyncNaming.SanitizeConstName(written);

            if (!taken.Add(propertyName))
            {
                continue;
            }

            var pascal = Naming.Pascal(written);

            if (EntryStrings(part, "choices").Count > 0)
            {
                columns.Add(new EfCoreConfigurationsRenderer.HybridIndexedColumn(
                    propertyName,
                    pascal,
                    valuesNamespace,
                    EfCoreConfigurationsRenderer.HybridIndexedColumnKind.ClosedSet));
                continue;
            }

            if (part.TryGetProperty(RecordFields.States, out var states)
                && states.ValueKind == System.Text.Json.JsonValueKind.Array
                && states.EnumerateArray().Any(entry => EntryText(entry, RecordFields.Name).Length > 0))
            {
                columns.Add(new EfCoreConfigurationsRenderer.HybridIndexedColumn(
                    propertyName,
                    pascal + "State",
                    valuesNamespace,
                    EfCoreConfigurationsRenderer.HybridIndexedColumnKind.ClosedSet));
                continue;
            }

            var partType = EntryText(part, RecordFields.Type);

            if (string.Equals(partType, "money", StringComparison.Ordinal))
            {
                columns.Add(new EfCoreConfigurationsRenderer.HybridIndexedColumn(
                    propertyName,
                    "Money",
                    root + ".Kernel.Values",
                    EfCoreConfigurationsRenderer.HybridIndexedColumnKind.Money));
                continue;
            }

            if (!EntryFlag(part, RecordFields.Identity) && !string.Equals(partType, "id", StringComparison.Ordinal))
            {
                columns.Add(new EfCoreConfigurationsRenderer.HybridIndexedColumn(
                    propertyName,
                    pascal,
                    valuesNamespace,
                    EfCoreConfigurationsRenderer.HybridIndexedColumnKind.ValueWrapper));
            }
        }

        foreach (var data in record.Objects("data"))
        {
            var written = EntryText(data, RecordFields.Name);

            if (written.Length == 0)
            {
                continue;
            }

            var propertyName = SyncNaming.SanitizeConstName(written);

            if (!taken.Add(propertyName))
            {
                continue;
            }

            if (string.Equals(EntryText(data, RecordFields.Type), "money", StringComparison.Ordinal))
            {
                columns.Add(new EfCoreConfigurationsRenderer.HybridIndexedColumn(
                    propertyName,
                    "Money",
                    root + ".Kernel.Values",
                    EfCoreConfigurationsRenderer.HybridIndexedColumnKind.Money));
            }
        }

        return columns;
    }
}
#pragma warning restore SA1402
