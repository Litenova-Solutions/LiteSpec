using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     Supplies the screen gaps section of <c>litespec_check</c>: structured
///     file+line fix packets for a screen record using <c>fe-reader</c> facts,
///     OpenAPI metadata, and model screen checks.
/// </summary>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
static class ServeScreenGapTools
{
    /// <summary>The generated use-case hook contract export pattern.</summary>
    static readonly Regex ContractBlock = new(@"export const (?<name>[A-Za-z_$][A-Za-z0-9_$]*)Contract = \{(?<body>[^}]*)\};", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The contract identifier field inside a generated contract object.</summary>
    static readonly Regex ContractId = new(@"id:\s*""(?<id>[^""]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The contract kind field inside a generated contract object.</summary>
    static readonly Regex ContractKind = new(@"kind:\s*""(?<kind>[^""]+)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The invalidates array field inside a generated contract object.</summary>
    static readonly Regex InvalidatesList = new(@"invalidates:\s*\[(?<items>[^\]]*)\]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>A double-quoted string literal inside an invalidates array.</summary>
    static readonly Regex StringLiteral = new(@"""(?<value>[^""]*)""", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Computes structured screen implementation gaps for <paramref name="screenId"/>.</summary>
    /// <param name="state">The warm serve model.</param>
    /// <param name="screenId">The screen record identifier or route target.</param>
    /// <param name="format">Output format: <c>text</c> or <c>json</c>.</param>
    /// <param name="factsOverride">Optional frontend coding facts override for deterministic testing.</param>
    /// <returns>The rendered gap report and whether the request failed validation.</returns>
    internal static (string Text, bool IsError) ScreenGapsText(
        ServeModel state,
        string screenId,
        string format,
        ModelBuilder.FrontendCodingFacts? factsOverride = null)
    {
        var normalizedFormat = string.IsNullOrWhiteSpace(format) ? "text" : format.Trim().ToLowerInvariant();

        if (normalizedFormat is not ("text" or "json"))
        {
            return ($"Unknown format '{format}': {ServeTools.CheckName} supports text and json.", true);
        }

        var model = state.Model;
        var screenRecord = ScreenPacket.TryResolve(model, state.Config, screenId);

        if (screenRecord is null || !string.Equals(screenRecord.Type, RecordTypes.Screen, StringComparison.Ordinal))
        {
            return ($"No screen record with id '{screenId}'.", true);
        }

        var routes = model.Screens
            .Where(s => string.Equals(s.ScreenId, screenRecord.Id, StringComparison.Ordinal))
            .ToList();

        var routeFiles = ResolveRouteFiles(state.Config, routes);
        var (defaultFile, defaultLine) = DefaultLocation(state.Config, screenRecord, routeFiles);
        var facts = factsOverride ?? ModelBuilder.FrontendCodingFactsOf(model);
        var gaps = new List<ScreenGap>();

        CollectCallGaps(model, screenRecord, routes, defaultFile, defaultLine, gaps);
        CollectPermissionGaps(state.Config, model, screenRecord, routeFiles, defaultFile, defaultLine, gaps);
        CollectRefusalGaps(state.Config, model, screenRecord, routes, routeFiles, facts.RefusalSwitches, defaultFile, defaultLine, gaps);
        CollectInvalidationGaps(state.Config, model, screenRecord, routeFiles, facts.Invalidations, defaultFile, defaultLine, gaps);
        CollectPrefetchGaps(state.Config, model, screenRecord, routeFiles, facts.PrefetchCatches, gaps);

        var sorted = gaps
            .Distinct()
            .OrderBy(g => g.File, StringComparer.Ordinal)
            .ThenBy(g => g.Line)
            .ThenBy(g => g.Kind, StringComparer.Ordinal)
            .ThenBy(g => g.Subject, StringComparer.Ordinal)
            .ToList();

        return normalizedFormat == "json"
            ? (RenderJson(screenRecord, routeFiles, sorted), false)
            : (RenderText(screenRecord, routeFiles, sorted), false);
    }

    /// <summary>Detects <c>missing-query-call</c> and <c>missing-mutation-call</c> for offered use cases not reached by the screen's routes.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routes">The route screens matching the screen record.</param>
    /// <param name="defaultFile">The fallback relative file path.</param>
    /// <param name="defaultLine">The fallback 1-based line number.</param>
    /// <param name="gaps">The output gap list.</param>
    static void CollectCallGaps(
        ProjectModel model,
        Record screenRecord,
        List<CodeScreen> routes,
        string defaultFile,
        int defaultLine,
        List<ScreenGap> gaps)
    {
        var reached = new HashSet<string>(routes.SelectMany(r => r.UseCases), StringComparer.Ordinal);

        foreach (var call in routes.SelectMany(r => r.Calls))
        {
            if (call.UseCase.Length > 0)
            {
                reached.Add(call.UseCase);
            }
        }

        foreach (var ucId in screenRecord.Ids(RecordFields.Offers))
        {
            if (reached.Contains(ucId))
            {
                continue;
            }

            var isQuery = model.ById.TryGetValue(ucId, out var uc)
                && string.Equals(uc.Field(RecordFields.Kind), "query", StringComparison.OrdinalIgnoreCase);

            var kind = isQuery ? "missing-query-call" : "missing-mutation-call";
            var role = isQuery ? "query" : "mutation";
            gaps.Add(new ScreenGap(
                kind,
                defaultFile,
                defaultLine,
                ucId,
                $"Screen '{screenRecord.Id}' offers {role} '{ucId}', which no route file calls.",
                $"Call the generated {role} hook for '{ucId}' in '{defaultFile}'."));
        }
    }

    /// <summary>Detects <c>missing-permission-gate</c> when declared permissions lack a gate in the route or <c>#permission-gate</c> slice.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <param name="defaultFile">The fallback relative file path.</param>
    /// <param name="defaultLine">The fallback 1-based line number.</param>
    /// <param name="gaps">The output gap list.</param>
    static void CollectPermissionGaps(
        ConsumerConfig config,
        ProjectModel model,
        Record screenRecord,
        List<ResolvedRouteFile> routeFiles,
        string defaultFile,
        int defaultLine,
        List<ScreenGap> gaps)
    {
        var requiredPermissions = RequiredPermissions(model, screenRecord);

        if (requiredPermissions.Count == 0)
        {
            return;
        }

        var checkedPermissions = new HashSet<string>(StringComparer.Ordinal);
        var candidateFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rf in routeFiles)
        {
            candidateFiles.Add(rf.AbsolutePath);
            var folder = Path.GetDirectoryName(rf.AbsolutePath);

            if (folder is not null && Directory.Exists(folder))
            {
                foreach (var sibling in Directory.GetFiles(folder))
                {
                    if (sibling.EndsWith(".svelte", StringComparison.OrdinalIgnoreCase)
                        || sibling.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                        || sibling.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                    {
                        candidateFiles.Add(Path.GetFullPath(sibling));
                    }
                }
            }
        }

        foreach (var element in model.Code.Elements.Where(e =>
            e.Kind is CodeKind.FrontendPart or CodeKind.FrontendRoute or CodeKind.FrontendModule))
        {
            if (element.Marks.Any(m =>
                string.Equals(m.RecordId, screenRecord.Id, StringComparison.Ordinal)
                && m.Facet is null or "permission-gate" or "route"))
            {
                candidateFiles.Add(Path.GetFullPath(element.File));
            }
        }

        foreach (var file in candidateFiles)
        {
            string raw;

            try
            {
                raw = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var stripped = ScreenChecks.CommentStripped(raw);

            foreach (var permission in requiredPermissions)
            {
                if (HasAnchoredPermissionGate(stripped, model, screenRecord, permission))
                {
                    checkedPermissions.Add(permission);
                }
            }
        }

        foreach (var permission in requiredPermissions.OrderBy(p => p, StringComparer.Ordinal))
        {
            if (!checkedPermissions.Contains(permission))
            {
                gaps.Add(new ScreenGap(
                    "missing-permission-gate",
                    defaultFile,
                    defaultLine,
                    permission,
                    $"Screen '{screenRecord.Id}' requires permission '{permission}' without a matching permission gate.",
                    $"Add a permission gate checking '{permission}' in '{defaultFile}' or a #permission-gate helper marked for '{screenRecord.Id}'."));
            }
        }
    }

    /// <summary>Detects <c>missing-refusal-case</c> from <c>fe-reader</c> refusal switches and declared refusals.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routes">The matching route screens.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <param name="switches">The extracted refusal switches from <c>fe-reader</c>.</param>
    /// <param name="defaultFile">The fallback relative file path.</param>
    /// <param name="defaultLine">The fallback 1-based line number.</param>
    /// <param name="gaps">The output gap list.</param>
    static void CollectRefusalGaps(
        ConsumerConfig config,
        ProjectModel model,
        Record screenRecord,
        List<CodeScreen> routes,
        List<ResolvedRouteFile> routeFiles,
        IReadOnlyList<RefusalSwitchFact> switches,
        string defaultFile,
        int defaultLine,
        List<ScreenGap> gaps)
    {
        var declaredByUseCase = DeclaredRefusalsByUseCase(model);
        var offered = screenRecord.Ids(RecordFields.Offers);
        var offeredWithRefusals = offered
            .Where(ucId => declaredByUseCase.TryGetValue(ucId, out var codes) && codes.Count > 0)
            .ToList();

        if (offeredWithRefusals.Count == 0)
        {
            return;
        }

        var offeredSet = new HashSet<string>(offered, StringComparer.Ordinal);
        var routeDirs = routeFiles
            .Select(r => Path.GetDirectoryName(r.AbsolutePath))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var ucId in offeredWithRefusals)
        {
            var ucRefusals = declaredByUseCase[ucId];
            var matchedSwitches = switches
                .Where(fact => MatchesUseCaseSwitch(fact, ucId, offeredSet, offeredWithRefusals.Count == 1, screenRecord.Id, routeFiles, routeDirs))
                .OrderBy(fact => fact.File, StringComparer.Ordinal)
                .ThenBy(fact => fact.Line)
                .ToList();

            if (matchedSwitches.Any(s => s.UsesSharedPresenter))
            {
                continue;
            }

            var handled = new HashSet<string>(
                matchedSwitches.SelectMany(s => s.HandledCodes),
                StringComparer.Ordinal);

            var firstSwitch = matchedSwitches.FirstOrDefault();
            var file = firstSwitch is not null ? SlashedRelative(config.Root, firstSwitch.File) : defaultFile;
            var line = firstSwitch?.Line ?? defaultLine;

            foreach (var code in ucRefusals.OrderBy(c => c, StringComparer.Ordinal))
            {
                if (handled.Contains(code))
                {
                    continue;
                }

                gaps.Add(new ScreenGap(
                    "missing-refusal-case",
                    file,
                    line,
                    code,
                    $"Screen '{screenRecord.Id}' does not handle declared refusal '{code}' for '{ucId}'.",
                    $"Add a switch case for '{code}' in '{file}' (or delegate '{ucId}' to the shared refusal presenter)."));
            }
        }
    }

    /// <summary>Detects <c>missing-invalidation</c> when offered mutations do not invalidate declared target queries.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <param name="invalidations">The extracted invalidation calls from <c>fe-reader</c>.</param>
    /// <param name="defaultFile">The fallback relative file path.</param>
    /// <param name="defaultLine">The fallback 1-based line number.</param>
    /// <param name="gaps">The output gap list.</param>
    static void CollectInvalidationGaps(
        ConsumerConfig config,
        ProjectModel model,
        Record screenRecord,
        List<ResolvedRouteFile> routeFiles,
        IReadOnlyList<InvalidationFact> invalidations,
        string defaultFile,
        int defaultLine,
        List<ScreenGap> gaps)
    {
        var expectedByCommand = ExpectedInvalidationsByCommand(model, screenRecord);

        if (expectedByCommand.Count == 0)
        {
            return;
        }

        var offeredMutationCount = screenRecord.Ids(RecordFields.Offers)
            .Count(id => !model.ById.TryGetValue(id, out var uc)
                || !string.Equals(uc.Field(RecordFields.Kind), "query", StringComparison.OrdinalIgnoreCase));
        var isSingleMutation = offeredMutationCount == 1;

        foreach (var (commandId, expectedQueries) in expectedByCommand.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var matched = invalidations
                .Where(fact => MatchesCommand(fact, commandId, routeFiles, isSingleMutation))
                .OrderBy(fact => fact.File, StringComparer.Ordinal)
                .ThenBy(fact => fact.Line)
                .ToList();

            var tokens = new HashSet<string>(matched.SelectMany(fact => fact.Invalidates), StringComparer.Ordinal);
            var first = matched.FirstOrDefault();
            var file = first is not null ? SlashedRelative(config.Root, first.File) : defaultFile;
            var line = first?.Line ?? defaultLine;

            foreach (var queryId in expectedQueries.OrderBy(q => q, StringComparer.Ordinal))
            {
                if (InvalidatesQuery(tokens, queryId))
                {
                    continue;
                }

                gaps.Add(new ScreenGap(
                    "missing-invalidation",
                    file,
                    line,
                    $"{commandId} -> {queryId}",
                    $"Command '{commandId}' on screen '{screenRecord.Id}' does not invalidate '{queryId}'.",
                    $"Invalidate '{queryId}' on success of '{commandId}' in '{file}'."));
            }
        }
    }

    /// <summary>Detects <c>uncaught-prefetch</c> from <c>fe-reader</c> route loader prefetch facts.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <param name="prefetches">The extracted prefetch calls from <c>fe-reader</c>.</param>
    /// <param name="gaps">The output gap list.</param>
    static void CollectPrefetchGaps(
        ConsumerConfig config,
        ProjectModel model,
        Record screenRecord,
        List<ResolvedRouteFile> routeFiles,
        IReadOnlyList<PrefetchFact> prefetches,
        List<ScreenGap> gaps)
    {
        var routeDirs = routeFiles
            .Select(r => Path.GetDirectoryName(r.AbsolutePath))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var offeredTokens = new HashSet<string>(StringComparer.Ordinal);

        foreach (var ucId in screenRecord.Ids(RecordFields.Offers))
        {
            offeredTokens.Add(ucId);

            if (Identifiers.TrySplit(ucId, out _, out _, out var name) && name.Length > 0)
            {
                offeredTokens.Add(name);
                offeredTokens.Add(Naming.Camel(name));
                offeredTokens.Add(Naming.Pascal(name));
            }
        }

        foreach (var fact in prefetches
            .Where(p => !p.HasCatch)
            .OrderBy(p => p.File, StringComparer.Ordinal)
            .ThenBy(p => p.Line))
        {
            var factDir = Path.GetDirectoryName(Path.GetFullPath(fact.File));
            var matchesDir = factDir is not null && routeDirs.Contains(factDir);
            var matchesQuery = fact.Query.Length > 0 && offeredTokens.Contains(fact.Query);

            if (!matchesDir && !matchesQuery)
            {
                continue;
            }

            var rel = SlashedRelative(config.Root, fact.File);
            var subject = fact.Query.Length > 0 ? fact.Query : screenRecord.Id;
            gaps.Add(new ScreenGap(
                "uncaught-prefetch",
                rel,
                fact.Line,
                subject,
                $"Route loader '{rel}' prefetches '{subject}' without a rejection handler.",
                $"Wrap the prefetch in try/catch or attach .catch(() => undefined) at {rel}:{fact.Line}."));
        }
    }

    /// <summary>Collects permissions required by the screen record and its offered use cases.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <returns>The distinct permission record identifiers.</returns>
    static HashSet<string> RequiredPermissions(ProjectModel model, Record screenRecord)
    {
        var permissions = new HashSet<string>(StringComparer.Ordinal);

        foreach (var perm in screenRecord.Ids(RecordFields.Permissions))
        {
            var unwrapped = UseCaseQueries.UnwrapSelf(perm);

            if (unwrapped.StartsWith("permission/", StringComparison.Ordinal))
            {
                permissions.Add(unwrapped);
            }
        }

        foreach (var ucId in screenRecord.Ids(RecordFields.Offers))
        {
            if (!model.ById.TryGetValue(ucId, out var uc)
                || uc.Raw.ValueKind != JsonValueKind.Object
                || !uc.Raw.TryGetProperty(RecordFields.Access, out var access)
                || access.ValueKind != JsonValueKind.Object
                || !access.TryGetProperty(RecordFields.Grant, out var grant))
            {
                continue;
            }

            foreach (var raw in ModelBuilder.TargetsOf(grant))
            {
                var unwrapped = UseCaseQueries.UnwrapSelf(raw);

                if (unwrapped.StartsWith("permission/", StringComparison.Ordinal))
                {
                    permissions.Add(unwrapped);
                }
            }
        }

        return permissions;
    }

    /// <summary>Collects declared refusal codes per use case from results, result records, and derived refusals.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>Declared refusal codes keyed by use case id.</returns>
    static Dictionary<string, HashSet<string>> DeclaredRefusalsByUseCase(ProjectModel model)
    {
        var declared = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var uc in model.RecordsOfType(RecordTypes.UseCase))
        {
            var codes = new HashSet<string>(StringComparer.Ordinal);

            foreach (var entry in uc.Objects(RecordFields.Results))
            {
                if (entry.TryGetProperty(RecordFields.Outcome, out var outcome)
                    && outcome.ValueKind == JsonValueKind.String
                    && outcome.GetString() == "refusal"
                    && entry.TryGetProperty(RecordFields.Refusal, out var refusal)
                    && refusal.ValueKind == JsonValueKind.String
                    && RefusalCode.CodeOf(refusal.GetString() ?? "") is { } code)
                {
                    codes.Add(code);
                }
            }

            if (model.DerivedRefusals.TryGetValue(uc.Id, out var derived))
            {
                codes.UnionWith(derived);
            }

            declared[uc.Id] = codes;
        }

        foreach (var result in model.RecordsOfType(RecordTypes.Result))
        {
            if (result.Field(RecordFields.Outcome) == "refusal"
                && result.PageId is { } useCaseId
                && declared.TryGetValue(useCaseId, out var codes)
                && RefusalCode.Of(result) is { } code)
            {
                codes.Add(code);
            }
        }

        return declared;
    }

    /// <summary>Determines whether a stripped source file contains an anchored permission gate check for <paramref name="permission"/>.</summary>
    /// <param name="stripped">Comment-stripped source text.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="permission">The required permission identifier.</param>
    /// <returns>True when an explicit permission identifier, <c>permissions.*</c> constant, <c>{screenBase}Permissions</c>, or <c>screenCapabilities</c> reference is present.</returns>
    static bool HasAnchoredPermissionGate(string stripped, ProjectModel model, Record screenRecord, string permission)
    {
        if (stripped.Contains(permission, StringComparison.Ordinal))
        {
            return true;
        }

        if (Identifiers.TrySplit(permission, out _, out var permHome, out var permName) && permName.Length > 0)
        {
            var pascal = Naming.Pascal(permName);

            if (ContainsBoundedToken(stripped, $"permissions.{pascal}"))
            {
                return true;
            }

            var module = model.ById.TryGetValue(permission, out var permRecord) && permRecord.Module is { Length: > 0 }
                ? permRecord.Module
                : permHome;

            if (module is { Length: > 0 })
            {
                var modulePascal = Sync.SyncNaming.ModulePascal(module);

                if (ContainsBoundedToken(stripped, $"permissions.{modulePascal}{pascal}")
                    || ContainsBoundedToken(stripped, $"{modulePascal}Permissions.{pascal}"))
                {
                    return true;
                }
            }
        }

        if (ContainsBoundedToken(stripped, "screenCapabilities"))
        {
            return true;
        }

        if (Identifiers.TrySplit(screenRecord.Id, out _, out var screenHome, out var screenName) && screenName.Length > 0)
        {
            var screenCamel = Naming.Camel(screenName);
            var screenPascal = Naming.Pascal(screenName);

            if (ContainsBoundedToken(stripped, $"{screenCamel}Permissions")
                || ContainsBoundedToken(stripped, $"{screenPascal}Permissions"))
            {
                return true;
            }

            if (screenHome is { Length: > 0 })
            {
                var homeCamel = Naming.Camel(screenHome);
                var homePascal = Naming.Pascal(screenHome);

                if (ContainsBoundedToken(stripped, $"{homeCamel}{screenPascal}Permissions")
                    || ContainsBoundedToken(stripped, $"{homePascal}{screenPascal}Permissions"))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Checks whether <paramref name="text"/> contains <paramref name="token"/> bounded by non-identifier characters.</summary>
    /// <param name="text">The comment-stripped source text.</param>
    /// <param name="token">The exact symbol token to locate.</param>
    /// <returns>True when a word-bounded occurrence exists.</returns>
    static bool ContainsBoundedToken(string text, string token)
    {
        var index = 0;

        while ((index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0)
        {
            var leftOk = index == 0 || !IsIdentChar(text[index - 1]);
            var rightPos = index + token.Length;
            var rightOk = rightPos >= text.Length || !IsIdentChar(text[rightPos]);

            if (leftOk && rightOk)
            {
                return true;
            }

            index += token.Length;
        }

        return false;
    }

    /// <summary>Whether <paramref name="ch"/> can appear inside an ASCII TypeScript/C# identifier.</summary>
    /// <param name="ch">The character to test.</param>
    /// <returns>True when identifier character.</returns>
    static bool IsIdentChar(char ch) =>
        (ch >= 'A' && ch <= 'Z')
        || (ch >= 'a' && ch <= 'z')
        || (ch >= '0' && ch <= '9')
        || ch is '_' or '$';

    /// <summary>Whether <paramref name="value"/> targets the specific use case <paramref name="ucId"/>.</summary>
    /// <param name="value">The fact use-case target or mark string.</param>
    /// <param name="ucId">The offered use-case identifier.</param>
    /// <returns>True when <paramref name="value"/> matches <paramref name="ucId"/>.</returns>
    static bool MatchesUseCaseNameOrMark(string value, string ucId)
    {
        if (value.Length == 0)
        {
            return false;
        }

        if (string.Equals(value, ucId, StringComparison.Ordinal))
        {
            return true;
        }

        if (Identifiers.TrySplitFacet(value, MarkVerb.Implements, out var baseId, out _)
            && string.Equals(baseId, ucId, StringComparison.Ordinal))
        {
            return true;
        }

        if (Identifiers.TrySplit(ucId, out _, out _, out var name) && name.Length > 0)
        {
            return string.Equals(value, name, StringComparison.Ordinal)
                || string.Equals(value, Naming.Camel(name), StringComparison.Ordinal)
                || string.Equals(value, Naming.Pascal(name), StringComparison.Ordinal);
        }

        return false;
    }

    /// <summary>Determines whether a <see cref="RefusalSwitchFact"/> covers the given offered use case.</summary>
    /// <param name="fact">The refusal switch fact.</param>
    /// <param name="ucId">The specific offered use case identifier being evaluated.</param>
    /// <param name="offered">All offered use case identifiers on the screen.</param>
    /// <param name="singleRefusalUseCase">Whether the screen offers only one refusal-bearing use case.</param>
    /// <param name="screenId">The screen record identifier.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <param name="routeDirs">The directories holding the screen's route files.</param>
    /// <returns>True when the switch covers <paramref name="ucId"/>.</returns>
    static bool MatchesUseCaseSwitch(
        RefusalSwitchFact fact,
        string ucId,
        HashSet<string> offered,
        bool singleRefusalUseCase,
        string screenId,
        List<ResolvedRouteFile> routeFiles,
        HashSet<string> routeDirs)
    {
        if (MatchesUseCaseNameOrMark(fact.UseCase, ucId))
        {
            return true;
        }

        if (fact.Marks is { Count: > 0 } marks)
        {
            if (marks.Any(mark => MatchesUseCaseNameOrMark(mark, ucId)))
            {
                return true;
            }
        }

        // If the switch explicitly names another use case (by id or offered token), do not apply it to ucId.
        if (fact.UseCase.Length > 0)
        {
            if (Identifiers.TrySplitFacet(fact.UseCase, MarkVerb.Implements, out var baseTarget, out _))
            {
                if (!string.Equals(baseTarget, screenId, StringComparison.Ordinal)
                    && !string.Equals(baseTarget, ucId, StringComparison.Ordinal))
                {
                    return false;
                }
            }
            else if (offered.Any(other => !string.Equals(other, ucId, StringComparison.Ordinal) && MatchesUseCaseNameOrMark(fact.UseCase, other)))
            {
                return false;
            }
        }

        if (fact.Marks is { Count: > 0 } && fact.Marks.Any(m =>
            Identifiers.TrySplitFacet(m, MarkVerb.Implements, out var baseMark, out _)
            && baseMark.StartsWith("use-case/", StringComparison.Ordinal)
            && !string.Equals(baseMark, ucId, StringComparison.Ordinal)))
        {
            return false;
        }

        if (fact.Marks is { Count: > 0 } && fact.Marks.Any(m =>
            Identifiers.TrySplitFacet(m, MarkVerb.Implements, out var baseMark, out _)
            && string.Equals(baseMark, screenId, StringComparison.Ordinal)))
        {
            return true;
        }

        if (!singleRefusalUseCase)
        {
            return false;
        }

        var full = Path.GetFullPath(fact.File);

        if (routeFiles.Any(r => string.Equals(r.AbsolutePath, full, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var dir = Path.GetDirectoryName(full);
        return dir is not null && routeDirs.Contains(dir);
    }

    /// <summary>Collects expected invalidated query use-case IDs per offered command use case from YAML, OpenAPI, and generated hooks.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <returns>Expected query use-case ids keyed by command use-case id.</returns>
    static Dictionary<string, HashSet<string>> ExpectedInvalidationsByCommand(ProjectModel model, Record screenRecord)
    {
        var expected = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var offered = screenRecord.Ids(RecordFields.Offers);
        var offeredSet = new HashSet<string>(offered, StringComparer.Ordinal);

        void AddExpected(string cmdId, IEnumerable<string> queries)
        {
            if (!offeredSet.Contains(cmdId))
            {
                return;
            }

            if (!expected.TryGetValue(cmdId, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                expected[cmdId] = set;
            }

            set.UnionWith(queries);
        }

        foreach (var ucId in offered)
        {
            if (model.ById.TryGetValue(ucId, out var uc))
            {
                var yamlInvalidates = uc.Ids("invalidates");

                if (yamlInvalidates.Count > 0)
                {
                    AddExpected(ucId, yamlInvalidates);
                }
            }
        }

        // Check OpenAPI x-litespec-invalidates across configured contracts.
        var contracts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (model.Config.ContractPath is { Length: > 0 } rootContract)
        {
            contracts.Add(Path.GetFullPath(rootContract));
        }

        foreach (var fe in model.Config.Frontends)
        {
            if (fe.Client?.Contract is { Length: > 0 } clientContract)
            {
                contracts.Add(Path.GetFullPath(clientContract));
            }
        }

        foreach (var contract in contracts)
        {
            var index = OpenApiMetadataReader.ForContract(model, contract);

            foreach (var ucId in offered)
            {
                if (index.OperationsByUseCase.TryGetValue(ucId, out var op) && op.Invalidates.Count > 0)
                {
                    AddExpected(ucId, op.Invalidates);
                }
            }
        }

        // Check generated use-case-hooks.generated.ts invalidates lists.
        foreach (var hooksFile in HooksFilesOf(model))
        {
            string text;

            try
            {
                text = File.ReadAllText(hooksFile);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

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

                if (list.Success)
                {
                    var items = StringLiteral.Matches(list.Groups["items"].Value).Select(m => m.Groups["value"].Value);
                    AddExpected(id.Groups["id"].Value, items);
                }
            }
        }

        return expected;
    }

    /// <summary>Finds generated hooks files on disk: workspace client folder, sync target, then each Svelte frontend default hooks file.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>Existing distinct hooks file paths.</returns>
    static List<string> HooksFilesOf(ProjectModel model)
    {
        var files = new List<string>();

        void Add(string candidate)
        {
            var full = Path.GetFullPath(candidate);

            if (File.Exists(full) && !files.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                files.Add(full);
            }
        }

        if (Sync.SyncPlan.WorkspaceClientLitespecFolder(model) is { } workspaceFolder)
        {
            Add(Path.Combine(workspaceFolder, "use-case-hooks.generated.ts"));
        }

        var target = model.Config.Sync.FirstOrDefault(candidate => candidate.Kind == "svelte-use-case-hooks");

        if (target is not null)
        {
            var folder = Path.GetFullPath(Path.Combine(model.Config.Root, target.Path.Replace('/', Path.DirectorySeparatorChar)));
            Add(Path.Combine(folder, "use-case-hooks.generated.ts"));
        }

        foreach (var frontend in model.Config.Frontends.Where(f => string.Equals(f.Platform, "svelte", StringComparison.OrdinalIgnoreCase)))
        {
            Add(Path.Combine(frontend.Path, "src", "lib", "litespec", "use-case-hooks.generated.ts"));
        }

        return files;
    }

    /// <summary>Whether an <see cref="InvalidationFact"/> belongs to the given command use case or a single-mutation screen route.</summary>
    /// <param name="fact">The invalidation fact.</param>
    /// <param name="commandId">The command use case identifier.</param>
    /// <param name="routeFiles">The screen's route files.</param>
    /// <param name="isSingleMutation">Whether the screen offers only a single mutation.</param>
    /// <returns>True when the fact corresponds to the command.</returns>
    static bool MatchesCommand(InvalidationFact fact, string commandId, List<ResolvedRouteFile> routeFiles, bool isSingleMutation)
    {
        if (string.Equals(fact.Command, commandId, StringComparison.Ordinal))
        {
            return true;
        }

        if (Identifiers.TrySplit(commandId, out _, out _, out var name) && name.Length > 0)
        {
            if (string.Equals(fact.Command, name, StringComparison.Ordinal)
                || string.Equals(fact.Command, Naming.Camel(name), StringComparison.Ordinal)
                || string.Equals(fact.Command, Naming.Pascal(name), StringComparison.Ordinal))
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
        }

        if (!isSingleMutation)
        {
            return false;
        }

        var full = Path.GetFullPath(fact.File);
        return routeFiles.Any(r => string.Equals(r.AbsolutePath, full, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether the collected invalidation tokens cover the target query use case.</summary>
    /// <param name="tokens">The invalidated token names.</param>
    /// <param name="queryId">The expected query use-case identifier.</param>
    /// <returns>True when covered.</returns>
    static bool InvalidatesQuery(HashSet<string> tokens, string queryId)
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
        var pascal = Naming.Pascal(name);
        return tokens.Contains(name)
            || tokens.Contains(camel)
            || tokens.Contains(camel + "Keys")
            || tokens.Contains(pascal + "Keys")
            || tokens.Contains(camel + "QueryKey");
    }

    /// <summary>Resolves absolute and relative paths for each <see cref="CodeScreen"/>.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="routes">The matching code screens.</param>
    /// <returns>Resolved route file descriptors.</returns>
    static List<ResolvedRouteFile> ResolveRouteFiles(ConsumerConfig config, List<CodeScreen> routes)
    {
        var resolved = new List<ResolvedRouteFile>();

        foreach (var route in routes)
        {
            var frontendRoot = config.Frontends
                .FirstOrDefault(f => string.Equals(f.Name, route.Frontend, StringComparison.Ordinal))
                ?.Path;

            if (frontendRoot is null || route.File.Length == 0)
            {
                continue;
            }

            var full = Path.GetFullPath(Path.Combine(frontendRoot, route.File.Replace('/', Path.DirectorySeparatorChar)));
            var rel = SlashedRelative(config.Root, full);
            resolved.Add(new ResolvedRouteFile(route.Frontend, route.Route, full, rel, route.Line > 0 ? route.Line : 1));
        }

        return resolved;
    }

    /// <summary>Picks the primary file and line for screen-level gaps: first route file, else screen YAML record.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <returns>The relative path and 1-based line number.</returns>
    static (string File, int Line) DefaultLocation(ConsumerConfig config, Record screenRecord, List<ResolvedRouteFile> routeFiles)
    {
        if (routeFiles.Count > 0)
        {
            return (routeFiles[0].RelativePath, routeFiles[0].Line);
        }

        var rel = screenRecord.File.Length > 0 ? SlashedRelative(config.Root, screenRecord.File) : "";
        return (rel, screenRecord.Line > 0 ? screenRecord.Line : 1);
    }

    /// <summary>Formats a consumer-relative path with forward slashes.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="path">The absolute file path.</param>
    /// <returns>The slashed relative path.</returns>
    static string SlashedRelative(string root, string path) =>
        PathText.Relative(root, path).Replace('\\', '/');

    /// <summary>Renders the screen gap fix packet as JSON.</summary>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <param name="gaps">The ordered screen gaps.</param>
    /// <returns>The JSON string.</returns>
    static string RenderJson(Record screenRecord, List<ResolvedRouteFile> routeFiles, List<ScreenGap> gaps)
    {
        var gapArray = new JsonArray();

        foreach (var gap in gaps)
        {
            gapArray.Add((JsonNode)new JsonObject
            {
                ["kind"] = gap.Kind,
                ["file"] = gap.File,
                ["line"] = gap.Line,
                ["subject"] = gap.Subject,
                ["message"] = gap.Message,
                ["fix"] = gap.Fix,
            });
        }

        return CliJson.Serialize(new JsonObject
        {
            ["screenId"] = screenRecord.Id,
            ["route"] = screenRecord.Field(RecordFields.Route),
            ["files"] = CliJson.Strings([.. routeFiles.Select(r => r.RelativePath).Distinct(StringComparer.Ordinal)]),
            ["gapCount"] = gaps.Count,
            ["gaps"] = gapArray,
        });
    }

    /// <summary>Renders the screen gap fix packet as human-readable text capped at <see cref="ServeTools.OutputCap"/>.</summary>
    /// <param name="screenRecord">The screen record.</param>
    /// <param name="routeFiles">The resolved route files.</param>
    /// <param name="gaps">The ordered screen gaps.</param>
    /// <returns>The formatted text report.</returns>
    static string RenderText(Record screenRecord, List<ResolvedRouteFile> routeFiles, List<ScreenGap> gaps)
    {
        var lines = new List<string>
        {
            $"Screen gaps for {screenRecord.Id}: {gaps.Count} gaps",
        };

        if (routeFiles.Count > 0)
        {
            lines.Add($"Routes: {string.Join(", ", routeFiles.Select(r => $"{r.Route} ({r.RelativePath})"))}");
        }

        foreach (var gap in gaps)
        {
            lines.Add($"- {gap.File}:{gap.Line} [{gap.Kind}] {gap.Subject}: {gap.Message}");
            lines.Add($"  fix: {gap.Fix}");
        }

        return ServeTools.CapItems(lines);
    }

    /// <summary>One resolved route file for a screen.</summary>
    /// <param name="Frontend">The frontend name.</param>
    /// <param name="Route">The route path.</param>
    /// <param name="AbsolutePath">The absolute file path.</param>
    /// <param name="RelativePath">The consumer-relative forward-slashed file path.</param>
    /// <param name="Line">The 1-based line number.</param>
    sealed record ResolvedRouteFile(string Frontend, string Route, string AbsolutePath, string RelativePath, int Line);

    /// <summary>One structured screen gap with file, line, subject, and fix recommendation.</summary>
    /// <param name="Kind">One of the six closed gap kinds.</param>
    /// <param name="File">The consumer-relative file path.</param>
    /// <param name="Line">The 1-based line number.</param>
    /// <param name="Subject">The missing use case, permission, refusal code, or query.</param>
    /// <param name="Message">The gap description.</param>
    /// <param name="Fix">The actionable fix instruction.</param>
    sealed record ScreenGap(string Kind, string File, int Line, string Subject, string Message, string Fix);
}
