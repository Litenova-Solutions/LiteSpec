using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the scope-ownership lookup and the delete-by-organizer eraser of every
///     tenant-scoped aggregate the records declare. Part A emits one
///     <c>{Prefix}{Aggregate}ScopeOwner.generated.cs</c> per tenant-scoped aggregate: a
///     sealed class over <c>IReadDbContext</c> with tracking disabled (EF Core) or over
///     <c>IQuerySession</c> (Marten) that finds the owning tenant of one aggregate by its
///     identity, so modules no longer hand-write a scope lookup per aggregate. Part B
///     emits one <c>{Prefix}{Module}OrganizerDataEraser.generated.cs</c> per module with
///     tenant-scoped aggregates: under EF Core it invokes <c>EraseWorkspaceAsync</c> on
///     each mapped tenant-scoped aggregate of the module, so modules no longer hand-write
///     a delete-by-organizer eraser. When the consumer platform declares
///     <c>IScopeOwnerLookup</c> or <c>IOrganizerDataEraser</c>, the generated classes
///     implement them; otherwise they stand alone with the same member shapes.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
#pragma warning disable SA1600, SA1611, SA1615, SA1618
internal static class ScopeOwnerAndEraserRenderer
{
    /// <summary>One file the renderer emits: its absolute path and its expected text.</summary>
    /// <param name="AbsolutePath">The absolute file path.</param>
    /// <param name="Content">The expected file text with LF line endings.</param>
    public sealed record GeneratedFile(string AbsolutePath, string Content)
    {
        /// <summary>Gets the simple file name of the emitted file.</summary>
        public string FileName => Path.GetFileName(AbsolutePath);
    }

    /// <summary>One tenant-scoped aggregate resolved for scope ownership and erasure.</summary>
    /// <param name="RecordId">The aggregate record identifier.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="Pascal">The aggregate name in PascalCase.</param>
    /// <param name="Plural">The aggregate folder segment in PascalCase plural.</param>
    /// <param name="TenantProperty">The PascalCase tenant property name.</param>
    /// <param name="TenantTypeName">The tenant property type name the lookup returns.</param>
    /// <param name="TenantUnwrap">The expression suffix unwrapping a typed tenant identifier to its value, or an empty string.</param>
    /// <param name="TenantGuidExpression">The candidate expression yielding the tenant as a <see cref="Guid" />.</param>
    private sealed record TenantScopedAggregate(
        string RecordId,
        string Module,
        string Pascal,
        string Plural,
        string TenantProperty,
        string TenantTypeName,
        string TenantUnwrap,
        string TenantGuidExpression);

    /// <summary>Renders every scope-owner and organizer-eraser file the tenant-scoped aggregates of the target module determine, in aggregate then module order.</summary>
    /// <param name="model">The built project model holding the aggregate records.</param>
    /// <param name="target">The validated sync target.</param>
    /// <returns>The generated scope-owner and eraser files.</returns>
    public static IReadOnlyList<GeneratedFile> Render(ProjectModel model, SyncTarget target)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(target);

        var persistence = PersistenceResolution.Resolve(model, target);
        var prefix = persistence.IsEfCore ? "EfCore" : "Marten";
        var productNamespace = SyncPlan.DeriveProductNamespace(model.Config);
        var (dbContextType, dbContextNamespace) = PlatformTypeLocator.ResolveProductDbContext(model, productNamespace);
        var readContextNamespace = "";
        var useQueryMethod = false;

        if (persistence.IsEfCore)
        {
            (readContextNamespace, useQueryMethod, _, _, _) = PlatformTypeLocator.InspectReadDbContext(
                model,
                productNamespace + ".Platform.Persistence");
        }
        var scopeLookupNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, "IScopeOwnerLookup");
        var eraserNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, "IOrganizerDataEraser");

        var aggregates = new List<TenantScopedAggregate>();

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Aggregate && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var splitModule, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module
                ?? RecordPlacement.ModuleOf(record.File, model.Config)
                ?? splitModule;

            if (module is null || !SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(record.Id))
            {
                continue;
            }

            var resolved = ResolveTenantScopedAggregate(model, record, module, SyncNaming.ModulePascal(name), Naming.PluralPascal(name));

            if (resolved is not null)
            {
                aggregates.Add(resolved);
            }
        }

        var files = new List<GeneratedFile>();

        foreach (var aggregate in aggregates)
        {
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, aggregate.Module);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, aggregate.Module);
            var folder = Path.Combine(moduleFolder, "Infrastructure", "Persistence", aggregate.Plural);
            var className = prefix + aggregate.Pascal + "ScopeOwner";
            var path = Path.Combine(folder, className + ".generated.cs");

            if (HasHandWrittenNamesake(folder, className))
            {
                continue;
            }

            var idNamespace = SyncPlan.TypedIdNamespaceOf(model, target, aggregate.Module, Naming.Kebab(aggregate.Pascal))
                ?? PlatformTypeLocator.ResolveAnyTypeNamespace(model, aggregate.Pascal + "Id")
                ?? moduleNamespace + ".Domain." + aggregate.Plural + ".Identifiers";
            var tenantTypeNamespace = aggregate.TenantTypeName is not ("Guid" or "string")
                ? PlatformTypeLocator.ResolveAnyTypeNamespace(model, aggregate.TenantTypeName)
                : null;
            files.Add(new GeneratedFile(
                path,
                RenderScopeOwner(
                    aggregate,
                    prefix,
                    persistence.IsEfCore,
                    moduleNamespace,
                    idNamespace,
                    tenantTypeNamespace,
                    readContextNamespace,
                    useQueryMethod,
                    scopeLookupNamespace)));
        }

        foreach (var group in aggregates.GroupBy(aggregate => aggregate.Module, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var module = group.Key;
            var modulePascal = SyncNaming.ModulePascal(module);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var folder = Path.Combine(moduleFolder, "Infrastructure", "Persistence");
            var className = prefix + modulePascal + "OrganizerDataEraser";
            var path = Path.Combine(folder, className + ".generated.cs");

            if (HasHandWrittenNamesake(folder, className))
            {
                continue;
            }

            files.Add(new GeneratedFile(
                path,
                RenderEraser(
                    module,
                    modulePascal,
                    group.OrderBy(aggregate => aggregate.RecordId, StringComparer.Ordinal).ToList(),
                    prefix,
                    persistence.IsEfCore,
                    moduleNamespace,
                    dbContextType,
                    dbContextNamespace,
                    productNamespace,
                    eraserNamespace)));
        }

        return files;
    }

    /// <summary>Collects the generated scope-owner and eraser files into the sync plan file list.</summary>
    /// <param name="model">The built project model holding the aggregate records.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list; the render reports none because an aggregate without a mapped tenant property emits no file.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(errors);

        foreach (var file in Render(model, target))
        {
            files.Add(new SyncPlan.SyncedFile(file.AbsolutePath, file.Content));
        }
    }

    /// <summary>Resolves one aggregate record to its tenant-scoped form when it declares a mapped tenant property, or null when it is not tenant-scoped.</summary>
    /// <param name="model">The built project model holding the tenancy configuration.</param>
    /// <param name="record">The aggregate record.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="plural">The aggregate folder segment in PascalCase plural.</param>
    /// <returns>The resolved tenant-scoped aggregate, or null.</returns>
    private static TenantScopedAggregate? ResolveTenantScopedAggregate(
        ProjectModel model,
        Record record,
        string module,
        string pascal,
        string plural)
    {
        var fields = DeclaredFieldsOf(record);
        var declaredNames = fields.Select(field => field.Name).ToHashSet(StringComparer.Ordinal);
        string? tenantProperty = null;

        if (SyncNaming.TenantIdentifierNameOf(model.Config.TenancyTenantTerm) is { } configuredTenant
            && declaredNames.Contains(configuredTenant))
        {
            tenantProperty = configuredTenant;
        }

        tenantProperty ??= declaredNames.Contains("TenantId") ? "TenantId" : null;

        if (tenantProperty is null)
        {
            foreach (var field in fields)
            {
                var lower = field.RawName.ToLowerInvariant();

                if (field.Name.EndsWith("Id", StringComparison.Ordinal)
                    && (lower.Contains("tenant", StringComparison.Ordinal)
                        || lower.Contains("organizer", StringComparison.Ordinal)
                        || lower.Contains("organiser", StringComparison.Ordinal)
                        || lower.Contains("workspace", StringComparison.Ordinal)))
                {
                    tenantProperty = field.Name;
                    break;
                }
            }
        }

        if (tenantProperty is null)
        {
            foreach (var index in SyncPlan.IndexesOf(record).Where(index => index.TenantScoped))
            {
                var candidate = index.Fields.Select(SyncNaming.Pascal).FirstOrDefault(declaredNames.Contains);

                if (candidate is not null)
                {
                    tenantProperty = candidate;
                    break;
                }
            }
        }

        if (tenantProperty is null)
        {
            return null;
        }

        var indexes = SyncPlan.IndexesOf(record);
        var mapped = new HashSet<string>(StringComparer.Ordinal) { "Id", "State", "TenantId" };

        foreach (var index in indexes)
        {
            foreach (var field in index.Fields)
            {
                mapped.Add(SyncNaming.Pascal(field));
            }
        }

        if (!mapped.Contains(tenantProperty))
        {
            return null;
        }

        var tenantField = fields.First(field => field.Name == tenantProperty);
        var (tenantTypeName, tenantUnwrap) = TenantTypeOf(tenantField);
        var guidExpression = string.Equals(tenantTypeName, "Guid", StringComparison.Ordinal)
            ? "candidate." + tenantProperty
            : tenantUnwrap.Length > 0
                ? "candidate." + tenantProperty + tenantUnwrap
                : "Guid.Parse(candidate." + tenantProperty + ")";

        return new TenantScopedAggregate(
            record.Id,
            module,
            pascal,
            plural,
            tenantProperty,
            tenantTypeName,
            tenantUnwrap,
            guidExpression);
    }

    /// <summary>One declared aggregate field reduced to the names tenant resolution reads.</summary>
    /// <param name="RawName">The field name as written in the record.</param>
    /// <param name="Name">The PascalCase property name.</param>
    /// <param name="Type">The field type as written in the record.</param>
    /// <param name="Identifies">The identifies value the record states, or null.</param>
    private sealed record DeclaredField(string RawName, string Name, string Type, string? Identifies);

    /// <summary>The declared fields of one aggregate record in declaration order, from its parts, fields, and data entries.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <returns>The declared fields.</returns>
    private static List<DeclaredField> DeclaredFieldsOf(Record record)
    {
        var fields = new List<DeclaredField>();

        foreach (var fieldName in new[] { RecordFields.Parts, RecordFields.Fields, "data" })
        {
            foreach (var entry in record.Objects(fieldName))
            {
                var name = SyncPlan.EntryText(entry, RecordFields.Name);

                if (name.Length > 0)
                {
                    fields.Add(new DeclaredField(
                        name,
                        SyncNaming.Pascal(name),
                        SyncPlan.EntryText(entry, RecordFields.Type),
                        SyncPlan.EntryText(entry, RecordFields.Identifies) is { Length: > 0 } identifies ? identifies : null));
                }
            }
        }

        return fields;
    }

    /// <summary>Maps one tenant field to its property type name and the suffix unwrapping a typed identifier to its GUID value.</summary>
    /// <param name="field">The declared tenant field.</param>
    /// <returns>The tenant type name and unwrap suffix.</returns>
    private static (string TypeName, string Unwrap) TenantTypeOf(DeclaredField field)
    {
        if (string.Equals(field.Type, "id", StringComparison.OrdinalIgnoreCase))
        {
            if (field.Identifies is not null)
            {
                var typeName = ScaffoldNaming.IdType(field.Identifies);
                return (typeName, string.Equals(typeName, "Guid", StringComparison.Ordinal) ? "" : ".Value");
            }

            return ("Guid", "");
        }

        if (string.Equals(field.Type, "text", StringComparison.OrdinalIgnoreCase))
        {
            return ("string", "");
        }

        return ("Guid", "");
    }

    /// <summary>Renders one <c>{Prefix}{Aggregate}ScopeOwner</c> class finding the owning tenant of one aggregate by identity.</summary>
    /// <param name="aggregate">The resolved tenant-scoped aggregate.</param>
    /// <param name="prefix">The persistence class prefix (<c>EfCore</c> or <c>Marten</c>).</param>
    /// <param name="useEfCore">Whether the lookup queries EF Core instead of Marten.</param>
    /// <param name="moduleNamespace">The namespace of the owning module.</param>
    /// <param name="idNamespace">The namespace declaring the aggregate identifier.</param>
    /// <param name="tenantTypeNamespace">Optional namespace declaring the typed tenant identifier, or null for primitive tenant types.</param>
    /// <param name="readContextNamespace">The namespace declaring <c>IReadDbContext</c> under EF Core.</param>
    /// <param name="useQueryMethod">Whether <c>IReadDbContext</c> exposes <c>Query</c> instead of <c>Set</c>.</param>
    /// <param name="scopeLookupNamespace">The namespace declaring <c>IScopeOwnerLookup</c> when the platform declares it, or null.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    private static string RenderScopeOwner(
        TenantScopedAggregate aggregate,
        string prefix,
        bool useEfCore,
        string moduleNamespace,
        string idNamespace,
        string? tenantTypeNamespace,
        string readContextNamespace,
        bool useQueryMethod,
        string? scopeLookupNamespace)
    {
        var className = prefix + aggregate.Pascal + "ScopeOwner";
        var namespaceName = moduleNamespace + ".Infrastructure.Persistence." + aggregate.Plural;
        var domainNamespace = moduleNamespace + ".Domain." + aggregate.Plural;
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            domainNamespace,
            idNamespace,
        };

        if (tenantTypeNamespace is { Length: > 0 })
        {
            usings.Add(tenantTypeNamespace);
        }

        if (useEfCore)
        {
            usings.Add("Microsoft.EntityFrameworkCore");
            usings.Add("System.Linq");

            if (readContextNamespace.Length > 0)
            {
                usings.Add(readContextNamespace);
            }
        }
        else
        {
            usings.Add("Marten");
            usings.Add("System.Linq");
        }

        if (scopeLookupNamespace is { Length: > 0 })
        {
            usings.Add(scopeLookupNamespace);
        }

        usings.Remove(namespaceName);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {namespaceName};");
        lines.Add("");
        lines.Add($"/// <summary>Finds the tenant owning one {SyncNaming.EscapeXml(Naming.Kebab(aggregate.Pascal))} aggregate ({SyncNaming.EscapeXml(aggregate.RecordId)}).</summary>");
        lines.Add(SyncNaming.ImplementsLine(aggregate.RecordId));

        if (scopeLookupNamespace is { Length: > 0 })
        {
            lines.Add($"internal sealed class {className} : IScopeOwnerLookup");
        }
        else
        {
            lines.Add($"internal sealed class {className}");
        }

        lines.Add("{");

        if (useEfCore)
        {
            lines.Add("    private readonly IReadDbContext _readContext;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>");
            lines.Add("    /// <param name=\"readContext\">The EF Core read context.</param>");
            lines.Add($"    public {className}(IReadDbContext readContext)");
            lines.Add("    {");
            lines.Add("        _readContext = readContext ?? throw new ArgumentNullException(nameof(readContext));");
            lines.Add("    }");
        }
        else
        {
            lines.Add("    private readonly IQuerySession _session;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>");
            lines.Add("    /// <param name=\"session\">The Marten query session.</param>");
            lines.Add($"    public {className}(IQuerySession session)");
            lines.Add("    {");
            lines.Add("        _session = session ?? throw new ArgumentNullException(nameof(session));");
            lines.Add("    }");
        }

        lines.Add("");
        lines.Add($"    /// <summary>Gets the aggregate type this lookup answers for.</summary>");
        lines.Add($"    public Type RecordType => typeof({aggregate.Pascal});");
        lines.Add("");
        lines.Add($"    /// <summary>Finds the tenant owning one {SyncNaming.EscapeXml(Naming.Kebab(aggregate.Pascal))} by its identity.</summary>");
        lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(Naming.Kebab(aggregate.Pascal))}.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">Cancels the lookup.</param>");
        lines.Add($"    /// <returns>The owning tenant identity, or null when no {SyncNaming.EscapeXml(Naming.Kebab(aggregate.Pascal))} carries the identity.</returns>");
        lines.Add($"    public async Task<{aggregate.TenantTypeName}?> FindOwnerIdAsync({aggregate.Pascal}Id id, CancellationToken cancellationToken = default)");
        lines.Add("    {");

        if (useEfCore)
        {
            var sourceMethod = useQueryMethod ? "Query" : "Set";
            lines.Add($"        var tenant = await _readContext.{sourceMethod}<{aggregate.Pascal}>().AsNoTracking()");
        }
        else
        {
            lines.Add($"        var tenant = await _session.Query<{aggregate.Pascal}>()");
        }

        var selectExpr = string.Equals(aggregate.TenantTypeName, "string", StringComparison.Ordinal)
            ? $"candidate.{aggregate.TenantProperty}"
            : $"({aggregate.TenantTypeName}?)candidate.{aggregate.TenantProperty}";
        lines.Add("            .Where(candidate => candidate.Id == id)");
        lines.Add($"            .Select(candidate => {selectExpr})");
        lines.Add("            .FirstOrDefaultAsync(cancellationToken)");
        lines.Add("            .ConfigureAwait(false);");
        lines.Add("");
        lines.Add("        return tenant;");
        lines.Add("    }");
        lines.Add("");
        lines.Add($"    /// <summary>Finds the owning tenant GUID of one {SyncNaming.EscapeXml(Naming.Kebab(aggregate.Pascal))} by its GUID identity.</summary>");
        lines.Add("    /// <param name=\"recordId\">The GUID identity of the aggregate.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">Cancels the lookup.</param>");
        lines.Add("    /// <returns>The owning tenant GUID, or null when no aggregate carries the identity.</returns>");
        lines.Add("    public async Task<Guid?> FindOrganizerIdAsync(Guid recordId, CancellationToken cancellationToken)");
        lines.Add("    {");
        lines.Add("        if (recordId == Guid.Empty)");
        lines.Add("        {");
        lines.Add("            return null;");
        lines.Add("        }");
        lines.Add("");
        lines.Add($"        var tenant = await FindOwnerIdAsync({aggregate.Pascal}Id.From(recordId), cancellationToken).ConfigureAwait(false);");
        lines.Add("");

        if (string.Equals(aggregate.TenantTypeName, "Guid", StringComparison.Ordinal))
        {
            lines.Add("        return tenant;");
        }
        else if (string.Equals(aggregate.TenantTypeName, "string", StringComparison.Ordinal))
        {
            lines.Add("        return Guid.TryParse(tenant, out var parsed) ? parsed : null;");
        }
        else
        {
            lines.Add("        return tenant?.Value;");
        }

        lines.Add("    }");
        lines.Add("}");

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders one <c>{Prefix}{Module}OrganizerDataEraser</c> class deleting every tenant-scoped aggregate of one module for one organizer.</summary>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="modulePascal">The module name in PascalCase.</param>
    /// <param name="aggregates">The tenant-scoped aggregates of the module in record order.</param>
    /// <param name="prefix">The persistence class prefix (<c>EfCore</c> or <c>Marten</c>).</param>
    /// <param name="useEfCore">Whether the eraser deletes through EF Core instead of Marten.</param>
    /// <param name="moduleNamespace">The namespace of the owning module.</param>
    /// <param name="dbContextType">The product DbContext type injected under EF Core.</param>
    /// <param name="dbContextNamespace">The namespace declaring the product DbContext, or null.</param>
    /// <param name="productNamespace">The product root namespace.</param>
    /// <param name="eraserNamespace">The namespace declaring <c>IOrganizerDataEraser</c> when the platform declares it, or null.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    private static string RenderEraser(
        string module,
        string modulePascal,
        List<TenantScopedAggregate> aggregates,
        string prefix,
        bool useEfCore,
        string moduleNamespace,
        string dbContextType,
        string? dbContextNamespace,
        string productNamespace,
        string? eraserNamespace)
    {
        var className = prefix + modulePascal + "OrganizerDataEraser";
        var namespaceName = moduleNamespace + ".Infrastructure.Persistence";
        var firstAggregate = aggregates[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Threading",
            "System.Threading.Tasks",
        };

        foreach (var aggregate in aggregates)
        {
            usings.Add(moduleNamespace + ".Domain." + aggregate.Plural);
        }

        if (useEfCore)
        {
            usings.Add(productNamespace + ".Platform.Persistence");

            if (dbContextNamespace is { Length: > 0 })
            {
                usings.Add(dbContextNamespace);
            }
        }
        else
        {
            usings.Add("Marten");
            usings.Add("System.Linq");
        }

        if (eraserNamespace is { Length: > 0 })
        {
            usings.Add(eraserNamespace);
        }

        usings.Remove(namespaceName);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {namespaceName};");
        lines.Add("");
        lines.Add($"/// <summary>Deletes everything the {SyncNaming.EscapeXml(modulePascal)} module keeps for one organizer, aggregate by aggregate.</summary>");
        lines.Add(SyncNaming.ImplementsLine(firstAggregate.RecordId, "erasure"));

        if (eraserNamespace is { Length: > 0 })
        {
            lines.Add($"internal sealed class {className} : IOrganizerDataEraser");
        }
        else
        {
            lines.Add($"internal sealed class {className}");
        }

        lines.Add("{");

        if (useEfCore)
        {
            lines.Add($"    private readonly {dbContextType} _dbContext;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>");
            lines.Add($"    /// <param name=\"dbContext\">The product DbContext the workspace erases run on.</param>");
            lines.Add($"    public {className}({dbContextType} dbContext)");
            lines.Add("    {");
            lines.Add("        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));");
            lines.Add("    }");
        }
        else
        {
            lines.Add("    private readonly IQuerySession _session;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>");
            lines.Add("    /// <param name=\"session\">The Marten session the deletes stage on.</param>");
            lines.Add($"    public {className}(IQuerySession session)");
            lines.Add("    {");
            lines.Add("        _session = session ?? throw new ArgumentNullException(nameof(session));");
            lines.Add("    }");
        }

        lines.Add("");
        lines.Add("    /// <summary>Gets the stable kind this eraser answers for, naming its module.</summary>");
        lines.Add($"    public string Kind => \"{SyncNaming.EscapeLiteral(module)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Deletes the module aggregates of one organizer and returns how many aggregates were removed.</summary>");
        lines.Add("    /// <param name=\"organizerId\">The identity of the organizer whose data is erased.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">Cancels the erase.</param>");
        lines.Add("    /// <returns>The number of aggregates removed across the module.</returns>");
        lines.Add("    public async Task<int> EraseAsync(Guid organizerId, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        var erased = 0;");

        foreach (var aggregate in aggregates)
        {
            if (useEfCore)
            {
                lines.Add($"        erased += await _dbContext.EraseWorkspaceAsync<{aggregate.Pascal}>(organizerId, cancellationToken).ConfigureAwait(false);");
            }
            else
            {
                lines.Add("");
                lines.Add($"        var {CharLower(aggregate.Pascal)}Items = await _session.Query<{aggregate.Pascal}>()");
                lines.Add($"            .Where(candidate => {aggregate.TenantGuidExpression} == organizerId)");
                lines.Add("            .ToListAsync(cancellationToken)");
                lines.Add("            .ConfigureAwait(false);");
                lines.Add($"        foreach (var item in {CharLower(aggregate.Pascal)}Items)");
                lines.Add("        {");
                lines.Add("            _session.Delete(item);");
                lines.Add("        }");
                lines.Add("");
                lines.Add($"        erased += {CharLower(aggregate.Pascal)}Items.Count;");
            }
        }

        if (!useEfCore)
        {
            lines.Add("");
            lines.Add("        await _session.SaveChangesAsync(cancellationToken).ConfigureAwait(false);");
        }

        lines.Add("");
        lines.Add("        return erased;");
        lines.Add("    }");
        lines.Add("}");

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Returns the hand-written namesake file declaring <paramref name="className" /> directly inside <paramref name="folder" />, if one stands there; a generated file from an earlier sync is the standard type itself, not a namesake.</summary>
    /// <param name="folder">The persistence folder the generated file lands in.</param>
    /// <param name="className">The generated class name to look for.</param>
    /// <returns>True when a hand-written file declares the class name.</returns>
    private static bool HasHandWrittenNamesake(string folder, string className)
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }

        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.cs").OrderBy(path => path, StringComparer.Ordinal))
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

                foreach (var type in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (type.Parent is not TypeDeclarationSyntax
                        && string.Equals(type.Identifier.ValueText, className, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }

    /// <summary>Returns <paramref name="pascal" /> with its first character lowered for a variable name.</summary>
    /// <param name="pascal">The PascalCase name.</param>
    /// <returns>The camelCase variable name.</returns>
    private static string CharLower(string pascal) =>
        pascal.Length == 0 ? pascal : char.ToLowerInvariant(pascal[0]) + pascal[1..];
}
#pragma warning restore SA1600, SA1611, SA1615, SA1618
