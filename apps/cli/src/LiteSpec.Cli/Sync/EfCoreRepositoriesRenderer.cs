using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the standard EF Core repository of every aggregate the records declare: one
///     sealed non-partial class per aggregate implementing its repository interface through
///     the single product DbContext under either closed EF Core binding
///     (<c>sqlite</c> with <c>efcore</c>, or <c>postgresql</c> with <c>efcore</c>). Loading
///     refuses an unknown identity with the aggregate's not-found domain exception, and
///     staging and removal only stage into the pipeline commit.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class EfCoreRepositoriesRenderer
{
    /// <summary>One standard EF Core repository the records determine for an aggregate.</summary>
    /// <param name="AggregateId">The aggregate identifier, such as <c>aggregate/lending.copy</c>.</param>
    /// <param name="Aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as copy.</param>
    /// <param name="DeclaresDeletion">Whether a command of the aggregate declares its removal, so the repository stages removals beside loads and stores.</param>
    /// <param name="NotFoundException">The aggregate's declared not-found refusal exception class name, such as CopyNotFoundDomainException.</param>
    /// <param name="DbContextType">The product DbContext type name injected through the constructor, such as LibraryDbContext.</param>
    /// <param name="DbContextNamespace">The namespace the product DbContext type lives in, or null when the type needs no using directive.</param>
    /// <param name="TenantParamTypes">Optional tenant identifier type names, simple or qualified, resolved from the repository interface's tenant-scoped overloads; null uses a <c>Guid</c> tenant parameter.</param>
    /// <param name="TenantUsings">Optional extra using namespaces the tenant identifier types need.</param>
    /// <param name="EraseParamType">Optional erase workspace parameter type, simple or qualified; defaults to the first tenant type when tenant types resolve and <c>Guid</c> otherwise.</param>
    /// <param name="TypedIdNamespace">Optional namespace holding the aggregate typed identifier; defaults to <c>{ModuleNamespace}.Domain.{Aggregates}.Identifiers</c>.</param>
    /// <param name="NotFoundNamespace">Optional namespace holding the not-found refusal exception; defaults to <c>{ModuleNamespace}.Domain.{Aggregates}.Exceptions</c>.</param>
    /// <param name="RepositoryInterfaceNamespace">Optional namespace holding <c>I{Aggregate}Repository</c> when it lives outside <c>Domain.{Aggregates}</c>.</param>
    /// <param name="DeclaresGuardLoad">Whether the repository interface declares a guard load (<c>GetForGuardAsync</c>), so the repository renders it through <c>LoadForGuardAsync</c>; false renders no guard method, keeping the standard signatures unchanged.</param>
    /// <param name="GuardTenantParamType">Optional tenant identifier type, simple or qualified, of a tenant-scoped guard load the repository interface declares; null renders the identity-only guard load.</param>
    /// <param name="DeclaresCustomFinders">Whether the repository interface declares methods beyond the generated CRUD set, so the generated class renders <c>partial</c> beside its hand-written finder companion; false keeps the standard non-partial class.</param>
    public sealed record EfCoreRepository(string AggregateId, string Aggregate, bool DeclaresDeletion, string NotFoundException, string DbContextType, string? DbContextNamespace, IReadOnlyList<string>? TenantParamTypes = null, IReadOnlyList<string>? TenantUsings = null, string? EraseParamType = null, string? TypedIdNamespace = null, string? NotFoundNamespace = null, string? RepositoryInterfaceNamespace = null, bool DeclaresGuardLoad = false, string? GuardTenantParamType = null, bool DeclaresCustomFinders = false);

    /// <summary>
    ///     Renders one aggregate's standard EF Core repository as C#: an internal sealed
    ///     non-partial class over the injected product DbContext under either closed
    ///     EF Core binding. Detached reads load through the platform hybrid helpers,
    ///     staging and removal stage through them, a declared guard load reads through
    ///     <c>LoadForGuardAsync</c>, and the repository adds the nullable and
    ///     tenant-scoped finds and erases one workspace by count.
    /// </summary>
    /// <param name="repository">The aggregate, its declared deletion, and the DbContext it injects.</param>
    /// <param name="namespace">The C# namespace of the module the repository belongs to.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(EfCoreRepository repository, string @namespace)
    {
        var pascal = SyncNaming.ModulePascal(repository.Aggregate);
        var kebab = Naming.Kebab(repository.Aggregate);
        var variable = SyncNaming.EscapeIdentifier(char.ToLowerInvariant(pascal[0]) + pascal[1..]);
        var domain = @namespace + ".Domain." + Naming.PluralPascal(repository.Aggregate);
        var repositoryNamespace = @namespace + ".Infrastructure.Persistence." + Naming.PluralPascal(repository.Aggregate);
        var typedIdNamespace = repository.TypedIdNamespace ?? (domain + ".Identifiers");
        var notFoundNamespace = repository.NotFoundNamespace ?? (domain + ".Exceptions");
        var className = "EfCore" + pascal + "Repository";
        var typedTenant = repository.TenantParamTypes is { Count: > 0 };
        var tenantTypes = ResolveTenantTypes(repository, typedTenant);
        var eraseParam = ResolveEraseParam(repository, typedTenant, tenantTypes);
        var guardTenant = repository.GuardTenantParamType is { Length: > 0 } guardText
            ? TenantParamOf(guardText)
            : null;
        var emitted = 1;
        var usings = new List<string>
        {
            "Microsoft.EntityFrameworkCore",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            domain,
        };

        void AddUsing(string? candidate)
        {
            if (candidate is { Length: > 0 }
                && !string.Equals(candidate, repositoryNamespace, StringComparison.Ordinal)
                && !repositoryNamespace.StartsWith(candidate + ".", StringComparison.Ordinal)
                && !usings.Contains(candidate, StringComparer.Ordinal))
            {
                usings.Add(candidate);
            }
        }

        AddUsing(notFoundNamespace);
        AddUsing(typedIdNamespace);
        AddUsing(repository.RepositoryInterfaceNamespace);

        // A DbContext of an enclosing namespace resolves without a using directive; any
        // other namespace is imported so the injected type name stays unqualified.
        AddUsing(repository.DbContextNamespace);

        // The hybrid reads and stages call the platform hybrid helpers of the product
        // DbContext, which live in the platform persistence namespace of the product root.
        AddUsing(@namespace.Split('.')[0] + ".Platform.Persistence");

        foreach (var tenantType in tenantTypes)
        {
            AddUsing(tenantType.Namespace);
        }

        if (guardTenant is not null)
        {
            AddUsing(guardTenant.Namespace);
        }

        AddUsing(eraseParam.Namespace);

        if (repository.TenantUsings is not null)
        {
            foreach (var tenantUsing in repository.TenantUsings)
            {
                AddUsing(tenantUsing);
            }
        }

        var lines = new List<string>
        {
            $"namespace {repositoryNamespace};",
            "",
            $"/// <summary>The generated EF Core repository of the {SyncNaming.EscapeXml(kebab)} aggregate ({SyncNaming.EscapeXml(repository.AggregateId)}).</summary>",
            SyncNaming.ImplementsLine(repository.AggregateId, "repository"),
            $"internal sealed{(repository.DeclaresCustomFinders ? " partial" : "")} class {className} : I{pascal}Repository",
            "{",
            $"    private readonly {repository.DbContextType} _dbContext;",
            "",
            $"    /// <summary>Creates a new <see cref=\"{className}\"/>.</summary>",
            "    /// <param name=\"dbContext\">The product DbContext the repository loads and stages through.</param>",
            $"    public {className}({repository.DbContextType} dbContext)",
            "    {",
            "        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));",
            "    }",
        };

        emitted = BeginMember(lines, emitted);
        lines.Add("    /// <summary>Finds one stored aggregate by its identity as a detached read for writing.</summary>");
        lines.Add("    /// <typeparam name=\"T\">The stored aggregate type.</typeparam>");
        lines.Add("    /// <param name=\"id\">The identity of the stored aggregate.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The detached aggregate, or null when no row carries the identity.</returns>");
        lines.Add("    private Task<T?> FindLocal<T>(object id, CancellationToken cancellationToken = default)");
        lines.Add("        where T : class");
        lines.Add("    {");
        lines.Add("        return _dbContext.LoadForWriteAsync<T>(id, cancellationToken);");
        lines.Add("    }");

        emitted = BeginMember(lines, emitted);
        lines.Add($"    /// <summary>Loads one {SyncNaming.EscapeXml(kebab)} by its identity, refusing an unknown one.</summary>");
        lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}.</returns>");
        lines.Add($"    /// <exception cref=\"{SyncNaming.EscapeXml(repository.NotFoundException)}\">No {SyncNaming.EscapeXml(kebab)} carries the identity.</exception>");
        lines.Add($"    public async Task<{pascal}> GetByIdAsync({pascal}Id id, CancellationToken cancellationToken = default)");
        lines.Add("    {");

        lines.Add($"        var {variable} = await FindLocal<{pascal}>(id, cancellationToken).ConfigureAwait(false);");

        lines.Add("");
        lines.Add($"        return {variable} ?? throw new {repository.NotFoundException}();");
        lines.Add("    }");

        foreach (var tenantType in tenantTypes)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Loads one {SyncNaming.EscapeXml(kebab)} by its identity inside one tenant, refusing an unknown one and one of another tenant.</summary>");
            lines.Add($"    /// <param name=\"{tenantType.ParameterName}\">The identity of the tenant the aggregate belongs to.</param>");
            lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}.</returns>");
            lines.Add($"    /// <exception cref=\"{SyncNaming.EscapeXml(repository.NotFoundException)}\">No {SyncNaming.EscapeXml(kebab)} carries the identity inside the tenant.</exception>");
            lines.Add($"    public async Task<{pascal}> GetByIdAsync({tenantType.SimpleName} {tenantType.ParameterName}, {pascal}Id id, CancellationToken cancellationToken = default)");
            lines.Add("    {");
            lines.Add($"        var {variable} = await _dbContext.LoadForWriteAsync<{pascal}>({tenantType.Argument}, id, cancellationToken).ConfigureAwait(false);");
            lines.Add("");
            lines.Add($"        return {variable} ?? throw new {repository.NotFoundException}();");
            lines.Add("    }");
        }

        emitted = BeginMember(lines, emitted);
        lines.Add($"    /// <summary>Finds one {SyncNaming.EscapeXml(kebab)} by its identity, or null when no row carries it.</summary>");
        lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}, or null when no row carries the identity.</returns>");
        lines.Add($"    public async Task<{pascal}?> FindByIdAsync({pascal}Id id, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add($"        return await FindLocal<{pascal}>(id, cancellationToken).ConfigureAwait(false);");
        lines.Add("    }");

        foreach (var tenantType in tenantTypes)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Finds one {SyncNaming.EscapeXml(kebab)} by its identity inside one tenant, or null when no row carries it there.</summary>");
            lines.Add($"    /// <param name=\"{tenantType.ParameterName}\">The identity of the tenant the aggregate belongs to.</param>");
            lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}, or null when no row carries the identity inside the tenant.</returns>");
            lines.Add($"    public async Task<{pascal}?> FindByIdAsync({tenantType.SimpleName} {tenantType.ParameterName}, {pascal}Id id, CancellationToken cancellationToken = default)");
            lines.Add("    {");
            lines.Add($"        return await _dbContext.LoadForWriteAsync<{pascal}>({tenantType.Argument}, id, cancellationToken).ConfigureAwait(false);");
            lines.Add("    }");
        }

        if (repository.DeclaresGuardLoad)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Guards one {SyncNaming.EscapeXml(kebab)} by its identity inside the guarded transaction, refusing an unknown one.</summary>");

            if (guardTenant is not null)
            {
                lines.Add($"    /// <param name=\"{guardTenant.ParameterName}\">The identity of the tenant the aggregate belongs to.</param>");
            }

            lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}.</returns>");
            lines.Add($"    /// <exception cref=\"{SyncNaming.EscapeXml(repository.NotFoundException)}\">No {SyncNaming.EscapeXml(kebab)} carries the identity.</exception>");

            var guardParameters = guardTenant is not null
                ? $"{guardTenant.SimpleName} {guardTenant.ParameterName}, {pascal}Id id, CancellationToken cancellationToken = default"
                : $"{pascal}Id id, CancellationToken cancellationToken = default";
            var guardArguments = guardTenant is not null
                ? $"{guardTenant.Argument}, id, cancellationToken"
                : "id, cancellationToken";

            lines.Add($"    public async Task<{pascal}> GetForGuardAsync({guardParameters})");
            lines.Add("    {");
            lines.Add($"        var {variable} = await _dbContext.LoadForGuardAsync<{pascal}, {pascal}Id>({guardArguments}).ConfigureAwait(false);");
            lines.Add("");
            lines.Add($"        return {variable} ?? throw new {repository.NotFoundException}();");
            lines.Add("    }");
        }

        emitted = BeginMember(lines, emitted);
        lines.Add($"    /// <summary>Stages a new or changed {SyncNaming.EscapeXml(kebab)} for the pipeline commit.</summary>");
        lines.Add($"    /// <param name=\"{variable}\">The {SyncNaming.EscapeXml(kebab)} to stage.</param>");
        lines.Add($"    public void Store({pascal} {variable})");
        lines.Add("    {");
        lines.Add($"        ArgumentNullException.ThrowIfNull({variable});");

        lines.Add($"        _dbContext.StageHybrid({variable});");

        lines.Add("    }");

        if (repository.DeclaresDeletion)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Stages the removal of one {SyncNaming.EscapeXml(kebab)} for the pipeline commit.</summary>");
            lines.Add($"    /// <param name=\"{variable}\">The {SyncNaming.EscapeXml(kebab)} to remove.</param>");
            lines.Add($"    public void Remove({pascal} {variable})");
            lines.Add("    {");
            lines.Add($"        ArgumentNullException.ThrowIfNull({variable});");

            lines.Add($"        _dbContext.RemoveHybrid({variable});");

            lines.Add("    }");
        }

        emitted = BeginMember(lines, emitted);
        lines.Add($"    /// <summary>Erases every {SyncNaming.EscapeXml(kebab)} of one workspace from the hybrid store.</summary>");
        lines.Add($"    /// <param name=\"{eraseParam.ParameterName}\">The identity of the workspace to erase.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The number of aggregates removed.</returns>");
        lines.Add($"    public async Task<int> EraseWorkspaceAsync({eraseParam.SimpleName} {eraseParam.ParameterName}, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add($"        return await _dbContext.EraseWorkspaceAsync<{pascal}>({eraseParam.Argument}, cancellationToken).ConfigureAwait(false);");
        lines.Add("    }");

        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), repositoryNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>One resolved tenant parameter: its simple type name, its namespace, its parameter name and the argument expression the platform helpers take.</summary>
    /// <param name="SimpleName">The simple tenant identifier type name.</param>
    /// <param name="Namespace">The namespace of the tenant identifier type, or null when the type needs no using directive.</param>
    /// <param name="ParameterName">The parameter name derived from the type name.</param>
    /// <param name="Argument">The argument expression passed to the platform helper, unwrapping a typed identifier to its underlying value.</param>
    private sealed record TenantParam(string SimpleName, string? Namespace, string ParameterName, string Argument);

    /// <summary>Resolves the tenant parameter types of the tenant-scoped overloads: the configured types for typed-id style, or <c>Guid</c> for guid style.</summary>
    /// <param name="repository">The repository being rendered.</param>
    /// <param name="typedTenant">Whether typed-id tenant style applies.</param>
    /// <returns>The resolved tenant parameters in declaration order.</returns>
    private static List<TenantParam> ResolveTenantTypes(EfCoreRepository repository, bool typedTenant)
    {
        if (!typedTenant)
        {
            return [TenantParamOf("Guid")];
        }

        var entries = repository.TenantParamTypes is { Count: > 0 } configured ? configured : ["TenantId"];
        var resolved = new List<TenantParam>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            if (entry is { Length: > 0 } text && seen.Add(text.Trim()))
            {
                resolved.Add(TenantParamOf(text));
            }
        }

        return resolved.Count > 0 ? resolved : [TenantParamOf("TenantId")];
    }

    /// <summary>Resolves the erase workspace parameter: the configured erase type, else the first tenant type for typed-id style, else <c>Guid</c>.</summary>
    /// <param name="repository">The repository being rendered.</param>
    /// <param name="typedTenant">Whether typed-id tenant style applies.</param>
    /// <param name="tenantTypes">The resolved tenant parameters of the tenant-scoped overloads.</param>
    /// <returns>The resolved erase parameter.</returns>
    private static TenantParam ResolveEraseParam(EfCoreRepository repository, bool typedTenant, List<TenantParam> tenantTypes)
    {
        if (repository.EraseParamType is { Length: > 0 } configured)
        {
            return TenantParamOf(configured, "workspaceId");
        }

        if (typedTenant && tenantTypes.Count > 0)
        {
            return tenantTypes[0];
        }

        return TenantParamOf("Guid", "workspaceId");
    }

    /// <summary>Splits one tenant type name into its simple name, namespace, parameter name and helper argument.</summary>
    /// <param name="typeName">The simple or qualified tenant type name.</param>
    /// <param name="guidParameterName">The parameter name a <c>Guid</c> tenant parameter carries.</param>
    /// <returns>The resolved tenant parameter.</returns>
    private static TenantParam TenantParamOf(string typeName, string guidParameterName = "tenantId")
    {
        var trimmed = typeName.Trim().TrimEnd('?');
        var dot = trimmed.LastIndexOf('.');
        var namespaceName = dot > 0 ? trimmed[..dot] : null;
        var simple = dot > 0 && dot < trimmed.Length - 1 ? trimmed[(dot + 1)..] : trimmed;
        var parameterName = string.Equals(simple, "Guid", StringComparison.Ordinal)
            ? guidParameterName
            : char.ToLowerInvariant(simple[0]) + simple[1..];
        var argument = string.Equals(simple, "Guid", StringComparison.Ordinal) ? parameterName : parameterName + ".Value";

        return new TenantParam(simple, namespaceName, parameterName, argument);
    }

    /// <summary>
    ///     Collects one generated repository file for each EF Core-backed aggregate of the target
    ///     module: the consumer declares EF Core as its .NET ORM, and no hand-written repository
    ///     under another class name already implements the aggregate's repository interface. A
    ///     non-partial hand-written class carrying the generated class name blocks the file,
    ///     because a second declaration beside it would not compile; when the interface declares
    ///     custom finders beyond the generated CRUD set the file renders <c>partial</c> instead,
    ///     beside its sanctioned hand-written partial companion. A generated file from an earlier
    ///     sync is the standard repository itself, not an override, so it never blocks the next render.
    /// </summary>
    /// <param name="model">The built project model holding the aggregate and use case records.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        var persistence = PersistenceResolution.Resolve(model, target);

        if (!persistence.IsEfCore)
        {
            return;
        }

        var bypass = SyncPlan.CurrentOptions.BypassSuppression;
        const string classPrefix = "EfCore";
        var productNamespace = SyncPlan.DeriveProductNamespace(model.Config);
        var (productDbContextType, productDbContextNamespace) = PlatformTypeLocator.ResolveProductDbContext(model, productNamespace);

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is not null)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);
            var module = record.Module!;

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var generatedName = classPrefix + pascal + "Repository";
            var folder = Path.Combine(
                moduleFolder,
                "Infrastructure",
                "Persistence",
                Naming.PluralPascal(name));
            var targetFile = Path.Combine(folder, $"{generatedName}.generated.cs");

            var handFile = HandWrittenRepositoryFileOf(model, pascal, generatedName, moduleFolder);

            if (handFile is not null && !bypass)
            {
                RecordSuppressed(model, module, record.Id, targetFile, handFile, "interface-impl", "A hand-written repository already implements the repository interface.");
                continue;
            }

            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var typedIdNamespace = SyncPlan.TypedIdNamespaceOf(model, target, module, name);
            var (notFoundException, notFoundNamespace) = ResolveNotFoundException(model, record, name, moduleFolder, moduleNamespace);
            var repositoryInterfaceNamespace = SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, SyncPlan.ResolveContractsFolder(moduleFolder), "I" + pascal + "Repository");
            var (tenantTypes, eraseType, tenantUsings, declaresGuardLoad, guardTenantType, hasInterfaceTenantTypes, declaresCustomFinders) = TenantFactsOf(model, target, moduleFolder, module, pascal);

            var namesake = HandWrittenNamesakeOf(folder, generatedName);

            if (namesake is { } found && !bypass
                && !(found.Trigger == "partial-companion" && declaresCustomFinders))
            {
                RecordSuppressed(
                    model,
                    module,
                    record.Id,
                    targetFile,
                    found.Path,
                    found.Trigger,
                    found.Trigger == "partial-companion"
                        ? "A hand-written partial repository class carries the generated class name."
                        : "A non-partial hand-written repository class carries the generated class name.");
                continue;
            }

            EnsureEraseTenantColumnMapped(model, record, tenantTypes, eraseType, guardTenantType, hasInterfaceTenantTypes);

            files.Add(new SyncPlan.SyncedFile(
                targetFile,
                RenderDotnet(
                    new EfCoreRepository(record.Id, name, DeclaresDeletion(model, record), notFoundException, productDbContextType, productDbContextNamespace, TenantParamTypes: tenantTypes, TenantUsings: tenantUsings, EraseParamType: eraseType, TypedIdNamespace: typedIdNamespace, NotFoundNamespace: notFoundNamespace, RepositoryInterfaceNamespace: repositoryInterfaceNamespace, DeclaresGuardLoad: declaresGuardLoad, GuardTenantParamType: guardTenantType, DeclaresCustomFinders: declaresCustomFinders),
                    moduleNamespace)));
        }
    }

    /// <summary>Records one suppressed audit entry for an EF Core repository a hand-written file replaces.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The aggregate record identifier.</param>
    /// <param name="targetPath">The absolute generated file path.</param>
    /// <param name="suppressorPath">The absolute hand-written suppressor path, or null.</param>
    /// <param name="trigger">The suppression trigger.</param>
    /// <param name="reason">The suppression reason.</param>
    private static void RecordSuppressed(ProjectModel model, string module, string recordId, string targetPath, string? suppressorPath, string trigger, string reason) =>
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            "efcore-repositories",
            module,
            recordId,
            RelativePathOf(model, targetPath),
            "suppressed",
            suppressorPath is null ? null : RelativePathOf(model, suppressorPath),
            trigger,
            reason));

    /// <summary>The consumer-relative path of one absolute file path, with forward slashes.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="path">The absolute file path.</param>
    /// <returns>The relative path text.</returns>
    private static string RelativePathOf(ProjectModel model, string path) =>
        Path.GetRelativePath(model.Config.Root, path).Replace('\\', '/');

    /// <summary>
    ///     The tenant identifier types the repository interface declares for typed-id style,
    ///     qualified with their declared namespace or resolved from the project's tenancy term and
    ///     <c>typed-ids</c> target when the interface declares none yet, plus the erase
    ///     parameter type, the guard load declaration, and the using namespaces the interface
    ///     file carries.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="moduleFolder">The resolved folder of the aggregate's module.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <returns>The qualified tenant type names, the erase parameter type, the using namespaces, whether a guard load is declared, its tenant parameter type, whether the tenant types came from the interface, and whether the interface declares methods beyond the generated CRUD set.</returns>
    private static (List<string>? Types, string? EraseType, List<string>? Usings, bool DeclaresGuardLoad, string? GuardTenantType, bool HasInterfaceTenantTypes, bool HasCustomMethods) TenantFactsOf(
        ProjectModel model,
        SyncTarget target,
        string moduleFolder,
        string module,
        string pascal)
    {
        var types = new List<string>();
        var seenTypes = new HashSet<string>(StringComparer.Ordinal);
        var usings = new SortedSet<string>(StringComparer.Ordinal);
        string? eraseType = null;
        var declaresGuardLoad = false;
        string? guardTenantType = null;
        var hasCustomMethods = false;
        var expectedInterface = "I" + pascal + "Repository";
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
        var roots = new[]
        {
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Domain"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Ports"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application"),
            contractsFolder,
        }
        .Where(path => path.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

        var declaredNamespaces = DeclaredTypeNamespaces(model, roots);

        string Qualify(string typeText)
        {
            if (typeText.Contains('.', StringComparison.Ordinal))
            {
                return typeText;
            }

            if (declaredNamespaces.TryGetValue(typeText, out var found) && found is { Length: > 0 })
            {
                return found + "." + typeText;
            }

            if (ResolveTypedIdTypeNamespaceFromRecords(model, target, typeText, module) is { Length: > 0 } recordNs)
            {
                return recordNs + "." + typeText;
            }

            return typeText;
        }

        foreach (var file in EnumerateCSharpFiles(roots))
        {
            if (SyncPlan.CachedCSharpRootOf(file) is not { } root)
            {
                continue;
            }

            foreach (var declaration in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, expectedInterface, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var usingDirective in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
                {
                    if (usingDirective.Alias is not null || usingDirective.StaticKeyword.RawKind != 0)
                    {
                        continue;
                    }

                    var usingName = usingDirective.Name?.ToString();

                    if (usingName is { Length: > 0 })
                    {
                        usings.Add(usingName);
                    }
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (method.Identifier.ValueText is not ("GetByIdAsync" or "FindByIdAsync" or "FindByIdForTenantAsync" or "GetByIdForTenantAsync" or "GetForGuardAsync" or "SaveAsync" or "RemoveAsync" or "EraseWorkspaceAsync" or "Store" or "Remove"))
                    {
                        hasCustomMethods = true;
                    }

                    var parameters = method.ParameterList.Parameters;
                    var count = parameters.Count;

                    if (count > 0 && IsNamedType(parameters[count - 1].Type, "CancellationToken"))
                    {
                        count--;
                    }

                    if (count == 0)
                    {
                        continue;
                    }

                    if ((method.Identifier.ValueText is "GetByIdAsync" or "FindByIdAsync") && count >= 2)
                    {
                        var qualified = Qualify(TypeTextOf(parameters[0].Type));

                        if (seenTypes.Add(qualified))
                        {
                            types.Add(qualified);
                        }
                    }
                    else if (method.Identifier.ValueText == "EraseWorkspaceAsync")
                    {
                        eraseType ??= Qualify(TypeTextOf(parameters[0].Type));
                    }
                    else if (method.Identifier.ValueText == "GetForGuardAsync")
                    {
                        declaresGuardLoad = true;

                        if (count >= 2)
                        {
                            guardTenantType ??= Qualify(TypeTextOf(parameters[0].Type));
                        }
                    }
                }
            }
        }

        var hasInterfaceTenantTypes = types.Count > 0;

        if (types.Count == 0 && SyncNaming.TenantIdentifierNameOf(model.Config.TenancyTenantTerm) is { } tenantTypeName)
        {
            var qualified = Qualify(tenantTypeName);

            if (!qualified.Contains('.', StringComparison.Ordinal))
            {
                var located = PlatformTypeLocator.ResolveNamespace(model, tenantTypeName, "__unresolved__");

                if (!string.Equals(located, "__unresolved__", StringComparison.Ordinal))
                {
                    qualified = located + "." + tenantTypeName;
                }
            }

            types.Add(qualified);
        }

        return (
            types.Count > 0 ? types : null,
            eraseType,
            usings.Count > 0 ? [.. usings] : null,
            declaresGuardLoad,
            guardTenantType,
            hasInterfaceTenantTypes,
            hasCustomMethods);
    }

    /// <summary>Resolves the typed-ID namespace for <paramref name="typeName"/> from aggregate or actor records in the model.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="typeName">The typed identifier type name, such as <c>WorkspaceId</c>.</param>
    /// <param name="fallbackModule">The current module name when an actor record names none.</param>
    /// <returns>The resolved identifier namespace, or null when no matching record exists.</returns>
    private static string? ResolveTypedIdTypeNamespaceFromRecords(
        ProjectModel model,
        SyncTarget target,
        string typeName,
        string fallbackModule)
    {
        if (!typeName.EndsWith("Id", StringComparison.Ordinal) || typeName.Length <= 2)
        {
            return null;
        }

        foreach (var record in model.Records
            .Where(candidate => !candidate.Derived && candidate.Type == RecordTypes.Aggregate && candidate.Module is { Length: > 0 })
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (Identifiers.TrySplit(record.Id, out _, out _, out var aggName)
                && string.Equals(SyncNaming.ModulePascal(aggName) + "Id", typeName, StringComparison.Ordinal))
            {
                return SyncPlan.TypedIdNamespaceOf(model, target, record.Module!, aggName);
            }
        }

        foreach (var record in model.Records
            .Where(candidate => !candidate.Derived && candidate.Type == RecordTypes.Actor)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (Identifiers.TrySplit(record.Id, out _, out var actorModule, out var actorName)
                && string.Equals(SyncNaming.ModulePascal(actorName) + "Id", typeName, StringComparison.Ordinal))
            {
                return SyncPlan.TypedIdNamespaceOf(model, target, actorModule ?? fallbackModule, actorName);
            }
        }

        return null;
    }

    /// <summary>The namespace each type name declares under the given roots and loaded model trees, first declaration in path order wins.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="roots">The folders to scan.</param>
    /// <returns>The simple type name to namespace map.</returns>
    private static Dictionary<string, string?> DeclaredTypeNamespaces(ProjectModel model, IReadOnlyList<string> roots)
    {
        var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in EnumerateCSharpFiles(roots))
        {
            if (SyncPlan.CachedCSharpRootOf(file) is { } root)
            {
                IndexDeclaredNamespaces(map, root);
            }
        }

        foreach (var (typeName, declaredNamespace) in SourceTreeTypeNamespaces(model))
        {
            map.TryAdd(typeName, declaredNamespace);
        }

        foreach (var type in model.Code.DomainTypes)
        {
            if (type.Namespace is { Length: > 0 })
            {
                map.TryAdd(type.Name, type.Namespace);
            }
        }

        return map;
    }

    /// <summary>Indexes the namespace each type name declares in one syntax root, first declaration in the root wins.</summary>
    /// <param name="map">The type name to namespace map receiving each declaration.</param>
    /// <param name="root">The syntax root to index.</param>
    private static void IndexDeclaredNamespaces(Dictionary<string, string?> map, SyntaxNode root)
    {
        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax)
            {
                continue;
            }

            var parts = declaration.Ancestors()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .Select(space => space.Name.ToString())
                .Reverse()
                .Where(part => part.Length > 0)
                .ToList();
            map.TryAdd(declaration.Identifier.ValueText, parts.Count > 0 ? string.Join('.', parts) : null);
        }
    }

    /// <summary>The namespace each type name declares across the model's source trees, first declaration in path order wins, computed once per build pass instead of once per aggregate.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The simple type name to namespace map of the source trees.</returns>
    private static Dictionary<string, string?> SourceTreeTypeNamespaces(ProjectModel model) =>
        SyncPlan.Memoize(
            "efcore-repositories-source-tree-namespaces",
            () =>
            {
                var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

                foreach (var (_, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    IndexDeclaredNamespaces(map, tree.GetRoot());
                }

                return map;
            });

    /// <summary>Enumerates the C# files under the given roots in path order, skipping generated and build output files, once per build pass per root set.</summary>
    /// <param name="roots">The folders to scan.</param>
    /// <returns>The file paths.</returns>
    private static List<string> EnumerateCSharpFiles(IReadOnlyList<string> roots) =>
        SyncPlan.Memoize(
            "efcore-repositories-csharp-files\0" + string.Join("\0", roots),
            () => EnumerateCSharpFilesUncached(roots));

    /// <summary>Enumerates the C# files under the given roots in path order, skipping generated and build output files.</summary>
    /// <param name="roots">The folders to scan.</param>
    /// <returns>The file paths.</returns>
    private static List<string> EnumerateCSharpFilesUncached(IReadOnlyList<string> roots)
    {
        var files = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rootFolder in roots)
        {
            if (!Directory.Exists(rootFolder))
            {
                continue;
            }

            try
            {
                foreach (var file in Directory.EnumerateFiles(rootFolder, "*.cs", SearchOption.AllDirectories))
                {
                    if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var relative = Path.GetRelativePath(rootFolder, file);
                    var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

                    if (segments.Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    files.Add(Path.GetFullPath(file));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable roots.
            }
        }

        return [.. files];
    }

    /// <summary>The type text of one parameter, without nullability or whitespace.</summary>
    /// <param name="type">The parameter type syntax.</param>
    /// <returns>The compact type text.</returns>
    private static string TypeTextOf(TypeSyntax? type)
    {
        if (type is null)
        {
            return "";
        }

        var unwrapped = type is NullableTypeSyntax nullable ? nullable.ElementType : type;

        return string.Concat(unwrapped.ToString().Where(character => !char.IsWhiteSpace(character)));
    }

    /// <summary>Adds the blank line before one rendered member and counts it, so the first member follows the opening brace directly.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="emitted">The count of members already rendered.</param>
    /// <returns>The count of members rendered including the one that follows.</returns>
    private static int BeginMember(List<string> lines, int emitted)
    {
        if (emitted > 0)
        {
            lines.Add("");
        }

        return emitted + 1;
    }

    /// <summary>The use-case verbs that declare the removal of the aggregate they write.</summary>
    private static readonly HashSet<string> DeletionVerbs = new(StringComparer.Ordinal) { "remove", "delete", "erase" };

    /// <summary>
    ///     Fails loudly when an aggregate that requires <c>EraseWorkspaceAsync</c> carries its
    ///     tenant property outside the mapped scalar columns: the EF Core configuration maps
    ///     only the identity and indexed fields as columns, so a workspace erase over an
    ///     unmapped tenant property would have no tenant column to delete by. An aggregate
    ///     requires the erase when its repository interface declares it, when its interface
    ///     declares tenant-scoped overloads over a tenant property the record declares, when
    ///     the configured tenancy term names a tenant property the record declares, or when a
    ///     tenant-scoped index rides on a declared <c>TenantId</c> property.
    /// </summary>
    /// <param name="model">The built project model holding the tenancy configuration.</param>
    /// <param name="record">The aggregate record.</param>
    /// <param name="tenantTypes">The resolved tenant identifier type names, or null for Guid style.</param>
    /// <param name="eraseType">The erase workspace parameter type the repository interface declares, or null when it declares none.</param>
    /// <param name="guardTenantType">The tenant identifier type of a tenant-scoped guard load the interface declares, or null.</param>
    /// <param name="hasInterfaceTenantTypes">Whether the tenant types came from the repository interface rather than the tenancy fallback.</param>
    /// <exception cref="InvalidOperationException">The aggregate requires a workspace erase but its tenant property is not an indexed scalar column.</exception>
    private static void EnsureEraseTenantColumnMapped(
        ProjectModel model,
        Record record,
        List<string>? tenantTypes,
        string? eraseType,
        string? guardTenantType,
        bool hasInterfaceTenantTypes)
    {
        var declared = DeclaredPropertyNamesOf(record);
        var tenancyProperty = SyncNaming.TenantIdentifierNameOf(model.Config.TenancyTenantTerm);
        var candidates = new List<string>();

        void AddCandidate(string? typeText)
        {
            if (typeText is not { Length: > 0 } text)
            {
                return;
            }

            var simple = TenantParamOf(text).SimpleName;

            if (simple.Length > 0
                && !string.Equals(simple, "Guid", StringComparison.Ordinal)
                && !candidates.Contains(simple, StringComparer.Ordinal))
            {
                candidates.Add(simple);
            }
        }

        AddCandidate(eraseType);

        if (tenantTypes is { Count: > 0 })
        {
            AddCandidate(tenantTypes[0]);
        }

        AddCandidate(guardTenantType);

        if (tenancyProperty is not null && !candidates.Contains(tenancyProperty, StringComparer.Ordinal))
        {
            candidates.Add(tenancyProperty);
        }

        var tenantProperty = candidates.FirstOrDefault(candidate => declared.Contains(candidate))
            ?? candidates.FirstOrDefault()
            ?? (declared.Contains("TenantId") ? "TenantId" : null);

        if (tenantProperty is null)
        {
            return;
        }

        var requiresErase = eraseType is not null
            || (tenancyProperty is not null && declared.Contains(tenancyProperty))
            || (hasInterfaceTenantTypes && declared.Contains(tenantProperty))
            || (string.Equals(tenantProperty, "TenantId", StringComparison.Ordinal)
                && SyncPlan.IndexesOf(record).Any(index => index.TenantScoped));

        if (!requiresErase)
        {
            return;
        }

        var mapped = new HashSet<string>(
            SyncPlan.IndexesOf(record).SelectMany(index => index.Fields).Select(SyncNaming.SanitizeConstName),
            StringComparer.Ordinal);
        mapped.Add("Id");

        if (!mapped.Contains(tenantProperty))
        {
            throw new InvalidOperationException(
                $"Aggregate '{record.Id}' requires EraseWorkspaceAsync over tenant property '{tenantProperty}', but that property is not mapped as an indexed scalar column. Declare an index over the tenant property so the EF Core configuration maps its column before sync emits the workspace erase.");
        }
    }

    /// <summary>The PascalCase property names the aggregate record declares in its parts, fields, and data entries.</summary>
    /// <param name="record">The aggregate record.</param>
    /// <returns>The declared property names.</returns>
    private static HashSet<string> DeclaredPropertyNamesOf(Record record)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in new[] { RecordFields.Parts, RecordFields.Fields, "data" })
        {
            foreach (var entry in record.Objects(field))
            {
                var name = SyncPlan.EntryText(entry, RecordFields.Name);

                if (name.Length > 0)
                {
                    names.Add(SyncNaming.SanitizeConstName(name));
                }
            }
        }

        return names;
    }

    /// <summary>Whether a hand-written repository under another class name already implements the aggregate's repository interface in the current module. A hand-written class carrying the generated class name is a namesake handled separately and never counts here.</summary>
    /// <param name="model">The built project model holding the code read.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="generatedName">The generated repository class name under the configured prefix.</param>
    /// <param name="moduleFolder">The resolved folder of the aggregate's module.</param>
    /// <returns>The hand-written repository file path, or null when none exists.</returns>
    private static string? HandWrittenRepositoryFileOf(ProjectModel model, string pascal, string generatedName, string moduleFolder) =>
        model.Code.RepositoryImplementations
            .FirstOrDefault(implementation =>
                string.Equals(implementation.Interface, "I" + pascal + "Repository", StringComparison.Ordinal)
                && !string.Equals(implementation.Class, generatedName, StringComparison.Ordinal)
                && !Path.GetFileName(implementation.File).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && !SyncPlan.IsDeletedPath(implementation.File)
                && IsUnderFolder(implementation.File, moduleFolder))
            ?.File;

    /// <summary>The hand-written file declaring the generated repository class name in its aggregate folder, if one stands there: a partial companion or a non-partial namesake. A generated file from an earlier sync is the standard repository itself, not a namesake.</summary>
    /// <param name="folder">The Persistence folder of the aggregate the generated file lands in.</param>
    /// <param name="className">The generated repository class name, such as EfCoreCopyRepository.</param>
    /// <returns>The namesake file path and its trigger, or null when no hand-written file declares the class name.</returns>
    private static (string Path, string Trigger)? HandWrittenNamesakeOf(string folder, string className)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.cs").OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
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
                    if (type.Parent is TypeDeclarationSyntax || type.Identifier.ValueText != className)
                    {
                        continue;
                    }

                    var partial = type.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword);
                    return (file, partial ? "partial-companion" : "non-partial-type");
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>Whether a type syntax node names the given unqualified type identifier.</summary>
    /// <param name="type">The parameter type syntax node.</param>
    /// <param name="simpleName">The expected unqualified identifier, such as <c>Guid</c> or <c>CancellationToken</c>.</param>
    /// <returns>True when the type syntax terminates with <paramref name="simpleName" />.</returns>
    private static bool IsNamedType(TypeSyntax? type, string simpleName)
    {
        if (type is NullableTypeSyntax nullable)
        {
            type = nullable.ElementType;
        }

        var identifier = type switch
        {
            IdentifierNameSyntax direct => direct.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax aliased => aliased.Name.Identifier.ValueText,
            _ => null,
        };

        return string.Equals(identifier, simpleName, StringComparison.Ordinal);
    }

    /// <summary>Whether a file sits under a folder.</summary>
    /// <param name="file">The file path under test.</param>
    /// <param name="folder">The folder path.</param>
    /// <returns>True when the file path lies under the folder path.</returns>
    private static bool IsUnderFolder(string file, string folder)
    {
        var root = Path.GetFullPath(folder);
        var prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;

        return Path.GetFullPath(file).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Resolves the not-found exception type name and namespace from the aggregate's declared not-found refusal.</summary>
    /// <param name="model">The built project model holding refusal sets and source trees.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <param name="name">The aggregate name in kebab-case.</param>
    /// <param name="moduleFolder">The resolved module folder on disk.</param>
    /// <param name="moduleNamespace">The resolved module C# namespace.</param>
    /// <returns>The simple exception type name and its resolved namespace.</returns>
    private static (string TypeName, string NamespaceName) ResolveNotFoundException(
        ProjectModel model,
        Record aggregate,
        string name,
        string moduleFolder,
        string moduleNamespace)
    {
        var fallbackNamespace = moduleNamespace + ".Domain." + Naming.PluralPascal(name) + ".Exceptions";
        var defaultName = NotFoundExceptionName(model, aggregate, name);
        var defaultDeclared = SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder: null, defaultName, ignoreCase: true);
        return (defaultName, string.IsNullOrWhiteSpace(defaultDeclared) ? fallbackNamespace : defaultDeclared);
    }

    /// <summary>
    ///     The exception class name of the aggregate's declared not-found refusal: the refusal
    ///     the aggregate's refusal set declares for an unknown identity, named as the domain
    ///     exception shells name it. An aggregate-specific name, such as <c>copy-unknown</c>,
    ///     wins over the generic <c>not-found</c> name; when the aggregate declares neither,
    ///     the name derives from the generic not-found refusal.
    /// </summary>
    /// <param name="model">The built project model holding the refusal sets.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <param name="name">The aggregate name in kebab-case.</param>
    /// <returns>The not-found refusal exception class name.</returns>
    private static string NotFoundExceptionName(ProjectModel model, Record aggregate, string name)
    {
        var kebab = Naming.Kebab(name);
        string? generic = null;
        string? categoryNotFound = null;

        foreach (RefusalEntry entry in model.RefusalSets)
        {
            if (entry.Aggregate is not { Length: > 0 } folder
                || !string.Equals(entry.Module, aggregate.Module, StringComparison.Ordinal)
                || !(string.Equals(folder, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(folder, Naming.PluralKebab(name), StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var refusalName = entry.Code.Contains('.', StringComparison.Ordinal)
                ? entry.Code[(entry.Code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : entry.Code;

            if (refusalName == kebab + "-not-found" || refusalName == kebab + "-unknown")
            {
                return DomainExceptionsRenderer.NameOf(name, refusalName);
            }

            if (refusalName is "not-found" or "unknown")
            {
                generic ??= refusalName;
            }
            else if (entry.Status == 404
                && (refusalName.EndsWith("-not-found", StringComparison.Ordinal)
                    || refusalName.EndsWith("-unknown", StringComparison.Ordinal)))
            {
                categoryNotFound ??= refusalName;
            }
        }

        return DomainExceptionsRenderer.NameOf(name, generic ?? categoryNotFound ?? "not-found");
    }

    /// <summary>
    ///     Whether deletion of the aggregate is declared: a command use case writing the aggregate
    ///     whose name opens with a removal verb.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <returns>True when a removal command writes the aggregate.</returns>
    private static bool DeclaresDeletion(ProjectModel model, Record aggregate) =>
        model.Records.Any(record =>
            record.Type == RecordTypes.UseCase
            && !record.Derived
            && record.Field(RecordFields.Kind) == "command"
            && record.Ids(RecordFields.Writes).Contains(aggregate.Id, StringComparer.Ordinal)
            && Identifiers.TrySplit(record.Id, out _, out _, out var useCaseName)
            && DeletionVerbs.Contains(useCaseName.Split('-')[0]));
}

// The renderer and the sync plan part it implements share one file, one per sync kind.
#pragma warning disable SA1402
/// <summary>The standard EF Core repositories part of the sync plan: the files the efcore-repositories target renders.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated EF Core repository files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectEfCoreRepositories(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        EfCoreRepositoriesRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
