using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the EF Core entity configuration of every aggregate and read model the
///     records declare: one internal sealed partial configuration per stored type.
///     The relational dialect carries the typed identifier converter, the Money
///     converter of every Money property, the state discriminator of an aggregate,
///     the version concurrency token, the declared indexes, the tenant filter
///     metadata of a tenant-scoped index, and one conflict refusal constant per
///     unique index. The hybrid-sqlite dialect maps each aggregate through the
///     platform hybrid aggregate mapping instead: a shadow payload beside indexed
///     scalar columns, unmapped properties ignored, no CLR Version property mapping
///     (because the hybrid mapping owns the shadow version concurrency token), and no
///     inline identifier converters, because the platform typed identifier convention
///     and its SQLite UTC ticks mapping own those conversions.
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
    /// <param name="Dialect">The EF Core persistence dialect the target selects; relational by default.</param>
    /// <param name="KeyType">The composite key struct type of a tuple-keyed read model, such as LoanSummaryKey, or null when the entity carries no tuple key.</param>
    /// <param name="KeyFields">The key struct components of a tuple-keyed read model, in declaration order, or null when the entity carries no tuple key.</param>
    /// <param name="HybridColumns">Optional typed column metadata for indexed aggregate parts and data fields in hybrid-sqlite.</param>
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
        EfCoreDialect Dialect = EfCoreDialect.Relational,
        string? KeyType = null,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? KeyFields = null,
        IReadOnlyList<HybridIndexedColumn>? HybridColumns = null);

    /// <summary>
    ///     Renders one entity configuration as C#: an internal sealed partial class
    ///     implementing <c>IEntityTypeConfiguration</c> of the entity. Relational
    ///     mapping names the table in snake_case, keys the entity with its typed
    ///     identifier converter or, for a tuple-keyed read model, with its composite
    ///     key struct converter, maps every declared property with its converter,
    ///     and adds the state discriminator and version token of an aggregate.
    ///     Hybrid-sqlite mapping of an aggregate instead calls the platform hybrid
    ///     aggregate mapping, ignores unmapped properties, and denormalizes the key
    ///     and indexed fields as scalar columns. Both dialects map every declared
    ///     index by its database name.
    /// </summary>
    /// <param name="configuration">The entity, its converters and its declared indexes.</param>
    /// <param name="namespace">The C# namespace of the module the configuration belongs to.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier Contracts placement.</param>
    /// <param name="target">Optional sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(EfCoreConfiguration configuration, string @namespace, ProjectModel? projectModel = null, SyncTarget? target = null)
    {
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
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {configurationNamespace};");
        lines.Add("");
        lines.Add($"/// <summary>The generated EF Core configuration of the {SyncNaming.EscapeXml(kebab)} ({SyncNaming.EscapeXml(configuration.RecordId)}).</summary>");
        lines.Add(SyncNaming.ImplementsLine(configuration.RecordId, "persistence"));
        lines.Add($"internal sealed partial class {configuration.EntityType}Configuration : IEntityTypeConfiguration<{entityTypeReference}>");
        lines.Add("{");

        var hybrid = IsHybridAggregate(configuration);
        var hybridClosedSets = hybrid ? IndexedHybridClosedSetsOf(configuration) : [];

        if (configuration.StateType is not null)
        {
            lines.Add($"    private static readonly ValueComparer<{configuration.StateType}> StateComparer = new(");
            lines.Add("        (left, right) => left == null ? right == null : left.Equals(right),");
            lines.Add("        state => state.Code.GetHashCode(StringComparison.Ordinal),");
            lines.Add($"        state => {configuration.StateType}.FromCode(state.Code));");
            lines.Add("");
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
            lines.Add($"        builder.MapHybridAggregate<{entityTypeReference}>(\"{SyncNaming.EscapeLiteral(table)}\");");
            lines.Add("        builder.IgnoreUnmappedProperties();");
            AddHybridScalarColumnsOf(lines, configuration, closedSetComparers);
        }
        else
        {
            lines.Add($"        builder.ToTable(\"{SyncNaming.EscapeLiteral(table)}\");");
            AddKeyOf(lines, configuration);
            AddPropertiesOf(lines, configuration);
        }

        AddStateAndVersionOf(lines, configuration, hybrid);
        AddIndexesOf(lines, configuration);
        lines.Add("        ConfigureDetails(builder);");
        lines.Add("    }");

        if (!hybrid && IsTupleKeyed(configuration))
        {
            AddTupleKeyHelpers(lines, configuration);
        }

        lines.Add("");
        lines.Add("    /// <summary>Maps the remaining declared properties the records determine no converter for; a hand-written partial part implements it.</summary>");
        lines.Add("    /// <param name=\"builder\">The entity type builder.</param>");
        lines.Add($"    partial void ConfigureDetails(EntityTypeBuilder<{entityTypeReference}> builder);");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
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

    /// <summary>Whether the hybrid-sqlite dialect maps the entity as a hybrid aggregate: the dialect selects it and the entity is a stored aggregate root.</summary>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <returns>True when the hybrid aggregate mapping applies.</returns>
    private static bool IsHybridAggregate(EfCoreConfiguration configuration) =>
        configuration.Dialect == EfCoreDialect.HybridSqlite && configuration.IsStoredAggregate;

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

        foreach (var field in configuration.Indexes.SelectMany(index => index.Fields))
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

    /// <summary>Adds the state discriminator and, for relational entities, the version concurrency token of an aggregate: the closed-set code converter with its value comparer, and the version token when the hybrid mapping does not own the shadow version column.</summary>
    /// <param name="lines">The output lines to append the mappings to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    /// <param name="hybrid">Whether the hybrid aggregate mapping applies.</param>
    private static void AddStateAndVersionOf(List<string> lines, EfCoreConfiguration configuration, bool hybrid)
    {
        if (configuration.StateType is not null)
        {
            lines.Add("        builder.Property(entity => entity.State)");
            lines.Add("            .HasConversion(");
            lines.Add("                state => state.Code,");
            lines.Add($"                code => {configuration.StateType}.FromCode(code),");
            lines.Add("                StateComparer);");
        }

        if (configuration.IsStoredAggregate && !hybrid)
        {
            lines.Add("        builder.Property(entity => entity.Version)");
            lines.Add("            .IsConcurrencyToken()");
            lines.Add("            .ValueGeneratedNever();");
        }
    }

    /// <summary>Adds one index mapping per declared index, in declaration order: the indexed properties, uniqueness when declared, the database name, the declared row order as index metadata when stated, and the tenant filter metadata when the index is tenant-scoped.</summary>
    /// <param name="lines">The output lines to append the index mappings to.</param>
    /// <param name="configuration">The entity configuration being rendered.</param>
    private static void AddIndexesOf(List<string> lines, EfCoreConfiguration configuration)
    {
        foreach (var index in configuration.Indexes)
        {
            var fields = index.Fields.Select(field => "entity." + SyncNaming.SanitizeConstName(field)).ToList();
            var selector = fields.Count == 1 ? fields[0] : "new { " + string.Join(", ", fields) + " }";
            var databaseName = (index.Unique ? "uq_" : "ix_") + Naming.Snake(index.Name.Length > 0 ? index.Name : string.Join("_", index.Fields));

            lines.Add($"        builder.HasIndex(entity => {selector})");

            if (index.Unique)
            {
                lines.Add("            .IsUnique()");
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
            || (!hybrid && (configuration.IdentifierType is not null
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
            usings.Add(configuration.EntityNamespace + ".States");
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
        EfCoreDialect dialect;

        try
        {
            dialect = PersistenceDialects.ParseEfCore(target.PersistenceDialect);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(exception.Message, exception);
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
            var hybridColumns = HybridColumnsOf(record, entityNamespace, moduleNamespace.Split('.')[0]);
            var configuration = new EfCoreConfigurationsRenderer.EfCoreConfiguration(
                record.Id,
                pascal,
                entityNamespace,
                pascal + "Id",
                TypedIdNamespaceOf(model, target, module, name),
                "Id",
                hasState ? pascal + "State" : null,
                true,
                [],
                IndexesOf(record),
                dialect,
                HybridColumns: hybridColumns);
            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Infrastructure",
                "Persistence",
                plural);

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{pascal}Configuration.generated.cs"),
                EfCoreConfigurationsRenderer.RenderDotnet(configuration, moduleNamespace, model, target)));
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
                    keyFields.Add(matched ?? new DomainEventsRenderer.DomainEventField(partName, "Guid"));
                }

                if (keyFields.Count >= 1)
                {
                    keyType = pascal + "Key";
                }
            }

            var (_, readModelNamespace, _, _) = ReadModelHomeOf(model, target, module, name);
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
                IndexesOf(record),
                dialect,
                keyType,
                keyFields);
            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Infrastructure",
                "Persistence",
                "ReadModelMappings",
                plural);

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{pascal}Configuration.generated.cs"),
                EfCoreConfigurationsRenderer.RenderDotnet(configuration, moduleNamespace, model, target)));
        }

        if (target.DbContext is { Length: > 0 })
        {
            PersistenceRegistryRenderer.CollectDbContext(model, target, files);
        }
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
