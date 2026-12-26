using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the typed cross-module reader of every read model the records
///     declare: an <c>I{Pascal}Reader</c> interface under
///     <c>{Module}.Contracts.{Plural}</c> with a <c>FindByIdAsync</c> and a
///     batched <c>FindByIdsAsync</c> over the read-model key, plus one
///     <c>FindBy{Fields}Async</c> lookup per declared index (single-field and
///     multi-field composite indexes alike, in declared index field order),
///     and its implementation under <c>{Module}.Infrastructure.Readers.{Plural}</c>
///     querying the Marten session or the single product <c>{Product}DbContext</c>
///     with tracking disabled. The reader is the generated replacement for raw
///     <c>mt_doc_*</c> SQL and JSONB lookups across module boundaries: consumers
///     name the typed reader, never another module's storage tables. The
///     interface is internal because the read-model document it returns is
///     internal to its module.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class CrossModuleReadersRenderer
{
    /// <summary>One parameter of an index lookup: an indexed field, its C# type and its camelCase parameter name, in declared index field order.</summary>
    /// <param name="FieldType">The C# type of the indexed field.</param>
    /// <param name="ParameterName">The camelCase parameter name.</param>
    /// <param name="PropertyName">The document property the lookup filters on.</param>
    public sealed record ReaderIndexParameter(
        string FieldType,
        string ParameterName,
        string PropertyName);

    /// <summary>One index lookup the reader offers, over one or more indexed fields in declared index field order.</summary>
    /// <param name="MethodName">The lookup method name, such as FindByShelfLabelAsync or FindByShelfLabelAndBranchIdAsync.</param>
    /// <param name="FieldType">The C# type of the first indexed field.</param>
    /// <param name="ParameterName">The camelCase parameter name of the first indexed field.</param>
    /// <param name="PropertyName">The document property of the first indexed field.</param>
    /// <param name="Parameters">Every indexed-field parameter in declared order, or null for a single-field lookup built from the three fields above.</param>
    public sealed record ReaderIndexMethod(
        string MethodName,
        string FieldType,
        string ParameterName,
        string PropertyName,
        IReadOnlyList<ReaderIndexParameter>? Parameters = null)
    {
        /// <summary>Gets every indexed-field parameter of the lookup in declared index field order.</summary>
        public IReadOnlyList<ReaderIndexParameter> AllParameters =>
            Parameters ?? [new ReaderIndexParameter(FieldType, ParameterName, PropertyName)];
    }

    /// <summary>The optional list paging a read-model record declares for its reader: the default limit and the maximum limit clamped onto list lookups.</summary>
    /// <param name="DefaultLimit">The limit applied when the caller states none.</param>
    /// <param name="MaxLimit">The largest limit a caller may state.</param>
    public sealed record ReaderPaging(int DefaultLimit, int MaxLimit);

    /// <summary>The resolved cross-module reader specification for one read-model record.</summary>
    /// <param name="RecordId">The read-model identifier the reader implements.</param>
    /// <param name="Name">The read-model name in kebab-case.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="Summary">The meaning the read-model record states.</param>
    /// <param name="KeyType">The identity parameter type: the keyed aggregate's typed identifier, or the composite key struct of a tuple-keyed model.</param>
    /// <param name="KeyNamespace">The namespace the key type lives in, or null when it needs no using directive.</param>
    /// <param name="Fields">The typed fields the read-model record declares, in record order.</param>
    /// <param name="IndexMethods">The index lookups (single-field and multi-field), in index declaration order.</param>
    /// <param name="UseEfCore">Whether the implementation queries EF Core instead of the Marten session.</param>
    /// <param name="DbContextType">The EF Core DbContext type name when <paramref name="UseEfCore" /> is true.</param>
    /// <param name="DbContextNamespace">The namespace holding <paramref name="DbContextType" />, or null when none is needed.</param>
    /// <param name="ReadModelNamespace">The namespace of the read-model document type.</param>
    /// <param name="ContractsNamespace">Optional explicit Contracts namespace holding the reader interface, overriding namespace-segment inference.</param>
    /// <param name="Paging">Optional declared list paging clamped onto the index list lookups, or null when the record declares none.</param>
    /// <param name="IdentityProperty">The CLR property name of the read model's key (e.g. <c>Id</c> or <c>StatementId</c>).</param>
    public sealed record CrossModuleReader(
        string RecordId,
        string Name,
        string Module,
        string Summary,
        string KeyType,
        string? KeyNamespace,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Fields,
        IReadOnlyList<ReaderIndexMethod> IndexMethods,
        bool UseEfCore,
        string? DbContextType,
        string? DbContextNamespace,
        string ReadModelNamespace,
        string? ContractsNamespace = null,
        ReaderPaging? Paging = null,
        string IdentityProperty = "Id");

    /// <summary>
    ///     Renders the reader interface as C#: an internal interface in the module
    ///     Contracts namespace, with <c>FindByIdAsync</c> and <c>FindByIdsAsync</c>
    ///     over the read-model key and one <c>FindBy{Fields}Async</c> per declared index.
    /// </summary>
    /// <param name="reader">The resolved reader specification.</param>
    /// <param name="namespace">The Contracts namespace of the synced interface.</param>
    /// <param name="model">Optional project model resolving typed identifier placement.</param>
    /// <param name="target">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderInterfaceDotnet(CrossModuleReader reader, string @namespace, ProjectModel? model = null, SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var pascal = SyncNaming.ModulePascal(reader.Name);
        var kebab = Naming.Kebab(reader.Name);
        var lines = new List<string>();
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
        };
        usings.UnionWith(model is not null
            ? SyncPlan.FieldUsingsOf(reader.Fields, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(reader.Fields, @namespace));

        if (reader.KeyNamespace is { Length: > 0 }
            && !string.Equals(reader.KeyNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(reader.KeyNamespace);
        }

        if (!string.Equals(reader.ReadModelNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(reader.ReadModelNamespace);
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(
            reader.Summary.Length > 0
                ? reader.Summary
                : $"Reader interface for the {kebab} read model ({reader.RecordId}).",
            ""));
        lines.Add(SyncNaming.ImplementsLine(reader.RecordId, "reader"));
        var visibility = @namespace.Contains(".Contracts.", StringComparison.Ordinal) ? "public" : "internal";
        lines.Add($"{visibility} interface I{pascal}Reader");
        lines.Add("{");
        lines.Add($"    /// <summary>Finds one {SyncNaming.EscapeXml(kebab)} read model by its key, or null when none carries it.</summary>");
        lines.Add("    /// <param name=\"id\">The read-model key.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The {SyncNaming.EscapeXml(kebab)} read model, or null when missing.</returns>");
        lines.Add($"    Task<{pascal}?> FindByIdAsync({reader.KeyType} id, CancellationToken cancellationToken = default);");
        lines.Add("");
        lines.Add($"    /// <summary>Finds every {SyncNaming.EscapeXml(kebab)} read model whose key is among the stated keys, keyed by identity; an empty key list loads nothing.</summary>");
        lines.Add("    /// <param name=\"ids\">The read-model keys to load.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The matching {SyncNaming.EscapeXml(kebab)} read models keyed by identity, with no stated order.</returns>");
        lines.Add($"    Task<IReadOnlyDictionary<{reader.KeyType}, {pascal}>> FindByIdsAsync(IReadOnlyList<{reader.KeyType}> ids, CancellationToken cancellationToken = default);");

        foreach (var method in reader.IndexMethods)
        {
            lines.Add("");
            lines.Add($"    /// <summary>Finds every {SyncNaming.EscapeXml(kebab)} read model whose {SyncNaming.EscapeXml(IndexPhraseOf(method))} equals the stated value{(method.AllParameters.Count > 1 ? "s" : "")}.</summary>");

            foreach (var parameter in method.AllParameters)
            {
                lines.Add($"    /// <param name=\"{parameter.ParameterName}\">The {SyncNaming.EscapeXml(Naming.Kebab(parameter.PropertyName))} value to match.</param>");
            }

            if (reader.Paging is not null)
            {
                lines.Add("    /// <param name=\"limit\">The maximum number of read models to return, clamped to the declared paging bounds; the declared default applies when null.</param>");
            }

            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The matching {SyncNaming.EscapeXml(kebab)} read models in store order.</returns>");
            lines.Add($"    Task<IReadOnlyList<{pascal}>> {method.MethodName}({IndexSignatureOf(reader, method)}CancellationToken cancellationToken = default);");
        }

        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), @namespace);

        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (trimmedUsings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);
        return string.Join('\n', fileLines) + "\n";
    }

    /// <summary>
    ///     Renders the reader implementation as C#: an internal sealed non-partial class
    ///     over the Marten session or the EF Core context, loading by key and
    ///     querying by the indexed fields through LINQ instead of raw storage SQL.
    /// </summary>
    /// <param name="reader">The resolved reader specification.</param>
    /// <param name="namespace">The Infrastructure namespace of the synced implementation.</param>
    /// <param name="model">Optional project model resolving typed identifier placement.</param>
    /// <param name="target">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderImplementationDotnet(CrossModuleReader reader, string @namespace, ProjectModel? model = null, SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var pascal = SyncNaming.ModulePascal(reader.Name);
        var kebab = Naming.Kebab(reader.Name);
        var className = (reader.UseEfCore ? "EfCore" : "Marten") + pascal + "Reader";
        var interfacesNamespace = reader.ContractsNamespace is { Length: > 0 } explicitContracts
            ? explicitContracts
            : ContractsNamespaceOf(reader, @namespace);
        var lines = new List<string>();
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System.Collections.Generic",
            "System.Linq",
            "System.Threading",
            "System.Threading.Tasks",
            reader.UseEfCore ? "Microsoft.EntityFrameworkCore" : "Marten",
        };
        usings.UnionWith(model is not null
            ? SyncPlan.FieldUsingsOf(reader.Fields, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(reader.Fields, @namespace));

        if (reader.Paging is not null)
        {
            usings.Add("System");
        }

        if (reader.KeyNamespace is { Length: > 0 }
            && !string.Equals(reader.KeyNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(reader.KeyNamespace);
        }

        if (!string.Equals(reader.ReadModelNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(reader.ReadModelNamespace);
        }

        if (!string.Equals(interfacesNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(interfacesNamespace);
        }

        if (reader.UseEfCore
            && reader.DbContextNamespace is { Length: > 0 } contextNamespace
            && !string.Equals(contextNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(contextNamespace);
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add($"/// <summary>The generated {(reader.UseEfCore ? "EF Core" : "Marten")} reader of the {SyncNaming.EscapeXml(kebab)} read model ({SyncNaming.EscapeXml(reader.RecordId)}).</summary>");
        lines.Add(SyncNaming.ImplementsLine(reader.RecordId, "reader"));
        lines.Add($"internal sealed class {className} : I{pascal}Reader");
        lines.Add("{");
        AddConstructorOf(lines, reader, className);
        lines.Add("");

        lines.Add($"    /// <summary>Finds one {SyncNaming.EscapeXml(kebab)} read model by its key, or null when none carries it.</summary>");
        lines.Add("    /// <param name=\"id\">The read-model key.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The {SyncNaming.EscapeXml(kebab)} read model, or null when missing.</returns>");
        lines.Add($"    public async Task<{pascal}?> FindByIdAsync({reader.KeyType} id, CancellationToken cancellationToken = default)");
        lines.Add("    {");

        if (reader.UseEfCore)
        {
            lines.Add($"        return await _dbContext.Set<{pascal}>()");
            lines.Add("            .AsNoTracking()");
            lines.Add($"            .FirstOrDefaultAsync(document => document.{reader.IdentityProperty} == id, cancellationToken)");
            lines.Add("            .ConfigureAwait(false);");
        }
        else
        {
            lines.Add($"        return await _session.LoadAsync<{pascal}>(id, cancellationToken).ConfigureAwait(false);");
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add($"    /// <summary>Finds every {SyncNaming.EscapeXml(kebab)} read model whose key is among the stated keys, keyed by identity; an empty key list loads nothing.</summary>");
        lines.Add("    /// <param name=\"ids\">The read-model keys to load.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The matching {SyncNaming.EscapeXml(kebab)} read models keyed by identity, with no stated order.</returns>");
        lines.Add($"    public async Task<IReadOnlyDictionary<{reader.KeyType}, {pascal}>> FindByIdsAsync(IReadOnlyList<{reader.KeyType}> ids, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add($"        if (ids.Count == 0) return new Dictionary<{reader.KeyType}, {pascal}>();");
        lines.Add("");

        if (reader.UseEfCore)
        {
            lines.Add($"        var rows = await _dbContext.Set<{pascal}>()");
            lines.Add("            .AsNoTracking()");
            lines.Add($"            .Where(document => ids.Contains(document.{reader.IdentityProperty}))");
            lines.Add("            .ToListAsync(cancellationToken)");
            lines.Add("            .ConfigureAwait(false);");
        }
        else if (MartenLoadManyIdsOf(reader) is { } loadManyIds)
        {
            lines.Add($"        var rows = await _session.LoadManyAsync<{pascal}>(cancellationToken, {loadManyIds}).ConfigureAwait(false);");
        }
        else
        {
            lines.Add($"        var rows = await _session.Query<{pascal}>()");
            lines.Add($"            .Where(document => ids.Contains(document.{reader.IdentityProperty}))");
            lines.Add("            .ToListAsync(cancellationToken)");
            lines.Add("            .ConfigureAwait(false);");
        }

        lines.Add($"        return rows.ToDictionary(document => document.{reader.IdentityProperty});");
        lines.Add("    }");

        foreach (var method in reader.IndexMethods)
        {
            lines.Add("");
            lines.Add($"    /// <summary>Finds every {SyncNaming.EscapeXml(kebab)} read model whose {SyncNaming.EscapeXml(IndexPhraseOf(method))} equals the stated value{(method.AllParameters.Count > 1 ? "s" : "")}.</summary>");

            foreach (var parameter in method.AllParameters)
            {
                lines.Add($"    /// <param name=\"{parameter.ParameterName}\">The {SyncNaming.EscapeXml(Naming.Kebab(parameter.PropertyName))} value to match.</param>");
            }

            if (reader.Paging is not null)
            {
                lines.Add("    /// <param name=\"limit\">The maximum number of read models to return, clamped to the declared paging bounds; the declared default applies when null.</param>");
            }

            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The matching {SyncNaming.EscapeXml(kebab)} read models in store order.</returns>");
            lines.Add($"    public async Task<IReadOnlyList<{pascal}>> {method.MethodName}({IndexSignatureOf(reader, method)}CancellationToken cancellationToken = default)");
            lines.Add("    {");

            if (reader.Paging is { } paging)
            {
                lines.Add($"        var take = Math.Clamp(limit ?? {paging.DefaultLimit}, 1, {paging.MaxLimit});");
                lines.Add("");
            }

            if (reader.UseEfCore)
            {
                lines.Add($"        return await _dbContext.Set<{pascal}>()");
                lines.Add("            .AsNoTracking()");
                lines.Add($"            .Where(document => {IndexPredicateOf(method)})");

                if (reader.Paging is not null)
                {
                    lines.Add("            .Take(take)");
                }

                lines.Add("            .ToListAsync(cancellationToken)");
                lines.Add("            .ConfigureAwait(false);");
            }
            else
            {
                lines.Add($"        return await _session.Query<{pascal}>()");
                lines.Add($"            .Where(document => {IndexPredicateOf(method)})");

                if (reader.Paging is not null)
                {
                    lines.Add("            .Take(take)");
                }

                lines.Add("            .ToListAsync(cancellationToken)");
                lines.Add("            .ConfigureAwait(false);");
            }

            lines.Add("    }");
        }

        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), @namespace);

        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (trimmedUsings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);
        return string.Join('\n', fileLines) + "\n";
    }

    /// <summary>The Contracts namespace holding the reader interface of one read model, derived from its read-model namespace.</summary>
    /// <param name="reader">The resolved reader specification.</param>
    /// <param name="implementationNamespace">The Infrastructure namespace of the implementation, used as the fallback when the read-model namespace names no module.</param>
    /// <returns>The Contracts namespace.</returns>
    private static string ContractsNamespaceOf(CrossModuleReader reader, string implementationNamespace)
    {
        var segments = reader.ReadModelNamespace.Split('.');

        if (segments.Length >= 2)
        {
            return segments[0] + "." + segments[1] + ".Contracts." + Naming.PluralPascal(reader.Name);
        }

        var parts = implementationNamespace.Split('.');

        return parts.Length >= 2
            ? parts[0] + "." + parts[1] + ".Contracts." + Naming.PluralPascal(reader.Name)
            : implementationNamespace + ".Contracts." + Naming.PluralPascal(reader.Name);
    }

    /// <summary>Adds the session or context field and constructor of the reader implementation.</summary>
    /// <param name="lines">The output lines to append the members to.</param>
    /// <param name="reader">The resolved reader specification.</param>
    /// <param name="className">The implementation class name.</param>
    private static void AddConstructorOf(List<string> lines, CrossModuleReader reader, string className)
    {
        if (reader.UseEfCore)
        {
            var dbContextType = reader.DbContextType
                ?? reader.ReadModelNamespace.Split('.')[0] + "DbContext";
            lines.Add("    /// <summary>The EF Core database context the reader queries with tracking disabled.</summary>");
            lines.Add($"    private readonly {dbContextType} _dbContext;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>");
            lines.Add("    /// <param name=\"dbContext\">The EF Core database context.</param>");
            lines.Add($"    public {className}({dbContextType} dbContext)");
            lines.Add("    {");
            lines.Add("        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));");
            lines.Add("    }");
        }
        else
        {
            lines.Add("    /// <summary>The Marten document session the reader queries.</summary>");
            lines.Add("    private readonly IDocumentSession _session;");
            lines.Add("");
            lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{className}\"/> class.</summary>");
            lines.Add("    /// <param name=\"session\">The Marten document session.</param>");
            lines.Add($"    public {className}(IDocumentSession session)");
            lines.Add("    {");
            lines.Add("        _session = session ?? throw new ArgumentNullException(nameof(session));");
            lines.Add("    }");
        }
    }

    /// <summary>
    ///     Collects the reader interface and implementation files of every read-model
    ///     record, under <c>Contracts/{Plural}/I{Pascal}Reader.generated.cs</c> and
    ///     <c>Infrastructure/Readers/{Plural}/{Marten|EfCore}{Pascal}Reader.generated.cs</c>.
    ///     A read model naming neither an aggregate key nor a tuple key raises a sync
    ///     error and writes no reader.
    /// </summary>
    /// <param name="model">The built project model holding the read-model records.</param>
    /// <param name="target">The validated <c>cross-module-readers</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        PersistenceResolution persistence;

        try
        {
            persistence = PersistenceResolution.Resolve(model, target);
        }
        catch (InvalidOperationException exception)
        {
            errors.Add(exception.Message);
            return;
        }

        var useEfCore = persistence.IsEfCore;

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.ReadModel && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var plural = Naming.PluralPascal(name);
            var pascal = SyncNaming.ModulePascal(name);
            var fields = DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), pascal);
            var (keyType, keyNamespace, keyFields) = ReadModelsRenderer.KeyOf(record, module, moduleNamespace, fields, model, target);
            string? readerKeyType;
            string? readerKeyNamespace;

            if (keyFields.Count > 0)
            {
                readerKeyType = pascal + "Key";
                readerKeyNamespace = null;
            }
            else if (keyType is not null)
            {
                readerKeyType = keyType;
                readerKeyNamespace = keyNamespace;
            }
            else
            {
                errors.Add($"Read model '{record.Id}' names no aggregate or tuple key, so no cross-module reader can load it by identity.");
                continue;
            }

            if (!TryBuildIndexMethods(record, fields, errors, out var indexMethods))
            {
                continue;
            }

            if (!TryBuildReaderPaging(record, errors, out var paging))
            {
                continue;
            }

            var (_, readModelNamespace, contractsNamespace, _) = SyncPlan.ReadModelHomeOf(model, target, module, name);
            var infrastructureNamespace = moduleNamespace + ".Infrastructure.Readers." + plural;
            var (dbContextType, dbContextNamespace) = useEfCore
                ? PlatformTypeLocator.ResolveProductDbContext(model, moduleNamespace.Split('.')[0])
                : (null, null);
            var identityProperty = keyFields.Count == 0 && keyType is not null
                ? fields.Where(field => string.Equals(field.CSharpType, keyType, StringComparison.Ordinal))
                    .Select(field => SyncNaming.SanitizeConstName(field.Name))
                    .FirstOrDefault() ?? "Id"
                : "Id";
            var reader = new CrossModuleReader(
                record.Id,
                name,
                module,
                record.Field(RecordFields.Summary) ?? record.Title,
                readerKeyType,
                readerKeyNamespace,
                fields,
                indexMethods,
                useEfCore,
                dbContextType,
                dbContextNamespace,
                readModelNamespace,
                contractsNamespace,
                paging,
                identityProperty);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var className = (useEfCore ? "EfCore" : "Marten") + pascal + "Reader";

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(SyncPlan.ResolveContractsFolder(moduleFolder), plural, $"I{pascal}Reader.generated.cs"),
                RenderInterfaceDotnet(reader, contractsNamespace, model, target)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(moduleFolder, "Infrastructure", "Readers", plural, $"{className}.generated.cs"),
                RenderImplementationDotnet(reader, infrastructureNamespace, model, target)));
        }
    }

    /// <summary>Builds the index lookups of one read model, in index declaration order: a single-field index offers a one-parameter lookup and a multi-field index offers one parameter per declared index field, in declared order. An index naming an undeclared field records a sync error and offers no lookup.</summary>
    /// <param name="record">The read-model record.</param>
    /// <param name="fields">The typed fields the record declares.</param>
    /// <param name="errors">The error list receiving undeclared index field errors.</param>
    /// <param name="methods">The index lookup methods with unique names.</param>
    /// <returns>True when every index resolves to declared fields; otherwise false.</returns>
    private static bool TryBuildIndexMethods(
        Record record,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        List<string> errors,
        out List<ReaderIndexMethod> methods)
    {
        methods = [];
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var valid = true;

        foreach (var index in SyncPlan.IndexesOf(record))
        {
            var parameters = new List<ReaderIndexParameter>();
            var resolved = true;

            foreach (var fieldName in index.Fields)
            {
                var field = fields.FirstOrDefault(candidate =>
                    string.Equals(candidate.Name, fieldName, StringComparison.Ordinal)
                    || string.Equals(
                        SyncNaming.SanitizeConstName(candidate.Name),
                        SyncNaming.SanitizeConstName(fieldName),
                        StringComparison.Ordinal));

                if (field is null)
                {
                    var label = index.Name.Length > 0 ? $"index '{index.Name}'" : "an index";
                    errors.Add($"Read model '{record.Id}' {label} names field '{fieldName}', which the read model does not declare.");
                    valid = false;
                    resolved = false;
                    continue;
                }

                var property = SyncNaming.SanitizeConstName(field.Name);
                parameters.Add(new ReaderIndexParameter(field.CSharpType, CamelOf(property), property));
            }

            if (!resolved || parameters.Count == 0)
            {
                continue;
            }

            var methodName = SyncNaming.UniqueName(
                "FindBy" + string.Join("And", parameters.Select(parameter => parameter.PropertyName)) + "Async",
                taken);
            var first = parameters[0];
            methods.Add(new ReaderIndexMethod(methodName, first.FieldType, first.ParameterName, first.PropertyName, parameters));
        }

        return valid;
    }

    /// <summary>Reads the optional <c>readerPaging</c> block of one read-model record: positive <c>defaultLimit</c> and <c>maxLimit</c> integers with the maximum at least the default. A present but malformed block records a sync error.</summary>
    /// <param name="record">The read-model record.</param>
    /// <param name="errors">The error list receiving the malformed paging error.</param>
    /// <param name="paging">The declared paging, or null when the record declares none.</param>
    /// <returns>True when the block is absent or well-formed; otherwise false.</returns>
    private static bool TryBuildReaderPaging(Record record, List<string> errors, out ReaderPaging? paging)
    {
        paging = null;

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty("readerPaging", out var block))
        {
            return true;
        }

        var valid = block.ValueKind == JsonValueKind.Object
            && block.TryGetProperty("defaultLimit", out var defaultLimitElement)
            && defaultLimitElement.ValueKind == JsonValueKind.Number
            && defaultLimitElement.TryGetInt32(out var defaultLimit)
            && defaultLimit > 0
            && block.TryGetProperty("maxLimit", out var maxLimitElement)
            && maxLimitElement.ValueKind == JsonValueKind.Number
            && maxLimitElement.TryGetInt32(out var maxLimit)
            && maxLimit >= defaultLimit;

        if (!valid)
        {
            errors.Add($"Read model '{record.Id}' declares readerPaging without positive defaultLimit and maxLimit integers with maxLimit at least defaultLimit.");
            return false;
        }

        paging = new ReaderPaging(
            block.GetProperty("defaultLimit").GetInt32(),
            block.GetProperty("maxLimit").GetInt32());
        return true;
    }

    /// <summary>The kebab-case phrase naming the indexed fields of one lookup, joined with "and" for a multi-field index.</summary>
    /// <param name="method">The index lookup.</param>
    /// <returns>The phrase, such as "shelf-label" or "shelf-label and branch-id".</returns>
    private static string IndexPhraseOf(ReaderIndexMethod method) =>
        string.Join(" and ", method.AllParameters.Select(parameter => Naming.Kebab(parameter.PropertyName)));

    /// <summary>The leading index-lookup parameters (without the cancellation token): one per indexed field in declared order, plus the optional limit when the read model declares paging.</summary>
    /// <param name="reader">The resolved reader specification.</param>
    /// <param name="method">The index lookup.</param>
    /// <returns>The parameter text with a trailing comma and space, or the empty string for a parameterless lookup.</returns>
    private static string IndexSignatureOf(CrossModuleReader reader, ReaderIndexMethod method)
    {
        var parts = method.AllParameters
            .Select(parameter => $"{parameter.FieldType} {parameter.ParameterName}")
            .ToList();

        if (reader.Paging is not null)
        {
            parts.Add("int? limit = null");
        }

        return parts.Count == 0 ? "" : string.Join(", ", parts) + ", ";
    }

    /// <summary>The filter predicate of one index lookup: an equality test per indexed field in declared order, joined with <c>&amp;&amp;</c>.</summary>
    /// <param name="method">The index lookup.</param>
    /// <returns>The predicate text.</returns>
    private static string IndexPredicateOf(ReaderIndexMethod method) =>
        string.Join(" && ", method.AllParameters.Select(parameter => $"document.{parameter.PropertyName} == {parameter.ParameterName}"));

    /// <summary>The ids expression of a Marten batched load, or null when the key shape cannot batch-load by value (a composite key) and the caller must query instead. Primitive keys pass through; a typed identifier passes its <c>Value</c>.</summary>
    /// <param name="reader">The resolved reader specification.</param>
    /// <returns>The ids expression, or null for a query fallback.</returns>
    private static string? MartenLoadManyIdsOf(CrossModuleReader reader)
    {
        if (reader.KeyType is "Guid" or "string" or "int" or "long")
        {
            return "ids.ToArray()";
        }

        return reader.KeyType.EndsWith("Id", StringComparison.Ordinal)
            ? "ids.Select(id => id.Value).ToArray()"
            : null;
    }

    /// <summary>The camelCase parameter name of one PascalCase property name.</summary>
    /// <param name="name">The PascalCase property name.</param>
    /// <returns>The camelCase form of the name.</returns>
    private static string CamelOf(string name) =>
        name.Length > 0 && char.IsLetter(name[0])
            ? char.ToLowerInvariant(name[0]) + name[1..]
            : name;
}

/// <summary>The cross-module-readers part of the sync plan: collects one generated reader interface and implementation per read-model record.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated cross-module reader files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectCrossModuleReaders(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        CrossModuleReadersRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
