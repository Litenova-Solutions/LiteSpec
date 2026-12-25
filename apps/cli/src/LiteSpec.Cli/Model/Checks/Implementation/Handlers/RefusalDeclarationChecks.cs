using System.Collections.Concurrent;
using LiteSpec.Cli.Model.Checks.RecordShape.Schema;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Proof;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation.Handlers;

/// <summary>The refusal declaration check: every refusal code a handler, a root method it calls or a one-hop helper throws is one its use case declares in a result, and every code a module's code throws is one its refusal catalog declares, and conversely.</summary>
/// <follows>litespec/core/backend-application#return-only-declared-results-and-refusals</follows>
internal static class RefusalDeclarationChecks
{
    /// <summary>Reports each refusal code thrown for a use case that no result of the use case declares.</summary>
    /// <param name="model">The loaded project model that holds every record and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var source = new MessageFieldChecks.MessageSource(model);
        var qualifiedCache = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        var fileIndex = BuildFileIndex(model);
        var methodCache = new ConcurrentDictionary<string, List<(string Code, string File, int Line, string Place)>>(StringComparer.Ordinal);
        var declaredCache = new ConcurrentDictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var declaring = DeclaringCodes(model, source, qualifiedCache, fileIndex);
        var roots = AggregateRoots(model);

        var literalsByFile = new Dictionary<string, List<CodeLiteral>>(StringComparer.Ordinal);

        foreach (var literal in model.Code.Literals)
        {
            if (!literalsByFile.TryGetValue(literal.File, out var inFile))
            {
                inFile = [];
                literalsByFile[literal.File] = inFile;
            }

            inFile.Add(literal);
        }

        var aggregateFiles = new Dictionary<(string Aggregate, string Method), string>();

        foreach (var read in model.Code.AggregateMethods)
        {
            aggregateFiles.TryAdd((read.Aggregate, read.Method), read.File);
        }

        _ = model.ById;
        _ = model.RecordsByHome;

        var handlers = model.Code.Handlers;

        // Each handler is judged into its own list in parallel, and the lists join in
        // handler order, so the findings match the sequential walk exactly.
        var slots = new List<Finding>[handlers.Count];

        Parallel.For(0, handlers.Count, index =>
        {
            var own = new List<Finding>();
            CheckHandler(model, source, handlers[index], declaring, qualifiedCache, roots, literalsByFile, aggregateFiles, fileIndex, methodCache, declaredCache, own);
            slots[index] = own;
        });

        // The result check already reported each code its handler directly produces at its site, so a
        // refusal-undeclared at the same site would report one defect twice.
        var priorResultSites = new HashSet<(string Subject, string File, int Line)>(
            findings.Where(finding => finding.Code == "result-undeclared")
                .Select(finding => (finding.Subject ?? string.Empty, finding.Path, finding.Line)));

        foreach (var slot in slots)
        {
            foreach (var finding in slot)
            {
                if (finding.Code == "refusal-undeclared"
                    && priorResultSites.Contains((finding.Subject ?? string.Empty, finding.Path, finding.Line)))
                {
                    continue;
                }

                findings.Add(finding);
            }
        }

        CheckCatalogDrift(model, findings);
    }

    /// <summary>Reports each refusal code one handler throws that no result of its use case declares.</summary>
    /// <param name="model">The loaded project model that holds every record and the scanned code.</param>
    /// <param name="source">The backend source each called method is read from.</param>
    /// <param name="handler">The handler being judged.</param>
    /// <param name="declaring">The refusal codes each declaring class carries, by qualified class name.</param>
    /// <param name="qualifiedCache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="roots">The simple names of the known aggregate roots.</param>
    /// <param name="literalsByFile">Every refusal code literal by the file that holds it.</param>
    /// <param name="aggregateFiles">The file each aggregate method was read from, by aggregate and method name.</param>
    /// <param name="fileIndex">Every backend file by its file stem, built once for the run.</param>
    /// <param name="methodCache">Every called method's refusal codes by its file, type, method and place, shared by the parallel handler walks.</param>
    /// <param name="declaredCache">The declared refusal codes of each use case, shared by the parallel handler walks.</param>
    /// <param name="findings">The list that receives each finding this check raises for the handler.</param>
    private static void CheckHandler(
        ProjectModel model,
        MessageFieldChecks.MessageSource source,
        CodeHandler handler,
        Dictionary<string, HashSet<string>> declaring,
        ConcurrentDictionary<string, string> qualifiedCache,
        HashSet<string> roots,
        Dictionary<string, List<CodeLiteral>> literalsByFile,
        Dictionary<(string Aggregate, string Method), string> aggregateFiles,
        Dictionary<string, List<string>> fileIndex,
        ConcurrentDictionary<string, List<(string Code, string File, int Line, string Place)>> methodCache,
        ConcurrentDictionary<string, HashSet<string>> declaredCache,
        List<Finding> findings)
    {
        if (!model.ById.TryGetValue(handler.UseCaseId, out var useCase) || useCase.Type != RecordTypes.UseCase)
        {
            return;
        }

        var declared = declaredCache.GetOrAdd(handler.UseCaseId, _ => DeclaredCodes(model, useCase));
        var produced = new Dictionary<(string Code, string File, int Line), string?>();

        foreach (var (code, file, line) in ProducedCodes(handler.Refusals, handler.Thrown, declaring, model, source, qualifiedCache, fileIndex))
        {
            produced.TryAdd((code, file, line), null);
        }

        foreach (var (code, file, line, place) in CalledCodes(model, source, handler, declaring, qualifiedCache, roots, literalsByFile, aggregateFiles, fileIndex, methodCache))
        {
            produced.TryAdd((code, file, line), place);
        }

        foreach (var ((code, file, line), place) in produced
            .OrderBy(entry => entry.Key.Line)
            .ThenBy(entry => entry.Key.Code, StringComparer.Ordinal))
        {
            if (!declared.Contains(code))
            {
                findings.Add(new Finding(
                    "refusal-undeclared",
                    place is null
                        ? $"Use case '{handler.UseCaseId}' throws '{code}', which no result of the use case declares."
                        : $"Use case '{handler.UseCaseId}' throws '{code}' {place}, which no result of the use case declares.",
                    file,
                    line,
                    handler.UseCaseId));
            }
        }
    }

    /// <summary>
    ///     Reports each refusal code a module's code throws that the module's refusal catalog does not
    ///     declare, each catalog entry the module's code never throws, and each thrown aggregate catalog
    ///     entry that no rule declares: <c>litespec sync</c> renders a Domain exception shell only for a
    ///     refusal a non-derived rule names, so such an entry keeps a hand-written exception with no
    ///     generated counterpart. Only literals in a declaring position state a code of their own; a
    ///     composed code reads as thrown through its key.
    /// </summary>
    /// <param name="model">The loaded project model that holds every refusal set and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCatalogDrift(ProjectModel model, List<Finding> findings)
    {
        if (model.Config.Layers.Implementation != LayerPractice.LiteSpec)
        {
            return;
        }

        var catalogued = model.RefusalSets
            .GroupBy(entry => entry.Module, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.GroupBy(entry => entry.Code, StringComparer.Ordinal)
                    .ToDictionary(entries => entries.Key, entries => entries.First(), StringComparer.Ordinal),
                StringComparer.Ordinal);

        var moduleByFolderName = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var key in catalogued.Keys)
        {
            moduleByFolderName.TryAdd(NormalizeModuleName(key), key);
        }

        var composedCache = new Dictionary<string, bool>(StringComparer.Ordinal);

        bool IsComposed(string code) =>
            composedCache.TryGetValue(code, out var composed) ? composed : composedCache[code] = IsComposedThrown(model, code);

        var thrown = ThrownCatalogCodes(model);

        foreach (var (code, folder, file, line) in thrown
            .OrderBy(entry => entry.File, StringComparer.Ordinal)
            .ThenBy(entry => entry.Line)
            .ThenBy(entry => entry.Code, StringComparer.Ordinal))
        {
            // A generic refusal is derived for every use case and never sits in a module catalog.
            if (IsComposed(code) || SchemaRefusalRules.IsGenericRefusal(code))
            {
                continue;
            }

            var module = moduleByFolderName.TryGetValue(NormalizeModuleName(folder), out var foundModule) ? foundModule : null;

            if (module is null || !catalogued[module].ContainsKey(code))
            {
                findings.Add(new Finding(
                    "refusal-catalog-drift",
                    $"Module '{folder}' throws refusal '{code}', which its refusal catalog does not declare.",
                    file,
                    line,
                    null));
            }
        }

        var thrownCodes = new HashSet<string>(thrown.Select(entry => entry.Code), StringComparer.Ordinal);

        foreach (var entry in model.RefusalSets
            .OrderBy(set => set.Module, StringComparer.Ordinal)
            .ThenBy(set => set.Code, StringComparer.Ordinal))
        {
            if (!thrownCodes.Contains(entry.Code) && !IsComposed(entry.Code))
            {
                findings.Add(new Finding(
                    "refusal-catalog-drift",
                    $"Module '{entry.Module}' declares refusal '{entry.Code}', which its code never throws.",
                    entry.File,
                    entry.Line,
                    null));
            }
        }

        // Sync renders one Domain exception shell per refusal a non-derived rule names, in the
        // declaring aggregate's Exceptions folder; a module-level or shared refusal writes no shell
        // by design. A thrown aggregate entry no rule names therefore has no generated type beside
        // the hand-written exception its code throws, which this finding names at the catalog entry.
        var ruleLinked = new HashSet<string>(StringComparer.Ordinal);

        foreach (var rule in model.Records)
        {
            if (rule.Type == RecordTypes.Rule && !rule.Derived && RefusalCode.Of(rule) is { } ruleCode)
            {
                ruleLinked.Add(ruleCode);
            }
        }

        var ruleChecked = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in model.RefusalSets
            .OrderBy(set => set.Module, StringComparer.Ordinal)
            .ThenBy(set => set.Code, StringComparer.Ordinal))
        {
            if (entry.Aggregate is not { Length: > 0 }
                || !thrownCodes.Contains(entry.Code)
                || ruleLinked.Contains(entry.Code)
                || IsComposed(entry.Code)
                || !ruleChecked.Add(entry.Code))
            {
                continue;
            }

            findings.Add(new Finding(
                "refusal-catalog-drift",
                $"Module '{entry.Module}' declares refusal '{entry.Code}', which no rule declares with 'refusal: refusal/{entry.Code}', so `litespec sync` cannot generate its generated Domain exception type in the '{entry.Aggregate}' aggregate's Exceptions folder.",
                entry.File,
                entry.Line,
                null));
        }
    }

    /// <summary>Every dotted refusal code the module code states in a declaring position, with its module, file and line.</summary>
    /// <param name="model">The loaded project model that holds each declaring code literal.</param>
    /// <returns>Each thrown code with the module its file sits in.</returns>
    private static List<(string Code, string Module, string File, int Line)> ThrownCatalogCodes(ProjectModel model)
    {
        var thrown = new List<(string Code, string Module, string File, int Line)>();
        var moduleByFile = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var literal in model.Code.Literals
            .Where(literal => literal.Declares)
            .OrderBy(literal => literal.File, StringComparer.Ordinal)
            .ThenBy(literal => literal.Line))
        {
            if (!literal.Value.Contains('.'))
            {
                continue;
            }

            if (!moduleByFile.TryGetValue(literal.File, out var module))
            {
                module = SourceRoots.ModulePath(model.Config, literal.File) is { } segments ? segments[0] : null;
                moduleByFile[literal.File] = module;
            }

            if (module is null)
            {
                continue;
            }

            thrown.Add((literal.Value, module, literal.File, literal.Line));
        }

        return thrown;
    }

    /// <summary>A module name in the form folder matching compares by: hyphens and underscores removed, case folded.</summary>
    /// <param name="name">The folder or module name as written.</param>
    /// <returns>The name with hyphens and underscores removed and case folded.</returns>
    private static string NormalizeModuleName(string name) =>
        name.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal).ToUpperInvariant();

    /// <summary>Whether a code reads as thrown through a composed refusal template whose key the code declares.</summary>
    /// <param name="model">The loaded project model that holds the composed templates and key literals.</param>
    /// <param name="code">The refusal code under test.</param>
    /// <returns>True when a composed template matches the code with a declared key; otherwise false.</returns>
    private static bool IsComposedThrown(ProjectModel model, string code) =>
        model.Config.RefusalComposed.Any(template =>
            RefusalTemplate.TryMatch(template, code, out var key) && model.Code.KeyLiterals.Contains(key));

    /// <summary>
    ///     Every refusal code a use case declares: its written refusal results plus the derived
    ///     generic codes, which read from the results the builder derived for the use case. A
    ///     derived result carrying a product refusal declares that code with its generic name.
    /// </summary>
    /// <param name="model">The loaded project model that holds every result record.</param>
    /// <param name="useCase">The use case record whose declared refusal codes are collected.</param>
    /// <returns>The refusal codes the use case declares in writing or by derivation.</returns>
    static HashSet<string> DeclaredCodes(ProjectModel model, Record useCase)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);

        if (Identifiers.TrySplit(useCase.Id, out _, out _, out var name))
        {
            foreach (var result in model.RecordsByHome[name])
            {
                if (result.Type != RecordTypes.Result || result.Field(RecordFields.Outcome) != "refusal")
                {
                    continue;
                }

                if (RefusalCode.Of(result) is { } code)
                {
                    declared.Add(code);
                }

                if (result.Derived && result.Field(RecordFields.Refusal) is not null
                    && Identifiers.TrySplit(result.Id, out _, out _, out var generic))
                {
                    declared.Add(generic);
                }
            }
        }

        // The configured project-global not-found code stands in for the derived not-found result
        // wherever that result is derived, naming an aggregate the input identifies.
        if (model.Config.RefusalsNotFound is { Length: > 0 } notFound
            && (model.DerivedRefusals.TryGetValue(useCase.Id, out var derived)
                ? derived
                : RefusalSetReader.DeriveFor(useCase, model.ById)).Contains("not-found", StringComparer.Ordinal))
        {
            declared.Add(notFound);
        }

        return declared;
    }

    /// <summary>The simple names of the known aggregate roots: the read aggregate methods with the marked roots.</summary>
    /// <param name="model">The loaded project model that holds every aggregate method and marked element.</param>
    /// <returns>The simple aggregate root names.</returns>
    static HashSet<string> AggregateRoots(ProjectModel model)
    {
        var roots = new HashSet<string>(StringComparer.Ordinal);

        foreach (var method in model.Code.AggregateMethods)
        {
            roots.Add(method.Aggregate);
        }

        foreach (var element in model.Code.Elements)
        {
            if (element.Kind == CodeKind.AggregateRoot && element.Class.Length > 0)
            {
                roots.Add(element.Class);
            }
        }

        return roots;
    }

    /// <summary>
    ///     Every refusal code the root methods and helpers a handler calls throw: each constructed
    ///     refusal type mapped through its declaring codes, with the declaring literals the called
    ///     method bodies carry. A root method reads as from its place, a helper as via its place.
    /// </summary>
    /// <param name="model">The loaded project model that names the Kernel and Platform roots.</param>
    /// <param name="source">The backend source each called method is read from.</param>
    /// <param name="handler">The handler whose calls are followed one hop.</param>
    /// <param name="declaring">The refusal codes each declaring class carries, by qualified class name.</param>
    /// <param name="qualifiedCache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="roots">The simple names of the known aggregate roots.</param>
    /// <param name="literalsByFile">Every refusal code literal by the file that holds it.</param>
    /// <param name="aggregateFiles">The file each aggregate method was read from, by aggregate and method name.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to resolve a missing type by walking the backend roots per name.</param>
    /// <param name="methodCache">Every called method's refusal codes by its file, type, method and place, or null to recompute per call.</param>
    /// <returns>Each thrown code with its site and its place.</returns>
    static List<(string Code, string File, int Line, string Place)> CalledCodes(
        ProjectModel model,
        MessageFieldChecks.MessageSource source,
        CodeHandler handler,
        Dictionary<string, HashSet<string>> declaring,
        ConcurrentDictionary<string, string> qualifiedCache,
        HashSet<string> roots,
        Dictionary<string, List<CodeLiteral>> literalsByFile,
        Dictionary<(string Aggregate, string Method), string> aggregateFiles,
        Dictionary<string, List<string>>? fileIndex = null,
        ConcurrentDictionary<string, List<(string Code, string File, int Line, string Place)>>? methodCache = null)
    {
        var produced = new List<(string Code, string File, int Line, string Place)>();

        if (handler.Class.Length == 0)
        {
            return produced;
        }

        var own = source.TypesIn(handler.File, handler.Class);

        if (own.Count == 0)
        {
            return produced;
        }

        var calls = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (_, declared) in own)
        {
            foreach (var call in MethodCalls.OfClass(declared, roots))
            {
                if (!calls.Add(call.Type + "." + call.Method))
                {
                    continue;
                }

                var place = roots.Contains(call.Type)
                    ? $"from '{call.Type}.{call.Method}'"
                    : $"via '{call.Type}.{call.Method}'";

                produced.AddRange(MethodCodes(model, source, handler.File, call.Type, call.Method, declaring, qualifiedCache, place, literalsByFile, aggregateFiles, fileIndex, methodCache));
            }
        }

        return produced;
    }

    /// <summary>Every refusal code the named method throws, across its overloads: its constructed refusal types with its declaring literals. A method of a Kernel or Platform value object is an opaque leaf: its validation refusals never expand into the caller.</summary>
    /// <param name="model">The loaded project model that names the Kernel and Platform roots.</param>
    /// <param name="source">The backend source the method is read from.</param>
    /// <param name="hintFile">The handler file the called type is searched beside.</param>
    /// <param name="type">The simple name of the called type.</param>
    /// <param name="method">The called method name.</param>
    /// <param name="declaring">The refusal codes each declaring class carries, by qualified class name.</param>
    /// <param name="qualifiedCache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="place">The place the message names for the call.</param>
    /// <param name="literalsByFile">Every refusal code literal by the file that holds it.</param>
    /// <param name="aggregateFiles">The file each aggregate method was read from, by aggregate and method name.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to resolve a missing type by walking the backend roots per name.</param>
    /// <param name="methodCache">Every called method's refusal codes by its file, type, method and place, or null to recompute per call.</param>
    /// <returns>Each thrown code with its site and its place.</returns>
    static List<(string Code, string File, int Line, string Place)> MethodCodes(
        ProjectModel model,
        MessageFieldChecks.MessageSource source,
        string hintFile,
        string type,
        string method,
        Dictionary<string, HashSet<string>> declaring,
        ConcurrentDictionary<string, string> qualifiedCache,
        string place,
        Dictionary<string, List<CodeLiteral>> literalsByFile,
        Dictionary<(string Aggregate, string Method), string> aggregateFiles,
        Dictionary<string, List<string>>? fileIndex = null,
        ConcurrentDictionary<string, List<(string Code, string File, int Line, string Place)>>? methodCache = null)
    {
        var produced = new List<(string Code, string File, int Line, string Place)>();
        var file = (aggregateFiles.TryGetValue((type, method), out var aggregateFile) ? aggregateFile : null)
            ?? source.FileOf(type, hintFile);

        if (file is null || SourceRoots.IsUnderKernelOrPlatform(model.Config, file))
        {
            return produced;
        }

        if (methodCache is not null)
        {
            var key = file + "|" + type + "|" + method + "|" + place;
            var computed = methodCache.GetOrAdd(
                key,
                _ => ComputeMethodCodes(model, source, file, type, method, declaring, qualifiedCache, place, literalsByFile, fileIndex));
            return [.. computed];
        }

        return ComputeMethodCodes(model, source, file, type, method, declaring, qualifiedCache, place, literalsByFile, fileIndex);
    }

    /// <summary>Every refusal code the named method in its resolved file throws: its constructed refusal types with its declaring literals.</summary>
    /// <param name="model">The loaded project model that names the Kernel and Platform roots.</param>
    /// <param name="source">The backend source the method is read from.</param>
    /// <param name="file">The file the called type was resolved to.</param>
    /// <param name="type">The simple name of the called type.</param>
    /// <param name="method">The called method name.</param>
    /// <param name="declaring">The refusal codes each declaring class carries, by qualified class name.</param>
    /// <param name="qualifiedCache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="place">The place the message names for the call.</param>
    /// <param name="literalsByFile">Every refusal code literal by the file that holds it.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to resolve a missing type by walking the backend roots per name.</param>
    /// <returns>Each thrown code with its site and its place.</returns>
    private static List<(string Code, string File, int Line, string Place)> ComputeMethodCodes(
        ProjectModel model,
        MessageFieldChecks.MessageSource source,
        string file,
        string type,
        string method,
        Dictionary<string, HashSet<string>> declaring,
        ConcurrentDictionary<string, string> qualifiedCache,
        string place,
        Dictionary<string, List<CodeLiteral>> literalsByFile,
        Dictionary<string, List<string>>? fileIndex)
    {
        var produced = new List<(string Code, string File, int Line, string Place)>();

        foreach (var (tree, declared) in source.TypesIn(file, type))
        {
            foreach (var candidate in declared.Members.OfType<MethodDeclarationSyntax>())
            {
                if (candidate.Identifier.ValueText != method)
                {
                    continue;
                }

                var span = tree.GetLineSpan(candidate.Span);

                foreach (var thrown in ThrownRefusals.OfMethod(candidate, tree))
                {
                    if (!declaring.TryGetValue(QualifiedKey(model, source, thrown.Name, file, cache: qualifiedCache, fileIndex: fileIndex), out var codes))
                    {
                        continue;
                    }

                    foreach (var code in codes.Order(StringComparer.Ordinal))
                    {
                        produced.Add((code, file, thrown.Line, place));
                    }
                }

                if (literalsByFile.TryGetValue(file, out var inFile))
                {
                    foreach (var literal in inFile)
                    {
                        if (literal.Declares
                            && literal.Line >= span.StartLinePosition.Line + 1
                            && literal.Line <= span.EndLinePosition.Line + 1)
                        {
                            produced.Add((literal.Value, literal.File, literal.Line, place));
                        }
                    }
                }
            }
        }

        return produced;
    }

    /// <summary>Refusal codes by the class whose declaring literal carries them, keyed by qualified class name so identically named exception types in two modules keep their own codes.</summary>
    /// <param name="model">The loaded project model that holds each declaring code literal.</param>
    /// <param name="source">The backend source each declaring type is located in.</param>
    /// <param name="qualifiedCache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to build the index for this call.</param>
    /// <returns>The refusal codes each declaring class carries, by qualified class name.</returns>
    static Dictionary<string, HashSet<string>> DeclaringCodes(
        ProjectModel model, MessageFieldChecks.MessageSource source, ConcurrentDictionary<string, string> qualifiedCache, Dictionary<string, List<string>>? fileIndex = null)
    {
        fileIndex ??= BuildFileIndex(model);
        var declaring = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var literal in model.Code.Literals)
        {
            if (!literal.Declares || literal.Class is null)
            {
                continue;
            }

            var key = QualifiedKey(model, source, literal.Class, literal.File, cache: qualifiedCache, fileIndex: fileIndex);

            if (!declaring.TryGetValue(key, out var codes))
            {
                codes = new HashSet<string>(StringComparer.Ordinal);
                declaring[key] = codes;
            }

            codes.Add(literal.Value);
        }

        return declaring;
    }

    /// <summary>The qualified key of one exception type as constructed at one site: its module and namespace scope with its simple name, resolved through the file that declares it.</summary>
    /// <param name="model">The loaded project model that names the module roots and parsed trees.</param>
    /// <param name="source">The backend source the declaring file is located in.</param>
    /// <param name="simpleName">The simple type name as constructed or declared.</param>
    /// <param name="contextFile">The file the type is constructed or declared in.</param>
    /// <param name="cache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to resolve a missing type by walking the backend roots per name.</param>
    /// <returns>The qualified key, module and namespace scope first.</returns>
    private static string QualifiedKey(
        ProjectModel model,
        MessageFieldChecks.MessageSource source,
        string simpleName,
        string contextFile,
        ConcurrentDictionary<string, string> cache,
        Dictionary<string, List<string>>? fileIndex = null)
    {
        return cache.GetOrAdd(
            "q|" + simpleName + "|" + contextFile,
            _ =>
            {
                var declaringFile = source.FileOf(simpleName, contextFile) ?? ModuleFileOf(model, simpleName, contextFile, cache, fileIndex);
                var keyFile = declaringFile ?? contextFile;
                var module = SourceRoots.ModulePath(model.Config, keyFile)?[0]
                    ?? SourceRoots.ModulePath(model.Config, contextFile)?[0]
                    ?? string.Empty;

                return module + "|" + NamespaceScopeOf(model, keyFile, simpleName, cache) + "|" + simpleName;
            });
    }

    /// <summary>The file declaring one type within the context file's module, when exactly one backend file with the type's name sits in that module.</summary>
    /// <param name="model">The loaded project model that names the backend roots.</param>
    /// <param name="simpleName">The simple type name to locate.</param>
    /// <param name="contextFile">The file the type is constructed in.</param>
    /// <param name="cache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to resolve by walking the backend roots per name.</param>
    /// <returns>The declaring file in the same module, or null when none or several sit there.</returns>
    private static string? ModuleFileOf(
        ProjectModel model, string simpleName, string contextFile, ConcurrentDictionary<string, string> cache, Dictionary<string, List<string>>? fileIndex = null)
    {
        var contextModule = SourceRoots.ModulePath(model.Config, contextFile)?[0] ?? string.Empty;
        var resolved = cache.GetOrAdd(
            "resolve|" + contextModule + "|" + simpleName,
            _ => ResolveModuleFile(model, simpleName, contextModule, fileIndex));

        return resolved.Length > 0 ? resolved : null;
    }

    /// <summary>Every backend C# file by its file stem, built in one walk of the backend roots so a missing type reads the index instead of walking the roots again per name.</summary>
    /// <param name="model">The loaded project model that names the backend roots.</param>
    /// <returns>Each backend file by the stem of its file name, in backend root order.</returns>
    private static Dictionary<string, List<string>> BuildFileIndex(ProjectModel model)
    {
        var index = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        try
        {
            foreach (var root in SourceRoots.BackendRoots(model.Config))
            {
                if (root.Length == 0 || !Directory.Exists(root))
                {
                    continue;
                }

                foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    var stem = Path.GetFileNameWithoutExtension(file);

                    if (!index.TryGetValue(stem, out var files))
                    {
                        files = [];
                        index[stem] = files;
                    }

                    files.Add(file);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new Dictionary<string, List<string>>(StringComparer.Ordinal);
        }

        return index;
    }

    /// <summary>The one backend file with one type's name inside one module, or an empty string when none or several sit there.</summary>
    /// <param name="model">The loaded project model that names the backend roots.</param>
    /// <param name="simpleName">The simple type name to locate.</param>
    /// <param name="module">The module name the file must sit in, or an empty string for no module.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to walk the backend roots for this name.</param>
    /// <returns>The declaring file, or an empty string.</returns>
    private static string ResolveModuleFile(ProjectModel model, string simpleName, string module, Dictionary<string, List<string>>? fileIndex = null)
    {
        if (fileIndex is not null)
        {
            if (!fileIndex.TryGetValue(simpleName, out var candidates))
            {
                return string.Empty;
            }

            string? only = null;

            foreach (var file in candidates)
            {
                if ((SourceRoots.ModulePath(model.Config, file)?[0] ?? string.Empty) != module)
                {
                    continue;
                }

                if (only is not null)
                {
                    return string.Empty;
                }

                only = file;
            }

            return only ?? string.Empty;
        }

        var found = new List<string>();

        try
        {
            foreach (var root in SourceRoots.BackendRoots(model.Config))
            {
                if (root.Length > 0 && Directory.Exists(root))
                {
                    found.AddRange(Directory.EnumerateFiles(root, simpleName + ".cs", SearchOption.AllDirectories)
                        .Where(file => (SourceRoots.ModulePath(model.Config, file)?[0] ?? string.Empty) == module));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }

        return found.Count == 1 ? found[0] : string.Empty;
    }

    /// <summary>The namespace and containing types scope one type declaration sits in, or an empty string when its file declares none under that name.</summary>
    /// <param name="model">The loaded project model that holds the parsed source trees.</param>
    /// <param name="file">The file declaring the type.</param>
    /// <param name="simpleName">The simple type name to locate.</param>
    /// <param name="cache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <returns>The dotted namespace and containing type scope, or an empty string.</returns>
    private static string NamespaceScopeOf(
        ProjectModel model, string file, string simpleName, ConcurrentDictionary<string, string> cache)
    {
        return cache.GetOrAdd(file + "|" + simpleName, _ => NamespaceScopeInFile(model, file, simpleName));
    }

    /// <summary>The namespace and containing types scope one type declaration sits in inside one file, read from the parsed tree of that file.</summary>
    /// <param name="model">The loaded project model that holds the parsed source trees.</param>
    /// <param name="file">The file declaring the type.</param>
    /// <param name="simpleName">The simple type name to locate.</param>
    /// <returns>The dotted namespace and containing type scope, or an empty string.</returns>
    private static string NamespaceScopeInFile(ProjectModel model, string file, string simpleName)
    {
        SyntaxTree? tree = model.SourceTrees.TryGetValue(file, out var cached)
            ? cached
            : SyntaxTreeCache.GetOrParse(model, file);

        if (tree is null)
        {
            return string.Empty;
        }

        var declaration = tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(candidate => candidate.Identifier.ValueText == simpleName);

        if (declaration is null)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        var space = declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();

        if (space is not null)
        {
            parts.Add(space.Name.ToString());
        }

        parts.AddRange(declaration.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(type => type.Identifier.ValueText));

        return string.Join(".", parts);
    }

    /// <summary>
    ///     Every refusal code a class produces: its declaring literals plus the codes of the
    ///     exception and failure types it constructs, earliest site first.
    /// </summary>
    /// <param name="refusals">The refusal literals the class produces, or null when it produces none directly.</param>
    /// <param name="thrown">The exception and failure constructions of the class, or null when it constructs none.</param>
    /// <param name="declaring">The refusal codes each declaring class carries, by qualified class name.</param>
    /// <param name="model">The loaded project model that names the module roots and parsed trees.</param>
    /// <param name="source">The backend source each constructed type is located in.</param>
    /// <param name="qualifiedCache">The qualified type name cache shared by the parallel handler walks.</param>
    /// <param name="fileIndex">Every backend file by its file stem, or null to resolve a missing type by walking the backend roots per name.</param>
    /// <returns>Each produced code with its earliest site, in line order.</returns>
    static List<(string Code, string File, int Line)> ProducedCodes(
        IReadOnlyList<CodeRefusal>? refusals,
        IReadOnlyList<CodeThrown>? thrown,
        Dictionary<string, HashSet<string>> declaring,
        ProjectModel model,
        MessageFieldChecks.MessageSource source,
        ConcurrentDictionary<string, string> qualifiedCache,
        Dictionary<string, List<string>>? fileIndex = null)
    {
        var produced = new Dictionary<string, (string File, int Line)>(StringComparer.Ordinal);

        if (refusals is not null)
        {
            foreach (var refusal in refusals)
            {
                produced.TryAdd(refusal.Code, (refusal.File, refusal.Line));
            }
        }

        if (thrown is not null)
        {
            foreach (var construction in thrown)
            {
                if (!declaring.TryGetValue(QualifiedKey(model, source, construction.Type, construction.File, cache: qualifiedCache, fileIndex: fileIndex), out var codes))
                {
                    continue;
                }

                foreach (var code in codes.Order(StringComparer.Ordinal))
                {
                    produced.TryAdd(code, (construction.File, construction.Line));
                }
            }
        }

        return [.. produced
            .OrderBy(entry => entry.Value.Line)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => (entry.Key, entry.Value.File, entry.Value.Line))];
    }
}
