using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the Marten store configuration of every aggregate and read model the
///     records declare: one internal sealed non-partial configuration per stored type
///     registering the document on the store options under its module schema with
///     its snake_case plural document alias, optimistic concurrency, and its declared
///     indexes as JSONB computed indexes. A tenant-scoped index is composite over
///     the tenant field in row-level tenancy, and a declared index order sets the
///     sort order. A stored type whose name ends in Summary is a summary projection
///     document: its configuration registers the document through an explicit
///     <c>ConfigureGeneratedProjections</c> method that <c>Configure</c> invokes, so
///     the module store configuration hook always registers summary documents.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class MartenConfigurationsRenderer
{
    /// <summary>One Marten store configuration the records determine for an aggregate or a read model.</summary>
    /// <param name="RecordId">The aggregate or read-model identifier the configuration configures.</param>
    /// <param name="Module">The module name in kebab-case, naming the database schema the documents register under.</param>
    /// <param name="EntityType">The stored document type name, such as Expense.</param>
    /// <param name="EntityNamespace">The namespace the document type lives in.</param>
    /// <param name="HasIdentity">Whether the document carries an identity property the store registers as its identity.</param>
    /// <param name="IdentityProperty">The name of the property the store registers as the document identity.</param>
    /// <param name="Indexes">The index entries the record declares, in declaration order.</param>
    /// <param name="NullableFields">Optional PascalCase field names declared nullable on the document, so index expressions suppress nullable-to-object CS8603 warnings.</param>
    /// <param name="IsSummaryProjection">Whether the record declares the document a summary projection through its projection metadata, so its registration renders inside the generated projections method even when the type name carries no Summary suffix.</param>
    public sealed record MartenConfiguration(
        string RecordId,
        string Module,
        string EntityType,
        string EntityNamespace,
        bool HasIdentity,
        string IdentityProperty,
        IReadOnlyList<SyncPlan.IndexEntry> Indexes,
        IReadOnlyList<string>? NullableFields = null,
        bool IsSummaryProjection = false);

    /// <summary>
    ///     Renders one store configuration as C#: an internal sealed non-partial class whose
    ///     <c>Configure</c> method registers the document mapping on the store options,
    ///     names its database schema and its snake_case plural document alias, registers
    ///     its identity and optimistic concurrency, and declares every declared index.
    /// </summary>
    /// <param name="configuration">The document, its schema and its declared indexes.</param>
    /// <param name="namespace">The C# namespace of the module the configuration belongs to.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(MartenConfiguration configuration, string @namespace)
    {
        var kebab = Naming.Kebab(configuration.EntityType);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            configuration.EntityNamespace,
            "Marten",
            "System",
        };

        if (configuration.Indexes.Any(index => CompositeCountOf(index) > 1 && (!index.Unique || SortOrderOf(index.Order) is not null)))
        {
            usings.Add("System.Linq.Expressions");
        }

        var currentNamespace = $"{@namespace}.Infrastructure.Persistence.{Naming.PluralPascal(kebab)}";
        var entityReference = CollidesWithNamespace(currentNamespace, configuration.EntityType)
            ? $"global::{configuration.EntityNamespace}.{configuration.EntityType}"
            : configuration.EntityType;
        var lines = new List<string>
        {
            $"namespace {currentNamespace};",
            "",
            $"/// <summary>The generated Marten store configuration of the {SyncNaming.EscapeXml(kebab)} ({SyncNaming.EscapeXml(configuration.RecordId)}).</summary>",
            SyncNaming.ImplementsLine(configuration.RecordId, "persistence"),
            $"internal sealed class {configuration.EntityType}StoreConfiguration",
            "{",
        };
        AddRefusalConstants(lines, [configuration]);
        var isSummaryProjection = configuration.EntityType.EndsWith("Summary", StringComparison.Ordinal)
            || configuration.IsSummaryProjection;
        lines.Add("    /// <summary>Registers the document on the store options.</summary>");
        lines.Add("    /// <param name=\"options\">The store options.</param>");
        lines.Add("    internal static void Configure(StoreOptions options)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(options);");

        if (isSummaryProjection)
        {
            lines.Add("        ConfigureGeneratedProjections(options);");
        }
        else
        {
            AddMappingOf(lines, configuration, "        ", entityReference);
        }

        lines.Add("    }");

        if (isSummaryProjection)
        {
            lines.Add("");
            lines.Add("    /// <summary>Registers the summary projection document on the store options, so summary queries never fail for an unregistered document.</summary>");
            lines.Add("    /// <param name=\"options\">The store options.</param>");
            lines.Add("    internal static void ConfigureGeneratedProjections(StoreOptions options)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(options);");
            AddMappingOf(lines, configuration, "        ", entityReference);
            lines.Add("    }");
        }

        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), currentNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>Adds one conflict refusal constant per unique index the given configurations declare, in configuration order and index name order.</summary>
    /// <param name="lines">The output lines to append the constants to.</param>
    /// <param name="configurations">The configurations whose unique indexes declare a refusal.</param>
    private static void AddRefusalConstants(List<string> lines, IReadOnlyList<MartenConfiguration> configurations)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var first = true;

        foreach (var configuration in configurations)
        {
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
        }

        if (!first)
        {
            lines.Add("");
        }
    }

    /// <summary>Adds the document mapping one configuration registers: its schema and alias, its identity, its optimistic concurrency, and every declared index.</summary>
    /// <param name="lines">The output lines to append the mapping to.</param>
    /// <param name="configuration">The document configuration being rendered.</param>
    /// <param name="indent">The indentation of the mapping lines.</param>
    /// <param name="entityReference">The document type reference as written: the simple type name, or its global-qualified full name when the simple name collides with a segment of the configuration namespace.</param>
    /// <param name="variable">The mapping variable name.</param>
    private static void AddMappingOf(List<string> lines, MartenConfiguration configuration, string indent, string entityReference, string variable = "mapping")
    {
        var schema = Naming.Snake(Naming.Kebab(configuration.Module));
        var alias = Naming.Snake(Naming.Plural(Naming.Kebab(configuration.EntityType)));

        lines.Add($"{indent}var {variable} = options.Schema.For<{entityReference}>();");
        lines.Add($"{indent}{variable}.DatabaseSchemaName(\"{SyncNaming.EscapeLiteral(schema)}\");");
        lines.Add($"{indent}{variable}.DocumentAlias(\"{SyncNaming.EscapeLiteral(alias)}\");");

        if (configuration.HasIdentity)
        {
            lines.Add($"{indent}{variable}.Identity(entity => entity.{configuration.IdentityProperty}!);");
        }

        lines.Add($"{indent}{variable}.UseOptimisticConcurrency(true);");

        foreach (var index in configuration.Indexes)
        {
            AddIndexOf(lines, configuration, index, indent, variable, entityReference);
        }
    }

    /// <summary>Adds the mapping of one declared index: a unique index over its fields or a JSONB computed index, composite over the tenant field when the index is tenant-scoped in row-level tenancy, with its declared sort order when it states one.</summary>
    /// <param name="lines">The output lines to append the index mapping to.</param>
    /// <param name="configuration">The document configuration being rendered.</param>
    /// <param name="index">The declared index entry.</param>
    /// <param name="indent">The indentation of the index lines.</param>
    /// <param name="variable">The mapping variable name the index lines configure.</param>
    /// <param name="entityReference">The document type reference the composite index expressions are typed over.</param>
    private static void AddIndexOf(List<string> lines, MartenConfiguration configuration, SyncPlan.IndexEntry index, string indent, string variable, string entityReference)
    {
        var nullableNames = new HashSet<string>(
            configuration.NullableFields ?? [],
            StringComparer.OrdinalIgnoreCase);
        var fields = index.Fields.Select(field =>
        {
            var prop = SyncNaming.SanitizeConstName(field);
            return nullableNames.Contains(prop)
                ? "entity => entity." + prop + "!"
                : "entity => entity." + prop;
        }).ToList();
        var composite = new List<string>(fields);

        if (index.TenantScoped)
        {
            composite.Insert(0, "entity => entity.TenantId");
        }
        var sortOrder = SortOrderOf(index.Order);

        if (index.Unique)
        {
            AddUniqueIndexOf(lines, entityReference, index, composite, sortOrder, indent, variable);
            return;
        }

        lines.Add(sortOrder is null
            ? $"{indent}{variable}.Index({IndexFieldsOf(composite, entityReference)});"
            : $"{indent}{variable}.Index({IndexFieldsOf(composite, entityReference)}, index => index.SortOrder = Weasel.Postgresql.Tables.SortOrder.{sortOrder});");
    }

    /// <summary>Adds the mapping of one unique index: a computed index carrying uniqueness and the declared sort order when the index states an order, or a plain unique index over its fields.</summary>
    /// <param name="lines">The output lines to append the index mapping to.</param>
    /// <param name="entityType">The stored document type name the composite index expressions are typed over.</param>
    /// <param name="index">The declared index entry.</param>
    /// <param name="composite">The indexed field expressions, composite over the tenant field in row-level tenancy.</param>
    /// <param name="sortOrder">The Marten sort order name, or null when the index states no order.</param>
    /// <param name="indent">The indentation of the index lines.</param>
    /// <param name="variable">The mapping variable name the index lines configure.</param>
    private static void AddUniqueIndexOf(List<string> lines, string entityType, SyncPlan.IndexEntry index, IReadOnlyList<string> composite, string? sortOrder, string indent, string variable)
    {
        if (sortOrder is not null)
        {
            var settings = new List<string>
            {
                "index.IsUnique = true",
                $"index.SortOrder = Weasel.Postgresql.Tables.SortOrder.{sortOrder}",
            };
            lines.Add($"{indent}{variable}.Index({IndexFieldsOf(composite, entityType)}, index => {{ {string.Join("; ", settings)}; }});");
            return;
        }

        lines.Add($"{indent}{variable}.UniqueIndex({string.Join(", ", composite)});");
    }

    /// <summary>Whether the simple document type name equals any segment of the namespace the generated configuration class sits in, so an unqualified reference would bind to the namespace instead of the type.</summary>
    /// <param name="namespace">The namespace of the generated configuration class.</param>
    /// <param name="entityType">The stored document type name.</param>
    /// <returns>True when the type name collides with a namespace segment.</returns>
    private static bool CollidesWithNamespace(string @namespace, string entityType) =>
        @namespace.Split('.').Any(segment => string.Equals(segment, entityType, StringComparison.Ordinal));

    /// <summary>Whether a read-model record declares a summary projection through its projection metadata: a projection value of summary, or a true projection flag.</summary>
    /// <param name="record">The read-model record.</param>
    /// <returns>True when the record declares a summary projection.</returns>
    internal static bool DeclaresSummaryProjectionOf(Record record) =>
        (record.Field("projection") is { } projection
            && string.Equals(projection.Trim(), "summary", StringComparison.OrdinalIgnoreCase))
        || (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty("projection", out var value)
            && value.ValueKind == JsonValueKind.True);

    /// <summary>The number of field expressions a composite index carries: its declared fields plus the tenant field of a tenant-scoped index.</summary>
    /// <param name="index">The declared index entry.</param>
    /// <returns>The field expression count.</returns>
    private static int CompositeCountOf(SyncPlan.IndexEntry index) =>
        index.Fields.Count + (index.TenantScoped ? 1 : 0);

    /// <summary>The field expressions argument of a computed index mapping: the single expression, or a typed expression array for a composite index, so the argument binds to the collection overload instead of initializing one expression.</summary>
    /// <param name="fields">The indexed field expressions, in declaration order.</param>
    /// <param name="entityType">The stored document type name the composite index expressions are typed over.</param>
    /// <returns>The single expression text, or the typed array text.</returns>
    private static string IndexFieldsOf(IReadOnlyList<string> fields, string entityType) =>
        fields.Count == 1
            ? fields[0]
            : $"new Expression<Func<{entityType}, object>>[] {{ {string.Join(", ", fields)} }}";

    /// <summary>The hand-written non-generated file declaring a non-partial type of one name in a folder, so generation of that type is suppressed.</summary>
    /// <param name="folder">The folder scanned for hand-written store configurations.</param>
    /// <param name="typeName">The store configuration type name.</param>
    /// <returns>The namesake file path, or null when no non-partial hand-written type of that name exists.</returns>
    internal static string? NonPartialNamesakePathOf(string folder, string typeName)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot()
                    .DescendantNodes()
                    .OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is not TypeDeclarationSyntax
                        && string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal)
                        && !declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
                    {
                        return file;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>The Marten sort order name an index order states: Desc for a descending order, Asc for an ascending order, or null when the order states neither.</summary>
    /// <param name="order">The index order text the record declares.</param>
    /// <returns>The sort order name, or null.</returns>
    private static string? SortOrderOf(string order)
    {
        var normalized = order.Trim().ToLowerInvariant();

        if (normalized.Length == 0)
        {
            return null;
        }

        if (normalized.Contains("desc", StringComparison.Ordinal))
        {
            return "Desc";
        }

        return normalized.Contains("asc", StringComparison.Ordinal) ? "Asc" : null;
    }
}

/// <summary>The Marten configuration part of the sync plan: collects one generated store configuration file per aggregate and read model.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated Marten store configuration files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectMartenConfigurations(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        var persistence = PersistenceResolution.Resolve(model, target);

        if (!persistence.IsMarten)
        {
            throw new InvalidOperationException($"Sync target 'marten-configurations' does not support persistence dialect '{persistence.Dialect}'; use 'marten'.");
        }
        var entries = new List<(string Module, string Plural, string Pascal, MartenConfigurationsRenderer.MartenConfiguration Configuration)>();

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
            var configuration = new MartenConfigurationsRenderer.MartenConfiguration(
                record.Id,
                module,
                pascal,
                moduleNamespace + ".Domain." + plural,
                true,
                "Id",
                IndexesOf(record));
            entries.Add((module, plural, pascal, configuration));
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
            var keyedBy = record.Field(RecordFields.KeyedBy);
            string? identityType = null;

            if (keyedBy is not null
                && keyedBy.StartsWith("aggregate/", StringComparison.Ordinal)
                && Identifiers.TrySplit(keyedBy, out _, out _, out var keyName)
                && keyName.Length > 0)
            {
                identityType = SyncNaming.ModulePascal(keyName) + "Id";
            }

            var readModelFields = DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), pascal);
            var identityProperty = identityType is null
                ? "Id"
                : readModelFields.Where(field => string.Equals(field.CSharpType, identityType, StringComparison.Ordinal))
                    .Select(field => SyncNaming.SanitizeConstName(field.Name))
                    .FirstOrDefault() ?? "Id";
            var (_, readModelNamespace, _, _) = ReadModelHomeOf(model, target, module, name);
            var hasTenantId = readModelFields.Any(field =>
                string.Equals(SyncNaming.SanitizeConstName(field.Name), "TenantId", StringComparison.OrdinalIgnoreCase));
            var nullableFields = readModelFields
                .Where(field => field.CSharpType.EndsWith('?'))
                .Select(field => SyncNaming.SanitizeConstName(field.Name))
                .ToList();
            var readModelIndexes = IndexesOf(record)
                .Select(index => index.TenantScoped && !hasTenantId ? index with { TenantScoped = false } : index)
                .ToList();
            var configuration = new MartenConfigurationsRenderer.MartenConfiguration(
                record.Id,
                module,
                pascal,
                readModelNamespace,
                identityType is not null,
                identityProperty,
                readModelIndexes,
                nullableFields,
                IsSummaryProjection: MartenConfigurationsRenderer.DeclaresSummaryProjectionOf(record));
            entries.Add((module, plural, pascal, configuration));
        }

        foreach (var entry in entries)
        {
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, entry.Module);
            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, entry.Module),
                "Infrastructure",
                "Persistence",
                entry.Plural);

            var targetPath = Path.Combine(folder, $"{entry.Pascal}StoreConfiguration.generated.cs");

            if (!CurrentOptions.BypassSuppression
                && MartenConfigurationsRenderer.NonPartialNamesakePathOf(folder, $"{entry.Pascal}StoreConfiguration") is { } namesake)
            {
                RecordAudit(new SyncAuditEntry(
                    target.Kind,
                    entry.Module,
                    entry.Configuration.RecordId,
                    RelativeTo(model.Config.Root, targetPath),
                    "suppressed",
                    RelativeTo(model.Config.Root, namesake),
                    "non-partial-type",
                    $"Hand-written store configuration '{entry.Pascal}StoreConfiguration' suppresses the generated configuration."));
                continue;
            }

            files.Add(new SyncedFile(
                targetPath,
                MartenConfigurationsRenderer.RenderDotnet(entry.Configuration, moduleNamespace)));
        }
    }
}
#pragma warning restore SA1402
