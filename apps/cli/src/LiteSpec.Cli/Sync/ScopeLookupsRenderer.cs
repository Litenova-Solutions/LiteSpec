using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the projection-only scope lookup of every aggregate that declares
///     <c>ownedBy</c>: one internal sealed partial class per aggregate under
///     <c>Infrastructure/Persistence/{Aggregates}/</c> implementing
///     <c>IScopeOwnerLookup&lt;TId&gt;</c> and <c>IScopeEventLookup&lt;TId&gt;</c> by
///     projecting only the declared scope columns or fields through Marten or EF Core
///     without loading full aggregate documents and returning null or empty on missing IDs.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScopeLookupsRenderer
{
    /// <summary>Supported persistence dialects for scope-lookup targets.</summary>
    private static readonly HashSet<string> SupportedDialects = new(StringComparer.Ordinal)
    {
        "relational",
        "hybrid-sqlite",
        "marten-standard",
        "marten-module-store",
    };

    /// <summary>The resolved scope lookup specification for one aggregate record.</summary>
    /// <param name="AggregateId">The aggregate record identifier, such as <c>aggregate/spending.expense</c>.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="AggregateName">The aggregate name in kebab-case.</param>
    /// <param name="OwnedByFields">The declared <c>ownedBy</c> field names in declaration order.</param>
    /// <param name="UseEfCore">Whether to emit an EF Core projection instead of a Marten LINQ projection.</param>
    /// <param name="DbContextType">The EF Core <c>DbContext</c> type name when <paramref name="UseEfCore"/> is true.</param>
    /// <param name="DbContextNamespace">The namespace holding <paramref name="DbContextType"/>, or null when none is needed.</param>
    public sealed record ScopeLookupSpec(
        string AggregateId,
        string Module,
        string AggregateName,
        IReadOnlyList<string> OwnedByFields,
        bool UseEfCore,
        string? DbContextType = null,
        string? DbContextNamespace = null);

    /// <summary>
    ///     Collects one generated scope-lookup file for each aggregate declaring <c>ownedBy</c>,
    ///     under <c>Infrastructure/Persistence/{Aggregates}/{Pascal}ScopeLookup.generated.cs</c>.
    ///     Uses <c>target.PersistenceDialect</c> when specified, falling back to
    ///     <c>model.Config.DotnetPersistenceOrm</c>. A hand-written <c>{Pascal}ScopeLookup.cs</c>
    ///     implementing <c>IScopeOwnerLookup</c> or <c>IScopeEventLookup</c> suppresses the generated file.
    /// </summary>
    /// <param name="model">The built project model holding the aggregate records and configuration.</param>
    /// <param name="target">The validated <c>scope-lookups</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        if (target.PersistenceDialect is { Length: > 0 } dialect && !SupportedDialects.Contains(dialect))
        {
            errors.Add($"Sync target 'scope-lookups' does not support persistenceDialect '{dialect}'; use relational, hybrid-sqlite, marten-standard, or marten-module-store.");
            return;
        }

        var useEfCore = target.PersistenceDialect is "relational" or "hybrid-sqlite"
            || (target.PersistenceDialect is null
                && string.Equals(model.Config.DotnetPersistenceOrm, "efcore", StringComparison.OrdinalIgnoreCase));

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Aggregate && !candidate.Derived && candidate.Module is not null)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var name)
                || module is null
                || name.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            if (record.Raw.ValueKind != JsonValueKind.Object
                || !record.Raw.TryGetProperty(RecordFields.OwnedBy, out var ownedByNode))
            {
                continue;
            }

            if (!TryReadOwnedBy(record.Id, ownedByNode, errors, out var ownedByFields))
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);
            var plural = Naming.PluralPascal(name);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var folder = Path.Combine(moduleFolder, "Infrastructure", "Persistence", plural);
            var handFile = Path.Combine(folder, $"{pascal}ScopeLookup.cs");

            if (HandWrittenLookupOverrides(handFile))
            {
                continue;
            }

            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var (dbContextType, dbContextNamespace) = useEfCore
                ? DbContextOf(target, module, moduleNamespace)
                : (null, null);

            var spec = new ScopeLookupSpec(
                record.Id,
                module,
                name,
                ownedByFields,
                useEfCore,
                dbContextType,
                dbContextNamespace);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, $"{pascal}ScopeLookup.generated.cs"),
                RenderDotnet(model, target, spec)));
        }
    }

    /// <summary>
    ///     Renders one projection-only scope lookup class as C#: an <c>internal sealed partial class</c>
    ///     implementing <c>IScopeOwnerLookup&lt;{Pascal}Id&gt;</c> and <c>IScopeEventLookup&lt;{Pascal}Id&gt;</c>,
    ///     querying only the declared <c>ownedBy</c> fields via Marten or EF Core projection and returning
    ///     null or empty rather than throwing when the aggregate identity is missing.
    /// </summary>
    /// <param name="model">The built project model used to resolve typed identifier namespaces.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="spec">The resolved scope lookup specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderDotnet(ProjectModel model, SyncTarget target, ScopeLookupSpec spec)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(spec);

        var pascal = SyncNaming.ModulePascal(spec.AggregateName);
        var kebab = Naming.Kebab(spec.AggregateName);
        var plural = Naming.PluralPascal(spec.AggregateName);
        var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, spec.Module);
        var rootNamespace = moduleNamespace.Split('.')[0];
        var persistenceNamespace = $"{moduleNamespace}.Infrastructure.Persistence.{plural}";
        var domainNamespace = $"{moduleNamespace}.Domain.{plural}";
        var typedIdNamespace = SyncPlan.TypedIdNamespaceOf(model, target, spec.Module, spec.AggregateName);
        var accessNamespace = SyncPlan.AccessPoliciesNamespaceOf(target, rootNamespace);
        var kernelValuesNamespace = rootNamespace + ".Kernel.Values";

        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            spec.UseEfCore ? "Microsoft.EntityFrameworkCore" : "Marten",
            "System",
            "System.Collections.Generic",
            "System.Linq",
            "System.Threading",
            "System.Threading.Tasks",
            accessNamespace,
            domainNamespace,
            kernelValuesNamespace,
            typedIdNamespace,
        };

        if (spec.UseEfCore
            && spec.DbContextNamespace is { Length: > 0 } contextNamespace
            && !string.Equals(contextNamespace, persistenceNamespace, StringComparison.Ordinal))
        {
            usings.Add(contextNamespace);
        }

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
        lines.Add($"namespace {persistenceNamespace};");
        lines.Add("");
        lines.Add($"/// <summary>The projection-only scope lookup for the {SyncNaming.EscapeXml(kebab)} aggregate ({SyncNaming.EscapeXml(spec.AggregateId)}).</summary>");
        lines.Add(SyncNaming.ImplementsLine(spec.AggregateId, "persistence"));
        lines.Add($"internal sealed partial class {pascal}ScopeLookup : IScopeOwnerLookup<{pascal}Id>, IScopeEventLookup<{pascal}Id>");
        lines.Add("{");

        if (spec.UseEfCore)
        {
            var dbContextType = spec.DbContextType ?? SyncNaming.ModulePascal(spec.Module) + "DbContext";
            lines.Add("    /// <summary>The EF Core database context queried with projection-only tracking disabled.</summary>");
            lines.Add($"    private readonly {dbContextType} _dbContext;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{pascal}ScopeLookup\"/> class.</summary>");
            lines.Add("    /// <param name=\"dbContext\">The EF Core database context.</param>");
            lines.Add($"    public {pascal}ScopeLookup({dbContextType} dbContext)");
            lines.Add("    {");
            lines.Add("        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));");
            lines.Add("    }");
        }
        else
        {
            lines.Add("    /// <summary>The Marten document session queried with projection-only selection.</summary>");
            lines.Add("    private readonly IDocumentSession _session;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{pascal}ScopeLookup\"/> class.</summary>");
            lines.Add("    /// <param name=\"session\">The Marten document session.</param>");
            lines.Add($"    public {pascal}ScopeLookup(IDocumentSession session)");
            lines.Add("    {");
            lines.Add("        _session = session ?? throw new ArgumentNullException(nameof(session));");
            lines.Add("    }");
        }

        lines.Add("");
        lines.Add($"    /// <summary>Finds the primary owner scope GUID for one {SyncNaming.EscapeXml(kebab)} without loading the full aggregate, returning null when absent.</summary>");
        lines.Add($"    /// <param name=\"id\">The {SyncNaming.EscapeXml(kebab)} identifier.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The primary owner scope GUID, or null when missing.</returns>");
        lines.Add($"    public async Task<Guid?> FindOwnerIdAsync({pascal}Id id, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        var scopes = await FindScopeIdsAsync(id, cancellationToken).ConfigureAwait(false);");
        lines.Add("        return scopes.Count > 0 ? scopes[0] : null;");
        lines.Add("    }");
        lines.Add("");
        lines.Add($"    /// <summary>Finds all declared scope GUIDs for one {SyncNaming.EscapeXml(kebab)} via projection, returning empty when absent.</summary>");
        lines.Add($"    /// <param name=\"id\">The {SyncNaming.EscapeXml(kebab)} identifier.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The distinct non-empty scope GUIDs in declared order, or an empty list when missing.</returns>");
        lines.Add($"    public async Task<IReadOnlyList<Guid>> FindScopeIdsAsync({pascal}Id id, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        if (id.Value == Guid.Empty)");
        lines.Add("        {");
        lines.Add("            return [];");
        lines.Add("        }");
        lines.Add("");
        lines.Add(spec.UseEfCore
            ? $"        var projected = await _dbContext.Set<{pascal}>()"
            : $"        var projected = await _session.Query<{pascal}>()");

        if (spec.UseEfCore)
        {
            lines.Add("            .AsNoTracking()");
        }

        lines.Add("            .Where(entity => entity.Id == id)");
        lines.Add("            .Select(entity => new");
        lines.Add("            {");

        var projectionNames = new List<string>(spec.OwnedByFields.Count);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < spec.OwnedByFields.Count; index++)
        {
            var property = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(spec.OwnedByFields[index]), taken);
            var projectionField = $"Scope{index}";
            projectionNames.Add(projectionField);
            lines.Add($"                {projectionField} = entity.{property},");
        }

        lines.Add("            })");
        lines.Add("            .FirstOrDefaultAsync(cancellationToken)");
        lines.Add("            .ConfigureAwait(false);");
        lines.Add("");
        lines.Add("        if (projected is null)");
        lines.Add("        {");
        lines.Add("            return [];");
        lines.Add("        }");
        lines.Add("");
        lines.Add($"        var scopes = new List<Guid>({projectionNames.Count});");

        foreach (var projectionField in projectionNames)
        {
            lines.Add($"        AddScopeGuid(scopes, ToScopeGuid(projected.{projectionField}));");
        }

        lines.Add("        return scopes;");
        lines.Add("    }");
        lines.Add("");
        lines.Add($"    /// <summary>Finds all event scope GUIDs for one {SyncNaming.EscapeXml(kebab)} via projection, returning empty when absent.</summary>");
        lines.Add($"    /// <param name=\"id\">The {SyncNaming.EscapeXml(kebab)} identifier.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The distinct non-empty scope GUIDs, or an empty list when missing.</returns>");
        lines.Add($"    public Task<IReadOnlyList<Guid>> FindEventScopeIdsAsync({pascal}Id id, CancellationToken cancellationToken = default) =>");
        lines.Add("        FindScopeIdsAsync(id, cancellationToken);");
        lines.Add("");
        lines.Add($"    /// <summary>Finds all event scope GUIDs for one {SyncNaming.EscapeXml(kebab)} by raw GUID via projection, returning empty when absent or empty.</summary>");
        lines.Add($"    /// <param name=\"id\">The raw {SyncNaming.EscapeXml(kebab)} GUID.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The distinct non-empty scope GUIDs, or an empty list when missing.</returns>");
        lines.Add("    public Task<IReadOnlyList<Guid>> FindEventScopeIdsAsync(Guid id, CancellationToken cancellationToken = default) =>");
        lines.Add($"        id == Guid.Empty ? Task.FromResult<IReadOnlyList<Guid>>([]) : FindScopeIdsAsync({pascal}Id.From(id), cancellationToken);");
        lines.Add("");
        lines.Add("    /// <summary>Appends a non-empty, non-duplicate scope GUID to the result list.</summary>");
        lines.Add("    /// <param name=\"scopes\">The collected scope GUIDs.</param>");
        lines.Add("    /// <param name=\"candidate\">The candidate scope GUID.</param>");
        lines.Add("    private static void AddScopeGuid(List<Guid> scopes, Guid candidate)");
        lines.Add("    {");
        lines.Add("        if (candidate != Guid.Empty && !scopes.Contains(candidate))");
        lines.Add("        {");
        lines.Add("            scopes.Add(candidate);");
        lines.Add("        }");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Extracts the underlying GUID from a raw <c>Guid</c> scope field.</summary>");
        lines.Add("    /// <param name=\"value\">The scope GUID value.</param>");
        lines.Add("    /// <returns>The GUID value.</returns>");
        lines.Add("    private static Guid ToScopeGuid(Guid value) => value;");
        lines.Add("");
        lines.Add("    /// <summary>Extracts the underlying GUID from a nullable <c>Guid</c> scope field.</summary>");
        lines.Add("    /// <param name=\"value\">The nullable scope GUID value.</param>");
        lines.Add("    /// <returns>The GUID value, or <c>Guid.Empty</c> when null.</returns>");
        lines.Add("    private static Guid ToScopeGuid(Guid? value) => value ?? Guid.Empty;");
        lines.Add("");
        lines.Add("    /// <summary>Extracts the underlying GUID from a strongly typed identifier scope field.</summary>");
        lines.Add("    /// <typeparam name=\"TId\">The strongly typed identifier type.</typeparam>");
        lines.Add("    /// <param name=\"value\">The typed identifier value.</param>");
        lines.Add("    /// <returns>The underlying GUID value.</returns>");
        lines.Add("    private static Guid ToScopeGuid<TId>(TId value)");
        lines.Add("        where TId : struct, ITypedId => value.Value;");
        lines.Add("");
        lines.Add("    /// <summary>Extracts the underlying GUID from a nullable strongly typed identifier scope field.</summary>");
        lines.Add("    /// <typeparam name=\"TId\">The strongly typed identifier type.</typeparam>");
        lines.Add("    /// <param name=\"value\">The nullable typed identifier value.</param>");
        lines.Add("    /// <returns>The underlying GUID value, or <c>Guid.Empty</c> when null.</returns>");
        lines.Add("    private static Guid ToScopeGuid<TId>(TId? value)");
        lines.Add("        where TId : struct, ITypedId => value?.Value ?? Guid.Empty;");
        lines.Add("");
        lines.Add("    /// <summary>Parses a scope GUID from a string scope field.</summary>");
        lines.Add("    /// <param name=\"value\">The scope string value.</param>");
        lines.Add("    /// <returns>The parsed GUID, or <c>Guid.Empty</c> when invalid or absent.</returns>");
        lines.Add("    private static Guid ToScopeGuid(string? value) =>");
        lines.Add("        Guid.TryParse(value, out var parsed) ? parsed : Guid.Empty;");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Reads and validates the <c>ownedBy</c> field list on an aggregate record.</summary>
    /// <param name="aggregateId">The aggregate record identifier for error messages.</param>
    /// <param name="ownedByNode">The raw <c>ownedBy</c> JSON element.</param>
    /// <param name="errors">The error list receiving validation errors.</param>
    /// <param name="fields">The validated field names in declaration order.</param>
    /// <returns>True when at least one valid field name was read; otherwise false.</returns>
    private static bool TryReadOwnedBy(
        string aggregateId,
        JsonElement ownedByNode,
        List<string> errors,
        out List<string> fields)
    {
        fields = [];

        if (ownedByNode.ValueKind != JsonValueKind.Array || ownedByNode.GetArrayLength() == 0)
        {
            errors.Add($"Aggregate '{aggregateId}' declares an empty or non-array 'ownedBy' field.");
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in ownedByNode.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String
                || entry.GetString() is not { Length: > 0 } raw
                || string.IsNullOrWhiteSpace(raw))
            {
                errors.Add($"Aggregate '{aggregateId}' declares an invalid entry in 'ownedBy'.");
                return false;
            }

            if (seen.Add(raw.Trim()))
            {
                fields.Add(raw.Trim());
            }
        }

        return fields.Count > 0;
    }

    /// <summary>Resolves the EF Core <c>DbContext</c> type name and namespace from <c>target.DbContext</c> or the module default.</summary>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <param name="moduleNamespace">The resolved module namespace.</param>
    /// <returns>The <c>DbContext</c> type name and optional namespace.</returns>
    private static (string TypeName, string? NamespaceName) DbContextOf(SyncTarget target, string module, string moduleNamespace)
    {
        var qualified = target.DbContext?.Trim();

        if (!string.IsNullOrEmpty(qualified))
        {
            var dot = qualified.LastIndexOf('.');

            return dot > 0 && dot < qualified.Length - 1
                ? (qualified[(dot + 1)..], qualified[..dot])
                : (qualified, null);
        }

        return (SyncNaming.ModulePascal(module) + "DbContext", moduleNamespace + ".Infrastructure.Persistence");
    }

    /// <summary>Whether a hand-written <c>{Pascal}ScopeLookup.cs</c> already implements the scope lookup contracts.</summary>
    /// <param name="handFile">The path to the hand-written lookup file.</param>
    /// <returns>True when the hand-written file exists and implements <c>IScopeOwnerLookup</c> or <c>IScopeEventLookup</c>.</returns>
    private static bool HandWrittenLookupOverrides(string handFile)
    {
        if (!File.Exists(handFile))
        {
            return false;
        }

        try
        {
            var text = File.ReadAllText(handFile);
            return text.Contains("IScopeOwnerLookup", StringComparison.Ordinal)
                || text.Contains("IScopeEventLookup", StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>The scope-lookups part of the sync plan: collects one projection-only scope lookup per aggregate declaring <c>ownedBy</c>.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated projection-only scope lookup files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScopeLookups(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ScopeLookupsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
