using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The frontend refusal checks: every refusal switch in a frontend route or slice handles each
///     refusal code the use case it serves declares, or the offered use cases of the screen it sits in.
/// </summary>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
internal static class FrontendRefusalChecks
{
    /// <summary>Reports frontend-refusal-unhandled for each declared refusal code no switch handles.</summary>
    /// <param name="model">The loaded project model that holds the declared frontends and the frontend data facts.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var facts = ModelBuilder.FrontendCodingFactsOf(model);
        CheckSwitches(model, facts.RefusalSwitches, findings);
    }

    /// <summary>Reports each declared refusal code the switches for one use case or screen leave unhandled.</summary>
    /// <param name="model">The loaded project model that holds every use case, screen and result record.</param>
    /// <param name="switches">The refusal switches the frontend readers found.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void CheckSwitches(ProjectModel model, IReadOnlyList<RefusalSwitchFact> switches, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: true)
            || switches.Count == 0)
        {
            return;
        }

        var declaredByUseCase = DeclaredRefusalsByUseCase(model);
        var useCaseByToken = RecordsByNameToken(model, RecordTypes.UseCase);
        var screenByToken = RecordsByNameToken(model, RecordTypes.Screen);
        var groups = new Dictionary<string, RefusalGroup>(StringComparer.Ordinal);

        foreach (var fact in switches
            .OrderBy(candidate => candidate.File, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Line))
        {
            var target = ResolveTarget(model, fact, useCaseByToken, screenByToken);

            if (target is null)
            {
                continue;
            }

            if (!groups.TryGetValue(target.Key, out var group))
            {
                group = new RefusalGroup(target.Key, target.Id, target.IsScreen, fact.File, fact.Line);
                groups.Add(target.Key, group);
            }

            group.Handled.UnionWith(fact.HandledCodes);
            group.UsesSharedPresenter |= fact.UsesSharedPresenter;
        }

        foreach (var group in groups.Values
            .OrderBy(candidate => candidate.File, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Line)
            .ThenBy(candidate => candidate.Key, StringComparer.Ordinal))
        {
            if (group.UsesSharedPresenter)
            {
                continue;
            }

            var declared = group.IsScreen
                ? DeclaredRefusalsOfScreen(model, group.Id, declaredByUseCase)
                : declaredByUseCase.GetValueOrDefault(group.Id, []);

            foreach (var code in declared.Order(StringComparer.Ordinal))
            {
                if (group.Handled.Contains(code))
                {
                    continue;
                }

                var message = group.IsScreen
                    ? $"Refusal handling for screen '{group.Id}' does not cover refusal '{code}', which an offered use case declares."
                    : $"Refusal handling for '{group.Id}' does not cover refusal '{code}', which the use case declares.";

                findings.Add(new Finding(
                    "frontend-refusal-unhandled",
                    message,
                    group.File,
                    group.Line,
                    code)
                {
                    Reader = Finding.TypeScriptReader,
                    ReaderIsQualified = model.TypeScriptQualified,
                });
            }
        }
    }

    /// <summary>Every refusal code each use case declares: its refusal results, its result entries, and its derived generic codes.</summary>
    /// <param name="model">The loaded project model that holds every use case and result record.</param>
    /// <returns>The declared refusal codes by use case identifier.</returns>
    private static Dictionary<string, HashSet<string>> DeclaredRefusalsByUseCase(ProjectModel model)
    {
        var declared = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase).OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var codes = new HashSet<string>(StringComparer.Ordinal);

            foreach (var entry in useCase.Objects(RecordFields.Results))
            {
                if (TextOf(entry, RecordFields.Outcome) == "refusal"
                    && RefusalCode.CodeOf(TextOf(entry, RecordFields.Refusal)) is { } code)
                {
                    codes.Add(code);
                }
            }

            if (model.DerivedRefusals.TryGetValue(useCase.Id, out var derived))
            {
                foreach (var code in derived)
                {
                    codes.Add(code switch
                    {
                        "forbidden" => model.Config.ForbiddenCode,
                        "invalid-input" => model.Config.InvalidInputCode,
                        _ => code,
                    });
                }
            }

            declared[useCase.Id] = codes;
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

    /// <summary>The refusal codes the use cases one screen offers declare.</summary>
    /// <param name="model">The loaded project model that holds the screen record.</param>
    /// <param name="screenId">The screen identifier the switches serve.</param>
    /// <param name="declaredByUseCase">The declared refusal codes by use case identifier.</param>
    /// <returns>The union of the offered use cases' declared codes.</returns>
    private static HashSet<string> DeclaredRefusalsOfScreen(
        ProjectModel model,
        string screenId,
        Dictionary<string, HashSet<string>> declaredByUseCase)
    {
        var codes = new HashSet<string>(StringComparer.Ordinal);

        if (model.ById.TryGetValue(screenId, out var screen))
        {
            foreach (var useCaseId in screen.Ids(RecordFields.Offers))
            {
                if (declaredByUseCase.TryGetValue(useCaseId, out var offered))
                {
                    codes.UnionWith(offered);
                }
            }
        }

        return codes;
    }

    /// <summary>The use case or screen one switch serves: by its exact identifier, by its frontend marks, by the name it reports, by the refusal copy helper name it reports, by its module folder, by a generated per-use-case slice file under its screen folder, or by its screen slice folder.</summary>
    /// <param name="model">The loaded project model that holds every record by identifier.</param>
    /// <param name="fact">The refusal switch the frontend reader found.</param>
    /// <param name="useCaseByToken">The use case identifiers by their name tokens.</param>
    /// <param name="screenByToken">The screen identifiers by their name tokens.</param>
    /// <returns>The resolved target, or null when the switch names no declared use case or screen.</returns>
    private static RefusalTarget? ResolveTarget(
        ProjectModel model,
        RefusalSwitchFact fact,
        Dictionary<string, string> useCaseByToken,
        Dictionary<string, string> screenByToken)
    {
        if (TryResolveExactMark(model, fact.UseCase, out var directTarget))
        {
            return directTarget;
        }

        if (fact.Marks is { Count: > 0 } marks)
        {
            if (fact.Facet is { Length: > 0 } facet
                && TryResolveFromMarks(model, marks, record => true, markFacet => string.Equals(markFacet, facet, StringComparison.Ordinal), out var facetMatched))
            {
                return facetMatched;
            }

            if (TryResolveFromMarks(
                model,
                marks,
                record => record.Type == RecordTypes.UseCase,
                markFacet => string.Equals(markFacet, "refusal-handler", StringComparison.Ordinal),
                out var refusalHandler))
            {
                return refusalHandler;
            }

            if (TryResolveFromMarks(
                model,
                marks,
                record => record.Type == RecordTypes.Screen,
                markFacet => markFacet is null or "route" or "cell" or "permission-gate" or "prefetch" or "refusal-handler",
                out var screenMark))
            {
                return screenMark;
            }
        }

        if (fact.UseCase.Length > 0 && useCaseByToken.TryGetValue(fact.UseCase, out var byName))
        {
            return new RefusalTarget("use-case:" + byName, byName, false);
        }

        if (TryResolveRefusalCopyName(fact.UseCase, useCaseByToken, out var byCopyName))
        {
            return byCopyName;
        }

        var segments = fact.File.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, '/'],
            StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length >= 2)
        {
            var folder = segments[^2];

            if (HasSegment(segments, "modules")
                && useCaseByToken.TryGetValue(folder, out var byFolder))
            {
                return new RefusalTarget("use-case:" + byFolder, byFolder, false);
            }

            var screensAt = Array.IndexOf(segments, "screens");

            if (screensAt >= 0 && screensAt + 1 < segments.Length - 1
                && screenByToken.TryGetValue(segments[screensAt + 1], out var screenId))
            {
                if (TryResolveSplitSlice(model, screenId, segments, useCaseByToken, out var sliceTarget))
                {
                    return sliceTarget;
                }

                return new RefusalTarget("screen:" + screenId, screenId, true);
            }
        }

        return null;
    }

    /// <summary>Resolves a generated refusal copy helper name to the use case it serves: the name after the <c>refusalCopyFor</c> prefix is the Pascal form of the use-case name.</summary>
    /// <param name="useCase">The enclosing function name the frontend reader reports for the switch.</param>
    /// <param name="useCaseByToken">The use case identifiers by their name tokens.</param>
    /// <param name="target">The resolved refusal target when found.</param>
    /// <returns>True when the helper name names a declared use case; otherwise false.</returns>
    private static bool TryResolveRefusalCopyName(
        string useCase,
        Dictionary<string, string> useCaseByToken,
        out RefusalTarget? target)
    {
        target = null;
        const string prefix = "refusalCopyFor";

        if (!useCase.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var remainder = useCase[prefix.Length..];

        if (remainder.Length == 0
            || !useCaseByToken.TryGetValue(remainder, out var useCaseId))
        {
            return false;
        }

        target = new RefusalTarget("use-case:" + useCaseId, useCaseId, false);
        return true;
    }

    /// <summary>Resolves a generated per-use-case slice file under a screen folder to that use case: a <c>commands/{stem}.generated.ts</c> or <c>queries/{stem}.generated.ts</c> file serves only the use case its stem names, which the screen offers, rather than every offered use case of the screen.</summary>
    /// <param name="model">The loaded project model that holds the screen and use case records.</param>
    /// <param name="screenId">The screen identifier the slice folder sits in.</param>
    /// <param name="segments">The file path segments of the switch file.</param>
    /// <param name="useCaseByToken">The use case identifiers by their name tokens.</param>
    /// <param name="target">The resolved refusal target when found.</param>
    /// <returns>True when the file is a generated per-use-case slice naming a declared use case; otherwise false.</returns>
    private static bool TryResolveSplitSlice(
        ProjectModel model,
        string screenId,
        string[] segments,
        Dictionary<string, string> useCaseByToken,
        out RefusalTarget? target)
    {
        target = null;
        const string suffix = ".generated.ts";
        var folder = segments[^2];
        var fileName = segments[^1];

        if ((folder != "commands" && folder != "queries")
            || !fileName.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        var stem = fileName[..^suffix.Length];

        if (stem.Length > 0
            && model.ById.TryGetValue(screenId, out var screen))
        {
            foreach (var offeredId in screen.Ids(RecordFields.Offers))
            {
                if (Identifiers.TrySplit(offeredId, out _, out _, out var offeredName)
                    && offeredName.Length > 0
                    && model.ById.TryGetValue(offeredId, out var offered)
                    && offered.Type == RecordTypes.UseCase
                    && (offeredName == stem
                        || Naming.Camel(offeredName) == stem
                        || Naming.Pascal(offeredName) == stem))
                {
                    target = new RefusalTarget("use-case:" + offeredId, offeredId, false);
                    return true;
                }
            }
        }

        if (stem.Length > 0 && useCaseByToken.TryGetValue(stem, out var byStem))
        {
            target = new RefusalTarget("use-case:" + byStem, byStem, false);
            return true;
        }

        return false;
    }

    /// <summary>Resolves a raw mark or identifier string to an exact declared use case or screen target.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="raw">The raw mark or identifier text.</param>
    /// <param name="target">The resolved refusal target when found.</param>
    /// <returns>True when the identifier names a declared use case or screen; otherwise false.</returns>
    private static bool TryResolveExactMark(ProjectModel model, string raw, out RefusalTarget? target)
    {
        target = null;

        if (string.IsNullOrEmpty(raw)
            || !Identifiers.TrySplitFacet(raw, MarkVerb.Implements, out var baseId, out _)
            || !model.ById.TryGetValue(baseId, out var exact))
        {
            return false;
        }

        if (exact.Type == RecordTypes.UseCase)
        {
            target = new RefusalTarget("use-case:" + exact.Id, exact.Id, false);
            return true;
        }

        if (exact.Type == RecordTypes.Screen)
        {
            target = new RefusalTarget("screen:" + exact.Id, exact.Id, true);
            return true;
        }

        return false;
    }

    /// <summary>Finds the first mark matching the record and facet predicates that resolves to a declared use case or screen.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="marks">The mark values carried by the file.</param>
    /// <param name="recordMatches">Predicate for the resolved record.</param>
    /// <param name="facetMatches">Predicate for the split mark facet.</param>
    /// <param name="target">The resolved refusal target when found.</param>
    /// <returns>True when a matching mark resolved; otherwise false.</returns>
    private static bool TryResolveFromMarks(
        ProjectModel model,
        IReadOnlyList<string> marks,
        Func<LiteSpec.Cli.Model.Records.Record, bool> recordMatches,
        Func<string?, bool> facetMatches,
        out RefusalTarget? target)
    {
        target = null;

        foreach (var mark in marks)
        {
            if (string.IsNullOrEmpty(mark)
                || !Identifiers.TrySplitFacet(mark, MarkVerb.Implements, out var baseId, out var facet)
                || !facetMatches(facet)
                || !model.ById.TryGetValue(baseId, out var record)
                || !recordMatches(record))
            {
                continue;
            }

            if (record.Type == RecordTypes.UseCase)
            {
                target = new RefusalTarget("use-case:" + record.Id, record.Id, false);
                return true;
            }

            if (record.Type == RecordTypes.Screen)
            {
                target = new RefusalTarget("screen:" + record.Id, record.Id, true);
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the path segments hold the segment.</summary>
    /// <param name="segments">The file path segments.</param>
    /// <param name="segment">The segment to find.</param>
    /// <returns>True when a segment matches exactly; otherwise false.</returns>
    private static bool HasSegment(string[] segments, string segment)
    {
        foreach (var candidate in segments)
        {
            if (string.Equals(candidate, segment, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every record of one type by each name token its identifier yields: the kebab name and its camel and Pascal forms.</summary>
    /// <param name="model">The loaded project model that holds the records.</param>
    /// <param name="type">The record type to index.</param>
    /// <returns>The first record identifier by each token, in identifier order.</returns>
    private static Dictionary<string, string> RecordsByNameToken(ProjectModel model, string type)
    {
        var byToken = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var record in model.RecordsOfType(type).OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            byToken.TryAdd(name, record.Id);
            byToken.TryAdd(Naming.Camel(name), record.Id);
            byToken.TryAdd(Naming.Pascal(name), record.Id);
        }

        return byToken;
    }

    /// <summary>Reads one string member of a JSON object, or an empty string when it is missing or not a string.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or an empty string.</returns>
    private static string TextOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>One switch target: its group key, its record identifier, and whether it is a screen.</summary>
    /// <param name="Key">The group key that collects every switch for the target.</param>
    /// <param name="Id">The use case or screen identifier.</param>
    /// <param name="IsScreen">Whether the target is a screen rather than a use case.</param>
    private sealed record RefusalTarget(string Key, string Id, bool IsScreen);

    /// <summary>Every switch one use case or screen carries: the codes they handle together and their first place.</summary>
    private sealed class RefusalGroup
    {
        /// <summary>Initializes a new instance of the <see cref="RefusalGroup" /> class.</summary>
        /// <param name="key">The group key that collects every switch for the target.</param>
        /// <param name="id">The use case or screen identifier.</param>
        /// <param name="isScreen">Whether the target is a screen rather than a use case.</param>
        /// <param name="file">The first switch file in the group.</param>
        /// <param name="line">The first switch line in the group.</param>
        public RefusalGroup(string key, string id, bool isScreen, string file, int line)
        {
            Key = key;
            Id = id;
            IsScreen = isScreen;
            File = file;
            Line = line;
        }

        /// <summary>Gets the group key that collects every switch for the target.</summary>
        public string Key { get; }

        /// <summary>Gets the use case or screen identifier.</summary>
        public string Id { get; }

        /// <summary>Gets a value indicating whether the target is a screen rather than a use case.</summary>
        public bool IsScreen { get; }

        /// <summary>Gets the first switch file in the group.</summary>
        public string File { get; }

        /// <summary>Gets the first switch line in the group.</summary>
        public int Line { get; }

        /// <summary>Gets the refusal codes every switch in the group handles.</summary>
        public HashSet<string> Handled { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets or sets a value indicating whether any switch in the group delegates to the shared refusal presenter.</summary>
        public bool UsesSharedPresenter { get; set; }
    }
}
