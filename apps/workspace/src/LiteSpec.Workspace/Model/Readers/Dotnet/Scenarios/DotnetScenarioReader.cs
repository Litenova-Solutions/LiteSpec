using System.Globalization;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Scenarios;

/// <summary>
///     Reads acceptance scenarios: the scenario each claims, the steps it runs,
///     the failure codes it asserts, whether it asserts anything at all, and every
///     test method as a marked element.
/// </summary>
sealed class DotnetScenarioReader : IScenarioReader
{
    /// <summary>Returns true when a test root belongs to <paramref name="onlyModule" /> (for example <c>Storefront.Ordering.Verification</c>).</summary>
    /// <param name="root">The test root directory path.</param>
    /// <param name="onlyModule">The target module name.</param>
    /// <returns>True when the test root matches <paramref name="onlyModule" />; otherwise false.</returns>
    private static bool TestRootMatchesModule(string root, string onlyModule)
    {
        var normalized = root.Replace('\\', '/').TrimEnd('/');
        var name = Path.GetFileName(normalized);
        if (name.Length == 0)
        {
            return false;
        }

        if (SourceRoots.ModuleNameOf(root) is { Length: > 0 } owner && ModelOptions.ModuleMatches(owner, onlyModule))
        {
            return true;
        }

        foreach (var segment in normalized.Split('/'))
        {
            if (ModelOptions.ModuleMatches(segment, onlyModule))
            {
                return true;
            }

            foreach (var part in segment.Split('.'))
            {
                if (ModelOptions.ModuleMatches(part, onlyModule))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Reads every scenario, test method and comment under the test roots.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The test read holding every scenario, test method, and comment under the test roots.</returns>
    public TestRead Read(ConsumerConfig config) => ReadWithProblems(config).Tests;

    /// <summary>Reads every scenario under the test roots, with one problem per file that could not be read or parsed.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The scenarios together with one problem per file that could not be read or parsed.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "ReadWithProblems is the reader entry point that consumers and tests call through a DotnetScenarioReader instance; making it static would break those instance calls without changing behaviour.")]
    public ScenarioRead ReadWithProblems(ConsumerConfig config) => ReadWithProblems(config, onlyModule: null);

    /// <summary>Reads scenarios scoped to <paramref name="onlyModule" /> when set, else all test roots.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <param name="onlyModule">Optional module name filter.</param>
    /// <returns>The scenarios together with any unreadable files.</returns>
    public ScenarioRead Read(ConsumerConfig config, string? onlyModule) => ReadWithProblems(config, onlyModule);

    /// <summary>Reads scenarios under matching test roots, with one problem per file that could not be read or parsed.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <param name="onlyModule">Optional module name filter.</param>
    /// <returns>The scenarios together with one problem per file that could not be read or parsed.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "ReadWithProblems is the reader entry point that consumers and tests call through a DotnetScenarioReader instance; making it static would break those instance calls without changing behaviour.")]
    public ScenarioRead ReadWithProblems(ConsumerConfig config, string? onlyModule)
    {
        var files = new List<string>();

        foreach (var root in config.TestRoots)
        {
            if (onlyModule is { Length: > 0 } && !TestRootMatchesModule(root, onlyModule))
            {
                continue;
            }

            files.AddRange(SourceTree.Files(root, ".cs"));
        }

        var parsedFiles = new System.Collections.Concurrent.ConcurrentBag<(string File, SyntaxTree Tree, SyntaxNode Root)>();
        var classMethods = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentBag<MethodDeclarationSyntax>>(StringComparer.Ordinal);
        var classBases = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentBag<string>>(StringComparer.Ordinal);
        var classMemberTypes = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentBag<(string Name, string Type)>>(StringComparer.Ordinal);
        var classProperties = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentBag<MemberDeclarationSyntax>>(StringComparer.Ordinal);
        var problems = new List<Finding>();
        var gate = new object();

        System.Threading.Tasks.Parallel.ForEach(
            files,
            () => new List<Finding>(),
            (file, _, localProblems) =>
            {
                if (TryParseTestFile(config, file, localProblems) is { } tree)
                {
                    var root = tree.GetRoot();
                    parsedFiles.Add((file, tree, root));

                    foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                    {
                        var typeName = type.Identifier.ValueText;
                        var methods = type.Members.OfType<MethodDeclarationSyntax>().ToList();

                        if (methods.Count > 0)
                        {
                            var bag = classMethods.GetOrAdd(typeName, static _ => []);

                            foreach (var method in methods)
                            {
                                bag.Add(method);
                            }
                        }

                        var memberTypes = MemberTypes(type);

                        if (memberTypes.Count > 0)
                        {
                            var memberBag = classMemberTypes.GetOrAdd(typeName, static _ => []);

                            foreach (var pair in memberTypes)
                            {
                                memberBag.Add((pair.Key, pair.Value));
                            }
                        }

                        var propertyMembers = type.Members.OfType<PropertyDeclarationSyntax>()
                            .Cast<MemberDeclarationSyntax>()
                            .Concat(type.Members.OfType<FieldDeclarationSyntax>())
                            .ToList();

                        if (propertyMembers.Count > 0)
                        {
                            var propertyBag = classProperties.GetOrAdd(typeName, static _ => []);

                            foreach (var propertyMember in propertyMembers)
                            {
                                propertyBag.Add(propertyMember);
                            }
                        }

                        if (type.BaseList is not null)
                        {
                            var bases = classBases.GetOrAdd(typeName, static _ => []);

                            foreach (var baseType in type.BaseList.Types)
                            {
                                var baseName = BaseTypeName(baseType.Type);

                                if (baseName is not null)
                                {
                                    bases.Add(baseName);
                                }
                            }
                        }
                    }
                }

                return localProblems;
            },
            localProblems =>
            {
                if (localProblems.Count > 0)
                {
                    lock (gate)
                    {
                        problems.AddRange(localProblems);
                    }
                }
            });

        var methodsByClass = classMethods.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToList(),
            StringComparer.Ordinal);
        var basesByClass = classBases.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Distinct(StringComparer.Ordinal).ToList(),
            StringComparer.Ordinal);
        var memberTypesByClass = classMemberTypes.ToDictionary(
            pair => pair.Key,
            pair =>
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);

                foreach (var (name, typeName) in pair.Value)
                {
                    map.TryAdd(name, typeName);
                }

                return map;
            },
            StringComparer.Ordinal);
        var propertiesByClass = classProperties.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToList(),
            StringComparer.Ordinal);

        var scenarios = new List<CodeScenarioTest>();
        var comments = new List<CodeComment>();
        var elements = new List<MarkedElement>();
        var strays = new List<StrayMark>();
        var stepCalls = new System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        var probes = new System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        var stepFacts = new System.Collections.Concurrent.ConcurrentDictionary<string, StepFacts>(StringComparer.Ordinal);

        System.Threading.Tasks.Parallel.ForEach(
            parsedFiles,
            () => (Scenarios: new List<CodeScenarioTest>(), Comments: new List<CodeComment>(), Elements: new List<MarkedElement>(), Strays: new List<StrayMark>()),
            (entry, _, local) =>
            {
                ReadParsedFile(entry.File, entry.Tree, entry.Root, methodsByClass, basesByClass, memberTypesByClass, propertiesByClass, local.Scenarios, local.Comments, local.Elements, local.Strays, stepCalls, probes, stepFacts);

                return local;
            },
            local =>
            {
                lock (gate)
                {
                    scenarios.AddRange(local.Scenarios);
                    comments.AddRange(local.Comments);
                    elements.AddRange(local.Elements);
                    strays.AddRange(local.Strays);
                }
            });

        problems.Sort((left, right) =>
        {
            var file = string.Compare(left.Path, right.Path, StringComparison.Ordinal);

            return file != 0 ? file : left.Line.CompareTo(right.Line);
        });

        var tests = new TestRead(
            [.. scenarios
                .OrderBy(scenario => scenario.File, StringComparer.Ordinal)
                .ThenBy(scenario => scenario.Line)],
            [.. comments
                .OrderBy(comment => comment.File, StringComparer.Ordinal)
                .ThenBy(comment => comment.Line)],
            stepCalls)
        {
            Elements = [.. elements
                .OrderBy(element => element.File, StringComparer.Ordinal)
                .ThenBy(element => element.Line)
                .ThenBy(element => element.Class, StringComparer.Ordinal)
                .ThenBy(element => element.Member ?? "", StringComparer.Ordinal)],
            StrayMarks = [.. strays
                .OrderBy(stray => stray.File, StringComparer.Ordinal)
                .ThenBy(stray => stray.Line)
                .ThenBy(stray => stray.Class, StringComparer.Ordinal)
                .ThenBy(stray => stray.Member ?? "", StringComparer.Ordinal)],
            ProbeRoutes = probes,
            StepFacts = stepFacts,
        };

        return new ScenarioRead(tests, problems);
    }

    /// <summary>Reads scenarios through the scenario reader interface, with their problems.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The scenarios together with one problem per file that could not be read or parsed.</returns>
    ScenarioRead IScenarioReader.Read(ConsumerConfig config) => ReadWithProblems(config);

    /// <summary>Parses one test source file, returning null and recording one problem when the file cannot be read or parsed.</summary>
    /// <param name="config">The consumer configuration whose parsed-tree cache this read shares.</param>
    /// <param name="file">The source file path to read.</param>
    /// <param name="problems">The problems collected so far, added to in place.</param>
    /// <returns>The parsed syntax tree, or null when reading or parsing failed.</returns>
    private static SyntaxTree? TryParseTestFile(ConsumerConfig config, string file, List<Finding> problems)
    {
        SyntaxTree tree;

        if (SyntaxTreeCache.TryGetCached(config, file, out var cached) && cached is not null)
        {
            tree = cached;
        }
        else
        {
            try
            {
                tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.Preview), file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                problems.Add(new Finding(
                    "reader-missing",
                    $"Test source file '{file}' could not be read: {exception.Message}",
                    file,
                    1,
                    null)
                {
                    Reader = Finding.RoslynReader,
                    ReaderIsQualified = true,
                });

                return null;
            }

            SyntaxTreeCache.Record(config, file, tree);
        }

        var parseError = tree.GetDiagnostics()
            .FirstOrDefault(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);

        if (parseError is not null)
        {
            problems.Add(new Finding(
                "reader-missing",
                $"Test source file '{file}' could not be parsed: {parseError.GetMessage(CultureInfo.InvariantCulture)}",
                file,
                1,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });

            return null;
        }

        return tree;
    }

    /// <summary>Extracts the simple type name from a base-list type syntax, or null when none applies.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The simple identifier name, or null.</returns>
    private static string? BaseTypeName(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => BaseTypeName(qualified.Right),
        AliasQualifiedNameSyntax aliasQualified => BaseTypeName(aliasQualified.Name),
        _ => null,
    };

    /// <summary>
    ///     Reads one parsed test source file into the shared collections, resolving helper methods
    ///     declared in the same file as well as inherited from base classes across the test roots.
    /// </summary>
    /// <param name="file">The source file path to read.</param>
    /// <param name="tree">The parsed syntax tree of the file.</param>
    /// <param name="root">The syntax root of the file.</param>
    /// <param name="methodsByClass">All declared methods indexed by simple class name across the test roots.</param>
    /// <param name="basesByClass">Direct base type names indexed by simple class name across the test roots.</param>
    /// <param name="memberTypesByClass">Declared field and property types indexed by simple class name across the test roots.</param>
    /// <param name="propertiesByClass">Declared property and field declarations indexed by simple class name across the test roots.</param>
    /// <param name="scenarios">The scenarios collected so far, added to in place.</param>
    /// <param name="comments">The code comments collected so far, added to in place.</param>
    /// <param name="elements">The marked elements collected so far, added to in place.</param>
    /// <param name="strays">The stray marks collected so far, added to in place.</param>
    /// <param name="stepCalls">The step calls by steps class, shared across files.</param>
    /// <param name="probes">The probe tables by steps class, shared across files.</param>
    /// <param name="stepFacts">The step facts by steps class, shared across files.</param>
    private static void ReadParsedFile(
        string file,
        SyntaxTree tree,
        SyntaxNode root,
        Dictionary<string, List<MethodDeclarationSyntax>> methodsByClass,
        Dictionary<string, List<string>> basesByClass,
        Dictionary<string, Dictionary<string, string>> memberTypesByClass,
        Dictionary<string, List<MemberDeclarationSyntax>> propertiesByClass,
        List<CodeScenarioTest> scenarios,
        List<CodeComment> comments,
        List<MarkedElement> elements,
        List<StrayMark> strays,
        System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlySet<string>> stepCalls,
        System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> probes,
        System.Collections.Concurrent.ConcurrentDictionary<string, StepFacts> stepFacts)
    {

        // A steps method names the generated-client operations it calls, such as api.BorrowCopyAsync,
        // so a scenario's when step is joined to the use case it really exercises. A LightBDD scenario
        // declares its step methods on its own partial test class, so every type with methods is indexed.
        foreach (var type in root.DescendantNodes().OfType<ClassDeclarationSyntax>()
                     .Where(type => type.Members.OfType<MethodDeclarationSyntax>().Any()))
        {
            if (ProbeTable(type) is { Count: > 0 } table)
            {
                probes[type.Identifier.Text] = table;
            }

            var methods = type.Members.OfType<MethodDeclarationSyntax>().ToList();
            var direct = methods.ToDictionary(
                method => method,
                method => method.DescendantNodes().OfType<InvocationExpressionSyntax>()
                    .Select(invocation => invocation.Expression)
                    .OfType<MemberAccessExpressionSyntax>()
                    .Select(access => access.Name.Identifier.Text)
                    .Where(name => name.Length > "Async".Length && name.EndsWith("Async", StringComparison.Ordinal))
                    .Select(name => name[..^"Async".Length])
                    .ToHashSet(StringComparer.Ordinal));

            // A step often calls a private helper of its own class that makes the client call, so the
            // operations a helper calls count for every method of the class that invokes it.
            var helpers = methods.GroupBy(method => method.Identifier.Text, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

            foreach (var method in methods)
            {
                var called = new HashSet<string>(direct[method], StringComparer.Ordinal);
                var seen = new HashSet<MethodDeclarationSyntax> { method };
                var pending = new Queue<MethodDeclarationSyntax>([method]);

                while (pending.Count > 0)
                {
                    foreach (var name in pending.Dequeue().DescendantNodes().OfType<InvocationExpressionSyntax>()
                                 .Select(invocation => invocation.Expression)
                                 .OfType<IdentifierNameSyntax>()
                                 .Select(identifier => identifier.Identifier.Text))
                    {
                        if (!helpers.TryGetValue(name, out var targets))
                        {
                            continue;
                        }

                        foreach (var target in targets.Where(seen.Add))
                        {
                            called.UnionWith(direct[target]);
                            pending.Enqueue(target);
                        }
                    }
                }

                stepCalls.AddOrUpdate(
                    $"{type.Identifier.Text}.{method.Identifier.Text}",
                    called,
                    (_, known) => known.Concat(called).ToHashSet(StringComparer.Ordinal));

                // What the step requests and asserts through its own helpers counts for every scenario that
                // runs it: a webhook step posts to a route no generated client names, and a shared then step
                // such as nothing_is_found asserts a status its caller never writes.
                var bodies = seen
                    .Select(reachedMethod => (SyntaxNode?)reachedMethod.Body ?? reachedMethod.ExpressionBody)
                    .OfType<SyntaxNode>()
                    .ToList();
                var facts = new StepFacts(
                    RoutesIn(bodies, null).ToHashSet(StringComparer.Ordinal),
                    AssertedStatuses([], [], bodies).ToHashSet(),
                    AssertedCodes([], bodies).ToHashSet(StringComparer.Ordinal));

                stepFacts.AddOrUpdate(
                    $"{type.Identifier.Text}.{method.Identifier.Text}",
                    facts,
                    (_, known) => new StepFacts(
                        known.Routes.Concat(facts.Routes).ToHashSet(StringComparer.Ordinal),
                        known.Statuses.Concat(facts.Statuses).ToHashSet(),
                        known.Codes.Concat(facts.Codes).ToHashSet(StringComparer.Ordinal)));

                // A method carrying an anchored process-step mark also keys its calls and facts
                // on that mark, so the step joins by its process mark and not only by method name.
                foreach (var mark in MarkReader.Read(method))
                {
                    if (mark.Verb != MarkVerb.Implements
                        || mark.Facet is not { Length: > 0 } facet
                        || !mark.RecordId.StartsWith("process/", StringComparison.Ordinal)
                        || !facet.StartsWith("step-", StringComparison.Ordinal)
                        || facet.Length <= "step-".Length)
                    {
                        continue;
                    }

                    stepCalls.AddOrUpdate(
                        mark.RawId,
                        called,
                        (_, known) => known.Concat(called).ToHashSet(StringComparer.Ordinal));
                    stepFacts.AddOrUpdate(
                        mark.RawId,
                        facts,
                        (_, known) => new StepFacts(
                            known.Routes.Concat(facts.Routes).ToHashSet(StringComparer.Ordinal),
                            known.Statuses.Concat(facts.Statuses).ToHashSet(),
                            known.Codes.Concat(facts.Codes).ToHashSet(StringComparer.Ordinal)));
                }
            }
        }

        foreach (var token in root.DescendantTokens())
        {
            foreach (var trivia in token.LeadingTrivia.Concat(token.TrailingTrivia))
            {
                if (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia
                    or SyntaxKind.MultiLineCommentTrivia
                    or SyntaxKind.SingleLineDocumentationCommentTrivia
                    or SyntaxKind.MultiLineDocumentationCommentTrivia)
                {
                    var span = tree.GetLineSpan(trivia.Span);

                    comments.Add(new CodeComment(
                        trivia.ToString(), file, span.StartLinePosition.Line + 1));
                }
            }
        }

        var allMethods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().ToList();
        var declaredInFile = allMethods
            .GroupBy(method => method.Identifier.ValueText, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var declaredForType = new Dictionary<string, Dictionary<string, List<MethodDeclarationSyntax>>>(StringComparer.Ordinal);

        Dictionary<string, List<MethodDeclarationSyntax>> DeclaredFor(TypeDeclarationSyntax? containingType)
        {
            if (containingType is null)
            {
                return declaredInFile;
            }

            var typeName = containingType.Identifier.ValueText;

            if (declaredForType.TryGetValue(typeName, out var cachedDeclared))
            {
                return cachedDeclared;
            }

            var merged = new Dictionary<string, List<MethodDeclarationSyntax>>(StringComparer.Ordinal);

            foreach (var pair in declaredInFile)
            {
                merged[pair.Key] = [.. pair.Value];
            }

            // A partial test class declares its LightBDD step methods in a sibling file, so the
            // methods every file declares for this type name count as declared here too.
            if (methodsByClass.TryGetValue(typeName, out var partialMethods))
            {
                foreach (var partial in partialMethods)
                {
                    var partialName = partial.Identifier.ValueText;

                    if (!merged.TryGetValue(partialName, out var partialList))
                    {
                        partialList = [];
                        merged[partialName] = partialList;
                    }

                    if (!partialList.Contains(partial))
                    {
                        partialList.Add(partial);
                    }
                }
            }

            if (!basesByClass.TryGetValue(typeName, out var directBases) || directBases.Count == 0)
            {
                declaredForType[typeName] = merged;
                return merged;
            }

            var visited = new HashSet<string>(StringComparer.Ordinal) { typeName };
            var queue = new Queue<string>(directBases);

            while (queue.Count > 0 && visited.Count < 16)
            {
                var current = queue.Dequeue();

                if (!visited.Add(current))
                {
                    continue;
                }

                if (methodsByClass.TryGetValue(current, out var inherited))
                {
                    foreach (var inheritedMethod in inherited)
                    {
                        var methodName = inheritedMethod.Identifier.ValueText;

                        if (!merged.TryGetValue(methodName, out var list))
                        {
                            list = [];
                            merged[methodName] = list;
                        }

                        list.Add(inheritedMethod);
                    }
                }

                if (basesByClass.TryGetValue(current, out var nextBases))
                {
                    foreach (var next in nextBases)
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            declaredForType[typeName] = merged;
            return merged;
        }

        foreach (var method in allMethods)
        {
            var read = MarkReader.Read(method);

            if (KindReader.KindOf(method, KindContext.Empty) == CodeKind.Test)
            {
                var containingType = method.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();

                elements.Add(new MarkedElement(
                    CodeKind.Test,
                    containingType?.Identifier.ValueText ?? "",
                    method.Identifier.ValueText,
                    file,
                    tree.GetLineSpan(method.Identifier.Span).StartLinePosition.Line + 1,
                    read
                        .Select(mark => new CodeMark(mark.RecordId, mark.Style, mark.Verb, file, mark.Line, mark.Facet, false, mark.HasMalformedFacet))
                        .ToList(),
                    true));
            }
            else if (read.Count > 0)
            {
                var holder = method.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();

                strays.Add(new StrayMark(
                    holder?.Identifier.ValueText ?? "",
                    method.Identifier.ValueText,
                    file,
                    tree.GetLineSpan(method.Identifier.Span).StartLinePosition.Line + 1,
                    read
                        .Select(mark => new CodeMark(mark.RecordId, mark.Style, mark.Verb, file, mark.Line, mark.Facet, false, mark.HasMalformedFacet))
                        .ToList()));
            }

            // A test proves the lowest record it verifies, from any of the kinds
            // the marks table lists for a test, so every proves target becomes a
            // claim: only scenario and rule claims confirm toward verified status.
            var claims = read
                .Where(mark => mark.Verb == MarkVerb.Proves && mark.HasRecordId)
                .Select(mark => mark.RecordId)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var claimPlanes = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var mark in read)
            {
                if (mark.Verb == MarkVerb.Proves
                    && mark.HasRecordId
                    && mark.Plane is { Length: > 0 } plane
                    && !claimPlanes.ContainsKey(mark.RecordId))
                {
                    claimPlanes[mark.RecordId] = plane;
                }
            }

            if (claims.Count == 0)
            {
                continue;
            }

            var containing = method.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
            var types = containing is null ? new Dictionary<string, string>(StringComparer.Ordinal) : MemberTypesWithBases(containing, basesByClass, memberTypesByClass);

            var steps = new List<ScenarioStep>();
            var statuses = new List<int>();
            var thenBodies = new List<SyntaxNode>();
            var body = (SyntaxNode?)method.Body ?? method.ExpressionBody;

            if (body is not null)
            {
                CollectSteps(body, containing?.Identifier.ValueText ?? "", types, steps, statuses, thenBodies);
            }

            var codes = new SortedSet<string>(StringComparer.Ordinal);
            var identifiers = new HashSet<string>(StringComparer.Ordinal);
            var created = new HashSet<string>(StringComparer.Ordinal);
            var scope = body ?? (SyntaxNode)method;

            // An integration test often sends its message from a helper declared in the same file or
            // inherited from a shared Support base class across the test roots, so what those helpers
            // name counts for the test.
            var declared = DeclaredFor(containing);
            var reached = ReachedInFile(scope, declared);
            var reachedMethods = ReachedMethodsInFile(scope, method, declared);

            foreach (var node in reached)
            {
                foreach (var literal in node.DescendantTokens())
                {
                    if (literal.IsKind(SyntaxKind.StringLiteralToken)
                        && literal.Value is string text)
                    {
                        foreach (System.Text.RegularExpressions.Match match in Identifiers.RefusalCode().Matches(text))
                        {
                            codes.Add(match.Value);
                        }
                    }
                }
                foreach (var name in node.DescendantNodes().OfType<IdentifierNameSyntax>())
                {
                    var ident = name.Identifier.ValueText;
                    identifiers.Add(ident);

                    if (types.TryGetValue(ident, out var memberType))
                    {
                        var simpleType = memberType.Split('<', '.').Last().TrimEnd('?');

                        if (simpleType.Length > 0)
                        {
                            identifiers.Add(simpleType);
                        }
                    }
                }

                foreach (var construction in node.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
                {
                    identifiers.Add(construction.Type.ToString().Split('<', '.').Last());

                    if (QualifiedName(construction.Type) is { Length: > 0 } built)
                    {
                        created.Add(built);
                    }
                }

                // A fact that drives its use case through the host pins the message with
                // typeof instead of constructing it, so the pinned type counts as built.
                foreach (var pinned in node.DescendantNodes().OfType<TypeOfExpressionSyntax>())
                {
                    if (QualifiedName(pinned.Type) is { Length: > 0 } built)
                    {
                        created.Add(built);
                    }
                }
            }

            var (hasNonTrivialAssertion, hasNonStatusAssertion) = AssertionFacts(reached, declared);
            if (steps.Any(step => step.Phase == "then"))
            {
                var statusOnlyThen = statuses.Count > 0 && codes.Count == 0 && !hasNonStatusAssertion;
                if (!statusOnlyThen)
                {
                    hasNonTrivialAssertion = true;
                    hasNonStatusAssertion = true;
                }
            }

            var invocationNames = InvocationNamesIn(reached);
            var (verificationKind, isolationMode, declaredRuns, usesFixture) = LiteVerifyMetadataOf(method, containing);

            scenarios.Add(new CodeScenarioTest(
                FullNameOf(method),
                containing?.Identifier.ValueText ?? "",
                file,
                tree.GetLineSpan(method.Span).StartLinePosition.Line + 1,
                claims,
                steps,
                [.. codes],
                AssertedStatuses(statuses, thenBodies, reached),
                identifiers,
                RoutesIn(reached, containing),
                AssertedCodes(thenBodies, reached),
                HasAssertion(reached),
                created,
                ResolvedServices(reached),
                StaticCalls(reached))
            {
                MethodHash = MethodHashOf(method),
                TransitiveHash = TransitiveHashOf(method, reachedMethods),
                DispatchedTypes = DispatchedTypesIn(reached, declared),
                RequestedRoutes = RequestedRoutesIn(reached, containing),
                HasNonTrivialAssertion = hasNonTrivialAssertion,
                HasNonStatusAssertion = hasNonStatusAssertion,
                NegatedCodes = NegatedCodesIn(reached),
                UsesOutboxDrain = invocationNames.Overlaps(OutboxDrainInvocationNames),
                UsesEnvelopeRedelivery = invocationNames.Overlaps(EnvelopeRedeliveryInvocationNames),
                UsesClockAdvance = invocationNames.Overlaps(ClockAdvanceInvocationNames),
                AssertsDeadLetter = invocationNames.Overlaps(DeadLetterInvocationNames),
                UsesSyncedExamples = UsesSyncedData(method, reachedMethods, "CalculationExamples", methodsByClass, propertiesByClass, basesByClass),
                UsesSyncedTransitions = UsesSyncedData(method, reachedMethods, "AggregateTransitions", methodsByClass, propertiesByClass, basesByClass),
                HasScenarioHarnessPhases = invocationNames.Contains("Given")
                    && invocationNames.Contains("When")
                    && invocationNames.Contains("Then"),
                ClaimPlanes = claimPlanes,
                VerificationKind = verificationKind,
                IsolationMode = isolationMode,
                DeclaredRuns = declaredRuns,
                UsesStateMachine = identifiers.Contains("StateMachine") || created.Any(t => t.StartsWith("StateMachine", StringComparison.Ordinal)),
                UsesVerifyRace = invocationNames.Contains("RaceAsync"),
                UsesRecurringJobDriver = identifiers.Contains("RecurringJobDriver") || created.Contains("RecurringJobDriver"),
                UsesPostgresTemplate = usesFixture || identifiers.Contains("PostgresTemplate"),
            });
        }
    }

    /// <summary>
    ///     The hash of a test method's own text: its attributes, signature and body, with line endings
    ///     normalised to <c>\n</c>. Its doc comment and the rest of its file stay out of the hash.
    /// </summary>
    /// <param name="method">The test method declaration to hash.</param>
    /// <returns>The sixteen-hex-character hash of the method text.</returns>
    private static string MethodHashOf(MethodDeclarationSyntax method) => HashText(NormalizedText(method));

    /// <summary>
    ///     The transitive hash of a test method: its own text plus the text of every same-file and
    ///     base-class helper method it reaches, helpers sorted by method name, so weakening a helper
    ///     changes the hash while an unrelated edit elsewhere in the file does not.
    /// </summary>
    /// <param name="method">The test method declaration whose transitive hash is computed.</param>
    /// <param name="helpers">The helper method declarations the test method reaches.</param>
    /// <returns>The sixteen-hex-character hash of the method and helper texts.</returns>
    private static string TransitiveHashOf(MethodDeclarationSyntax method, IReadOnlyList<MethodDeclarationSyntax> helpers)
    {
        var helperTexts = helpers
            .OrderBy(helper => helper.Identifier.ValueText, StringComparer.Ordinal)
            .ThenBy(helper => NormalizedText(helper), StringComparer.Ordinal)
            .Select(helper => NormalizedText(helper));

        return HashText(string.Join("\n", new[] { NormalizedText(method) }.Concat(helperTexts)));
    }

    /// <summary>The node text with line endings normalised to <c>\n</c>.</summary>
    /// <param name="node">The syntax node whose text is normalised.</param>
    /// <returns>The node text with every line ending written as <c>\n</c>.</returns>
    private static string NormalizedText(SyntaxNode node) => node.ToString()
        .Replace("\r\n", "\n", StringComparison.Ordinal)
        .Replace("\r", "\n", StringComparison.Ordinal);

    /// <summary>The first sixteen hex characters of the SHA-256 hash of a text.</summary>
    /// <param name="text">The text to hash.</param>
    /// <returns>The sixteen-hex-character hash of the text.</returns>
    private static string HashText(string text) =>
        Convert.ToHexString(Sha256.Hash(System.Text.Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();

    /// <summary>
    ///     Every helper method declared in the same file or inherited from a base class that the test
    ///     method calls, directly or through another helper, followed transitively. The test method
    ///     itself never counts as its own helper.
    /// </summary>
    /// <param name="scope">The test method body or expression whose calls are followed.</param>
    /// <param name="testMethod">The test method declaration, excluded from the helpers.</param>
    /// <param name="declared">The declared methods indexed by name, including inherited methods.</param>
    /// <returns>The distinct helper method declarations the test reaches.</returns>
    private static List<MethodDeclarationSyntax> ReachedMethodsInFile(
        SyntaxNode scope,
        MethodDeclarationSyntax testMethod,
        Dictionary<string, List<MethodDeclarationSyntax>> declared)
    {
        var helpers = new List<MethodDeclarationSyntax>();
        var seenMethods = new HashSet<MethodDeclarationSyntax>();
        var seenBodies = new HashSet<SyntaxNode> { scope };
        var pending = new Queue<SyntaxNode>([scope]);

        while (pending.Count > 0)
        {
            foreach (var invocation in pending.Dequeue().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = invocation.Expression switch
                {
                    IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                    MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
                    GenericNameSyntax generic => generic.Identifier.ValueText,
                    _ => null,
                };

                if (name is null || !declared.TryGetValue(name, out var targets))
                {
                    continue;
                }

                foreach (var target in targets)
                {
                    if (ReferenceEquals(target, testMethod) || !seenMethods.Add(target))
                    {
                        continue;
                    }

                    helpers.Add(target);
                    var targetBody = (SyntaxNode?)target.Body ?? target.ExpressionBody;

                    if (targetBody is not null && seenBodies.Add(targetBody))
                    {
                        pending.Enqueue(targetBody);
                    }
                }
            }
        }

        return helpers;
    }

    /// <summary>
    ///     The test's fully qualified name: its namespace, its containing types
    ///     joined with dots, and its method. Test runs are matched on this name,
    ///     so a renamed test matches nothing instead of another test's method.
    /// </summary>
    /// <param name="method">The test method declaration whose fully qualified name is built.</param>
    /// <returns>The dotted name built from the namespace, the containing types, and the method name.</returns>
    private static string FullNameOf(MethodDeclarationSyntax method)
    {
        var space = method.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString() ?? "";
        var holders = method.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(type => type.Identifier.ValueText);
        var parts = (space.Length > 0 ? new[] { space } : []).Concat(holders).Concat([method.Identifier.ValueText]);

        return string.Join('.', parts);
    }

    /// <summary>
    ///     The refusal codes the test asserts: codes inside its then steps, and codes
    ///     passed to an assertion call. A code mentioned anywhere else, such as in
    ///     setup or in an unused helper, proves no refusal.
    /// </summary>
    /// <param name="thenBodies">The syntax bodies of the test's then steps.</param>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <returns>The refusal codes asserted through then steps and assertion calls.</returns>
    private static List<string> AssertedCodes(IReadOnlyList<SyntaxNode> thenBodies, IReadOnlyList<SyntaxNode> reached)
    {
        var asserted = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var body in thenBodies)
        {
            var excluded = NegatedArgumentSpans(body);

            foreach (var token in body.DescendantTokens())
            {
                if (excluded.Any(span => span.Contains(token.Span)))
                {
                    continue;
                }

                AddCodes(token, asserted);
            }

            AddMemberCodes(body, asserted, excluded);
        }

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (!AssertsThrough(invocation) || IsNegatedAssertion(invocation))
                {
                    continue;
                }

                foreach (var token in invocation.ArgumentList.DescendantTokens())
                {
                    AddCodes(token, asserted);
                }

                AddMemberCodes(invocation.ArgumentList, asserted);
                AddThrownExceptionTypes(invocation, asserted);
            }
        }

        return [.. asserted];
    }

    /// <summary>
    ///     Adds generated refusal-code constant references (<c>*RefusalCodes.Member</c>) found
    ///     in an assertion argument or then-step body, so tests that assert through synced constants
    ///     confirm the refusal just as string literals do.
    /// </summary>
    /// <param name="node">The syntax node whose member accesses are inspected.</param>
    /// <param name="asserted">The asserted codes collected so far, added to in place.</param>
    /// <param name="excludedSpans">The spans of negated assertion arguments to leave out, or null for none.</param>
    private static void AddMemberCodes(
        SyntaxNode node,
        SortedSet<string> asserted,
        IReadOnlyList<Microsoft.CodeAnalysis.Text.TextSpan>? excludedSpans = null)
    {
        foreach (var access in node.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            if (excludedSpans is not null && excludedSpans.Any(span => span.Contains(access.Span)))
            {
                continue;
            }
            if (ReceiverName(access.Expression) is not { Length: > 0 } receiver)
            {
                continue;
            }

            if (receiver.EndsWith("RefusalCodes", StringComparison.Ordinal))
            {
                asserted.Add($"{receiver}.{access.Name.Identifier.ValueText}");
            }
            else if (string.Equals(access.Name.Identifier.ValueText, "RefusalCode", StringComparison.Ordinal)
                && char.IsUpper(receiver[0]))
            {
                asserted.Add(receiver);
            }
        }
    }

    /// <summary>
    ///     Adds exception type names asserted through <c>Throws&lt;T&gt;</c>, <c>ThrowsAsync&lt;T&gt;</c>,
    ///     a fluent <c>ThrowAsync&lt;T&gt;</c> or <c>ThrowExactly&lt;T&gt;</c>, or a refusal helper such as <c>RefusalAsync&lt;T&gt;</c>, so domain and application tests
    ///     that assert a typed domain exception confirm its refusal code.
    /// </summary>
    /// <param name="invocation">The assertion invocation to inspect for a thrown exception type argument.</param>
    /// <param name="asserted">The asserted codes collected so far, added to in place.</param>
    private static void AddThrownExceptionTypes(InvocationExpressionSyntax invocation, SortedSet<string> asserted)
    {
        var (name, arguments) = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => (member.Name.Identifier.ValueText, TypeArguments(member.Name)),
            GenericNameSyntax generic => (generic.Identifier.ValueText, TypeArguments(generic)),
            _ => ((string?)null, new List<TypeSyntax>()),
        };

        if (name is null
            || !(name is "Throws" or "ThrowsAsync" or "ThrowsAny" or "ThrowsAnyAsync"
                or "Throw" or "ThrowAsync" or "ThrowAny" or "ThrowAnyAsync" or "ThrowExactly" or "ThrowExactlyAsync"
                || name.Contains("Refusal", StringComparison.Ordinal)))
        {
            return;
        }

        foreach (var argument in arguments)
        {
            if (TypeName(argument) is { Length: > 0 } exceptionType)
            {
                asserted.Add(exceptionType);
            }
        }
    }

    /// <summary>The invocation names that send a command or query through a mediator or harness.</summary>
    private static readonly HashSet<string> SendQueryInvocationNames = new(StringComparer.Ordinal)
    {
        "SendAsync", "TrySendAsync", "QueryAsync", "TryQueryAsync", "Send", "Query", "Dispatch",
    };

    /// <summary>The invocation names that request a route through an HTTP client or driver.</summary>
    private static readonly HashSet<string> HttpRequestInvocationNames = new(StringComparer.Ordinal)
    {
        "GetAsync", "PostAsync", "PostAsJsonAsync", "PutAsync", "PutAsJsonAsync",
        "PatchAsync", "PatchAsJsonAsync", "DeleteAsync", "SendAsync", "RequestAsync",
    };

    /// <summary>The invocation names that drain or step a deterministic outbox.</summary>
    private static readonly HashSet<string> OutboxDrainInvocationNames = new(StringComparer.Ordinal)
    {
        "DrainOutboxAsync", "DrainToSettledAsync", "DeliverOneHopAsync", "DeliverUntilDeadLetteredAsync",
        "RunOutboxPassAsync", "ProcessPendingAsync", "DeliverAsync", "AdvanceAndExhaustRetriesAsync",
    };

    /// <summary>The invocation names that redeliver or requeue a captured outbox envelope.</summary>
    private static readonly HashSet<string> EnvelopeRedeliveryInvocationNames = new(StringComparer.Ordinal)
    {
        "RedeliverAsync", "RedeliverEnvelopeAsync", "Redeliver", "RequeueAsync", "RequeueDeadLetterAsync",
    };

    /// <summary>The invocation names that advance or set a manual clock.</summary>
    private static readonly HashSet<string> ClockAdvanceInvocationNames = new(StringComparer.Ordinal)
    {
        "Advance", "AdvanceTo", "AdvanceAsync", "SetUtcNow",
    };

    /// <summary>The invocation names that inspect or assert a dead-lettered outbox envelope.</summary>
    private static readonly HashSet<string> DeadLetterInvocationNames = new(StringComparer.Ordinal)
    {
        "DeadLetter", "DeadLetterAsync", "AssertDeadLettered", "AssertDeadLetteredAsync",
        "AssertNoDeadLettersAsync", "AdvanceAndExhaustRetriesAsync",
        "ReadDeadLetters", "ReadDeadLettersAsync",
    };

    /// <summary>Extracts LiteVerify attribute metadata (kind, isolation mode, runs/cases, fixture usage) from a method and its enclosing type.</summary>
    /// <param name="method">The verification method syntax.</param>
    /// <param name="containing">The enclosing type declaration, or null.</param>
    /// <returns>The parsed kind, isolation mode, run/case count, and whether <c>[UseFixture&lt;T&gt;]</c> is present.</returns>
    private static (string Kind, string IsolationMode, int DeclaredRuns, bool UsesFixture) LiteVerifyMetadataOf(
        MethodDeclarationSyntax method,
        TypeDeclarationSyntax? containing)
    {
        var kind = "Test";
        var isolationMode = "";
        var runs = 1;
        var usesFixture = false;

        void ReadAttributes(SyntaxList<AttributeListSyntax> lists, bool readKind)
        {
            foreach (var list in lists)
            {
                foreach (var attr in list.Attributes)
                {
                    var rawName = attr.Name.ToString();
                    var genericIndex = rawName.IndexOf('<');
                    var bare = genericIndex >= 0 ? rawName[..genericIndex] : rawName;
                    var dotIndex = bare.LastIndexOf('.');
                    if (dotIndex >= 0)
                    {
                        bare = bare[(dotIndex + 1)..];
                    }

                    if (bare.EndsWith("Attribute", StringComparison.Ordinal))
                    {
                        bare = bare[..^"Attribute".Length];
                    }

                    if (readKind)
                    {
                        if (bare == "Property")
                        {
                            kind = "Property";
                            runs = ExtractPositiveIntAttributeArg(attr, ["Cases", "Runs"], 100);
                        }
                        else if (bare == "Simulation")
                        {
                            kind = "Simulation";
                            runs = ExtractPositiveIntAttributeArg(attr, ["Runs"], 100);
                        }
                        else if (bare == "Theorem")
                        {
                            kind = "Theorem";
                            runs = 1;
                        }
                    }

                    if (bare == "UseFixture")
                    {
                        usesFixture = true;
                        isolationMode = ExtractIsolationMode(attr);
                    }
                }
            }
        }

        if (containing is not null)
        {
            ReadAttributes(containing.AttributeLists, readKind: false);
        }

        ReadAttributes(method.AttributeLists, readKind: true);

        return (kind, isolationMode, runs, usesFixture);
    }

    /// <summary>Extracts a positive integer named argument from an attribute, or returns <paramref name="defaultValue" />.</summary>
    /// <param name="attribute">The attribute syntax.</param>
    /// <param name="names">Candidate named argument names.</param>
    /// <param name="defaultValue">Default when not explicitly supplied.</param>
    /// <returns>The positive integer count.</returns>
    private static int ExtractPositiveIntAttributeArg(AttributeSyntax attribute, string[] names, int defaultValue)
    {
        if (attribute.ArgumentList is null)
        {
            return defaultValue;
        }

        foreach (var arg in attribute.ArgumentList.Arguments)
        {
            var argName = arg.NameEquals?.Name.Identifier.ValueText ?? arg.NameColon?.Name.Identifier.ValueText;
            if (argName is not null
                && names.Contains(argName, StringComparer.Ordinal)
                && arg.Expression is LiteralExpressionSyntax literal
                && literal.Token.Value is int value
                && value > 0)
            {
                return value;
            }
        }

        return defaultValue;
    }

    /// <summary>Extracts the <c>Isolation</c> enum member name from a <c>[UseFixture&lt;T&gt;]</c> attribute.</summary>
    /// <param name="attribute">The attribute syntax.</param>
    /// <returns>The isolation mode name (defaults to <c>Savepoint</c> when omitted).</returns>
    private static string ExtractIsolationMode(AttributeSyntax attribute)
    {
        if (attribute.ArgumentList is not null)
        {
            foreach (var arg in attribute.ArgumentList.Arguments)
            {
                var argName = arg.NameEquals?.Name.Identifier.ValueText ?? arg.NameColon?.Name.Identifier.ValueText;
                if (string.Equals(argName, "Isolation", StringComparison.Ordinal))
                {
                    var text = arg.Expression.ToString().Trim();
                    var dot = text.LastIndexOf('.');
                    return dot >= 0 ? text[(dot + 1)..] : text;
                }
            }
        }

        return "Savepoint";
    }

    /// <summary>A client refusal code: upper snake case, such as the generated client's vocabulary.</summary>
    private static readonly System.Text.RegularExpressions.Regex ClientCode = new(
        @"(?<![A-Z0-9_])[A-Z][A-Z0-9]*(_[A-Z0-9]+)+(?![A-Z0-9_])",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    ///     Adds every refusal code and client code the string literal token states to the asserted set.
    /// </summary>
    /// <param name="token">The syntax token whose text is searched for refusal codes.</param>
    /// <param name="asserted">The asserted codes collected so far, added to in place.</param>
    private static void AddCodes(SyntaxToken token, SortedSet<string> asserted)
    {
        if (token.IsKind(SyntaxKind.StringLiteralToken) && token.Value is string text)
        {
            foreach (System.Text.RegularExpressions.Match match in Identifiers.RefusalCode().Matches(text))
            {
                asserted.Add(match.Value);
            }

            foreach (System.Text.RegularExpressions.Match match in ClientCode.Matches(text))
            {
                asserted.Add(match.Value);
            }
        }
    }

    /// <summary>
    ///     The HTTP statuses the test asserts: the LightBDD then-step statuses, an integer
    ///     status passed to an assertion call, and an <c>HttpStatusCode</c> member or a
    ///     <c>StatusCodes</c> constant named there. A status mentioned anywhere else, such
    ///     as in setup, proves no refusal.
    /// </summary>
    /// <param name="stepStatuses">The HTTP statuses the test's steps state directly.</param>
    /// <param name="thenBodies">The syntax bodies of the test's then steps.</param>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <returns>The HTTP status codes asserted through then steps and assertion calls.</returns>
    private static List<int> AssertedStatuses(
        IReadOnlyList<int> stepStatuses,
        IReadOnlyList<SyntaxNode> thenBodies,
        IReadOnlyList<SyntaxNode> reached)
    {
        var asserted = new SortedSet<int>(stepStatuses);

        foreach (var body in thenBodies)
        {
            foreach (var access in body.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
            {
                if (StatusOf(access) is { } status)
                {
                    asserted.Add(status);
                }
            }
        }

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (!AssertsThrough(invocation))
                {
                    continue;
                }

                foreach (var token in invocation.ArgumentList.DescendantTokens())
                {
                    if (token.IsKind(SyntaxKind.NumericLiteralToken)
                        && token.Value is int status
                        && status is >= 400 and <= 599)
                    {
                        asserted.Add(status);
                    }
                }

                foreach (var access in invocation.ArgumentList.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
                {
                    if (StatusOf(access) is { } status)
                    {
                        asserted.Add(status);
                    }
                }
            }
        }

        return [.. asserted];
    }

    /// <summary>
    ///     The HTTP status a member access names: an <c>HttpStatusCode</c> member, or a
    ///     <c>StatusCodes.StatusXXX</c> constant. Null when the access names neither.
    /// </summary>
    /// <param name="access">The member access expression that may name an HttpStatusCode or StatusCodes constant.</param>
    /// <returns>The status code the member names, or null when it names neither form.</returns>
    private static int? StatusOf(MemberAccessExpressionSyntax access)
    {
        var receiver = access.Expression.ToString();

        if (receiver is "HttpStatusCode" || receiver.EndsWith(".HttpStatusCode", StringComparison.Ordinal))
        {
            if (Enum.TryParse<System.Net.HttpStatusCode>(access.Name.Identifier.ValueText, out var code)
                && (int)code is >= 100 and <= 599)
            {
                return (int)code;
            }

            return null;
        }

        if ((receiver is "StatusCodes" || receiver.EndsWith(".StatusCodes", StringComparison.Ordinal))
            && access.Name.Identifier.ValueText is { } name
            && name.StartsWith("Status", StringComparison.Ordinal)
            && name.Length >= "Status".Length + 3
            && int.TryParse(name.AsSpan("Status".Length, 3), out var status)
            && status is >= 100 and <= 599)
        {
            return status;
        }

        return null;
    }

    /// <summary>
    ///     The service types the test resolves from the host: the type arguments of
    ///     <c>GetRequiredService</c>, <c>GetService</c> and <c>GetKeyedService</c>, or the
    ///     <c>typeof</c> a non-generic <c>GetService</c> call carries.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <returns>The simple names of the service types the test resolves.</returns>
    private static HashSet<string> ResolvedServices(IReadOnlyList<SyntaxNode> reached)
    {
        var resolved = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                var (name, arguments) = invocation.Expression switch
                {
                    MemberAccessExpressionSyntax member => (member.Name.Identifier.ValueText, TypeArguments(member.Name)),
                    GenericNameSyntax generic => (generic.Identifier.ValueText, TypeArguments(generic)),
                    IdentifierNameSyntax plain => (plain.Identifier.ValueText, new List<TypeSyntax>()),
                    _ => ((string?)null, new List<TypeSyntax>()),
                };

                if (name is not ("GetRequiredService" or "GetService" or "GetKeyedService"))
                {
                    continue;
                }

                if (arguments is [var first, ..] && TypeName(first) is { Length: > 0 } service)
                {
                    resolved.Add(service);
                }
                else if (invocation.ArgumentList.Arguments is [var only, ..]
                    && only.Expression is TypeOfExpressionSyntax pinned
                    && TypeName(pinned.Type) is { Length: > 0 } carried)
                {
                    resolved.Add(carried);
                }
            }
        }

        return resolved;
    }

    /// <summary>
    ///     The static calls the test body makes: each <c>Type.Method</c> invocation on a
    ///     type-like receiver, so a call onto an aggregate type counts for the test.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <returns>One Type.Method entry per static call the test makes.</returns>
    private static HashSet<string> StaticCalls(IReadOnlyList<SyntaxNode> reached)
    {
        var calls = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (invocation.Expression is MemberAccessExpressionSyntax member
                    && ReceiverName(member.Expression) is { Length: > 0 } receiver
                    && char.IsUpper(receiver[0]))
                {
                    calls.Add($"{receiver}.{member.Name.Identifier.ValueText}");
                }
            }
        }

        return calls;
    }

    /// <summary>The rightmost name of a call receiver: the type for a static call.</summary>
    /// <param name="expression">The receiver expression whose rightmost name is wanted.</param>
    /// <returns>The rightmost name of the receiver, or null when the expression has no name.</returns>
    private static string? ReceiverName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        _ => null,
    };

    /// <summary>The type arguments a call name carries, or none when it carries no list.</summary>
    /// <param name="name">The call name that may carry a type argument list.</param>
    /// <returns>The type argument syntax nodes, or an empty list when the name carries none.</returns>
    private static List<TypeSyntax> TypeArguments(SimpleNameSyntax name) =>
        name is GenericNameSyntax generic
            ? [.. generic.TypeArgumentList.Arguments]
            : [];

    /// <summary>
    ///     Whether the test asserts anything: an assertion call in its own body or in
    ///     a helper declared in the same file. Assertion presence in other files, such
    ///     as inside a steps class, is the analyzer's check, not the reader's.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <returns>True when an assertion call is reached; otherwise false.</returns>
    private static bool HasAssertion(IReadOnlyList<SyntaxNode> reached) =>
        reached.Any(node => node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().Any(AssertsThrough));

    /// <summary>
    ///     Whether the call asserts: an <c>Assert</c> or <c>Should</c> call, a bare
    ///     <c>Expect</c> or <c>Verify</c> call, a call on an assert holder such as
    ///     <c>ClassicAssert</c>, or a call chained onto an assertion such as
    ///     <c>value.Should().Be(expected)</c>.
    /// </summary>
    /// <param name="invocation">The invocation to test for an assertion call.</param>
    /// <returns>True when the invocation asserts directly or chains onto an assertion; otherwise false.</returns>
    private static bool AssertsThrough(InvocationExpressionSyntax invocation)
    {
        if (IsAssertion(invocation))
        {
            return true;
        }

        return invocation.Expression is MemberAccessExpressionSyntax member
            && member.Expression is InvocationExpressionSyntax inner
            && AssertsThrough(inner);
    }

    /// <summary>Whether the invocation is an assertion entry point, by the name it calls.</summary>
    /// <param name="invocation">The invocation to test for an assertion entry point.</param>
    /// <returns>True when the invoked name is an assertion entry point; otherwise false.</returns>
    private static bool IsAssertion(InvocationExpressionSyntax invocation)
    {
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            _ => null,
        };

        if (name is not null
            && (name.StartsWith("Assert", StringComparison.Ordinal)
                || name.StartsWith("Should", StringComparison.Ordinal)
                || name is "Expect" or "Verify" or "Prove" or "CheckSatisfiability" or "RunAsync" or "DrainAsync"
                    or "DrainToSettledAsync" or "DeliverOneHopAsync" or "RequeueDeadLetterAsync" or "RaceAsync" or "TickAsync" or "That"))
        {
            return true;
        }

        return invocation.Expression is MemberAccessExpressionSyntax access
            && access.Expression is IdentifierNameSyntax receiver
            && (receiver.Identifier.ValueText is "Assert" or "Expect" or "SmtSolver" or "StateMachine" or "OutboxDriver" or "Verify"
                || receiver.Identifier.ValueText.EndsWith("Assert", StringComparison.Ordinal)
                || receiver.Identifier.ValueText.EndsWith("Assertions", StringComparison.Ordinal));
    }

    /// <summary>The constructed type's simple name, without arguments or qualification.</summary>
    /// <param name="type">The type syntax whose simple name is read.</param>
    /// <returns>The simple name text, without arguments or qualification.</returns>
    private static string TypeName(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        QualifiedNameSyntax qualified => TypeName(qualified.Right),
        NullableTypeSyntax nullable => TypeName(nullable.ElementType),
        ArrayTypeSyntax array => TypeName(array.ElementType),
        _ => "",
    };

    /// <summary>
    ///     The constructed type's dotted name, without arguments: a nested value keeps its
    ///     holder, so <c>new OrderLineFulfillmentType.Membership(...)</c> never reads as
    ///     constructing the <c>Membership</c> aggregate.
    /// </summary>
    /// <param name="type">The type syntax whose dotted name is read.</param>
    /// <returns>The dotted name text, keeping a nested type holder and dropping arguments.</returns>
    private static string QualifiedName(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        QualifiedNameSyntax qualified => $"{QualifiedName(qualified.Left)}.{QualifiedName(qualified.Right)}",
        NullableTypeSyntax nullable => QualifiedName(nullable.ElementType),
        ArrayTypeSyntax array => QualifiedName(array.ElementType),
        _ => "",
    };

    /// <summary>
    ///     The test's own body and the body of every method declared in the same file that it calls,
    ///     directly or through a member access, followed transitively.
    /// </summary>
    /// <param name="scope">The node whose own body and called helpers are collected.</param>
    /// <param name="declared">The methods declared in the same file, indexed by name.</param>
    /// <returns>The scope body together with the bodies of same-file methods it calls, followed transitively.</returns>
    private static List<SyntaxNode> ReachedInFile(SyntaxNode scope, Dictionary<string, List<MethodDeclarationSyntax>> declared)
    {
        var reached = new List<SyntaxNode> { scope };
        var seen = new HashSet<SyntaxNode> { scope };
        var pending = new Queue<SyntaxNode>([scope]);

        while (pending.Count > 0)
        {
            foreach (var invocation in pending.Dequeue().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = invocation.Expression switch
                {
                    IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                    MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
                    GenericNameSyntax generic => generic.Identifier.ValueText,
                    _ => null
                };

                if (name is null || !declared.TryGetValue(name, out var targets))
                {
                    continue;
                }

                foreach (var target in targets)
                {
                    var targetBody = (SyntaxNode?)target.Body ?? target.ExpressionBody;

                    if (targetBody is not null && seen.Add(targetBody))
                    {
                        reached.Add(targetBody);
                        pending.Enqueue(targetBody);
                    }
                }
            }
        }

        return reached;
    }

    /// <summary>
    ///     Records every scenario step a test body states: the delegates of a LightBDD Runner.RunScenario
    ///     or RunScenarioAsync call, whose parameters may be discarded and whose step methods may be
    ///     method groups or methods of the test class itself, and any other step lambda. A step phase
    ///     comes from the lambda parameter name, else the step method name, else the delegate position.
    /// </summary>
    /// <param name="body">The test method body to read.</param>
    /// <param name="containingType">The simple name of the type declaring the test method.</param>
    /// <param name="types">The member types of the containing type, by member name.</param>
    /// <param name="steps">The scenario steps collected so far, added to in place.</param>
    /// <param name="statuses">The asserted HTTP statuses collected so far, added to in place.</param>
    /// <param name="thenBodies">The syntax bodies of the test's then steps.</param>
    private static void CollectSteps(
        SyntaxNode body,
        string containingType,
        IReadOnlyDictionary<string, string> types,
        List<ScenarioStep> steps,
        List<int> statuses,
        List<SyntaxNode> thenBodies)
    {
        var handled = new HashSet<SyntaxNode>();

        foreach (var runner in body.DescendantNodes().OfType<InvocationExpressionSyntax>()
                     .Where(candidate => InvocationNameOf(candidate) is "RunScenario" or "RunScenarioAsync"))
        {
            var arguments = runner.ArgumentList.Arguments;

            for (var index = 0; index < arguments.Count; index++)
            {
                var phaseByPosition = index switch { 0 => "given", 1 => "when", _ => "then" };
                var expression = arguments[index].Expression;

                switch (expression)
                {
                    case SimpleLambdaExpressionSyntax simple:
                        handled.Add(simple);
                        AddStep(simple.Parameter.Identifier.ValueText, simple.Body, types, steps, statuses, thenBodies, containingType, phaseByPosition);
                        break;
                    case ParenthesizedLambdaExpressionSyntax parenthesized:
                        handled.Add(parenthesized);
                        var parameter = parenthesized.ParameterList.Parameters is [{ Identifier.ValueText: var named }] ? named : "";
                        AddStep(parameter, parenthesized.Body, types, steps, statuses, thenBodies, containingType, phaseByPosition);
                        break;
                    case IdentifierNameSyntax or MemberAccessExpressionSyntax:
                        AddMethodGroupStep(expression, phaseByPosition, "", containingType, types, steps, thenBodies);
                        break;
                }
            }
        }

        foreach (var lambda in body.DescendantNodes().OfType<SimpleLambdaExpressionSyntax>())
        {
            if (!handled.Contains(lambda))
            {
                AddStep(lambda.Parameter.Identifier.ValueText, lambda.Body, types, steps, statuses, thenBodies, containingType);
            }
        }

        foreach (var lambda in body.DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>())
        {
            if (handled.Contains(lambda))
            {
                continue;
            }

            var parameter = lambda.ParameterList.Parameters is [{ Identifier.ValueText: var named }] ? named : "";
            AddStep(parameter, lambda.Body, types, steps, statuses, thenBodies, containingType);
        }
    }

    /// <summary>The invocations a step lambda body runs: its single invocation, unwrapping await and parentheses, or each top-level statement invocation of a block body.</summary>
    /// <param name="lambdaBody">The step lambda body to read.</param>
    /// <returns>The step invocations in order.</returns>
    private static List<InvocationExpressionSyntax> StepInvocationsOf(CSharpSyntaxNode lambdaBody)
    {
        var unwrapped = UnwrappedBody(lambdaBody);

        if (unwrapped is InvocationExpressionSyntax invocation)
        {
            return [invocation];
        }

        if (unwrapped is BlockSyntax block)
        {
            var invocations = new List<InvocationExpressionSyntax>();

            foreach (var statement in block.Statements)
            {
                var expression = statement switch
                {
                    ExpressionStatementSyntax expressionStatement => UnwrappedBody(expressionStatement.Expression),
                    ReturnStatementSyntax returnStatement when returnStatement.Expression is not null => UnwrappedBody(returnStatement.Expression),
                    _ => null,
                };

                if (expression is InvocationExpressionSyntax called)
                {
                    invocations.Add(called);
                }
            }

            return invocations;
        }

        return [];
    }

    /// <summary>The expression a step body runs once await and parentheses are unwrapped.</summary>
    /// <param name="node">The syntax node to unwrap.</param>
    /// <returns>The unwrapped syntax node.</returns>
    private static CSharpSyntaxNode UnwrappedBody(CSharpSyntaxNode node)
    {
        var current = node;

        while (true)
        {
            switch (current)
            {
                case AwaitExpressionSyntax awaited:
                    current = awaited.Expression;
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    break;
                default:
                    return current;
            }
        }
    }

    /// <summary>The step phase a method group step runs in, and the step it records: the phase from its method name when it names one, else the phase it was passed.</summary>
    /// <param name="expression">The method group expression naming the step method.</param>
    /// <param name="phase">The phase the step was passed in, used when the method name names none.</param>
    /// <param name="lambdaParam">The step lambda parameter name the receiver may be, or an empty string.</param>
    /// <param name="containingType">The simple name of the type declaring the test method.</param>
    /// <param name="types">The member types of the containing type, by member name.</param>
    /// <param name="steps">The scenario steps collected so far, added to in place.</param>
    /// <param name="thenBodies">The syntax bodies of the test's then steps.</param>
    private static void AddMethodGroupStep(
        ExpressionSyntax expression,
        string phase,
        string lambdaParam,
        string containingType,
        IReadOnlyDictionary<string, string> types,
        List<ScenarioStep> steps,
        List<SyntaxNode> thenBodies)
    {
        string method;
        var receiver = "";
        string? receiverType = containingType.Length > 0 ? containingType : null;

        switch (expression)
        {
            case IdentifierNameSyntax identifier:
                method = identifier.Identifier.ValueText;
                break;
            case MemberAccessExpressionSyntax member:
                method = member.Name.Identifier.ValueText;

                if (member.Expression is IdentifierNameSyntax receiverName)
                {
                    receiver = receiverName.Identifier.ValueText;
                    receiverType = lambdaParam.Length > 0
                        && receiver == lambdaParam
                        && containingType.Length > 0
                            ? containingType
                            : types.GetValueOrDefault(receiver);
                }
                else if (member.Expression is ThisExpressionSyntax)
                {
                    receiver = "";
                    receiverType = containingType.Length > 0 ? containingType : null;
                }
                else if (member.Expression is InvocationExpressionSyntax { Expression: GenericNameSyntax { TypeArgumentList.Arguments: [var stepsType] } })
                {
                    receiver = "";
                    receiverType = stepsType.ToString();
                }
                else if (member.Expression is ObjectCreationExpressionSyntax created)
                {
                    receiver = "";
                    receiverType = created.Type.ToString();
                }

                break;
            default:
                return;
        }

        var resolved = PhaseOfMethodName(method) ?? (phase is "given" or "when" or "then" ? phase : null);

        if (resolved is null)
        {
            return;
        }

        steps.Add(new ScenarioStep(resolved, receiver, receiverType, method));

        if (resolved == "then")
        {
            thenBodies.Add(expression);
        }
    }

    /// <summary>The step phase a step invocation runs in: the lambda parameter phase when it names one, else the phase its method name names, else the delegate position phase.</summary>
    /// <param name="parameterPhase">The step lambda parameter name, such as given, when, then or a discarded parameter.</param>
    /// <param name="methodName">The name of the step method the invocation calls.</param>
    /// <param name="phaseFallback">The delegate position phase of a Runner scenario argument, or null outside one.</param>
    /// <returns>The step phase, or null when neither name nor position states one.</returns>
    private static string? PhaseOfStep(string parameterPhase, string methodName, string? phaseFallback)
    {
        if (parameterPhase is "given" or "when" or "then")
        {
            return parameterPhase;
        }

        return PhaseOfMethodName(methodName) ?? phaseFallback;
    }

    /// <summary>The step phase a step method name states by its Given, When or Then head, or null when it states none.</summary>
    /// <param name="methodName">The step method name.</param>
    /// <returns>The step phase, or null.</returns>
    private static string? PhaseOfMethodName(string methodName) => methodName switch
    {
        _ when methodName.StartsWith("Given", StringComparison.Ordinal) => "given",
        _ when methodName.StartsWith("When", StringComparison.Ordinal) => "when",
        _ when methodName.StartsWith("Then", StringComparison.Ordinal) => "then",
        _ => null,
    };

    /// <summary>
    ///     Records the step a step lambda invokes, and for a then step also records its body and any HTTP
    ///     status it states.
    /// </summary>
    /// <param name="phase">The step lambda parameter name: given, when or then, or any other parameter a Runner delegate discards.</param>
    /// <param name="lambdaBody">The body of the step lambda, holding the step invocation.</param>
    /// <param name="types">The member types of the containing type, by member name.</param>
    /// <param name="steps">The scenario steps collected so far, added to in place.</param>
    /// <param name="statuses">The asserted HTTP statuses collected so far, added to in place.</param>
    /// <param name="thenBodies">The syntax bodies of the test's then steps.</param>
    /// <param name="containingType">The simple name of the type declaring the test method.</param>
    /// <param name="phaseFallback">The delegate position phase of a Runner scenario argument, or null outside one.</param>
    private static void AddStep(
        string phase,
        CSharpSyntaxNode lambdaBody,
        IReadOnlyDictionary<string, string> types,
        List<ScenarioStep> steps,
        List<int> statuses,
        List<SyntaxNode> thenBodies,
        string containingType = "",
        string? phaseFallback = null)
    {
        var invocations = StepInvocationsOf(lambdaBody);

        foreach (var invocation in invocations)
        {
            var resolved = PhaseOfStep(phase, InvocationNameOf(invocation) ?? "", phaseFallback);

            if (resolved is null)
            {
                continue;
            }

            steps.Add(ReadStep(resolved, invocation, types, containingType, phase));

            if (resolved == "then")
            {
                thenBodies.Add(lambdaBody is BlockSyntax ? invocation : lambdaBody);

                foreach (var argument in invocation.ArgumentList.Arguments)
                {
                    if (argument.Expression is LiteralExpressionSyntax literal
                        && literal.Token.Value is int status
                        && status is >= 400 and <= 599)
                    {
                        statuses.Add(status);
                    }
                }
            }
        }

        if (invocations.Count == 0
            && UnwrappedBody(lambdaBody) is ExpressionSyntax groupTarget
            && groupTarget is IdentifierNameSyntax or MemberAccessExpressionSyntax
            && PhaseOfStep(phase, "", phaseFallback) is { } groupPhase)
        {
            AddMethodGroupStep(groupTarget, groupPhase, phase, containingType, types, steps, thenBodies);
        }
    }

    /// <summary>The scenario step for an invocation, with its string literal arguments.</summary>
    /// <param name="phase">The step phase: given, when, or then.</param>
    /// <param name="invocation">The invocation expression to inspect.</param>
    /// <param name="types">The member types of the containing type, by member name.</param>
    /// <param name="containingType">The simple name of the type declaring the test method.</param>
    /// <param name="lambdaParam">The step lambda parameter name the receiver may be, or an empty string.</param>
    /// <returns>The step together with its string literal arguments.</returns>
    private static ScenarioStep ReadStep(
        string phase,
        InvocationExpressionSyntax invocation,
        IReadOnlyDictionary<string, string> types,
        string containingType = "",
        string lambdaParam = "") =>
        StepOf(phase, invocation, types, containingType, lambdaParam) with
        {
            Arguments = [.. invocation.ArgumentList.Arguments
                .Select(argument => argument.Expression)
                .OfType<LiteralExpressionSyntax>()
                .Where(literal => literal.IsKind(SyntaxKind.StringLiteralExpression))
                .Select(literal => literal.Token.ValueText)],
        };

    /// <summary>The scenario step for an invocation: its phase, steps class, member type, and method name.</summary>
    /// <param name="phase">The step phase: given, when, or then.</param>
    /// <param name="invocation">The invocation expression to inspect.</param>
    /// <param name="types">The member types of the containing type, by member name.</param>
    /// <param name="containingType">The simple name of the type declaring the test method.</param>
    /// <param name="lambdaParam">The step lambda parameter name the receiver may be, or an empty string.</param>
    /// <returns>The step naming its steps class, member type, and method.</returns>
    private static ScenarioStep StepOf(
        string phase,
        InvocationExpressionSyntax invocation,
        IReadOnlyDictionary<string, string> types,
        string containingType = "",
        string lambdaParam = "")
    {
        if (invocation.Expression is MemberAccessExpressionSyntax member)
        {
            if (member.Expression is IdentifierNameSyntax receiver)
            {
                var receiverType = lambdaParam.Length > 0
                    && receiver.Identifier.ValueText == lambdaParam
                    && containingType.Length > 0
                        ? containingType
                        : types.GetValueOrDefault(receiver.Identifier.ValueText);

                return new ScenarioStep(
                    phase,
                    receiver.Identifier.ValueText,
                    receiverType,
                    member.Name.Identifier.ValueText);
            }

            if (member.Expression is ThisExpressionSyntax)
            {
                return new ScenarioStep(
                    phase,
                    "",
                    containingType.Length > 0 ? containingType : null,
                    member.Name.Identifier.ValueText);
            }

            // A scenario may fetch its steps inline, as Steps<ListLoansSteps>().ListTheLoans(), so the type
            // argument names the steps class.
            if (member.Expression is InvocationExpressionSyntax { Expression: GenericNameSyntax { TypeArgumentList.Arguments: [var stepsType] } })
            {
                return new ScenarioStep(
                    phase,
                    "",
                    stepsType.ToString(),
                    member.Name.Identifier.ValueText);
            }

            if (member.Expression is ObjectCreationExpressionSyntax created)
            {
                return new ScenarioStep(
                    phase,
                    "",
                    created.Type.ToString(),
                    member.Name.Identifier.ValueText);
            }
        }

        return new ScenarioStep(phase, "", containingType.Length > 0 ? containingType : null, CalledName(invocation) ?? "");
    }

    /// <summary>
    ///     The request paths a test names: string literals beginning with a slash, in the method, in a helper
    ///     of the same file it calls, or in its class's constants, with each interpolation hole read as one
    ///     path parameter.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <param name="containing">The containing type whose constants are read, or null when there is none.</param>
    /// <returns>The request paths, with each interpolation hole written as one path parameter.</returns>
    private static List<string> RoutesIn(IReadOnlyList<SyntaxNode> reached, TypeDeclarationSyntax? containing)
    {
        var routes = new SortedSet<string>(StringComparer.Ordinal);
        var nodes = reached.SelectMany(node => node.DescendantNodesAndSelf()).ToList();

        if (containing is not null)
        {
            nodes.AddRange(containing.Members.OfType<FieldDeclarationSyntax>().SelectMany(field => field.DescendantNodes()));
        }

        foreach (var node in nodes)
        {
            var text = node switch
            {
                LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => literal.Token.ValueText,
                InterpolatedStringExpressionSyntax interpolated => string.Concat(interpolated.Contents.Select(part =>
                    part is InterpolatedStringTextSyntax piece ? piece.TextToken.ValueText : "{}")),
                _ => null,
            };

            if (text is not null && text.StartsWith('/') && text.Length > 1 && !text.Contains(' '))
            {
                routes.Add(text.Split('?')[0]);
            }
        }

        return [.. routes];
    }

    /// <summary>
    ///     The probe table of a steps class: a static dictionary field whose entries map a string key to a
    ///     value naming a request route, such as <c>["product"] = new Request(HttpMethod.Get, "/api/products/{}")</c>.
    ///     A probe step looks its argument up in the table and requests that route, so the key a scenario
    ///     passes names the endpoint it reaches.
    /// </summary>
    /// <param name="type">The steps class declaration whose fields are read.</param>
    /// <returns>The probe entries by key; empty when the class declares no probe table.</returns>
    private static Dictionary<string, string> ProbeTable(ClassDeclarationSyntax type)
    {
        var table = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var field in type.Members.OfType<FieldDeclarationSyntax>())
        {
            if (!field.Modifiers.Any(SyntaxKind.StaticKeyword))
            {
                continue;
            }

            foreach (var initializer in field.DescendantNodes().OfType<InitializerExpressionSyntax>())
            {
                foreach (var entry in initializer.Expressions)
                {
                    var (key, value) = entry switch
                    {
                        AssignmentExpressionSyntax
                        {
                            Left: ImplicitElementAccessSyntax { ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax literal }] },
                        } assignment when literal.IsKind(SyntaxKind.StringLiteralExpression) => (literal.Token.ValueText, (SyntaxNode)assignment.Right),
                        InitializerExpressionSyntax { Expressions: [LiteralExpressionSyntax literal, var rest, ..] }
                            when literal.IsKind(SyntaxKind.StringLiteralExpression) => (literal.Token.ValueText, rest),
                        _ => ((string?)null, (SyntaxNode?)null),
                    };

                    if (key is null || value is null)
                    {
                        continue;
                    }

                    var route = value.DescendantNodesAndSelf()
                        .OfType<LiteralExpressionSyntax>()
                        .Where(literal => literal.IsKind(SyntaxKind.StringLiteralExpression))
                        .Select(literal => literal.Token.ValueText)
                        .FirstOrDefault(text => text.StartsWith('/') && text.Length > 1 && !text.Contains(' '));

                    if (route is not null)
                    {
                        table.TryAdd(key, route.Split('?')[0]);
                    }
                }
            }
        }

        return table;
    }

    /// <summary>The declared type text of every property and field of the containing type, by member name.</summary>
    /// <param name="containing">The type declaration whose properties and fields are mapped.</param>
    /// <returns>The member names by their declared type text.</returns>
    private static Dictionary<string, string> MemberTypes(TypeDeclarationSyntax containing)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var property in containing.Members.OfType<PropertyDeclarationSyntax>())
        {
            types.TryAdd(property.Identifier.ValueText, property.Type.ToString());
        }

        foreach (var field in containing.Members.OfType<FieldDeclarationSyntax>())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                types.TryAdd(variable.Identifier.ValueText, field.Declaration.Type.ToString());
            }
        }

        return types;
    }

    /// <summary>The declared field and property types of a containing type and its inherited base-class chain across the test roots.</summary>
    /// <param name="containing">The type declaring the test method.</param>
    /// <param name="basesByClass">Direct base type names indexed by simple class name across the test roots.</param>
    /// <param name="memberTypesByClass">Declared field and property types indexed by simple class name across the test roots.</param>
    /// <returns>The member types by member name.</returns>
    private static Dictionary<string, string> MemberTypesWithBases(
        TypeDeclarationSyntax containing,
        Dictionary<string, List<string>> basesByClass,
        Dictionary<string, Dictionary<string, string>> memberTypesByClass)
    {
        var types = MemberTypes(containing);
        var typeName = containing.Identifier.ValueText;

        if (!basesByClass.TryGetValue(typeName, out var directBases) || directBases.Count == 0)
        {
            return types;
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { typeName };
        var queue = new Queue<string>(directBases);

        while (queue.Count > 0 && visited.Count < 16)
        {
            var current = queue.Dequeue();

            if (!visited.Add(current))
            {
                continue;
            }

            if (memberTypesByClass.TryGetValue(current, out var inheritedTypes))
            {
                foreach (var pair in inheritedTypes)
                {
                    types.TryAdd(pair.Key, pair.Value);
                }
            }

            if (basesByClass.TryGetValue(current, out var nextBases))
            {
                foreach (var next in nextBases)
                {
                    queue.Enqueue(next);
                }
            }
        }

        return types;
    }

    /// <summary>
    ///     The refusal codes appearing inside negated assertions, such as <c>Assert.NotEqual</c> with a
    ///     refusal code, so proof confirmation never mistakes a negated refusal check for proving it.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <returns>The refusal codes named inside negated assertion arguments.</returns>
    private static HashSet<string> NegatedCodesIn(IReadOnlyList<SyntaxNode> reached)
    {
        var negated = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (!IsNegatedAssertion(invocation))
                {
                    continue;
                }

                foreach (var token in invocation.ArgumentList.DescendantTokens())
                {
                    AddCodes(token, negated);
                }

                AddMemberCodes(invocation.ArgumentList, negated);
            }
        }

        return negated.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Whether the invocation is a negated assertion such as <c>IsNotEqualTo</c> or <c>DoesNotContain</c>.</summary>
    /// <param name="invocation">The invocation to test for a negated assertion.</param>
    /// <returns>True when the invocation negates an expected value; otherwise false.</returns>
    private static bool IsNegatedAssertion(InvocationExpressionSyntax invocation) =>
        InvocationNameOf(invocation) is "IsNotEqualTo" or "IsNotSameAs" or "DoesNotContain"
            or "NotEqual" or "NotBe" or "NotBeEquivalentTo" or "ShouldNotBe" or "NotContain"
        && AssertsThrough(invocation);

    /// <summary>The argument spans of every negated assertion under a node, so their codes stay out of asserted codes.</summary>
    /// <param name="node">The syntax node whose negated assertions are located.</param>
    /// <returns>The argument list spans of the negated assertions under the node.</returns>
    private static List<Microsoft.CodeAnalysis.Text.TextSpan> NegatedArgumentSpans(SyntaxNode node) =>
        [.. node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
            .Where(IsNegatedAssertion)
            .Select(invocation => invocation.ArgumentList.Span)];

    /// <summary>The names of every invocation the test reaches, direct or through a helper.</summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <returns>The distinct invoked method names in the reached syntax.</returns>
    private static HashSet<string> InvocationNamesIn(IReadOnlyList<SyntaxNode> reached)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (InvocationNameOf(invocation) is { } name)
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    /// <summary>The name an invocation calls, or null when its expression names none.</summary>
    /// <param name="invocation">The invocation whose called name is wanted.</param>
    /// <returns>The called method name, or null when the invocation names none.</returns>
    private static string? InvocationNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => null,
    };

    /// <summary>
    ///     Whether the test makes a non-trivial assertion and a non-status assertion. An assertion inside a
    ///     same-file or base-class helper counts through its own inner calls; an empty helper named
    ///     <c>Assert*</c> and a literal tautology such as <c>Assert.True(true)</c> count for neither.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <param name="declared">The declared methods indexed by name, including inherited methods.</param>
    /// <returns>True for each fact when a qualifying assertion exists; otherwise false.</returns>
    private static (bool HasNonTrivialAssertion, bool HasNonStatusAssertion) AssertionFacts(
        IReadOnlyList<SyntaxNode> reached,
        Dictionary<string, List<MethodDeclarationSyntax>> declared)
    {
        var localFunctions = new Dictionary<string, List<LocalFunctionStatementSyntax>>(StringComparer.Ordinal);

        foreach (var node in reached)
        {
            foreach (var local in node.DescendantNodesAndSelf().OfType<LocalFunctionStatementSyntax>())
            {
                if (!localFunctions.TryGetValue(local.Identifier.ValueText, out var locals))
                {
                    locals = [];
                    localFunctions[local.Identifier.ValueText] = locals;
                }

                locals.Add(local);
            }
        }

        var hasNonTrivialAssertion = false;
        var hasNonStatusAssertion = false;

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (hasNonTrivialAssertion && hasNonStatusAssertion)
                {
                    return (true, true);
                }

                if (!AssertsThrough(invocation)
                    || IsBareExpectThat(invocation)
                    || IsAssertionChainInner(invocation)
                    || IsDeclaredHelperInvocation(invocation, declared, localFunctions)
                    || IsTautologicalAssertion(invocation))
                {
                    continue;
                }

                hasNonTrivialAssertion = true;

                if (!IsStatusOnlyAssertion(invocation))
                {
                    hasNonStatusAssertion = true;
                }
            }
        }

        return (hasNonTrivialAssertion, hasNonStatusAssertion);
    }

    /// <summary>Whether the invocation calls a helper declared in the same file, a base class, or as a local function.</summary>
    /// <param name="invocation">The invocation to test for a declared helper call.</param>
    /// <param name="declared">The declared methods indexed by name, including inherited methods.</param>
    /// <param name="localFunctions">The local functions in the reached syntax, indexed by name.</param>
    /// <returns>True when the invocation calls a declared helper; otherwise false.</returns>
    private static bool IsDeclaredHelperInvocation(
        InvocationExpressionSyntax invocation,
        Dictionary<string, List<MethodDeclarationSyntax>> declared,
        Dictionary<string, List<LocalFunctionStatementSyntax>> localFunctions)
    {
        var name = InvocationNameOf(invocation);

        if (name is null)
        {
            return false;
        }

        if (invocation.Expression is MemberAccessExpressionSyntax member
            && member.Expression is IdentifierNameSyntax receiver
            && (string.Equals(receiver.Identifier.ValueText, "Assert", StringComparison.Ordinal)
                || receiver.Identifier.ValueText.EndsWith("Assert", StringComparison.Ordinal)))
        {
            return false;
        }

        return localFunctions.ContainsKey(name) || declared.ContainsKey(name);
    }

    /// <summary>Whether the invocation is the inner assertion of a chain such as <c>value.Should().Be(expected)</c>.</summary>
    /// <param name="invocation">The invocation to test for an assertion chain inner position.</param>
    /// <returns>True when another assertion invocation chains onto this one; otherwise false.</returns>
    private static bool IsAssertionChainInner(InvocationExpressionSyntax invocation) =>
        invocation.Parent is MemberAccessExpressionSyntax access
        && access.Expression == invocation
        && access.Parent is InvocationExpressionSyntax outer
        && AssertsThrough(outer);

    /// <summary>Whether the invocation is a bare <c>Expect.That(...)</c> or <c>all.That(...)</c> without a chained matcher.</summary>
    /// <param name="invocation">The invocation to check.</param>
    /// <returns>True when the call is <c>That</c> with no outer assertion chained onto it.</returns>
    private static bool IsBareExpectThat(InvocationExpressionSyntax invocation) =>
        string.Equals(InvocationNameOf(invocation), "That", StringComparison.Ordinal)
        && !IsAssertionChainInner(invocation);

    /// <summary>
    ///     Whether the assertion is a literal tautology: <c>Expect.That(true).IsTrue()</c>,
    ///     <c>Expect.That(false).IsFalse()</c>, <c>Expect.That(1).IsEqualTo(1)</c>, or identical
    ///     legacy constant checks.
    /// </summary>
    /// <param name="invocation">The assertion invocation to test for a literal tautology.</param>
    /// <returns>True when the assertion compares a literal with itself; otherwise false.</returns>
    private static bool IsTautologicalAssertion(InvocationExpressionSyntax invocation)
    {
        var name = InvocationNameOf(invocation);
        var arguments = invocation.ArgumentList.Arguments;

        if (name == "IsTrue" && ChainedSubject(invocation) is { } expectTrue && IsBoolLiteral(expectTrue, true))
        {
            return true;
        }

        if (name == "IsFalse" && ChainedSubject(invocation) is { } expectFalse && IsBoolLiteral(expectFalse, false))
        {
            return true;
        }

        if (name is "IsEqualTo" or "IsAtLeast" or "IsAtMost"
            && ChainedSubject(invocation) is { } expectSubject
            && arguments.Count > 0
            && IsIdenticalLiteral(expectSubject, arguments[0].Expression))
        {
            return true;
        }

        if (name == "True" && arguments.Count > 0 && IsBoolLiteral(arguments[0].Expression, true))
        {
            return true;
        }

        if (name == "False" && arguments.Count > 0 && IsBoolLiteral(arguments[0].Expression, false))
        {
            return true;
        }

        if (name == "Equal" && arguments.Count >= 2 && IsIdenticalLiteral(arguments[0].Expression, arguments[1].Expression))
        {
            return true;
        }

        if (name == "Be" && ChainedSubject(invocation) is { } beSubject && arguments.Count > 0 && IsIdenticalLiteral(beSubject, arguments[0].Expression))
        {
            return true;
        }

        if (name == "BeTrue" && ChainedSubject(invocation) is { } trueSubject && IsBoolLiteral(trueSubject, true))
        {
            return true;
        }

        return name == "BeFalse" && ChainedSubject(invocation) is { } falseSubject && IsBoolLiteral(falseSubject, false);
    }

    /// <summary>Whether the expression is the given boolean literal, through parentheses.</summary>
    /// <param name="expression">The expression to test for the boolean literal.</param>
    /// <param name="expected">True to test for <c>true</c>; false to test for <c>false</c>.</param>
    /// <returns>True when the expression is that boolean literal; otherwise false.</returns>
    private static bool IsBoolLiteral(ExpressionSyntax expression, bool expected) =>
        Unwrapped(expression) is LiteralExpressionSyntax literal
        && literal.IsKind(expected ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression);

    /// <summary>Whether two expressions are the same literal token, through parentheses.</summary>
    /// <param name="left">The first expression to compare.</param>
    /// <param name="right">The second expression to compare.</param>
    /// <returns>True when both expressions are identical literals; otherwise false.</returns>
    private static bool IsIdenticalLiteral(ExpressionSyntax left, ExpressionSyntax right) =>
        Unwrapped(left) is LiteralExpressionSyntax leftLiteral
        && Unwrapped(right) is LiteralExpressionSyntax rightLiteral
        && leftLiteral.Token.IsKind(rightLiteral.Token.Kind())
        && string.Equals(leftLiteral.Token.ValueText, rightLiteral.Token.ValueText, StringComparison.Ordinal);

    /// <summary>The subject expression of a chained assertion such as <c>Expect.That(value)</c> or <c>value.Should()</c>, or null.</summary>
    /// <param name="invocation">The outer assertion invocation of the chain.</param>
    /// <returns>The chained subject expression, or null when the invocation chains onto no assertion.</returns>
    private static ExpressionSyntax? ChainedSubject(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member
            || member.Expression is not InvocationExpressionSyntax inner
            || !IsAssertion(inner))
        {
            return null;
        }

        if (string.Equals(InvocationNameOf(inner), "That", StringComparison.Ordinal)
            && inner.ArgumentList.Arguments.Count >= 1)
        {
            return inner.ArgumentList.Arguments[0].Expression;
        }

        return inner.Expression is MemberAccessExpressionSyntax innerMember
            ? innerMember.Expression
            : null;
    }

    /// <summary>
    ///     Whether the assertion inspects only an HTTP status: every value it reads names
    ///     <c>StatusCode</c>, <c>HttpStatusCode</c>, or <c>StatusCodes</c>, or is a literal beside one.
    /// </summary>
    /// <param name="invocation">The assertion invocation to test for status-only inspection.</param>
    /// <returns>True when the assertion reads a status and nothing else; otherwise false.</returns>
    private static bool IsStatusOnlyAssertion(InvocationExpressionSyntax invocation)
    {
        var inspected = new List<ExpressionSyntax>();

        if (ChainedSubject(invocation) is { } subject)
        {
            inspected.Add(subject);
        }

        inspected.AddRange(invocation.ArgumentList.Arguments.Select(argument => argument.Expression));

        if (inspected.Count == 0)
        {
            return false;
        }

        var referencesStatus = inspected.Any(expression => expression.DescendantNodesAndSelf()
            .OfType<IdentifierNameSyntax>()
            .Any(identifier => IsStatusTokenName(identifier.Identifier.ValueText)));

        return referencesStatus && inspected.All(ExpressionIsStatusOnly);
    }

    /// <summary>Whether the expression reads only an HTTP status or a literal beside one.</summary>
    /// <param name="expression">The expression to test for status-only reading.</param>
    /// <returns>True when the expression names only a status value or a literal; otherwise false.</returns>
    private static bool ExpressionIsStatusOnly(ExpressionSyntax expression) => Unwrapped(expression) switch
    {
        LiteralExpressionSyntax => true,
        IdentifierNameSyntax identifier => IsStatusTokenName(identifier.Identifier.ValueText),
        MemberAccessExpressionSyntax member => IsStatusTokenName(member.Name.Identifier.ValueText)
            || (ExpressionIsStatusOnly(member.Expression) && IsTypeLikeChain(member.Expression)),
        InvocationExpressionSyntax invocation => StatusOnlyInvocation(invocation),
        BinaryExpressionSyntax binary => ExpressionIsStatusOnly(binary.Left) && ExpressionIsStatusOnly(binary.Right),
        PrefixUnaryExpressionSyntax prefix => ExpressionIsStatusOnly(prefix.Operand),
        PostfixUnaryExpressionSyntax postfix => ExpressionIsStatusOnly(postfix.Operand),
        TupleExpressionSyntax tuple => tuple.Arguments.All(argument => ExpressionIsStatusOnly(argument.Expression)),
        _ => false,
    };

    /// <summary>Whether the invocation reads only a status, as a call on a status value or a conversion of one.</summary>
    /// <param name="invocation">The invocation expression to test for status-only reading.</param>
    /// <returns>True when the invocation receiver or every argument reads only a status; otherwise false.</returns>
    private static bool StatusOnlyInvocation(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        if (ExpressionIsStatusOnly(member.Expression))
        {
            return true;
        }

        return IsTypeLikeChain(member.Expression)
            && invocation.ArgumentList.Arguments.Count > 0
            && invocation.ArgumentList.Arguments.All(argument => ExpressionIsStatusOnly(argument.Expression));
    }

    /// <summary>Whether the expression is a plain dotted name chain with no call.</summary>
    /// <param name="expression">The expression to test for a name chain.</param>
    /// <returns>True when the expression is an identifier or a member access chain; otherwise false.</returns>
    private static bool IsTypeLikeChain(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax => true,
        MemberAccessExpressionSyntax member => IsTypeLikeChain(member.Expression),
        _ => false,
    };

    /// <summary>Whether the name reads as an HTTP status name.</summary>
    /// <param name="name">The identifier name to test.</param>
    /// <returns>True when the name is or contains a status code token; otherwise false.</returns>
    private static bool IsStatusTokenName(string name) =>
        string.Equals(name, "StatusCodes", StringComparison.OrdinalIgnoreCase)
        || name.Contains("StatusCode", StringComparison.OrdinalIgnoreCase);

    /// <summary>The expression inside any parentheses and casts around it.</summary>
    /// <param name="expression">The expression to unwrap.</param>
    /// <returns>The innermost expression inside parentheses and casts.</returns>
    private static ExpressionSyntax Unwrapped(ExpressionSyntax expression) => expression switch
    {
        ParenthesizedExpressionSyntax parenthesized => Unwrapped(parenthesized.Expression),
        CastExpressionSyntax cast => Unwrapped(cast.Expression),
        PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression) => Unwrapped(postfix.Operand),
        _ => expression,
    };

    /// <summary>
    ///     The message types actually passed to a mediator or harness send or query invocation: created
    ///     inside an argument, pinned with <c>typeof</c> inside an argument, carried as a type argument,
    ///     or held by a variable passed as the argument. A bare <c>typeof</c> and an unused creation
    ///     outside such a call dispatch nothing.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <param name="declared">Methods declared in the same file, used to resolve factory helpers returning commands or queries.</param>
    /// <returns>The dotted names of the types passed to send or query invocations.</returns>
    private static HashSet<string> DispatchedTypesIn(
        IReadOnlyList<SyntaxNode> reached,
        Dictionary<string, List<MethodDeclarationSyntax>> declared)
    {
        var dispatched = new HashSet<string>(StringComparer.Ordinal);

        void CollectReturnTypes(string helperName)
        {
            if (!declared.TryGetValue(helperName, out var helpers))
            {
                return;
            }

            foreach (var helper in helpers)
            {
                if (QualifiedName(helper.ReturnType) is { Length: > 0 } returnType)
                {
                    dispatched.Add(returnType);
                }

                foreach (var creation in helper.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
                {
                    if (QualifiedName(creation.Type) is { Length: > 0 } built)
                    {
                        dispatched.Add(built);
                    }
                }
            }
        }

        foreach (var node in reached)
        {
            var variables = CreatedTypeVariables(node, declared);

            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                var name = InvocationNameOf(invocation);

                if (name is null || !SendQueryInvocationNames.Contains(name))
                {
                    continue;
                }

                var typeArguments = invocation.Expression switch
                {
                    MemberAccessExpressionSyntax member => TypeArguments(member.Name),
                    GenericNameSyntax generic => TypeArguments(generic),
                    _ => new List<TypeSyntax>(),
                };

                foreach (var typeArgument in typeArguments)
                {
                    if (QualifiedName(typeArgument) is { Length: > 0 } carried)
                    {
                        dispatched.Add(carried);
                    }
                }

                foreach (var argument in invocation.ArgumentList.Arguments)
                {
                    foreach (var creation in argument.Expression.DescendantNodesAndSelf().OfType<ObjectCreationExpressionSyntax>())
                    {
                        if (QualifiedName(creation.Type) is { Length: > 0 } built)
                        {
                            dispatched.Add(built);
                        }
                    }

                    foreach (var pinned in argument.Expression.DescendantNodesAndSelf().OfType<TypeOfExpressionSyntax>())
                    {
                        if (QualifiedName(pinned.Type) is { Length: > 0 } built)
                        {
                            dispatched.Add(built);
                        }
                    }

                    var argExpr = Unwrapped(argument.Expression);
                    if (argExpr is IdentifierNameSyntax identifier
                        && variables.TryGetValue(identifier.Identifier.ValueText, out var held))
                    {
                        dispatched.Add(held);
                    }
                    else if (argExpr is InvocationExpressionSyntax argCall
                        && InvocationNameOf(argCall) is { Length: > 0 } factoryName)
                    {
                        CollectReturnTypes(factoryName);
                    }
                    else if (argExpr is WithExpressionSyntax withExpr)
                    {
                        var withTarget = Unwrapped(withExpr.Expression);
                        if (withTarget is IdentifierNameSyntax withId
                            && variables.TryGetValue(withId.Identifier.ValueText, out var withHeld))
                        {
                            dispatched.Add(withHeld);
                        }
                        else if (withTarget is InvocationExpressionSyntax withCall
                            && InvocationNameOf(withCall) is { Length: > 0 } withFactory)
                        {
                            CollectReturnTypes(withFactory);
                        }
                    }
                }
            }
        }

        return dispatched;
    }

    /// <summary>The message type each variable in a node is created with, by variable name.</summary>
    /// <param name="node">The syntax node whose variable creations are read.</param>
    /// <param name="declared">Declared methods in the file and its base classes, indexed by name.</param>
    /// <returns>The created type name by variable name, from declarations and assignments in the node.</returns>
    private static Dictionary<string, string> CreatedTypeVariables(
        SyntaxNode node,
        Dictionary<string, List<MethodDeclarationSyntax>> declared)
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);

        string HelperReturnType(string helperName)
        {
            if (declared.TryGetValue(helperName, out var helpers))
            {
                foreach (var helper in helpers)
                {
                    if (QualifiedName(helper.ReturnType) is { Length: > 0 } returnType)
                    {
                        return returnType;
                    }
                }
            }

            return "";
        }

        void Hold(string name, ExpressionSyntax? value, TypeSyntax? declaredType)
        {
            var held = value switch
            {
                ObjectCreationExpressionSyntax creation => QualifiedName(creation.Type),
                ImplicitObjectCreationExpressionSyntax when declaredType is not null => QualifiedName(declaredType),
                InvocationExpressionSyntax call when InvocationNameOf(call) is { Length: > 0 } factory => HelperReturnType(factory),
                WithExpressionSyntax { Expression: IdentifierNameSyntax id } when variables.TryGetValue(id.Identifier.ValueText, out var existing) => existing,
                WithExpressionSyntax { Expression: InvocationExpressionSyntax call } when InvocationNameOf(call) is { Length: > 0 } factory => HelperReturnType(factory),
                _ when declaredType is not null && !declaredType.IsVar => QualifiedName(declaredType),
                _ => "",
            };

            if (held.Length > 0 && held != "var")
            {
                variables[name] = held;
            }
        }

        foreach (var declarator in node.DescendantNodesAndSelf().OfType<VariableDeclaratorSyntax>())
        {
            var declaredType = (declarator.Parent as VariableDeclarationSyntax)?.Type;
            Hold(declarator.Identifier.ValueText, declarator.Initializer?.Value, declaredType);
        }

        foreach (var assignment in node.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.Left is IdentifierNameSyntax identifier)
            {
                Hold(identifier.Identifier.ValueText, assignment.Right, null);
            }
        }

        return variables;
    }

    /// <summary>
    ///     The routes actually passed to an HTTP client or driver request invocation, or to an
    ///     <c>HttpRequestMessage</c> creation: string literals and interpolated paths in the arguments,
    ///     and route constants the arguments name. An unused route constant requests nothing.
    /// </summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <param name="containing">The containing type whose route constants are read, or null when there is none.</param>
    /// <returns>The requested routes, with each interpolation hole written as one path parameter.</returns>
    private static List<string> RequestedRoutesIn(IReadOnlyList<SyntaxNode> reached, TypeDeclarationSyntax? containing)
    {
        var routes = new SortedSet<string>(StringComparer.Ordinal);
        var stringVariables = StringVariableRoutes(reached, containing);

        foreach (var node in reached)
        {
            foreach (var invocation in node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                var name = InvocationNameOf(invocation);

                if (name is null || !HttpRequestInvocationNames.Contains(name))
                {
                    continue;
                }

                foreach (var argument in invocation.ArgumentList.Arguments)
                {
                    AddRoutesFromExpression(argument.Expression, stringVariables, routes);
                }
            }

            foreach (var creation in node.DescendantNodesAndSelf().OfType<ObjectCreationExpressionSyntax>())
            {
                if (!string.Equals(TypeName(creation.Type), "HttpRequestMessage", StringComparison.Ordinal)
                    || creation.ArgumentList is null)
                {
                    continue;
                }

                foreach (var argument in creation.ArgumentList.Arguments)
                {
                    AddRoutesFromExpression(argument.Expression, stringVariables, routes);
                }
            }
        }

        return [.. routes];
    }

    /// <summary>The route text each string variable in the reached syntax and the containing type holds, by name.</summary>
    /// <param name="reached">The syntax nodes the test reaches in its own file, including helpers it calls.</param>
    /// <param name="containing">The containing type whose fields and properties are read, or null when there is none.</param>
    /// <returns>The routes by variable, field, and property name.</returns>
    private static Dictionary<string, HashSet<string>> StringVariableRoutes(
        IReadOnlyList<SyntaxNode> reached,
        TypeDeclarationSyntax? containing)
    {
        var variables = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void Hold(string name, ExpressionSyntax? value)
        {
            var text = value is null ? null : RouteTextOf(value);

            if (text is not null && text.StartsWith('/') && text.Length > 1 && !text.Contains(' '))
            {
                if (!variables.TryGetValue(name, out var held))
                {
                    held = new HashSet<string>(StringComparer.Ordinal);
                    variables[name] = held;
                }

                held.Add(text.Split('?')[0]);
            }
        }

        foreach (var node in reached)
        {
            foreach (var declarator in node.DescendantNodesAndSelf().OfType<VariableDeclaratorSyntax>())
            {
                Hold(declarator.Identifier.ValueText, declarator.Initializer?.Value);
            }

            foreach (var assignment in node.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>())
            {
                if (assignment.Left is IdentifierNameSyntax identifier)
                {
                    Hold(identifier.Identifier.ValueText, assignment.Right);
                }
            }
        }

        if (containing is not null)
        {
            foreach (var field in containing.Members.OfType<FieldDeclarationSyntax>())
            {
                foreach (var declarator in field.Declaration.Variables)
                {
                    Hold(declarator.Identifier.ValueText, declarator.Initializer?.Value);
                }
            }

            foreach (var property in containing.Members.OfType<PropertyDeclarationSyntax>())
            {
                Hold(property.Identifier.ValueText, property.ExpressionBody?.Expression);
            }
        }

        return variables;
    }

    /// <summary>Adds every route literal, interpolated path, and named route constant in an argument expression.</summary>
    /// <param name="expression">The request argument expression to read routes from.</param>
    /// <param name="stringVariables">The routes by variable name, for constants the argument names.</param>
    /// <param name="routes">The requested routes collected so far, added to in place.</param>
    private static void AddRoutesFromExpression(
        ExpressionSyntax expression,
        Dictionary<string, HashSet<string>> stringVariables,
        SortedSet<string> routes)
    {
        var pending = new Stack<SyntaxNode>([expression]);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            var node = current is ExpressionSyntax syntax ? Unwrapped(syntax) : current;

            switch (node)
            {
                case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
                    AddRouteText(literal.Token.ValueText, routes);
                    break;
                case InterpolatedStringExpressionSyntax:
                    AddRouteText(RouteTextOf((ExpressionSyntax)node), routes);
                    break;
                case IdentifierNameSyntax identifier:
                    if (stringVariables.TryGetValue(identifier.Identifier.ValueText, out var held))
                    {
                        routes.UnionWith(held);
                    }

                    break;
                case MemberAccessExpressionSyntax member:
                    if (stringVariables.TryGetValue(member.Name.Identifier.ValueText, out var memberHeld))
                    {
                        routes.UnionWith(memberHeld);
                    }

                    pending.Push(member.Expression);
                    break;
                default:
                    foreach (var child in node.ChildNodes())
                    {
                        pending.Push(child);
                    }

                    break;
            }
        }
    }

    /// <summary>The route text of a string literal or interpolated string expression, or null for any other expression.</summary>
    /// <param name="expression">The expression whose route text is read.</param>
    /// <returns>The literal or interpolated route text, or null when the expression states none.</returns>
    private static string? RouteTextOf(ExpressionSyntax expression) => Unwrapped(expression) switch
    {
        LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => literal.Token.ValueText,
        InterpolatedStringExpressionSyntax interpolated => string.Concat(interpolated.Contents.Select(part =>
            part is InterpolatedStringTextSyntax piece ? piece.TextToken.ValueText : "{}")),
        _ => null,
    };

    /// <summary>Adds one route text to the requested routes when it states a request path.</summary>
    /// <param name="text">The route text to add, or null.</param>
    /// <param name="routes">The requested routes collected so far, added to in place.</param>
    private static void AddRouteText(string? text, SortedSet<string> routes)
    {
        if (text is not null && text.StartsWith('/') && text.Length > 1 && !text.Contains(' '))
        {
            routes.Add(text.Split('?')[0]);
        }
    }

    /// <summary>
    ///     Whether a <c>MemberData</c> attribute on the test or a reached helper references the synced
    ///     data marker: directly in the attribute, through a <c>using</c> alias, or by naming a static
    ///     property or method whose body reads the synced data, as <c>[MemberData(nameof(Examples))]</c>
    ///     does when <c>Examples</c> returns the synced examples through their alias.
    /// </summary>
    /// <param name="method">The test method declaration whose attributes are read first.</param>
    /// <param name="helpers">The helper method declarations the test reaches.</param>
    /// <param name="marker">The synced data name the attribute must reference.</param>
    /// <param name="methodsByClass">All declared methods indexed by simple class name across the test roots.</param>
    /// <param name="propertiesByClass">Declared property and field declarations indexed by simple class name across the test roots.</param>
    /// <param name="basesByClass">Direct base type names indexed by simple class name across the test roots.</param>
    /// <returns>True when a MemberData attribute binds the test to the synced data; otherwise false.</returns>
    private static bool UsesSyncedData(
        MethodDeclarationSyntax method,
        IReadOnlyList<MethodDeclarationSyntax> helpers,
        string marker,
        IReadOnlyDictionary<string, List<MethodDeclarationSyntax>> methodsByClass,
        IReadOnlyDictionary<string, List<MemberDeclarationSyntax>> propertiesByClass,
        IReadOnlyDictionary<string, List<string>> basesByClass)
    {
        foreach (var declaration in helpers.Prepend(method))
        {
            var aliases = SyncedAliases(declaration, marker);

            foreach (var attributeList in declaration.AttributeLists)
            {
                foreach (var attribute in attributeList.Attributes)
                {
                    var attributeName = RightmostName(attribute.Name);

                    if (attributeName.EndsWith("Attribute", StringComparison.Ordinal)
                        && attributeName.Length > "Attribute".Length)
                    {
                        attributeName = attributeName[..^"Attribute".Length];
                    }

                    if (!string.Equals(attributeName, "MemberData", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var text = attribute.ToString();

                    if (MentionsSyncedData(text, marker, aliases))
                    {
                        return true;
                    }

                    foreach (var referenced in ReferencedMemberNames(attribute))
                    {
                        if (ReferencesSyncedData(referenced, declaration, marker, helpers, methodsByClass, propertiesByClass, basesByClass, aliases))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    /// <summary>The <c>using</c> aliases of one syntax tree that name the synced data marker: the compilation-unit usings and the usings of every enclosing namespace declaration.</summary>
    /// <param name="node">A node of the tree whose using directives are read.</param>
    /// <param name="marker">The synced data name an alias target must contain.</param>
    /// <returns>The alias names that stand for the synced data in this tree.</returns>
    private static List<string> SyncedAliases(SyntaxNode node, string marker)
    {
        var aliases = new List<string>();

        void Collect(IEnumerable<UsingDirectiveSyntax> usings)
        {
            foreach (var usingDirective in usings)
            {
                if (usingDirective.Alias is not null
                    && usingDirective.NamespaceOrType.ToString().Contains(marker, StringComparison.Ordinal))
                {
                    var alias = usingDirective.Alias.Name.Identifier.ValueText;

                    if (!aliases.Contains(alias, StringComparer.Ordinal))
                    {
                        aliases.Add(alias);
                    }
                }
            }
        }

        if (node.SyntaxTree.GetRoot() is CompilationUnitSyntax unit)
        {
            Collect(unit.Usings);
        }

        // A using alias may sit inside the enclosing namespace instead of the
        // compilation unit, in a block-scoped or file-scoped namespace alike.
        foreach (var space in node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>())
        {
            Collect(space.Usings);
        }

        return aliases;
    }

    /// <summary>Whether a text names the synced data marker or uses one of its aliases.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="marker">The synced data name to look for.</param>
    /// <param name="aliases">The alias names that stand for the synced data.</param>
    /// <returns>True when the text names the marker or an alias; otherwise false.</returns>
    private static bool MentionsSyncedData(string text, string marker, IReadOnlyCollection<string> aliases) =>
        text.Contains(marker, StringComparison.Ordinal)
        || aliases.Any(alias =>
            text.Contains(alias + ".", StringComparison.Ordinal)
            || text.Contains($"typeof({alias})", StringComparison.Ordinal));

    /// <summary>
    ///     The member and type names a <c>MemberData</c> attribute references: the <c>nameof</c> argument
    ///     or string member name, and every <c>typeof</c> type the attribute names.
    /// </summary>
    /// <param name="attribute">The MemberData attribute whose referenced names are wanted.</param>
    /// <returns>The referenced member and type names, without duplicates.</returns>
    private static List<string> ReferencedMemberNames(AttributeSyntax attribute)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var arguments = attribute.ArgumentList?.Arguments ?? [];

        for (var position = 0; position < arguments.Count; position++)
        {
            switch (arguments[position].Expression)
            {
                case InvocationExpressionSyntax
                {
                    Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" },
                } nameofCall when nameofCall.ArgumentList.Arguments.Count > 0:
                    AddRightmost(names, nameofCall.ArgumentList.Arguments[0].Expression);
                    break;
                case LiteralExpressionSyntax literal
                    when position == 0 && literal.IsKind(SyntaxKind.StringLiteralExpression):
                    names.Add(literal.Token.ValueText);
                    break;
                case TypeOfExpressionSyntax pinned:
                    AddRightmost(names, pinned.Type);
                    break;
            }
        }

        return [.. names];
    }

    /// <summary>Adds the rightmost identifier of a name expression or type to a name set.</summary>
    /// <param name="names">The names collected so far, added to in place.</param>
    /// <param name="expression">The expression or type whose rightmost name is wanted.</param>
    private static void AddRightmost(HashSet<string> names, SyntaxNode expression)
    {
        var name = expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            QualifiedNameSyntax qualified => RightmostName(qualified.Right),
            AliasQualifiedNameSyntax aliasQualified => RightmostName(aliasQualified.Name),
            _ => "",
        };

        if (name.Length > 0)
        {
            names.Add(name);
        }
    }

    /// <summary>
    ///     Whether the static property, method, or field a MemberData attribute names reads the synced
    ///     data, following at most one hop into a helper the named member calls.
    /// </summary>
    /// <param name="name">The referenced member name.</param>
    /// <param name="declaration">The declaration carrying the MemberData attribute.</param>
    /// <param name="marker">The synced data name to look for.</param>
    /// <param name="helpers">The helper methods the test reaches.</param>
    /// <param name="methodsByClass">All declared methods indexed by simple class name across the test roots.</param>
    /// <param name="propertiesByClass">Declared property and field declarations indexed by simple class name across the test roots.</param>
    /// <param name="basesByClass">Direct base type names indexed by simple class name across the test roots.</param>
    /// <param name="aliases">The synced data aliases of the declaring tree.</param>
    /// <returns>True when the named member reads the synced data; otherwise false.</returns>
    private static bool ReferencesSyncedData(
        string name,
        MethodDeclarationSyntax declaration,
        string marker,
        IReadOnlyList<MethodDeclarationSyntax> helpers,
        IReadOnlyDictionary<string, List<MethodDeclarationSyntax>> methodsByClass,
        IReadOnlyDictionary<string, List<MemberDeclarationSyntax>> propertiesByClass,
        IReadOnlyDictionary<string, List<string>> basesByClass,
        IReadOnlyCollection<string> aliases)
    {
        var pending = new Queue<MemberDeclarationSyntax>(
            SyncedDataMembers(name, declaration, methodsByClass, propertiesByClass, basesByClass));
        var seen = new HashSet<MemberDeclarationSyntax>(ReferenceEqualityComparer.Instance);
        var processed = 0;

        while (pending.Count > 0 && processed < 16)
        {
            var candidate = pending.Dequeue();

            if (!seen.Add(candidate))
            {
                continue;
            }

            processed++;

            var candidateAliases = aliases.Concat(SyncedAliases(candidate, marker)).Distinct(StringComparer.Ordinal).ToList();

            if (MentionsSyncedData(candidate.ToString(), marker, candidateAliases))
            {
                return true;
            }

            var calledNames = candidate.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
                .Select(InvocationNameOf)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .ToList();

            foreach (var called in calledNames)
            {
                foreach (var helper in helpers.Where(helper => helper.Identifier.ValueText == called))
                {
                    pending.Enqueue(helper);
                }

                var holder = candidate.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();

                if (holder is not null)
                {
                    foreach (var sibling in holder.Members.OfType<MethodDeclarationSyntax>()
                                 .Where(sibling => sibling.Identifier.ValueText == called))
                    {
                        pending.Enqueue(sibling);
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     The members named <paramref name="name" /> on the containing type of a declaration: in its own
    ///     tree, in same-tree partial declarations of that type, and across the test roots in partial
    ///     files and base classes of that type. A referenced type name also seeds the search, so a
    ///     member carried by a <c>typeof</c> type argument is found on that type.
    /// </summary>
    /// <param name="name">The member name to find.</param>
    /// <param name="declaration">The declaration carrying the MemberData attribute.</param>
    /// <param name="methodsByClass">All declared methods indexed by simple class name across the test roots.</param>
    /// <param name="propertiesByClass">Declared property and field declarations indexed by simple class name across the test roots.</param>
    /// <param name="basesByClass">Direct base type names indexed by simple class name across the test roots.</param>
    /// <returns>The matching members, without duplicates.</returns>
    private static List<MemberDeclarationSyntax> SyncedDataMembers(
        string name,
        MethodDeclarationSyntax declaration,
        IReadOnlyDictionary<string, List<MethodDeclarationSyntax>> methodsByClass,
        IReadOnlyDictionary<string, List<MemberDeclarationSyntax>> propertiesByClass,
        IReadOnlyDictionary<string, List<string>> basesByClass)
    {
        var found = new List<MemberDeclarationSyntax>();
        var seen = new HashSet<MemberDeclarationSyntax>(ReferenceEqualityComparer.Instance);

        void Add(MemberDeclarationSyntax member)
        {
            if (seen.Add(member))
            {
                found.Add(member);
            }
        }

        bool Matches(MemberDeclarationSyntax member) => member switch
        {
            PropertyDeclarationSyntax property => property.Identifier.ValueText == name,
            MethodDeclarationSyntax method => method.Identifier.ValueText == name,
            FieldDeclarationSyntax field => field.Declaration.Variables.Any(variable => variable.Identifier.ValueText == name),
            _ => false,
        };

        var containing = declaration.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();

        if (containing is not null)
        {
            foreach (var member in containing.Members.Where(Matches))
            {
                Add(member);
            }

            if (declaration.SyntaxTree.GetRoot() is CompilationUnitSyntax unit)
            {
                foreach (var partial in unit.DescendantNodes().OfType<TypeDeclarationSyntax>()
                             .Where(type => type.Identifier.ValueText == containing.Identifier.ValueText))
                {
                    foreach (var member in partial.Members.Where(Matches))
                    {
                        Add(member);
                    }
                }
            }
        }

        var seeds = new List<string>();

        if (containing is not null)
        {
            seeds.Add(containing.Identifier.ValueText);
        }

        if (propertiesByClass.ContainsKey(name) || methodsByClass.ContainsKey(name))
        {
            seeds.Add(name);
        }

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(seeds);

        while (queue.Count > 0 && visited.Count < 16)
        {
            var current = queue.Dequeue();

            if (!visited.Add(current))
            {
                continue;
            }

            if (propertiesByClass.TryGetValue(current, out var properties))
            {
                foreach (var member in properties.Where(Matches))
                {
                    Add(member);
                }
            }

            if (methodsByClass.TryGetValue(current, out var methods))
            {
                foreach (var method in methods.Where(method => method.Identifier.ValueText == name))
                {
                    Add(method);
                }
            }

            if (basesByClass.TryGetValue(current, out var bases))
            {
                foreach (var baseType in bases)
                {
                    queue.Enqueue(baseType);
                }
            }
        }

        return found;
    }

    /// <summary>The rightmost name of a dotted attribute name.</summary>
    /// <param name="name">The attribute name syntax whose rightmost name is wanted.</param>
    /// <returns>The rightmost identifier of the name.</returns>
    private static string RightmostName(NameSyntax name) => name switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => RightmostName(qualified.Right),
        AliasQualifiedNameSyntax aliasQualified => RightmostName(aliasQualified.Name),
        _ => "",
    };

    /// <summary>The name an invocation calls, or null when its expression names none.</summary>
    /// <param name="invocation">The invocation whose called name is wanted.</param>
    /// <returns>The called method name, or null when the invocation names none.</returns>
    private static string? CalledName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            _ => null,
        };
}
