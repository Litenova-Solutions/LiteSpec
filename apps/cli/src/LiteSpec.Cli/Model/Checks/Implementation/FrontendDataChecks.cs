using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The frontend data checks: every <c>+page.ts</c> prefetch catches its rejection, every command slice
///     invalidates each query its generated contract lists under <c>invalidates</c> or the generated HeyAPI
///     composition hook of the command invalidates it through the imported query-key factory, and every
///     frontend with a client contract enables the svelte-use-case-hooks sync target.
/// </summary>
/// <follows>litespec/packs/svelte/data#prefetch-route-data-without-failing-the-load</follows>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
internal static class FrontendDataChecks
{
    /// <summary>The generated use-case hook contract export with its body: the export base and the contract fields.</summary>
    private static readonly Regex ContractBlock = new(@"export const (?<name>[A-Za-z_$][A-Za-z0-9_$]*)Contract = \{(?<body>(?:[^}""']|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*')*)\}\s*(?:as\s+const\s*)?;", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The contract identifier field of one generated contract body.</summary>
    private static readonly Regex ContractId = new(@"id:\s*""(?<id>[^""]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The contract kind field of one generated contract body.</summary>
    private static readonly Regex ContractKind = new(@"kind:\s*""(?<kind>[^""]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The invalidates list field of one generated command contract body.</summary>
    private static readonly Regex InvalidatesList = new(@"invalidates:\s*\[(?<items>[^\]]*)\]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>One generated SDK or TanStack Query import block of a composition hooks file.</summary>
    private static readonly Regex SdkImportBlock = new(@"import\s*\{([^}]*)\}\s*from\s*""[^""]*(?:sdk|svelte-query)\.gen[^""]*""", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>One double-quoted string literal.</summary>
    private static readonly Regex StringLiteral = new(@"""(?<value>[^""]*)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Reports cache-invalidation-missing, prefetch-uncaught and frontend-hooks-disabled.</summary>
    /// <param name="model">The loaded project model that holds the declared frontends, the sync targets and the frontend data facts.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: true))
        {
            return;
        }

        var facts = ModelBuilder.FrontendCodingFactsOf(model);
        CheckPrefetches(model, facts.PrefetchCatches, findings);
        CheckInvalidations(model, facts.Invalidations, findings);
        CheckHooksDisabled(model, findings);
    }

    /// <summary>Reports each route loader prefetch that carries no rejection handler.</summary>
    /// <param name="model">The loaded project model that holds the consumer root and the reader qualification state.</param>
    /// <param name="prefetches">The route loader prefetch calls the frontend readers found.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPrefetches(ProjectModel model, IReadOnlyList<PrefetchFact> prefetches, List<Finding> findings)
    {
        foreach (var fact in prefetches
            .OrderBy(candidate => candidate.File, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Line))
        {
            if (fact.HasCatch)
            {
                continue;
            }

            var shown = PathText.Relative(model.Config.Root, fact.File);
            var message = fact.Query.Length > 0
                ? $"Route loader '{shown}' prefetches '{fact.Query}' with no rejection handler."
                : $"Route loader '{shown}' prefetches a query with no rejection handler.";

            findings.Add(new Finding(
                "prefetch-uncaught",
                message,
                fact.File,
                fact.Line,
                fact.Query.Length > 0 ? fact.Query : null)
            {
                Reader = Finding.TypeScriptReader,
                ReaderIsQualified = model.TypeScriptQualified,
            });
        }
    }

    /// <summary>Reports each query a generated command contract lists under <c>invalidates</c> that no matching command slice invalidates.</summary>
    /// <param name="model">The loaded project model that holds the sync targets, the declared frontends and the reader qualification state.</param>
    /// <param name="invalidations">The invalidation calls the frontend readers found in command slices.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckInvalidations(ProjectModel model, IReadOnlyList<InvalidationFact> invalidations, List<Finding> findings)
    {
        var seenCommands = new HashSet<string>(StringComparer.Ordinal);
        var operations = SvelteHooksRenderer.OperationsIndexOf(model).OperationsByUseCase;

        foreach (var hooksFile in HooksFilesOf(model))
        {
            foreach (var command in CommandsOf(hooksFile).Where(candidate => seenCommands.Add(candidate.Id)))
            {
                var matched = invalidations
                    .Where(fact => MatchesCommand(fact, command))
                    .OrderBy(fact => fact.File, StringComparer.Ordinal)
                    .ThenBy(fact => fact.Line)
                    .ToList();
                var tokens = new HashSet<string>(
                    matched.SelectMany(fact => fact.Invalidates),
                    StringComparer.Ordinal);

                foreach (var query in command.Invalidates)
                {
                    if (Invalidates(tokens, query) || CompositionInvalidates(command.Text, command.Name, query, operations))
                    {
                        continue;
                    }

                    var first = matched.Count > 0 ? matched[0] : null;

                    findings.Add(new Finding(
                        "cache-invalidation-missing",
                        $"Command '{command.Id}' does not invalidate '{query}', which its generated contract lists under invalidates.",
                        first?.File ?? command.File,
                        first?.Line ?? command.Line,
                        query)
                    {
                        Reader = Finding.TypeScriptReader,
                        ReaderIsQualified = model.TypeScriptQualified,
                    });
                }
            }
        }
    }

    /// <summary>The generated use-case hooks files present on disk, first the workspace composition file, then the declared sync target file, then each Svelte frontend default hooks file.</summary>
    /// <param name="model">The loaded project model that holds the sync targets and the declared frontends.</param>
    /// <returns>The hooks file paths that exist, without repeats.</returns>
    private static List<string> HooksFilesOf(ProjectModel model)
    {
        var files = new List<string>();

        void Add(string candidate)
        {
            var full = Path.GetFullPath(candidate);

            if (File.Exists(full) && !files.Contains(full, StringComparer.Ordinal))
            {
                files.Add(full);
            }
        }

        if (SyncPlan.WorkspaceClientLitespecFolder(model) is { } workspaceFolder)
        {
            Add(Path.Combine(workspaceFolder, "use-case-hooks.generated.ts"));
        }

        var target = model.Config.Sync.FirstOrDefault(candidate => candidate.Kind == "svelte-use-case-hooks");

        if (target is not null)
        {
            var folder = Path.GetFullPath(Path.Combine(
                model.Config.Root,
                target.Path.Replace('/', Path.DirectorySeparatorChar)));
            Add(Path.Combine(folder, "use-case-hooks.generated.ts"));
        }

        foreach (var frontend in model.Config.Frontends.Where(IsSvelte))
        {
            Add(Path.Combine(
                frontend.Path, "src", "lib", "litespec", "use-case-hooks.generated.ts"));
        }

        return files;
    }

    /// <summary>The command contracts one generated hooks file declares, each with the queries it lists under <c>invalidates</c>.</summary>
    /// <param name="file">The generated hooks file path.</param>
    /// <returns>The command contracts in file order; empty when the file cannot be read.</returns>
    private static List<GeneratedCommand> CommandsOf(string file)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var commands = new List<GeneratedCommand>();

        foreach (Match block in ContractBlock.Matches(text))
        {
            var body = block.Groups["body"].Value;
            var id = ContractId.Match(body);
            var kind = ContractKind.Match(body);

            if (!id.Success || !kind.Success
                || !string.Equals(kind.Groups["kind"].Value, "command", StringComparison.Ordinal))
            {
                continue;
            }

            var list = InvalidatesList.Match(body);
            IReadOnlyList<string> invalidates = list.Success
                ? [.. StringLiteral.Matches(list.Groups["items"].Value).Select(match => match.Groups["value"].Value)]
                : [];

            commands.Add(new GeneratedCommand(
                id.Groups["id"].Value,
                block.Groups["name"].Value,
                invalidates,
                file,
                LineOf(text, block.Index),
                text));
        }

        return commands;
    }

    /// <summary>Decides whether an invalidation call belongs to one generated command contract: by the slice function name the contract export derives from, or by the use-case folder in its file path.</summary>
    /// <param name="fact">The invalidation call the frontend reader found.</param>
    /// <param name="command">The generated command contract.</param>
    /// <returns>True when the call belongs to the command; otherwise false.</returns>
    private static bool MatchesCommand(InvalidationFact fact, GeneratedCommand command)
    {
        if (string.Equals(fact.Command, command.Name, StringComparison.Ordinal))
        {
            return true;
        }

        if (!Identifiers.TrySplit(command.Id, out _, out _, out var name) || name.Length == 0)
        {
            return false;
        }

        if (string.Equals(fact.Command, Naming.Camel(name), StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var segment in fact.File.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (string.Equals(segment, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Decides whether the invalidated key names cover one generated query: by its identifier, kebab name, camel name, or generated keys export name.</summary>
    /// <param name="tokens">The query key names the matching command slice invalidates.</param>
    /// <param name="queryId">The query use case identifier the generated contract lists.</param>
    /// <returns>True when a token names the query; otherwise false.</returns>
    private static bool Invalidates(HashSet<string> tokens, string queryId)
    {
        if (tokens.Contains(queryId))
        {
            return true;
        }

        if (!Identifiers.TrySplit(queryId, out _, out _, out var name) || name.Length == 0)
        {
            return false;
        }

        var camel = Naming.Camel(name);

        return tokens.Contains(name)
            || tokens.Contains(camel)
            || tokens.Contains(camel + "Keys")
            || tokens.Contains(Naming.Pascal(name) + "Keys");
    }

    /// <summary>Reports each Svelte frontend that declares a client contract while the svelte-use-case-hooks sync target is disabled.</summary>
    /// <param name="model">The loaded project model that holds the sync targets and the declared frontends.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckHooksDisabled(ProjectModel model, List<Finding> findings)
    {
        if (model.Config.Sync.Any(candidate => candidate.Kind == "svelte-use-case-hooks"))
        {
            return;
        }

        foreach (var frontend in model.Config.Frontends
            .Where(candidate => IsSvelte(candidate) && candidate.Client is not null)
            .OrderBy(candidate => candidate.Name, StringComparer.Ordinal))
        {
            findings.Add(new Finding(
                "frontend-hooks-disabled",
                $"Frontend '{frontend.Name}' declares a client contract but the svelte-use-case-hooks sync target is disabled; enable it to generate the HeyAPI composition hooks.",
                frontend.Client!.Contract,
                1,
                frontend.Name));
        }
    }

    /// <summary>Decides whether the generated composition hook of one command invalidates one query: the hooks file imports the query-key factory named by its OpenAPI operationId (falling back to the use-case camel name) from the SDK and the hook segment names that factory or its _id predicate, or for a partial contract where the query lacks an OpenAPI operation, invalidates its emitted legacy keys.</summary>
    /// <param name="text">The full hooks file text the command contract was read from.</param>
    /// <param name="commandName">The contract export base name of the command.</param>
    /// <param name="queryId">The query use case identifier the generated contract lists.</param>
    /// <param name="operations">The OpenAPI operations indexed by <c>x-litespec-use-case</c>.</param>
    /// <returns>True when the composition hook invalidates the query; otherwise false.</returns>
    private static bool CompositionInvalidates(
        string text,
        string commandName,
        string queryId,
        IReadOnlyDictionary<string, OpenApiOperationMetadata> operations)
    {
        if (!Identifiers.TrySplit(queryId, out _, out _, out var queryName) || queryName.Length == 0)
        {
            return false;
        }

        var hookStart = text.IndexOf($"export const {commandName}Hook", StringComparison.Ordinal);

        if (hookStart < 0)
        {
            return false;
        }

        var segmentEnd = text.IndexOf("\nexport ", hookStart + 1, StringComparison.Ordinal);
        var segment = segmentEnd < 0 ? text[hookStart..] : text[hookStart..segmentEnd];

        if (operations.TryGetValue(queryId, out var operation) && operation.OperationId.Length > 0)
        {
            var operationPascal = SyncNaming.SanitizeConstName(operation.OperationId);
            var operationCamel = SyncNaming.Camel(operationPascal);
            var keyName = operationCamel + "QueryKey";

            return ImportsIdentifier(text, keyName)
                && (segment.Contains(keyName, StringComparison.Ordinal)
                    || segment.Contains($"_id === \"{operationCamel}\"", StringComparison.Ordinal)
                    || segment.Contains($"_id === \"{operationPascal}\"", StringComparison.Ordinal));
        }

        var camel = Naming.Camel(queryName);
        var fallbackKeyName = camel + "QueryKey";

        if (ImportsIdentifier(text, fallbackKeyName)
            && (segment.Contains(fallbackKeyName, StringComparison.Ordinal)
                || segment.Contains($"_id === \"{camel}\"", StringComparison.Ordinal)
                || segment.Contains($"_id === \"{Naming.Pascal(queryName)}\"", StringComparison.Ordinal)))
        {
            return true;
        }

        return operations.Count > 0
            && text.Contains($"export const {camel}Keys =", StringComparison.Ordinal)
            && segment.Contains($"{camel}Keys.all", StringComparison.Ordinal);
    }

    /// <summary>Decides whether a hooks file imports one identifier from a generated SDK module.</summary>
    /// <param name="text">The full hooks file text.</param>
    /// <param name="identifier">The imported identifier.</param>
    /// <returns>True when an SDK import block names the identifier; otherwise false.</returns>
    private static bool ImportsIdentifier(string text, string identifier)
    {
        foreach (Match block in SdkImportBlock.Matches(text))
        {
            foreach (var part in block.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries))
            {
                var name = part.Split(" as ")[0].Trim();

                if (string.Equals(name, identifier, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether the frontend is a Svelte frontend, the platform whose generated hooks this check reads.</summary>
    /// <param name="frontend">The declared frontend under test.</param>
    /// <returns>True when the frontend declares the svelte platform; otherwise false.</returns>
    private static bool IsSvelte(FrontendConfig frontend) =>
        string.Equals(frontend.Platform, "svelte", StringComparison.OrdinalIgnoreCase);

    /// <summary>The 1-based line of an index in the source text.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="index">The match index the line is wanted for.</param>
    /// <returns>The 1-based line number.</returns>
    private static int LineOf(string text, int index)
    {
        var line = 1;

        for (var at = 0; at < index && at < text.Length; at++)
        {
            if (text[at] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>One generated command contract: its use case identifier, its contract export base name, the queries it invalidates, and its place in the hooks file.</summary>
    /// <param name="Id">The command use case identifier.</param>
    /// <param name="Name">The contract export base name without the Contract suffix.</param>
    /// <param name="Invalidates">The query identifiers the contract lists under invalidates.</param>
    /// <param name="File">The generated hooks file path.</param>
    /// <param name="Line">The 1-based line of the contract export.</param>
    /// <param name="Text">The full hooks file text the contract was read from.</param>
    private sealed record GeneratedCommand(string Id, string Name, IReadOnlyList<string> Invalidates, string File, int Line, string Text);
}
