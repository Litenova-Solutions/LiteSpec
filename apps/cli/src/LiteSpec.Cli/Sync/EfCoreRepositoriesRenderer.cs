using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the standard EF Core repository of every aggregate the records declare: one
///     partial class per aggregate implementing its repository interface through the module
///     DbContext. Loading refuses an unknown identity with the aggregate's not-found
///     domain exception, staging and removal only stage into the pipeline commit, and the
///     partial declaration leaves room for hand-written custom methods beside the generated file.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class EfCoreRepositoriesRenderer
{
    /// <summary>The suppression key for the plain identity-only <c>GetByIdAsync</c> overload.</summary>
    internal const string PlainGetByIdMethod = "GetByIdAsync(id)";

    /// <summary>The suppression key for the tenant-scoped <c>GetByIdAsync</c> overload.</summary>
    internal const string TenantGetByIdMethod = "GetByIdAsync(tenantId,id)";

    /// <summary>The suppression key for the plain identity-only <c>FindByIdAsync</c> overload.</summary>
    internal const string PlainFindByIdMethod = "FindByIdAsync(id)";

    /// <summary>The suppression key for the tenant-scoped <c>FindByIdAsync</c> overload.</summary>
    internal const string TenantFindByIdMethod = "FindByIdAsync(tenantId,id)";

    /// <summary>One standard EF Core repository the records determine for an aggregate.</summary>
    /// <param name="AggregateId">The aggregate identifier, such as <c>aggregate/lending.copy</c>.</param>
    /// <param name="Aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as copy.</param>
    /// <param name="DeclaresDeletion">Whether a command of the aggregate declares its removal, so the repository stages removals beside loads and stores.</param>
    /// <param name="NotFoundException">The aggregate's declared not-found refusal exception class name, such as CopyNotFoundDomainException.</param>
    /// <param name="DbContextType">The DbContext type name injected through the primary constructor, such as LendingDbContext.</param>
    /// <param name="DbContextNamespace">The namespace the DbContext type lives in, or null when the type needs no using directive.</param>
    /// <param name="Dialect">The EF Core dialect the target selects: relational tracked access, or hybrid-sqlite detached payload access.</param>
    /// <param name="SuppressedMethods">The generated method keys or names a hand-written partial part already declares, so only those methods or overloads are left out; null when no hand-written part stands beside the generated file.</param>
    public sealed record EfCoreRepository(string AggregateId, string Aggregate, bool DeclaresDeletion, string NotFoundException, string DbContextType, string? DbContextNamespace, EfCoreDialect Dialect = EfCoreDialect.Relational, IReadOnlySet<string>? SuppressedMethods = null);

    /// <summary>
    ///     Renders one aggregate's standard EF Core repository as C#: an internal sealed partial
    ///     class over the primary-constructed DbContext, loading by identity with the aggregate's
    ///     not-found refusal exception, staging stores through the entity state check, and staging removals when deletion is declared. The hybrid-sqlite dialect loads detached reads through the platform hybrid helpers, stages and removes through them, adds the nullable and tenant-scoped finds, and erases one workspace by count. A method a hand-written partial part already declares is left out; every other method still renders.
    /// </summary>
    /// <param name="repository">The aggregate, its declared deletion, and the DbContext it injects.</param>
    /// <param name="namespace">The C# namespace of the module the repository belongs to.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(EfCoreRepository repository, string @namespace)
    {
        var pascal = SyncNaming.ModulePascal(repository.Aggregate);
        var kebab = Naming.Kebab(repository.Aggregate);
        var variable = char.ToLowerInvariant(pascal[0]) + pascal[1..];
        var domain = @namespace + ".Domain." + Naming.PluralPascal(repository.Aggregate);
        var repositoryNamespace = @namespace + ".Infrastructure.Persistence." + Naming.PluralPascal(repository.Aggregate);
        var hybrid = repository.Dialect == EfCoreDialect.HybridSqlite;
        var suppressed = repository.SuppressedMethods ?? new HashSet<string>(StringComparer.Ordinal);
        var emitted = 0;
        var usings = new List<string>
        {
            "Microsoft.EntityFrameworkCore",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            domain,
            domain + ".Exceptions",
            domain + ".Identifiers",
        };

        // A DbContext of an enclosing namespace resolves without a using directive; any
        // other namespace is imported so the injected type name stays unqualified.
        if (repository.DbContextNamespace is { Length: > 0 } contextNamespace
            && !string.Equals(contextNamespace, repositoryNamespace, StringComparison.Ordinal)
            && !repositoryNamespace.StartsWith(contextNamespace + ".", StringComparison.Ordinal))
        {
            usings.Add(contextNamespace);
        }

        // The hybrid reads and stages call the platform hybrid helpers of the product
        // DbContext, which live in the platform persistence namespace of the product root.
        if (hybrid && !usings.Contains(@namespace.Split('.')[0] + ".Platform.Persistence"))
        {
            usings.Add(@namespace.Split('.')[0] + ".Platform.Persistence");
        }

        usings.Sort(StringComparer.Ordinal);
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
        lines.Add($"namespace {repositoryNamespace};");
        lines.Add("");
        lines.Add($"/// <summary>The generated EF Core repository of the {SyncNaming.EscapeXml(kebab)} aggregate ({SyncNaming.EscapeXml(repository.AggregateId)}).</summary>");
        lines.Add(SyncNaming.ImplementsLine(repository.AggregateId, "repository"));
        lines.Add($"internal sealed partial class EfCore{pascal}Repository({repository.DbContextType} dbContext) : I{pascal}Repository");
        lines.Add("{");

        var emitPlainGetById = !IsSuppressed(suppressed, PlainGetByIdMethod, "GetByIdAsync");
        var emitTenantGetById = hybrid && !IsSuppressed(suppressed, TenantGetByIdMethod, "GetByIdAsync");
        var emitPlainFindById = hybrid && !IsSuppressed(suppressed, PlainFindByIdMethod, "FindByIdAsync");
        var emitTenantFindById = hybrid && !IsSuppressed(suppressed, TenantFindByIdMethod, "FindByIdAsync");

        if (hybrid && !suppressed.Contains("FindLocal") && (emitPlainGetById || emitPlainFindById))
        {
            emitted = BeginMember(lines, emitted);
            lines.Add("    /// <summary>Finds one stored aggregate by its identity as a detached read for writing.</summary>");
            lines.Add("    /// <typeparam name=\"T\">The stored aggregate type.</typeparam>");
            lines.Add("    /// <param name=\"id\">The identity of the stored aggregate.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add("    /// <returns>The detached aggregate, or null when no row carries the identity.</returns>");
            lines.Add("    private Task<T?> FindLocal<T>(object id, CancellationToken cancellationToken = default)");
            lines.Add("        where T : class");
            lines.Add("    {");
            lines.Add("        return dbContext.LoadForWriteAsync<T>(id, cancellationToken);");
            lines.Add("    }");
        }

        if (emitPlainGetById)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Loads one {SyncNaming.EscapeXml(kebab)} by its identity, refusing an unknown one.</summary>");
            lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}.</returns>");
            lines.Add($"    /// <exception cref=\"{SyncNaming.EscapeXml(repository.NotFoundException)}\">No {SyncNaming.EscapeXml(kebab)} carries the identity.</exception>");
            lines.Add($"    public async Task<{pascal}> GetByIdAsync({pascal}Id id, CancellationToken cancellationToken = default)");
            lines.Add("    {");

            if (hybrid)
            {
                lines.Add($"        var {variable} = await FindLocal<{pascal}>(id, cancellationToken).ConfigureAwait(false);");
            }
            else
            {
                lines.Add($"        var {variable} = await dbContext.Set<{pascal}>().FindAsync(new object[] {{ id }}, cancellationToken).ConfigureAwait(false);");
            }

            lines.Add("");
            lines.Add($"        return {variable} ?? throw new {repository.NotFoundException}();");
            lines.Add("    }");
        }

        if (emitTenantGetById)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Loads one {SyncNaming.EscapeXml(kebab)} by its identity inside one tenant, refusing an unknown one and one of another tenant.</summary>");
            lines.Add("    /// <param name=\"tenantId\">The identity of the tenant the aggregate belongs to.</param>");
            lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}.</returns>");
            lines.Add($"    /// <exception cref=\"{SyncNaming.EscapeXml(repository.NotFoundException)}\">No {SyncNaming.EscapeXml(kebab)} carries the identity inside the tenant.</exception>");
            lines.Add($"    public async Task<{pascal}> GetByIdAsync(Guid tenantId, {pascal}Id id, CancellationToken cancellationToken = default)");
            lines.Add("    {");
            lines.Add($"        var {variable} = await dbContext.LoadForWriteAsync<{pascal}>(tenantId, id, cancellationToken).ConfigureAwait(false);");
            lines.Add("");
            lines.Add($"        return {variable} ?? throw new {repository.NotFoundException}();");
            lines.Add("    }");
        }

        if (emitPlainFindById)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Finds one {SyncNaming.EscapeXml(kebab)} by its identity, or null when no row carries it.</summary>");
            lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}, or null when no row carries the identity.</returns>");
            lines.Add($"    public async Task<{pascal}?> FindByIdAsync({pascal}Id id, CancellationToken cancellationToken = default)");
            lines.Add("    {");
            lines.Add($"        return await FindLocal<{pascal}>(id, cancellationToken).ConfigureAwait(false);");
            lines.Add("    }");
        }

        if (emitTenantFindById)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Finds one {SyncNaming.EscapeXml(kebab)} by its identity inside one tenant, or null when no row carries it there.</summary>");
            lines.Add("    /// <param name=\"tenantId\">The identity of the tenant the aggregate belongs to.</param>");
            lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}, or null when no row carries the identity inside the tenant.</returns>");
            lines.Add($"    public async Task<{pascal}?> FindByIdAsync(Guid tenantId, {pascal}Id id, CancellationToken cancellationToken = default)");
            lines.Add("    {");
            lines.Add($"        return await dbContext.LoadForWriteAsync<{pascal}>(tenantId, id, cancellationToken).ConfigureAwait(false);");
            lines.Add("    }");
        }

        if (!suppressed.Contains("Store"))
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Stages a new or changed {SyncNaming.EscapeXml(kebab)} for the pipeline commit.</summary>");
            lines.Add($"    /// <param name=\"{variable}\">The {SyncNaming.EscapeXml(kebab)} to stage.</param>");
            lines.Add($"    public void Store({pascal} {variable})");
            lines.Add("    {");
            lines.Add($"        ArgumentNullException.ThrowIfNull({variable});");

            if (hybrid)
            {
                lines.Add($"        dbContext.StageHybrid({variable});");
            }
            else
            {
                lines.Add("");
                lines.Add($"        if (dbContext.Entry({variable}).State == EntityState.Detached)");
                lines.Add("        {");
                lines.Add($"            dbContext.Set<{pascal}>().Add({variable});");
                lines.Add("        }");
                lines.Add("        else");
                lines.Add("        {");
                lines.Add($"            dbContext.Set<{pascal}>().Update({variable});");
                lines.Add("        }");
            }

            lines.Add("    }");
        }

        if (repository.DeclaresDeletion && !suppressed.Contains("Remove"))
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Stages the removal of one {SyncNaming.EscapeXml(kebab)} for the pipeline commit.</summary>");
            lines.Add($"    /// <param name=\"{variable}\">The {SyncNaming.EscapeXml(kebab)} to remove.</param>");
            lines.Add($"    public void Remove({pascal} {variable})");
            lines.Add("    {");
            lines.Add($"        ArgumentNullException.ThrowIfNull({variable});");

            if (hybrid)
            {
                lines.Add($"        dbContext.RemoveHybrid({variable});");
            }
            else
            {
                lines.Add($"        dbContext.Set<{pascal}>().Remove({variable});");
            }

            lines.Add("    }");
        }

        if (hybrid && !suppressed.Contains("EraseWorkspaceAsync"))
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Erases every {SyncNaming.EscapeXml(kebab)} of one workspace from the hybrid store.</summary>");
            lines.Add("    /// <param name=\"workspaceId\">The identity of the workspace to erase.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add("    /// <returns>The number of aggregates removed.</returns>");
            lines.Add($"    public async Task<int> EraseWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default)");
            lines.Add("    {");
            lines.Add($"        return await dbContext.EraseWorkspaceAsync<{pascal}>(workspaceId, cancellationToken).ConfigureAwait(false);");
            lines.Add("    }");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Collects one generated repository file for each EF Core-backed aggregate of the target
    ///     module: the consumer declares EF Core as its .NET ORM, and no hand-written repository
    ///     under another class name already implements the aggregate's repository interface. The
    ///     generated class's own hand-written partial part never blocks the file: only the
    ///     individual methods it declares are left out of the generated part, and every other
    ///     standard method still renders beside the custom queries. A non-partial hand-written
    ///     class of the generated name does block the file, because a partial declaration beside
    ///     it would not compile. A generated file from an earlier sync is the standard repository
    ///     itself, not an override, so it never blocks the next render.
    /// </summary>
    /// <param name="model">The built project model holding the aggregate and use case records.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        if (!string.Equals(model.Config.DotnetPersistenceOrm, "efcore", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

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

            var pascal = SyncNaming.ModulePascal(name);
            var module = record.Module!;
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);

            if (HasHandWrittenRepository(model, pascal, moduleFolder))
            {
                continue;
            }

            var folder = Path.Combine(
                moduleFolder,
                "Infrastructure",
                "Persistence",
                Naming.PluralPascal(name));
            var (collides, handMethods) = HandPartialFactsOf(folder, "EfCore" + pascal + "Repository");

            if (collides)
            {
                continue;
            }

            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var (dbContextType, dbContextNamespace) = DbContextOf(target, module, moduleNamespace);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, $"EfCore{pascal}Repository.generated.cs"),
                RenderDotnet(
                    new EfCoreRepository(record.Id, name, DeclaresDeletion(model, record), NotFoundExceptionName(model, record, name), dbContextType, dbContextNamespace, dialect, handMethods.Count > 0 ? handMethods : null),
                    moduleNamespace)));
        }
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
    ///     The DbContext type and namespace the target selects for one module: the configured
    ///     qualified type name split into its namespace and its type name, an unqualified
    ///     configured name with no namespace, or the module default of the module DbContext
    ///     in the module Infrastructure Persistence namespace when the target names none.
    /// </summary>
    /// <param name="target">The validated sync target holding the optional DbContext name.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <param name="moduleNamespace">The resolved C# namespace of the module.</param>
    /// <returns>The DbContext type name and its namespace, or null for the namespace.</returns>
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

    /// <summary>Whether a hand-written repository under another class name already implements the aggregate's repository interface in the current module. The generated class's own hand-written partial part carries the generated class name, so it never blocks the standard file; only its individually declared methods are left out.</summary>
    /// <param name="model">The built project model holding the code read.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="moduleFolder">The resolved folder of the aggregate's module.</param>
    /// <returns>True when a non-generated implementation of the interface under another class name exists in the current module folder.</returns>
    private static bool HasHandWrittenRepository(ProjectModel model, string pascal, string moduleFolder) =>
        model.Code.RepositoryImplementations.Any(implementation =>
            string.Equals(implementation.Interface, "I" + pascal + "Repository", StringComparison.Ordinal)
            && !string.Equals(implementation.Class, "EfCore" + pascal + "Repository", StringComparison.Ordinal)
            && !Path.GetFileName(implementation.File).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            && IsUnderFolder(implementation.File, moduleFolder));

    /// <summary>
    ///     The hand-written partial facts of the generated repository class in its aggregate
    ///     folder: whether a non-partial hand-written class of the generated name collides
    ///     with the generated partial declaration, and the suppression keys of the methods
    ///     a hand-written partial part already implements, which the generated part leaves out.
    /// </summary>
    /// <param name="folder">The Persistence folder of the aggregate the generated file lands in.</param>
    /// <param name="className">The generated repository class name, such as EfCoreCopyRepository.</param>
    /// <returns>Whether a non-partial namesake stands in the folder, and the implemented method keys of its partial parts.</returns>
    private static (bool Collides, HashSet<string> Methods) HandPartialFactsOf(string folder, string className)
    {
        var methods = new HashSet<string>(StringComparer.Ordinal);
        var collides = false;

        if (!Directory.Exists(folder))
        {
            return (collides, methods);
        }

        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.cs"))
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

                    if (!type.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword))
                    {
                        collides = true;
                        continue;
                    }

                    foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
                    {
                        if ((method.Body is not null || method.ExpressionBody is not null)
                            && SuppressedKeyOf(method) is { } key)
                        {
                            methods.Add(key);
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (collides, methods);
        }

        return (collides, methods);
    }

    /// <summary>Whether a generated method or overload is suppressed by its exact signature key or its unoverloaded name.</summary>
    /// <param name="suppressed">The declared suppression set.</param>
    /// <param name="methodKey">The overload-specific or method key.</param>
    /// <param name="groupName">The optional bare method name matching every overload.</param>
    /// <returns>True when the generated member should be omitted.</returns>
    private static bool IsSuppressed(IReadOnlySet<string> suppressed, string methodKey, string? groupName = null) =>
        suppressed.Contains(methodKey)
        || (groupName is not null && suppressed.Contains(groupName));

    /// <summary>
    ///     Resolves a hand-written method declaration to the generated member key it overrides,
    ///     distinguishing plain one-or-two-parameter identity lookups from two-or-three-parameter
    ///     tenant-scoped lookups by parameter count and type syntax.
    /// </summary>
    /// <param name="method">The hand-written method syntax node.</param>
    /// <returns>The suppression key for the matching generated member, or null when the signature matches no generated member.</returns>
    private static string? SuppressedKeyOf(MethodDeclarationSyntax method)
    {
        var parameters = method.ParameterList.Parameters;

        return method.Identifier.ValueText switch
        {
            "GetByIdAsync" => LookupOverloadKey(parameters, PlainGetByIdMethod, TenantGetByIdMethod),
            "FindByIdAsync" => LookupOverloadKey(parameters, PlainFindByIdMethod, TenantFindByIdMethod),
            "Store" when parameters.Count == 1 => "Store",
            "Remove" when parameters.Count == 1 => "Remove",
            "EraseWorkspaceAsync" when parameters.Count is 1 or 2 => "EraseWorkspaceAsync",
            "FindLocal" when parameters.Count is 1 or 2 => "FindLocal",
            _ => null,
        };
    }

    /// <summary>Maps a <c>GetByIdAsync</c> or <c>FindByIdAsync</c> parameter list to its plain or tenant-scoped suppression key.</summary>
    /// <param name="parameters">The parameter syntax list of the declared method.</param>
    /// <param name="plainKey">The key for the plain identity-only overload.</param>
    /// <param name="tenantKey">The key for the tenant-scoped overload.</param>
    /// <returns>The matching overload key, or null when the parameter list matches neither generated overload.</returns>
    private static string? LookupOverloadKey(Microsoft.CodeAnalysis.SeparatedSyntaxList<ParameterSyntax> parameters, string plainKey, string tenantKey) =>
        parameters.Count switch
        {
            1 => plainKey,
            2 when IsNamedType(parameters[1].Type, "CancellationToken") => plainKey,
            2 when IsNamedType(parameters[0].Type, "Guid") => tenantKey,
            3 when IsNamedType(parameters[0].Type, "Guid") => tenantKey,
            _ => null,
        };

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
        }

        return DomainExceptionsRenderer.NameOf(name, generic ?? "not-found");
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
