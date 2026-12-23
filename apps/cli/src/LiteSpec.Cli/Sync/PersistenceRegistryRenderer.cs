using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the persistence registry of one module: one generated module file listing
///     every stored type the records determine for the module, namely each aggregate typed
///     identifier, each single-value Domain value wrapper a part declares, and each
///     closed-set or States hierarchy with its base type, its sealed case types and the
///     stable discriminator of every case. A separate generated file carries the
///     executable store JSON configuration of the module, registering one coded value
///     converter per closed set and one discriminated hierarchy converter per States
///     hierarchy. Every file carries the module wiring trace mark where one module
///     determines the file, and the sync-record provision mark where none does, beside
///     its GeneratedCode attribute. This renderer also renders the sealed product
///     DbContext wiring under the
///     EF Core binding: one set per stored entity and the registration of every generated
///     entity configuration.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class PersistenceRegistryRenderer
{
    /// <summary>One stored type the registry lists: its type name and the namespace it lives in.</summary>
    /// <param name="Name">The stored type name, such as LoanId.</param>
    /// <param name="NamespaceName">The namespace the stored type lives in.</param>
    public sealed record StoredType(string Name, string NamespaceName);

    /// <summary>One sealed case of a closed hierarchy: its type name and the stable discriminator the store carries for it.</summary>
    /// <param name="TypeName">The sealed case type name.</param>
    /// <param name="Discriminator">The stable discriminator text the store carries.</param>
    public sealed record HierarchyCase(string TypeName, string Discriminator);

    /// <summary>One closed hierarchy the registry lists: its base type, the namespace it lives in, and its sealed cases.</summary>
    /// <param name="BaseType">The abstract base type name.</param>
    /// <param name="NamespaceName">The namespace the hierarchy lives in.</param>
    /// <param name="Cases">The sealed case types with their discriminators, in declaration order.</param>
    public sealed record Hierarchy(string BaseType, string NamespaceName, IReadOnlyList<HierarchyCase> Cases);

    /// <summary>One module persistence registry: every stored type and hierarchy its aggregates determine.</summary>
    /// <param name="Module">The module name in kebab-case.</param>
    /// <param name="ModulePascal">The module name in PascalCase, naming the registry type.</param>
    /// <param name="TypedIds">The typed identifier types of the module aggregates.</param>
    /// <param name="ValueWrappers">The single-value Domain wrapper types the aggregate parts declare.</param>
    /// <param name="ClosedSets">The closed-set hierarchies the aggregate parts declare.</param>
    /// <param name="StateHierarchies">The States hierarchies of the aggregates and their parts.</param>
    public sealed record Registry(
        string Module,
        string ModulePascal,
        IReadOnlyList<StoredType> TypedIds,
        IReadOnlyList<StoredType> ValueWrappers,
        IReadOnlyList<Hierarchy> ClosedSets,
        IReadOnlyList<Hierarchy> StateHierarchies);

    /// <summary>One stored entity the product DbContext wires: its entity type, its generated configuration type, and the module that determines both.</summary>
    /// <param name="Module">The module name in kebab-case.</param>
    /// <param name="EntityType">The stored entity type name, such as Copy.</param>
    /// <param name="EntityNamespace">The namespace the entity type lives in.</param>
    /// <param name="ConfigurationType">The generated entity configuration type name, such as CopyConfiguration.</param>
    /// <param name="ConfigurationNamespace">The namespace the configuration type lives in.</param>
    public sealed record DbContextEntity(
        string Module,
        string EntityType,
        string EntityNamespace,
        string ConfigurationType,
        string ConfigurationNamespace);

    /// <summary>One product DbContext wiring: the context type, the namespace it lives in, and every stored entity it wires.</summary>
    /// <param name="DbContextType">The DbContext type name, such as LibraryDbContext.</param>
    /// <param name="DbContextNamespace">The namespace the DbContext type lives in.</param>
    /// <param name="Entities">The stored entities the context wires, in module then type order.</param>
    public sealed record DbContextWiring(
        string DbContextType,
        string DbContextNamespace,
        IReadOnlyList<DbContextEntity> Entities);

    /// <summary>One unique constraint the PostgreSQL EF Core fault refusal classifier maps: its database constraint name and the refusal code a violation answers.</summary>
    /// <param name="ConstraintName">The database constraint name, such as uq_shelf_label.</param>
    /// <param name="Refusal">The refusal code a repeated write on the constraint answers, such as lending.copy-already-registered.</param>
    public sealed record UniqueConstraintRefusal(string ConstraintName, string Refusal);

    /// <summary>
    ///     Renders one module persistence registry as C#: the header and one generated
    ///     static class holding the typed identifiers, the value wrappers, the closed-set
    ///     hierarchies and the States hierarchies of the module as literal lists in record
    ///     order. The executable store JSON configuration renders in its own file through
    ///     <see cref="RenderStoreJsonConfigurationDotnet" />.
    /// </summary>
    /// <param name="registry">The module registry and its stored types.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(Registry registry, string @namespace, string version)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System.CodeDom.Compiler",
            "System.Collections.Generic",
        };

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(
            $"The stored types of the {SyncNaming.EscapeXml(registry.Module)} module: its typed identifiers, its value wrappers,\nand its closed hierarchies with their discriminators.",
            ""));
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(registry.Module)}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"[GeneratedCode(\"LiteSpec\", \"{SyncNaming.EscapeLiteral(version)}\")]");
        lines.Add($"internal static class {registry.ModulePascal}PersistenceRegistry");
        lines.Add("{");
        AddStoredTypes(lines, "TypedIds", "The typed identifier types of the module aggregates.", registry.TypedIds);
        AddStoredTypes(lines, "ValueWrappers", "The single-value Domain wrapper types the aggregate parts declare.", registry.ValueWrappers);
        AddHierarchies(lines, "ClosedSets", "The closed-set hierarchies the aggregate parts declare, each with its case discriminators.", registry.ClosedSets);
        AddHierarchies(lines, "StateHierarchies", "The States hierarchies of the aggregates, each with its case discriminators.", registry.StateHierarchies);
        lines.Add("}");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the stored-type record one module registry lists as its own C# file beside the registry: one internal sealed record holding the stored type name and the namespace it lives in.</summary>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    /// <param name="module">The kebab-case module determining the file, or null to take it from the namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderStoredTypeDotnet(string @namespace, string version, string? module = null)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines());
        lines.Add("using System.CodeDom.Compiler;");
        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add("/// <summary>One stored type the registry lists: its type name and the namespace it lives in.</summary>");
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(ModuleOfNamespace(@namespace, module))}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("/// <param name=\"Name\">The stored type name.</param>");
        lines.Add("/// <param name=\"NamespaceName\">The namespace the stored type lives in.</param>");
        lines.Add($"[GeneratedCode(\"LiteSpec\", \"{SyncNaming.EscapeLiteral(version)}\")]");
        lines.Add("internal sealed record StoredType(string Name, string NamespaceName);");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the sealed-case record of one closed hierarchy as its own C# file beside the registry: one internal sealed record holding the case type name and the stable discriminator the store carries for it.</summary>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    /// <param name="module">The kebab-case module determining the file, or null to take it from the namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderHierarchyCaseDotnet(string @namespace, string version, string? module = null)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines());
        lines.Add("using System.CodeDom.Compiler;");
        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add("/// <summary>One sealed case of a closed hierarchy: its type name and the stable discriminator the store carries for it.</summary>");
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(ModuleOfNamespace(@namespace, module))}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("/// <param name=\"TypeName\">The sealed case type name.</param>");
        lines.Add("/// <param name=\"Discriminator\">The stable discriminator text the store carries.</param>");
        lines.Add($"[GeneratedCode(\"LiteSpec\", \"{SyncNaming.EscapeLiteral(version)}\")]");
        lines.Add("internal sealed record HierarchyCase(string TypeName, string Discriminator);");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the closed-hierarchy record one module registry lists as its own C# file beside the registry: one internal sealed record holding the base type, the namespace it lives in, and its sealed cases.</summary>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    /// <param name="module">The kebab-case module determining the file, or null to take it from the namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderHierarchyDotnet(string @namespace, string version, string? module = null)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines());
        lines.Add("using System.CodeDom.Compiler;");
        lines.Add("using System.Collections.Generic;");
        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add("/// <summary>One closed hierarchy the registry lists: its base type, the namespace it lives in, and its sealed cases.</summary>");
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(ModuleOfNamespace(@namespace, module))}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("/// <param name=\"BaseType\">The abstract base type name.</param>");
        lines.Add("/// <param name=\"NamespaceName\">The namespace the hierarchy lives in.</param>");
        lines.Add("/// <param name=\"Cases\">The sealed case types with their discriminators.</param>");
        lines.Add($"[GeneratedCode(\"LiteSpec\", \"{SyncNaming.EscapeLiteral(version)}\")]");
        lines.Add("internal sealed record Hierarchy(string BaseType, string NamespaceName, IReadOnlyList<HierarchyCase> Cases);");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders the executable store JSON configuration of one module as its own C#
    ///     file: the header and one generated sealed class registering one coded value
    ///     converter per closed set and one discriminated hierarchy converter per States
    ///     hierarchy. Returns null when no hierarchy of the module declares a case, so
    ///     no executable configuration file stands beside a metadata-only registry.
    /// </summary>
    /// <param name="registry">The module registry whose hierarchies the configuration registers.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    /// <returns>The file text with LF line endings, or null when no hierarchy declares a case.</returns>
    public static string? RenderStoreJsonConfigurationDotnet(Registry registry, string @namespace, string version)
    {
        if (!registry.ClosedSets.Any(hierarchy => hierarchy.Cases.Count > 0)
            && !registry.StateHierarchies.Any(hierarchy => hierarchy.Cases.Count > 0))
        {
            return null;
        }

        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.CodeDom.Compiler",
            "System.Collections.Generic",
            "System.Text.Json",
            @namespace.Split('.')[0] + ".Platform.Persistence",
            @namespace.Split('.')[0] + ".Platform.Persistence.Serialization",
        };

        foreach (var hierarchy in registry.ClosedSets.Concat(registry.StateHierarchies))
        {
            usings.Add(hierarchy.NamespaceName);
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        AddStoreJsonConfigurationOf(lines, registry, version);

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Adds the executable store JSON configuration of one module: one coded value converter per closed set, keyed by its discriminator codes, and one discriminated hierarchy converter per States hierarchy, keyed by the $kind discriminator.</summary>
    /// <param name="lines">The output lines to append the configuration class to.</param>
    /// <param name="registry">The module registry whose hierarchies the configuration registers.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    private static void AddStoreJsonConfigurationOf(List<string> lines, Registry registry, string version)
    {
        var duplicatedBases = registry.ClosedSets.Concat(registry.StateHierarchies)
            .GroupBy(hierarchy => hierarchy.BaseType, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

        string Qualified(Hierarchy hierarchy, string typeName) =>
            duplicatedBases.Contains(hierarchy.BaseType) ? hierarchy.NamespaceName + "." + typeName : typeName;

        lines.AddRange(SyncNaming.XmlDocLines(
            $"The executable store JSON configuration of the {SyncNaming.EscapeXml(registry.Module)} module: coded closed sets by their code\nand States hierarchies by $kind.",
            ""));
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(registry.Module)}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"[GeneratedCode(\"LiteSpec\", \"{SyncNaming.EscapeLiteral(version)}\")]");
        lines.Add($"internal sealed class {registry.ModulePascal}StoreJsonConfiguration : IStoreJsonConfiguration");
        lines.Add("{");
        lines.Add("    /// <inheritdoc />");
        lines.Add("    public void Configure(JsonSerializerOptions options)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(options);");

        foreach (var hierarchy in registry.ClosedSets.Where(hierarchy => hierarchy.Cases.Count > 0))
        {
            lines.Add($"        options.Converters.Add(new CodedValueJsonConverter<{Qualified(hierarchy, hierarchy.BaseType)}>(");
            lines.Add("            new Dictionary<string, Type>");
            lines.Add("            {");

            foreach (var hierarchyCase in hierarchy.Cases)
            {
                lines.Add($"                [\"{SyncNaming.EscapeLiteral(hierarchyCase.Discriminator)}\"] = typeof({Qualified(hierarchy, hierarchyCase.TypeName)}),");
            }

            lines.Add("            }));");
        }

        foreach (var hierarchy in registry.StateHierarchies.Where(hierarchy => hierarchy.Cases.Count > 0))
        {
            lines.Add($"        options.Converters.Add(new DiscriminatedHierarchyJsonConverter<{Qualified(hierarchy, hierarchy.BaseType)}>(");
            lines.Add("            \"$kind\",");
            lines.Add("            new Dictionary<Type, string>");
            lines.Add("            {");

            foreach (var hierarchyCase in hierarchy.Cases)
            {
                lines.Add($"                [typeof({Qualified(hierarchy, hierarchyCase.TypeName)})] = \"{SyncNaming.EscapeLiteral(hierarchyCase.Discriminator)}\",");
            }

            lines.Add("            }));");
        }

        lines.Add("    }");
        lines.Add("}");
    }

    /// <summary>
    ///     Renders the sealed product DbContext wiring as C#: one set property per stored
    ///     entity and an <c>OnModelCreating</c> override registering every generated entity
    ///     configuration. The context is a sealed generated class with its options
    ///     constructor; no hand-written partial part sits beside it.
    /// </summary>
    /// <param name="wiring">The context type and its stored entities.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDbContext(DbContextWiring wiring, string version)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "Microsoft.EntityFrameworkCore",
            "System",
            "System.CodeDom.Compiler",
        };

        foreach (var entity in wiring.Entities)
        {
            if (!string.Equals(entity.EntityNamespace, wiring.DbContextNamespace, StringComparison.Ordinal))
            {
                usings.Add(entity.EntityNamespace);
            }

            if (!string.Equals(entity.ConfigurationNamespace, wiring.DbContextNamespace, StringComparison.Ordinal))
            {
                usings.Add(entity.ConfigurationNamespace);
            }
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {wiring.DbContextNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(
            $"The generated EF Core wiring of the {SyncNaming.EscapeXml(wiring.DbContextType)} context: one set per stored type\nand the registration of every generated configuration.",
            ""));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"[GeneratedCode(\"LiteSpec\", \"{SyncNaming.EscapeLiteral(version)}\")]");
        lines.Add($"public sealed class {wiring.DbContextType} : DbContext");
        lines.Add("{");
        lines.Add($"    /// <summary>Creates the {SyncNaming.EscapeXml(wiring.DbContextType)} context over its options.</summary>");
        lines.Add($"    /// <param name=\"options\">The context options, holding the provider and connection string.</param>");
        lines.Add($"    public {wiring.DbContextType}(DbContextOptions<{wiring.DbContextType}> options)");
        lines.Add("        : base(options)");
        lines.Add("    {");
        lines.Add("    }");
        lines.Add("");
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var duplicatedEntities = wiring.Entities
            .GroupBy(entity => entity.EntityType, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        var duplicatedConfigurations = wiring.Entities
            .GroupBy(entity => entity.ConfigurationType, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

        static string Qualified(HashSet<string> duplicated, string typeName, string namespaceName) =>
            duplicated.Contains(typeName) ? namespaceName + "." + typeName : typeName;

        foreach (var entity in wiring.Entities)
        {
            var setName = SyncNaming.UniqueName(Naming.PluralPascal(entity.EntityType), taken);
            var entityType = Qualified(duplicatedEntities, entity.EntityType, entity.EntityNamespace);
            lines.Add($"    /// <summary>The stored {SyncNaming.EscapeXml(Naming.Kebab(entity.EntityType))} rows.</summary>");
            lines.Add($"    public DbSet<{entityType}> {setName} => Set<{entityType}>();");
            lines.Add("");
        }

        lines.Add("    /// <inheritdoc />");
        lines.Add("    protected override void OnModelCreating(ModelBuilder modelBuilder)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(modelBuilder);");
        lines.Add("        base.OnModelCreating(modelBuilder);");

        foreach (var entity in wiring.Entities)
        {
            var configurationType = Qualified(duplicatedConfigurations, entity.ConfigurationType, entity.ConfigurationNamespace);
            lines.Add($"        modelBuilder.ApplyConfiguration(new {configurationType}());");
        }

        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, wiring.DbContextNamespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders the generated PostgreSQL EF Core fault refusal classifier as C#: a
    ///     sealed class implementing the LiteBus fault refusal classifier contract. An
    ///     EF Core concurrency fault anywhere in the exception chain answers the shared
    ///     concurrency conflict refusal, and a PostgreSQL unique violation (23505)
    ///     found in the inner chain of a database update fault answers, by constraint
    ///     name, the refusal the matching declared unique index states. Every other
    ///     fault passes through untouched, so unexpected database faults propagate.
    /// </summary>
    /// <param name="typeName">The classifier type name, such as LibraryPostgreSqlEfCoreFaultRefusalClassifier.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="uniqueConstraintRefusals">The unique constraint names and their refusal codes, in constraint name order.</param>
    /// <param name="version">The LiteSpec release version the GeneratedCode attribute names.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderPostgreSqlEfCoreFaultRefusalClassifier(
        string typeName,
        string @namespace,
        List<UniqueConstraintRefusal> uniqueConstraintRefusals,
        string version)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Messaging.Abstractions",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "System",
            "System.CodeDom.Compiler",
            "System.Collections.Generic",
        };

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(
            $"The generated fault refusal classifier for PostgreSQL with EF Core: a concurrency fault answers the\nconcurrency conflict refusal, a unique violation answers the refusal its constraint declares, and every other fault propagates.",
            ""));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"[GeneratedCode(\"LiteSpec\", \"{SyncNaming.EscapeLiteral(version)}\")]");
        lines.Add($"public sealed class {typeName} : IFaultRefusalClassifier");
        lines.Add("{");

        if (uniqueConstraintRefusals.Count == 0)
        {
            lines.Add("    private static readonly Dictionary<string, string> UniqueConstraintRefusals = new(StringComparer.OrdinalIgnoreCase);");
        }
        else
        {
            lines.Add("    private static readonly Dictionary<string, string> UniqueConstraintRefusals = new(StringComparer.OrdinalIgnoreCase)");
            lines.Add("    {");

            foreach (var uniqueConstraintRefusal in uniqueConstraintRefusals)
            {
                lines.Add($"        [\"{SyncNaming.EscapeLiteral(uniqueConstraintRefusal.ConstraintName)}\"] = \"{SyncNaming.EscapeLiteral(uniqueConstraintRefusal.Refusal)}\",");
            }

            lines.Add("    };");
        }

        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add("    public bool TryClassify(Exception exception, out Refusal refusal)");
        lines.Add("    {");
        lines.Add("        for (var current = exception; current is not null; current = current.InnerException)");
        lines.Add("        {");
        lines.Add("            if (current is DbUpdateConcurrencyException)");
        lines.Add("            {");
        lines.Add("                refusal = Refusal.Denied(");
        lines.Add("                    \"The stored record was changed by a concurrent update; reload it and retry.\",");
        lines.Add("                    \"concurrency.conflict\");");
        lines.Add("                return true;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            if (current is DbUpdateException)");
        lines.Add("            {");
        lines.Add("                for (var inner = current.InnerException; inner is not null; inner = inner.InnerException)");
        lines.Add("                {");
        lines.Add("                    if (inner is PostgresException postgres");
        lines.Add("                        && string.Equals(postgres.SqlState, \"23505\", StringComparison.Ordinal)");
        lines.Add("                        && postgres.ConstraintName is { Length: > 0 } constraint");
        lines.Add("                        && UniqueConstraintRefusals.TryGetValue(constraint, out var code))");
        lines.Add("                    {");
        lines.Add("                        refusal = Refusal.Denied(");
        lines.Add("                            $\"A conflicting record already exists for the '{constraint}' unique constraint.\",");
        lines.Add("                            code);");
        lines.Add("                        return true;");
        lines.Add("                    }");
        lines.Add("                }");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        refusal = default;");
        lines.Add("        return false;");
        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, @namespace);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Collects the generated product DbContext wiring file under the EF Core binding: one set and one configuration registration per stored aggregate and read model, written once in the product Platform persistence folder when one exists and otherwise beside the first module Persistence folder.</summary>
    /// <param name="model">The built project model holding the aggregate and read-model records.</param>
    /// <param name="target">The validated sync target carrying the closed persistence dialect.</param>
    /// <param name="files">The output list to append the generated file to.</param>
    public static void CollectDbContext(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        var persistence = PersistenceResolution.Resolve(model, target);

        if (DbContextSpecOf(model, target, persistence) is not var (path, wiring))
        {
            return;
        }

        if (files.Any(file => string.Equals(file.AbsolutePath, path, StringComparison.Ordinal)))
        {
            return;
        }

        var version = LiteSpecHome.Version is { } release ? ReleaseVersion.PackageOf(release) : "unknown";
        files.Add(new SyncPlan.SyncedFile(path, RenderDbContext(wiring, version)));
    }

    /// <summary>Collects the generated PostgreSQL EF Core fault refusal classifier file under the PostgreSQL EF Core binding: one sealed classifier beside the generated product DbContext, mapping every declared unique constraint across all modules to its refusal code. A hand-written classifier file of the same name in the emission folder suppresses the generated file.</summary>
    /// <param name="model">The built project model holding the aggregate and read-model records.</param>
    /// <param name="target">The validated sync target carrying the closed persistence dialect.</param>
    /// <param name="files">The output list to append the generated file to.</param>
    public static void CollectPostgreSqlEfCoreFaultRefusalClassifier(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        var persistence = PersistenceResolution.Resolve(model, target);

        if (!persistence.IsPostgreSql || !persistence.IsEfCore)
        {
            return;
        }

        string? firstModule = null;
        string? firstRecordId = null;
        string? root = null;

        foreach (var record in model.Records
            .Where(record => (record.Type == RecordTypes.Aggregate || record.Type == RecordTypes.ReadModel) && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var module = ModuleOf(record);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            firstModule ??= module;
            firstRecordId ??= record.Id;
            root ??= moduleNamespace.Split('.')[0];
        }

        if (root is null || firstModule is null)
        {
            return;
        }

        var typeName = root + "PostgreSqlEfCoreFaultRefusalClassifier";
        var folder = DbContextFolderOf(model, target, root, firstModule);
        var path = Path.Combine(folder, $"{typeName}.generated.cs");

        if (files.Any(file => string.Equals(file.AbsolutePath, path, StringComparison.Ordinal)))
        {
            return;
        }

        if (!SyncPlan.CurrentOptions.BypassSuppression
            && HandWrittenClassifierOf(folder, typeName) is { } suppressor)
        {
            SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                target.Kind,
                firstModule,
                firstRecordId ?? "",
                PathText.Relative(model.Config.Root, path),
                "suppressed",
                PathText.Relative(model.Config.Root, suppressor.Path),
                suppressor.Trigger,
                $"Hand-written fault refusal classifier '{typeName}' suppresses the generated classifier file."));
            return;
        }

        var version = LiteSpecHome.Version is { } release ? ReleaseVersion.PackageOf(release) : "unknown";
        files.Add(new SyncPlan.SyncedFile(
            path,
            RenderPostgreSqlEfCoreFaultRefusalClassifier(
                typeName,
                root + ".Platform.Persistence",
                UniqueConstraintRefusalsOf(model),
                version)));
    }

    /// <summary>The unique constraint refusals the records declare across every module: one entry per declared unique index stating a refusal, keyed by the database constraint name the EF Core configuration writes, first declaration winning, in constraint name order.</summary>
    /// <param name="model">The built project model holding the aggregate and read-model records.</param>
    /// <returns>The unique constraint names and refusal codes, in constraint name order.</returns>
    private static List<UniqueConstraintRefusal> UniqueConstraintRefusalsOf(ProjectModel model)
    {
        var refusals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in model.Records
            .Where(record => (record.Type == RecordTypes.Aggregate || record.Type == RecordTypes.ReadModel) && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            foreach (var index in SyncPlan.IndexesOf(record))
            {
                if (!index.Unique || index.Refusal.Length == 0)
                {
                    continue;
                }

                var databaseName = "uq_" + Naming.Snake(index.Name.Length > 0 ? index.Name : string.Join("_", index.Fields));
                refusals.TryAdd(databaseName, index.Refusal);
            }
        }

        return refusals
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new UniqueConstraintRefusal(entry.Key, entry.Value))
            .ToList();
    }

    /// <summary>The hand-written fault refusal classifier file standing in the emission folder, if one stands: a non-generated C# file named for the classifier type, unless deleted in the active adoption pass.</summary>
    /// <param name="folder">The folder holding the generated classifier file.</param>
    /// <param name="typeName">The classifier type name, such as LibraryPostgreSqlEfCoreFaultRefusalClassifier.</param>
    /// <returns>The suppressing file path and trigger, or null when no hand-written classifier stands beside the generated wiring.</returns>
    private static (string Path, string Trigger)? HandWrittenClassifierOf(string folder, string typeName)
    {
        var handWrittenPath = Path.Combine(folder, $"{typeName}.cs");

        if (File.Exists(handWrittenPath) && !SyncPlan.IsDeletedPath(handWrittenPath))
        {
            return (handWrittenPath, "file-name");
        }

        return null;
    }

    /// <summary>Resolves the output path and wiring of the canonical sealed product DbContext, or null outside the EF Core binding, without stored entities, or when a hand-written product DbContext already stands under the Platform or Hosts folder.</summary>
    /// <param name="model">The built project model holding the aggregate and read-model records.</param>
    /// <param name="target">The validated sync target carrying the closed persistence dialect.</param>
    /// <param name="persistence">The resolved closed persistence binding.</param>
    /// <returns>The absolute file path and DbContext wiring, or null.</returns>
    private static (string AbsolutePath, DbContextWiring Wiring)? DbContextSpecOf(ProjectModel model, SyncTarget target, PersistenceResolution persistence)
    {
        if (!persistence.IsEfCore)
        {
            return null;
        }
        var entities = new List<DbContextEntity>();
        string? firstRecordId = null;

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is not null)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module!;
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var pascal = SyncNaming.ModulePascal(name);
            var plural = Naming.PluralPascal(name);
            firstRecordId ??= record.Id;
            entities.Add(new DbContextEntity(
                module,
                pascal,
                moduleNamespace + ".Domain." + plural,
                pascal + "Configuration",
                moduleNamespace + ".Infrastructure.Persistence." + plural));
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
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var pascal = SyncNaming.ModulePascal(name);
            var plural = Naming.PluralPascal(name);
            var (_, readModelNamespace, _, _) = SyncPlan.ReadModelHomeOf(model, target, module, name);
            firstRecordId ??= record.Id;
            entities.Add(new DbContextEntity(
                module,
                pascal,
                readModelNamespace,
                pascal + "Configuration",
                moduleNamespace + ".Infrastructure.Persistence.ReadModelMappings." + plural));
        }

        if (entities.Count == 0)
        {
            return null;
        }

        var ordered = entities
            .OrderBy(entity => entity.Module, StringComparer.Ordinal)
            .ThenBy(entity => entity.EntityType, StringComparer.Ordinal)
            .ThenBy(entity => entity.EntityNamespace, StringComparer.Ordinal)
            .ToList();
        var root = ordered[0].EntityNamespace.Split('.')[0];
        var folder = DbContextFolderOf(model, target, root, ordered[0].Module);
        var typeName = root + "DbContext";
        var path = Path.Combine(folder, $"{typeName}.generated.cs");

        if (HandWrittenProductDbContextOf(model.Config.Root, root, typeName) is { } suppressor)
        {
            if (IsPlatformInfrastructureDbContext(suppressor.Path))
            {
                return null;
            }

            if (!SyncPlan.CurrentOptions.BypassSuppression)
            {
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    target.Kind,
                    ordered[0].Module,
                    firstRecordId ?? "",
                    PathText.Relative(model.Config.Root, path),
                    "suppressed",
                    PathText.Relative(model.Config.Root, suppressor.Path),
                    suppressor.Trigger,
                    $"Hand-written product DbContext '{typeName}' suppresses the generated DbContext file."));
                return null;
            }
        }
        var wiring = new DbContextWiring(typeName, root + ".Platform.Persistence", ordered);

        return (path, wiring);
    }

    /// <summary>
    ///     Resolves the folder of the generated product DbContext: the product Platform
    ///     persistence folder when one exists on disk, either under the configured
    ///     Platform root or under <c>apps/api/src</c>, and otherwise the Infrastructure
    ///     Persistence folder of the first stored-entity module, where the generated
    ///     DbContext stood before the Platform folder preference.
    /// </summary>
    /// <param name="model">The built project model holding the consumer configuration.</param>
    /// <param name="target">The validated sync target resolving the first module folder.</param>
    /// <param name="root">The product root namespace stem, such as Library.</param>
    /// <param name="firstModule">The kebab-case module of the first stored entity.</param>
    /// <returns>The absolute DbContext folder.</returns>
    private static string DbContextFolderOf(ProjectModel model, SyncTarget target, string root, string firstModule)
    {
        var candidates = new List<string>();

        if (model.Config.PlatformRoot is { Length: > 0 } platformRoot)
        {
            candidates.Add(Path.Combine(platformRoot, "Persistence"));
        }

        if (model.Config.Root is { Length: > 0 } consumerRoot)
        {
            candidates.Add(Path.Combine(consumerRoot, "apps", "api", "src", root + ".Platform", "Persistence"));
            candidates.Add(Path.Combine(consumerRoot, "apps", "api", "src", "Platform", "Persistence"));
        }

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(
            SyncPlan.ResolveDotnetFolder(model.Config.Root, target, firstModule),
            "Infrastructure",
            "Persistence");
    }

    /// <summary>Whether one hand-written product DbContext is a Platform infrastructure context implementing the host's outbox or read-context contracts (<c>IOutboxDbContext</c> or <c>IReadDbContext</c>), which owns modular <c>Action&lt;ModelBuilder&gt;</c> registration rather than suppressing a standalone generated DbContext.</summary>
    /// <param name="filePath">The absolute path of the hand-written DbContext file.</param>
    /// <returns>True when the file declares a Platform infrastructure DbContext.</returns>
    private static bool IsPlatformInfrastructureDbContext(string filePath)
    {
        try
        {
            var text = File.ReadAllText(filePath);
            return text.Contains("IOutboxDbContext", StringComparison.Ordinal)
                || text.Contains("IReadDbContext", StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The hand-written product DbContext suppressor standing under the Platform or Hosts folder, if one stands: a non-generated C# file named for the context type, or a non-generated C# file declaring the context class. Generated files from an earlier sync are the standard itself, not an override, and files deleted in the active adoption pass never suppress.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="productRoot">The product root namespace stem, such as Library.</param>
    /// <param name="typeName">The product DbContext type name, such as LibraryDbContext.</param>
    /// <returns>The suppressing file path and trigger, or null when no hand-written product DbContext stands beside the generated wiring.</returns>
    private static (string Path, string Trigger)? HandWrittenProductDbContextOf(string root, string productRoot, string typeName)
    {
        var probeFolders = new[]
        {
            Path.Combine(root, "apps", "api", "src", $"{productRoot}.Platform"),
            Path.Combine(root, "apps", "api", "src", "Hosts"),
        };
        var fileName = $"{typeName}.cs";

        foreach (var probeFolder in probeFolders)
        {
            if (!Directory.Exists(probeFolder))
            {
                continue;
            }

            string[] files;

            try
            {
                files = Directory.GetFiles(probeFolder, "*.cs", SearchOption.AllDirectories);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files.OrderBy(candidate => candidate, StringComparer.Ordinal))
            {
                var candidateName = Path.GetFileName(file);

                if (candidateName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                if (string.Equals(candidateName, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    return (file, "file-name");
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

                if (text.StartsWith(SyncNaming.HeaderLine, StringComparison.Ordinal))
                {
                    continue;
                }

                var treeRoot = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(text).GetRoot();

                foreach (var declaration in treeRoot.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>())
                {
                    if (declaration.Parent is Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    if (string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal))
                    {
                        return (file, "non-partial-type");
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Rewrites the using block of one rendered file in place, keeping only the namespaces <see cref="SyncNaming.TrimUsings" /> retains for the rendered body beyond the using block.</summary>
    /// <param name="lines">The rendered file lines, opening with the unified file header.</param>
    /// <param name="currentNamespace">The namespace the file declares.</param>
    private static void TrimRenderedUsings(List<string> lines, string currentNamespace)
    {
        const int headerLineCount = 4;

        if (lines.Count <= headerLineCount)
        {
            return;
        }

        var candidates = new List<string>();
        var index = headerLineCount;

        while (index < lines.Count
            && lines[index].StartsWith("using ", StringComparison.Ordinal)
            && lines[index].EndsWith(';'))
        {
            candidates.Add(lines[index]["using ".Length..^1].Trim());
            index++;
        }

        if (candidates.Count == 0)
        {
            return;
        }

        var restStart = index;

        if (restStart < lines.Count && lines[restStart].Length == 0)
        {
            restStart++;
        }

        var body = string.Join("\n", lines.Skip(restStart));
        var trimmed = SyncNaming.TrimUsings(candidates, body, currentNamespace).ToList();
        lines.RemoveRange(headerLineCount, restStart - headerLineCount);

        for (var position = 0; position < trimmed.Count; position++)
        {
            lines.Insert(headerLineCount + position, $"using {trimmed[position]};");
        }

        if (trimmed.Count > 0)
        {
            lines.Insert(headerLineCount + trimmed.Count, "");
        }
    }

    /// <summary>The kebab-case module determining one standalone registry record file: the stated module, else the namespace segment before its Infrastructure segment, else its second segment, else its first segment.</summary>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="module">The stated module, or null.</param>
    /// <returns>The module name in kebab-case.</returns>
    private static string ModuleOfNamespace(string @namespace, string? module)
    {
        if (module is { Length: > 0 })
        {
            return module;
        }

        var segments = @namespace.Split('.');
        var infrastructure = Array.IndexOf(segments, "Infrastructure");

        if (infrastructure > 0)
        {
            return segments[infrastructure - 1];
        }

        return segments.Length > 1 ? segments[1] : segments[0];
    }

    /// <summary>Adds one stored-type list property of the registry: its summary and its literal entries in declaration order.</summary>
    /// <param name="lines">The output lines to append the property to.</param>
    /// <param name="property">The property name.</param>
    /// <param name="summary">The property summary text.</param>
    /// <param name="types">The stored types to list.</param>
    private static void AddStoredTypes(List<string> lines, string property, string summary, IReadOnlyList<StoredType> types)
    {
        lines.Add("");
        lines.Add($"    /// <summary>{summary}</summary>");
        lines.Add($"    public static IReadOnlyList<StoredType> {property} {{ get; }} =");

        if (types.Count == 0)
        {
            lines.Add("    [];");
            return;
        }

        lines.Add("    [");

        foreach (var type in types)
        {
            lines.Add($"        new(\"{SyncNaming.EscapeLiteral(type.Name)}\", \"{SyncNaming.EscapeLiteral(type.NamespaceName)}\"),");
        }

        lines.Add("    ];");
    }

    /// <summary>Adds one hierarchy list property of the registry: its summary and its literal hierarchies with their cases.</summary>
    /// <param name="lines">The output lines to append the property to.</param>
    /// <param name="property">The property name.</param>
    /// <param name="summary">The property summary text.</param>
    /// <param name="hierarchies">The hierarchies to list.</param>
    private static void AddHierarchies(List<string> lines, string property, string summary, IReadOnlyList<Hierarchy> hierarchies)
    {
        lines.Add("");
        lines.Add($"    /// <summary>{summary}</summary>");
        lines.Add($"    public static IReadOnlyList<Hierarchy> {property} {{ get; }} =");

        if (hierarchies.Count == 0)
        {
            lines.Add("    [];");
            return;
        }

        lines.Add("    [");

        foreach (var hierarchy in hierarchies)
        {
            if (hierarchy.Cases.Count == 0)
            {
                lines.Add($"        new(\"{SyncNaming.EscapeLiteral(hierarchy.BaseType)}\", \"{SyncNaming.EscapeLiteral(hierarchy.NamespaceName)}\", []),");
                continue;
            }

            lines.Add($"        new(\"{SyncNaming.EscapeLiteral(hierarchy.BaseType)}\", \"{SyncNaming.EscapeLiteral(hierarchy.NamespaceName)}\",");
            lines.Add("        [");

            foreach (var hierarchyCase in hierarchy.Cases)
            {
                lines.Add($"            new HierarchyCase(\"{SyncNaming.EscapeLiteral(hierarchyCase.TypeName)}\", \"{SyncNaming.EscapeLiteral(hierarchyCase.Discriminator)}\"),");
            }

            lines.Add("        ]),");
        }

        lines.Add("    ];");
    }

    /// <summary>Collects one generated persistence registry file per module whose aggregates determine stored types, beside its standalone stored-type and hierarchy record files, which the registry properties always reference, and beside the separate generated store JSON configuration file when the module hierarchies declare cases and the configuration is emitted.</summary>
    /// <param name="model">The built project model holding the aggregate records.</param>
    /// <param name="target">The validated persistence-registry sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    public static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        var version = LiteSpecHome.Version is { } release ? ReleaseVersion.PackageOf(release) : "unknown";
        var aggregates = model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();

        var typedIdSegment = SyncPlan.TypedIdSegmentOf(SyncPlan.TypedIdsPlacementOf(model, target));
        var persistence = PersistenceResolution.Resolve(model, target);
        var isMarten = persistence.IsMarten;

        foreach (var group in aggregates
            .GroupBy(record => ModuleOf(record), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var module = group.Key;

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }
            var entries = group;
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var registry = RegistryOf(module, entries, moduleNamespace, typedIdSegment, model, target);

            if (registry.TypedIds.Count == 0
                && registry.ValueWrappers.Count == 0
                && registry.ClosedSets.Count == 0
                && registry.StateHierarchies.Count == 0)
            {
                continue;
            }

            var persistenceFolder = Path.Combine(
                SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module),
                "Infrastructure",
                "Persistence");

            var emitStoreJson = ShouldEmitStoreJsonConfiguration(model, isMarten, persistenceFolder, registry.ModulePascal, moduleNamespace);

            if (!emitStoreJson
                && !isMarten
                && !SyncPlan.CurrentOptions.BypassSuppression
                && StoreJsonSuppressorOf(persistenceFolder, registry.ModulePascal) is { } storeJsonSuppressor)
            {
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    target.Kind,
                    module,
                    entries.FirstOrDefault()?.Id ?? "",
                    PathText.Relative(model.Config.Root, Path.Combine(persistenceFolder, $"{registry.ModulePascal}StoreJsonConfiguration.generated.cs")),
                    "suppressed",
                    PathText.Relative(model.Config.Root, storeJsonSuppressor.Path),
                    storeJsonSuppressor.Trigger,
                    $"Hand-written store configuration suppresses the generated '{registry.ModulePascal}StoreJsonConfiguration' file."));
            }

            var persistenceNamespace = moduleNamespace + ".Infrastructure.Persistence";

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(persistenceFolder, $"{registry.ModulePascal}PersistenceRegistry.generated.cs"),
                RenderDotnet(registry, persistenceNamespace, version)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(persistenceFolder, "StoredType.generated.cs"),
                RenderStoredTypeDotnet(persistenceNamespace, version, module)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(persistenceFolder, "HierarchyCase.generated.cs"),
                RenderHierarchyCaseDotnet(persistenceNamespace, version, module)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(persistenceFolder, "Hierarchy.generated.cs"),
                RenderHierarchyDotnet(persistenceNamespace, version, module)));

            if (emitStoreJson
                && RenderStoreJsonConfigurationDotnet(registry, persistenceNamespace, version) is { } storeJsonConfiguration)
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(persistenceFolder, $"{registry.ModulePascal}StoreJsonConfiguration.generated.cs"),
                    storeJsonConfiguration));
            }
        }

        CollectDbContext(model, target, files);
        CollectPostgreSqlEfCoreFaultRefusalClassifier(model, target, files);
    }

    /// <summary>Whether the executable store JSON configuration class is emitted in its own file beside one module registry: never under the marten persistence dialect, never when a hand-written store configuration file or a hand-written store JSON configuration file for the module already owns the type, and never when a Platform project stands in the consumer without declaring the <c>IStoreJsonConfiguration</c> interface it implements. A hand-written suppressor does not suppress the registry file itself, and suppression is bypassed under a suppression-bypassing build.</summary>
    /// <param name="model">The built project model holding the aggregate records and the consumer configuration.</param>
    /// <param name="isMarten">Whether the resolved persistence dialect is marten.</param>
    /// <param name="persistenceFolder">The module Infrastructure Persistence folder holding a hand-written store configuration when one exists.</param>
    /// <param name="modulePascal">The module name in PascalCase, naming the hand-written store configuration file.</param>
    /// <param name="moduleNamespace">The namespace of the module, whose first segment names the Platform project folder.</param>
    /// <returns>True when the store JSON configuration class is emitted beside the registry.</returns>
    private static bool ShouldEmitStoreJsonConfiguration(ProjectModel model, bool isMarten, string persistenceFolder, string modulePascal, string moduleNamespace)
    {
        if (isMarten)
        {
            return false;
        }

        if (!SyncPlan.CurrentOptions.BypassSuppression
            && StoreJsonSuppressorOf(persistenceFolder, modulePascal) is not null)
        {
            return false;
        }

        return !HasPlatformProject(model, moduleNamespace)
            || PlatformTypeLocator.InspectTypeMember(model, "IStoreJsonConfiguration", "Configure").FoundType;
    }

    /// <summary>The hand-written file suppressing the executable store JSON configuration of one module, if one stands: the hand-written store configuration file, or the hand-written store JSON configuration file, each unless deleted in the active adoption pass.</summary>
    /// <param name="persistenceFolder">The module Infrastructure Persistence folder holding a hand-written store configuration when one exists.</param>
    /// <param name="modulePascal">The module name in PascalCase, naming the hand-written store configuration files.</param>
    /// <returns>The suppressing file path and trigger, or null when no hand-written file owns the store configuration.</returns>
    private static (string Path, string Trigger)? StoreJsonSuppressorOf(string persistenceFolder, string modulePascal)
    {
        var storeConfigurationPath = Path.Combine(persistenceFolder, $"{modulePascal}StoreConfiguration.cs");

        if (File.Exists(storeConfigurationPath) && !SyncPlan.IsDeletedPath(storeConfigurationPath))
        {
            return (storeConfigurationPath, "non-partial-type");
        }

        var handWrittenPath = Path.Combine(persistenceFolder, $"{modulePascal}StoreJsonConfiguration.cs");

        if (File.Exists(handWrittenPath) && !SyncPlan.IsDeletedPath(handWrittenPath))
        {
            return (handWrittenPath, "file-name");
        }

        return null;
    }

    /// <summary>Whether a Platform project stands in the consumer: the configured Platform root exists on disk, a Platform folder for the product stands under <c>apps/api/src</c>, any <c>*.Platform</c> folder stands under <c>apps/api/src</c>, or a loaded source tree sits under a Platform folder.</summary>
    /// <param name="model">The built project model holding the consumer configuration and the loaded source trees.</param>
    /// <param name="moduleNamespace">The namespace of the module, whose first segment names the Platform project folder.</param>
    /// <returns>True when a Platform project stands in the consumer.</returns>
    internal static bool HasPlatformProject(ProjectModel model, string moduleNamespace)
    {
        if (model.Config.PlatformRoot is { Length: > 0 } platformRoot && Directory.Exists(platformRoot))
        {
            return true;
        }

        foreach (var file in model.SourceTrees.Keys)
        {
            var segments = file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (segments.Any(segment => string.Equals(segment, "Platform", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        if (model.Config.Root is not { Length: > 0 } root)
        {
            return false;
        }

        var apiSrc = Path.Combine(root, "apps", "api", "src");
        var product = moduleNamespace.Split('.')[0];

        if (Directory.Exists(Path.Combine(apiSrc, product + ".Platform"))
            || Directory.Exists(Path.Combine(apiSrc, "Platform")))
        {
            return true;
        }

        try
        {
            return Directory.Exists(apiSrc)
                && Directory.EnumerateDirectories(apiSrc, "*.Platform").Any();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The registry of one module: each aggregate typed identifier, each value part, closed-set part and states part, and each aggregate States hierarchy, in record order.</summary>
    /// <param name="module">The module name in kebab-case.</param>
    /// <param name="aggregates">The aggregate records of the module, in identifier order.</param>
    /// <param name="moduleNamespace">The namespace of the module.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="target">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The module registry.</returns>
    private static Registry RegistryOf(string module, IEnumerable<Record> aggregates, string moduleNamespace, string typedIdSegment = "Domain", ProjectModel? model = null, SyncTarget? target = null)
    {
        var typedIds = new List<StoredType>();
        var wrappers = new List<StoredType>();
        var closedSets = new List<Hierarchy>();
        var stateHierarchies = new List<Hierarchy>();
        var ownerBase = moduleNamespace;

        if (ownerBase.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            ownerBase = ownerBase[..^".Contracts".Length];
        }
        else if (ownerBase.EndsWith(".Domain", StringComparison.Ordinal))
        {
            ownerBase = ownerBase[..^".Domain".Length];
        }

        foreach (var record in aggregates)
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);
            var plural = Naming.PluralPascal(name);
            var domainNamespace = moduleNamespace + ".Domain." + plural;
            var idName = pascal + "Id";
            var idNamespace = model is not null
                && PlatformTypeLocator.ResolveKernelTypeNamespace(model, idName) is { Length: > 0 } kernelNamespace
                    ? kernelNamespace
                    : model is not null && target is not null
                        ? SyncPlan.TypedIdNamespaceOf(model, target, module, name)
                        : ownerBase + "." + typedIdSegment + "." + plural + ".Identifiers";

            typedIds.Add(new StoredType(idName, idNamespace));

            foreach (var part in record.Objects(RecordFields.Parts))
            {
                AddPart(part, domainNamespace, wrappers, closedSets, stateHierarchies);
            }

            if (StateHierarchyOf(record, pascal, domainNamespace + ".States") is { } hierarchy)
            {
                stateHierarchies.Add(hierarchy);
            }
        }

        return new Registry(module, SyncNaming.ModulePascal(module), typedIds, wrappers, closedSets, stateHierarchies);
    }

    /// <summary>Adds one aggregate part to its registry list: a choices part as a closed-set hierarchy, a states part as a States hierarchy, and any other value part as a single-value wrapper.</summary>
    /// <param name="part">The part entry object.</param>
    /// <param name="domainNamespace">The Domain namespace of the aggregate holding the part.</param>
    /// <param name="wrappers">The value wrapper list to append to.</param>
    /// <param name="closedSets">The closed-set hierarchy list to append to.</param>
    /// <param name="stateHierarchies">The States hierarchy list to append to.</param>
    private static void AddPart(
        JsonElement part,
        string domainNamespace,
        List<StoredType> wrappers,
        List<Hierarchy> closedSets,
        List<Hierarchy> stateHierarchies)
    {
        if (SyncPlan.EntryText(part, RecordFields.Name) is not { Length: > 0 } written)
        {
            return;
        }

        var pascal = Naming.Pascal(written);
        var valuesNamespace = domainNamespace + ".Values";
        var choices = SyncPlan.EntryStrings(part, "choices");

        if (choices.Count > 0)
        {
            var cases = choices
                .Select(choice => new HierarchyCase(pascal + SyncNaming.SanitizeConstName(choice), choice))
                .ToList();
            closedSets.Add(new Hierarchy(pascal, valuesNamespace, cases));
            return;
        }

        if (StateNamesOf(part) is { Count: > 0 } stateNames)
        {
            stateHierarchies.Add(StateHierarchy(pascal, valuesNamespace, stateNames));
            return;
        }

        if (!SyncPlan.EntryFlag(part, RecordFields.Identity))
        {
            wrappers.Add(new StoredType(pascal, valuesNamespace));
        }
    }

    /// <summary>The States hierarchy of one aggregate record, or null when the record declares no states.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="statesNamespace">The States namespace of the aggregate.</param>
    /// <returns>The hierarchy, or null.</returns>
    private static Hierarchy? StateHierarchyOf(Record record, string pascal, string statesNamespace)
    {
        var names = record.Objects(RecordFields.States)
            .Select(entry => SyncPlan.EntryText(entry, RecordFields.Name))
            .Where(name => name.Length > 0)
            .ToList();

        return names.Count == 0 ? null : StateHierarchy(pascal, statesNamespace, names);
    }

    /// <summary>One States hierarchy: the abstract state base with one sealed case and one stable code discriminator per state, in code order.</summary>
    /// <param name="pascal">The owner name in PascalCase.</param>
    /// <param name="namespaceName">The namespace the hierarchy lives in.</param>
    /// <param name="stateNames">The state names as written.</param>
    /// <returns>The hierarchy.</returns>
    private static Hierarchy StateHierarchy(string pascal, string namespaceName, IReadOnlyList<string> stateNames)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var cases = new List<HierarchyCase>();

        foreach (var state in stateNames
            .Where(name => name.Trim().Length > 0)
            .OrderBy(name => Naming.Kebab(name), StringComparer.Ordinal)
            .ThenBy(name => name, StringComparer.Ordinal))
        {
            if (taken.Add(Naming.Kebab(state)))
            {
                cases.Add(new HierarchyCase(
                    SyncNaming.AppendSuffixOnce(
                        SyncNaming.JoinPascalNames(pascal, SyncNaming.SanitizeConstName(state)),
                        "State"),
                    Naming.Kebab(state)));
            }
        }

        return new Hierarchy(SyncNaming.AppendSuffixOnce(pascal, "State"), namespaceName, cases);
    }

    /// <summary>The state names a part entry declares, or null when it declares none.</summary>
    /// <param name="part">The part entry object.</param>
    /// <returns>The state names in declaration order, or null.</returns>
    private static List<string>? StateNamesOf(JsonElement part)
    {
        if (part.ValueKind != JsonValueKind.Object
            || !part.TryGetProperty(RecordFields.States, out var states)
            || states.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var names = states.EnumerateArray()
            .Where(entry => entry.ValueKind == JsonValueKind.Object)
            .Select(entry => SyncPlan.EntryText(entry, RecordFields.Name))
            .Where(name => name.Length > 0)
            .ToList();

        return names.Count > 0 ? names : null;
    }

    /// <summary>The module name of one aggregate record: its declared module, else its identifier home segment.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <returns>The module name in kebab-case.</returns>
    private static string ModuleOf(Record record)
    {
        if (record.Module is { Length: > 0 } module)
        {
            return module;
        }

        return Identifiers.TrySplit(record.Id, out _, out var home, out var name)
            && home is { Length: > 0 }
                ? home
                : name;
    }
}

/// <summary>The persistence registry part of the sync plan: collects one generated registry file per module.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated module persistence registry files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectPersistenceRegistry(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        PersistenceRegistryRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
