using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The detail level checks: browser navigation stays within its detail level limits, every
///     named detail level is declared, every flow step stays reachable at its actor's default
///     level, and default-level screens show glossary terms by their plain labels.
/// </summary>
/// <follows>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</follows>
/// <follows>litespec/core/ui-ia#keep-required-steps-on-the-default-level</follows>
/// <follows>litespec/core/ui-ia#add-detail-without-removing-default-content</follows>
/// <follows>litespec/core/ui-ia#use-plain-labels-on-default-level-screens</follows>
internal static class UiDetailLevelChecks
{
    /// <summary>The field holding the navigation items of a group.</summary>
    private const string ItemsField = "items";

    /// <summary>The field holding the label of a navigation item.</summary>
    private const string LabelField = "label";

    /// <summary>The field holding the screen of a navigation item.</summary>
    private const string ScreenField = "screen";

    /// <summary>The field holding the route of a navigation item.</summary>
    private const string RouteField = "route";

    /// <summary>The field holding the name of a navigation group or a screen state.</summary>
    private const string NameField = "name";

    /// <summary>The field holding what a screen state shows.</summary>
    private const string ShowsField = "shows";

    /// <summary>The most navigation groups a primary sidebar holds.</summary>
    private const int MaxNavigationGroups = 4;

    /// <summary>The most navigation groups a primary sidebar shows at the default level.</summary>
    private const int MaxDefaultNavigationGroups = 3;

    /// <summary>The most navigation groups higher levels add to a primary sidebar.</summary>
    private const int MaxAddedNavigationGroups = 1;

    /// <summary>The most navigation items shown at the default level on a primary sidebar.</summary>
    private const int MaxDefaultNavigationItems = 10;

    /// <summary>One declared detail level: its identifier and the actors it serves.</summary>
    /// <param name="Id">The level identifier the navigation groups, items and screen states name.</param>
    /// <param name="Audiences">The actor identifiers the level serves, empty when it serves every audience.</param>
    private sealed record Level(string Id, IReadOnlyList<string> Audiences);

    /// <summary>Reports record-invalid, detail-level-unknown, step-default-screen-missing, term-specialist-shown and term-plain-label-missing.</summary>
    /// <param name="model">The loaded project model that holds every entry point, screen, flow and glossary term.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        CheckNavigationLevels(model, findings);
        CheckDetailLevelUnknown(model, findings);
        CheckStepDefaultScreen(model, findings);
        CheckDefaultLevelWording(model, findings);
    }

    /// <summary>Reports each browser entry point whose declared navigation exceeds the detail level limits.</summary>
    /// <param name="model">The loaded project model that holds every entry point.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckNavigationLevels(ProjectModel model, List<Finding> findings)
    {
        foreach (var point in model.Records
            .Where(record => record.Type == RecordTypes.EntryPoint
                && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal))
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var levels = LevelsOf(point);
            var groups = point.Objects(RecordFields.Navigation);

            if (groups.Count == 0)
            {
                continue;
            }

            var defaultGroups = groups.Count(group => EffectiveIndex(levels, group, 0) == 0);
            var higherGroups = groups.Count(group => EffectiveIndex(levels, group, 0) > 0);
            var defaultItems = groups
                .Sum(group => ItemsOf(group).Count(item => EffectiveIndex(levels, item, EffectiveIndex(levels, group, 0)) == 0));
            var breaches = new List<string>();

            if (groups.Count > MaxNavigationGroups)
            {
                breaches.Add($"{groups.Count} groups");
            }

            if (defaultGroups > MaxDefaultNavigationGroups)
            {
                breaches.Add($"{defaultGroups} groups at the default level");
            }

            if (higherGroups > MaxAddedNavigationGroups)
            {
                breaches.Add($"{higherGroups} groups above the default level");
            }

            if (defaultItems > MaxDefaultNavigationItems)
            {
                breaches.Add($"{defaultItems} default items");
            }

            if (breaches.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "record-invalid",
                $"Entry point '{point.Id}' declares navigation with {string.Join(", ", breaches)}; keep at most {MaxNavigationGroups} groups, {MaxDefaultNavigationGroups} groups at the default level, {MaxAddedNavigationGroups} group added by higher levels and {MaxDefaultNavigationItems} default items.",
                point.File, point.Line, SubjectOf(point)));
        }
    }

    /// <summary>Reports each navigation group, item and screen state naming a detail level its entry point does not declare.</summary>
    /// <param name="model">The loaded project model that holds every entry point and screen.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDetailLevelUnknown(ProjectModel model, List<Finding> findings)
    {
        foreach (var point in model.Records
            .Where(record => record.Type == RecordTypes.EntryPoint
                && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal))
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var known = new HashSet<string>(LevelsOf(point).Select(level => level.Id), StringComparer.Ordinal);

            foreach (var group in point.Objects(RecordFields.Navigation))
            {
                if (StringOf(group, RecordFields.DetailLevel) is { Length: > 0 } groupLevel && !known.Contains(groupLevel))
                {
                    findings.Add(new Finding(
                        "detail-level-unknown",
                        $"Entry point '{point.Id}' names unknown detail level '{groupLevel}' on navigation group '{StringOf(group, NameField) ?? "?"}'.",
                        point.File, point.Line, SubjectOf(point)));
                }

                foreach (var item in ItemsOf(group))
                {
                    if (StringOf(item, RecordFields.DetailLevel) is { Length: > 0 } itemLevel && !known.Contains(itemLevel))
                    {
                        findings.Add(new Finding(
                            "detail-level-unknown",
                            $"Entry point '{point.Id}' names unknown detail level '{itemLevel}' on navigation item '{StringOf(item, LabelField) ?? StringOf(item, ScreenField) ?? StringOf(item, RouteField) ?? "?"}'.",
                            point.File, point.Line, SubjectOf(point)));
                    }

                    foreach (var child in ChildrenOf(item))
                    {
                        if (StringOf(child, RecordFields.DetailLevel) is { Length: > 0 } childLevel && !known.Contains(childLevel))
                        {
                            findings.Add(new Finding(
                                "detail-level-unknown",
                                $"Entry point '{point.Id}' names unknown detail level '{childLevel}' on navigation item '{StringOf(child, LabelField) ?? StringOf(child, ScreenField) ?? StringOf(child, RouteField) ?? "?"}'.",
                                point.File, point.Line, SubjectOf(point)));
                        }
                    }
                }
            }

            foreach (var screen in ScreenRecords(model)
                .Where(screen => string.Equals(FrontendRecords.EntryPointOf(screen), point.Id, StringComparison.Ordinal))
                .OrderBy(screen => screen.Id, StringComparer.Ordinal))
            {
                foreach (var state in screen.Objects(RecordFields.States))
                {
                    if (StringOf(state, RecordFields.DetailLevel) is { Length: > 0 } stateLevel && !known.Contains(stateLevel))
                    {
                        findings.Add(new Finding(
                            "detail-level-unknown",
                            $"Screen '{screen.Id}' names unknown detail level '{stateLevel}' on state '{StringOf(state, NameField) ?? "?"}'.",
                            screen.File, screen.Line, SubjectOf(screen)));
                    }
                }
            }
        }
    }

    /// <summary>Reports each flow step whose actor cannot reach any serving screen at the actor's default detail level.</summary>
    /// <param name="model">The loaded project model that holds every flow, screen and entry point.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStepDefaultScreen(ProjectModel model, List<Finding> findings)
    {
        foreach (var flow in model.Records
            .Where(record => record.Type == RecordTypes.Flow)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            foreach (var step in StepEntries(flow).OrderBy(entry => entry.Id, StringComparer.Ordinal))
            {
                if (step.Id.Length == 0 || step.Actor.Length == 0)
                {
                    continue;
                }

                var serving = ScreenRecords(model)
                    .Where(screen => screen.Ids(RecordFields.Serves).Contains(step.Id, StringComparer.Ordinal))
                    .ToList();

                if (serving.Count == 0)
                {
                    continue;
                }

                foreach (var screens in serving
                    .Where(screen => FrontendRecords.EntryPointOf(screen) is { Length: > 0 })
                    .GroupBy(screen => FrontendRecords.EntryPointOf(screen)!)
                    .OrderBy(group => group.Key, StringComparer.Ordinal))
                {
                    if (!model.ById.TryGetValue(screens.Key, out var point)
                        || point.Type != RecordTypes.EntryPoint
                        || !string.Equals(point.Field(RecordFields.Kind), "browser", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var levels = LevelsOf(point);

                    if (levels.Count == 0)
                    {
                        continue;
                    }

                    var byId = ScreensById(model, point);
                    var atDefault = screens.Where(screen => ReachableAt(screen, point, levels, byId, DefaultIndex(levels, step.Actor))).ToList();

                    if (atDefault.Count > 0)
                    {
                        continue;
                    }

                    findings.Add(new Finding(
                        "step-default-screen-missing",
                        $"Flow step '{step.Id}' for '{step.Actor}' is served only above the actor's default detail level on entry point '{point.Id}'.",
                        flow.File, flow.Line, step.Id));
                }
            }
        }
    }

    /// <summary>Reports each default-level screen showing a specialist wording and each used term missing its plain labels.</summary>
    /// <param name="model">The loaded project model that holds every entry point, screen and glossary term.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDefaultLevelWording(ProjectModel model, List<Finding> findings)
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);

        foreach (var point in model.Records
            .Where(record => record.Type == RecordTypes.EntryPoint
                && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal))
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var levels = LevelsOf(point);

            if (levels.Count == 0)
            {
                continue;
            }

            var byId = ScreensById(model, point);

            foreach (var screen in ScreenRecords(model)
                .Where(screen => string.Equals(FrontendRecords.EntryPointOf(screen), point.Id, StringComparison.Ordinal))
                .OrderBy(screen => screen.Id, StringComparer.Ordinal))
            {
                if (!ReachableAt(screen, point, levels, byId, 0))
                {
                    continue;
                }

                var texts = DisplayTexts(screen, levels, 0);

                foreach (var termId in screen.Ids(RecordFields.Terms).Order(StringComparer.Ordinal))
                {
                    if (!model.ById.TryGetValue(termId, out var term) || term.Type != RecordTypes.Term)
                    {
                        continue;
                    }

                    var plainLabels = PlainLabelTexts(term);

                    if (plainLabels.Count == 0)
                    {
                        if (reported.Add(term.Id))
                        {
                            findings.Add(new Finding(
                                "term-plain-label-missing",
                                $"Glossary term '{term.Id}' is used at the default level of entry point '{point.Id}' and declares no plain labels.",
                                term.File, term.Line, SubjectOf(term)));
                        }

                        continue;
                    }

                    if (term.Title.Length > 0
                        && texts.Any(text => NamesOutside(text, term.Title, plainLabels, LabelTexts(term))))
                    {
                        findings.Add(new Finding(
                            "term-specialist-shown",
                            $"Screen '{screen.Id}' shows glossary term '{term.Id}' by its specialist wording at the default level of entry point '{point.Id}'.",
                            screen.File, screen.Line, SubjectOf(screen)));
                    }
                }
            }
        }
    }

    /// <summary>One flow step entry: its identifier and the actor who takes it.</summary>
    /// <param name="Id">The step identifier.</param>
    /// <param name="Actor">The actor identifier, empty when the step names none.</param>
    private sealed record StepEntry(string Id, string Actor);

    /// <summary>The step entries of a flow, each with its identifier and actor.</summary>
    /// <param name="flow">The flow record whose steps are read.</param>
    /// <returns>Each step entry of the flow, in step order.</returns>
    private static List<StepEntry> StepEntries(Record flow)
    {
        var entries = new List<StepEntry>();

        if (flow.Raw.ValueKind != JsonValueKind.Object
            || !flow.Raw.TryGetProperty(RecordFields.Steps, out var steps)
            || steps.ValueKind != JsonValueKind.Array)
        {
            return entries;
        }

        foreach (var step in steps.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
        {
            var id = StringOf(step, RecordFields.Id) ?? "";

            entries.Add(new StepEntry(id, StringOf(step, RecordFields.Actor) ?? ""));
        }

        return entries;
    }

    /// <summary>The declared detail levels of an entry point, in order.</summary>
    /// <param name="point">The entry point record whose levels are read.</param>
    /// <returns>Each declared level, empty when the entry point declares none.</returns>
    private static List<Level> LevelsOf(Record point)
    {
        var levels = new List<Level>();

        foreach (var entry in point.Objects(RecordFields.DetailLevels))
        {
            if (StringOf(entry, RecordFields.Id) is not { Length: > 0 } id)
            {
                continue;
            }

            levels.Add(new Level(id, StringsOf(entry, RecordFields.Audiences)));
        }

        return levels;
    }

    /// <summary>The index of one detail level, with no level reading as the default.</summary>
    /// <param name="levels">The declared levels in order.</param>
    /// <param name="id">The level identifier, or null for the default.</param>
    /// <returns>The level index, or -1 when the identifier names no declared level.</returns>
    private static int LevelIndex(IReadOnlyList<Level> levels, string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return 0;
        }

        for (var index = 0; index < levels.Count; index++)
        {
            if (string.Equals(levels[index].Id, id, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>The effective level index of a navigation group or item, falling back to its parent.</summary>
    /// <param name="levels">The declared levels in order.</param>
    /// <param name="entry">The navigation group or item to read.</param>
    /// <param name="parent">The parent index a group falls back to, or the group index an item falls back to.</param>
    /// <returns>The effective index, reading an unknown level as the default.</returns>
    private static int EffectiveIndex(IReadOnlyList<Level> levels, JsonElement entry, int parent)
    {
        var id = StringOf(entry, RecordFields.DetailLevel);

        // An entry with no level of its own is shown from the level of the group that holds it.
        if (string.IsNullOrEmpty(id))
        {
            return parent;
        }

        var index = LevelIndex(levels, id);

        return index < 0 ? 0 : index;
    }

    /// <summary>The default level index of one actor: the first level serving the actor, else the default.</summary>
    /// <param name="levels">The declared levels in order, holding at least one.</param>
    /// <param name="actor">The actor identifier.</param>
    /// <returns>The actor's default level index.</returns>
    private static int DefaultIndex(IReadOnlyList<Level> levels, string actor)
    {
        for (var index = 0; index < levels.Count; index++)
        {
            if (levels[index].Audiences.Contains(actor, StringComparer.Ordinal))
            {
                return index;
            }
        }

        return 0;
    }

    /// <summary>Whether a screen shows at one detail level on an entry point: through navigation, a led-to screen, or the start route.</summary>
    /// <param name="screen">The screen record whose reachability is read.</param>
    /// <param name="point">The entry point record holding the navigation.</param>
    /// <param name="levels">The declared levels in order.</param>
    /// <param name="screens">The entry point's screens by identifier.</param>
    /// <param name="index">The detail level index the person stands on.</param>
    /// <returns>True when the person reaches the screen at the level.</returns>
    private static bool ReachableAt(Record screen, Record point, IReadOnlyList<Level> levels, Dictionary<string, Record> screens, int index)
    {
        if (NavLevelOf(point, levels, screens, screen.Id) is { } at && at <= index)
        {
            return true;
        }

        if (IsStart(screen))
        {
            return true;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var next = new Queue<string>();

        foreach (var reached in ScreensAtOrBelow(point, levels, screens, index))
        {
            if (seen.Add(reached))
            {
                next.Enqueue(reached);
            }
        }

        while (next.Count > 0)
        {
            var current = next.Dequeue();

            if (string.Equals(current, screen.Id, StringComparison.Ordinal))
            {
                return true;
            }

            if (!screens.TryGetValue(current, out var from))
            {
                continue;
            }

            foreach (var target in from.Ids(RecordFields.LeadsTo))
            {
                if (screens.ContainsKey(target) && seen.Add(target))
                {
                    next.Enqueue(target);
                }
            }
        }

        return false;
    }

    /// <summary>The entry point's screens by identifier.</summary>
    /// <param name="model">The loaded project model that holds every screen.</param>
    /// <param name="point">The entry point record owning the screens.</param>
    /// <returns>Each screen of the entry point by identifier.</returns>
    private static Dictionary<string, Record> ScreensById(ProjectModel model, Record point)
    {
        var screens = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var screen in ScreenRecords(model))
        {
            if (string.Equals(FrontendRecords.EntryPointOf(screen), point.Id, StringComparison.Ordinal))
            {
                screens[screen.Id] = screen;
            }
        }

        return screens;
    }

    /// <summary>The lowest navigation level opening a screen, or null when no navigation item opens it.</summary>
    /// <param name="point">The entry point record holding the navigation.</param>
    /// <param name="levels">The declared levels in order.</param>
    /// <param name="screens">The entry point's screens by identifier, for items naming a route.</param>
    /// <param name="screenId">The screen identifier.</param>
    /// <returns>The lowest opening level index, or null.</returns>
    private static int? NavLevelOf(Record point, IReadOnlyList<Level> levels, Dictionary<string, Record> screens, string screenId)
    {
        int? open = null;

        foreach (var group in point.Objects(RecordFields.Navigation))
        {
            var groupIndex = EffectiveIndex(levels, group, 0);

            foreach (var item in ItemsOf(group))
            {
                var itemIndex = EffectiveIndex(levels, item, groupIndex);

                if (string.Equals(ScreenOfItem(item, screens), screenId, StringComparison.Ordinal)
                    && (open is null || itemIndex < open))
                {
                    open = itemIndex;
                }

                foreach (var child in ChildrenOf(item))
                {
                    if (!string.Equals(ScreenOfItem(child, screens), screenId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var childIndex = EffectiveIndex(levels, child, itemIndex);

                    if (open is null || childIndex < open)
                    {
                        open = childIndex;
                    }
                }
            }
        }

        return open;
    }

    /// <summary>The screens navigation opens at or below one detail level.</summary>
    /// <param name="point">The entry point record holding the navigation.</param>
    /// <param name="levels">The declared levels in order.</param>
    /// <param name="screens">The entry point's screens by identifier, for items naming a route.</param>
    /// <param name="index">The detail level index the person stands on.</param>
    /// <returns>Each screen identifier navigation opens at or below the level.</returns>
    private static List<string> ScreensAtOrBelow(Record point, IReadOnlyList<Level> levels, Dictionary<string, Record> screens, int index)
    {
        var open = new List<string>();

        foreach (var group in point.Objects(RecordFields.Navigation))
        {
            var groupIndex = EffectiveIndex(levels, group, 0);

            foreach (var item in ItemsOf(group))
            {
                var itemIndex = EffectiveIndex(levels, item, groupIndex);

                if (itemIndex <= index
                    && ScreenOfItem(item, screens) is { Length: > 0 } screenId)
                {
                    open.Add(screenId);
                }

                foreach (var child in ChildrenOf(item))
                {
                    if (EffectiveIndex(levels, child, itemIndex) <= index
                        && ScreenOfItem(child, screens) is { Length: > 0 } childScreenId)
                    {
                        open.Add(childScreenId);
                    }
                }
            }
        }

        return open;
    }

    /// <summary>
    ///     The screen a navigation item opens: the screen it names, or else the entry point's screen
    ///     whose route equals the route it names. An item may name either, as the schema allows.
    /// </summary>
    /// <param name="item">The navigation item.</param>
    /// <param name="screens">The entry point's screens by identifier.</param>
    /// <returns>The opened screen identifier, or null when the item opens no known screen.</returns>
    private static string? ScreenOfItem(JsonElement item, Dictionary<string, Record> screens)
    {
        if (StringOf(item, ScreenField) is { Length: > 0 } named)
        {
            return named;
        }

        if (StringOf(item, RouteField) is not { Length: > 0 } route)
        {
            return null;
        }

        return screens.Values
            .Where(screen => string.Equals(screen.Field(RecordFields.Route), route, StringComparison.Ordinal))
            .Select(screen => screen.Id)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>Whether the screen starts its entry point: its address is the root or the sign-in route.</summary>
    /// <param name="screen">The screen record whose address is read.</param>
    /// <returns>True when the address is the root or its last segment is sign-in; otherwise false.</returns>
    private static bool IsStart(Record screen)
    {
        if (screen.Field(RecordFields.Route) is not { Length: > 0 } address)
        {
            return false;
        }

        if (address.Trim() == "/")
        {
            return true;
        }

        var segments = address.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return segments.Length > 0 && segments[^1].Equals("sign-in", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The text a screen shows at one detail level: its title and job, and the shown states.</summary>
    /// <param name="screen">The screen record whose text is read.</param>
    /// <param name="levels">The declared levels in order.</param>
    /// <param name="index">The detail level index the person stands on.</param>
    /// <returns>Each shown copy of the screen at the level.</returns>
    private static List<string> DisplayTexts(Record screen, IReadOnlyList<Level> levels, int index)
    {
        var texts = new List<string>();

        if (screen.Title.Length > 0)
        {
            texts.Add(screen.Title);
        }

        if (screen.Field(RecordFields.Job) is { Length: > 0 } job)
        {
            texts.Add(job);
        }

        foreach (var state in screen.Objects(RecordFields.States))
        {
            if (LevelIndex(levels, StringOf(state, RecordFields.DetailLevel)) <= index
                && StringOf(state, ShowsField) is { Length: > 0 } shows)
            {
                texts.Add(shows);
            }
        }

        return texts;
    }

    /// <summary>The non-empty plain labels of a glossary term, across languages.</summary>
    /// <param name="term">The glossary term record whose plain labels are read.</param>
    /// <returns>Each declared plain label text.</returns>
    private static List<string> PlainLabelTexts(Record term)
    {
        var texts = new List<string>();

        if (term.Raw.ValueKind != JsonValueKind.Object
            || !term.Raw.TryGetProperty(RecordFields.PlainLabels, out var plainLabels)
            || plainLabels.ValueKind != JsonValueKind.Object)
        {
            return texts;
        }

        foreach (var label in plainLabels.EnumerateObject())
        {
            if (label.Value.ValueKind == JsonValueKind.String
                && label.Value.GetString() is { Length: > 0 } text
                && text.Trim().Length > 0)
            {
                texts.Add(text);
            }
        }

        return texts;
    }

    /// <summary>The non-empty labels of a glossary term, across languages.</summary>
    /// <param name="term">The glossary term record whose labels are read.</param>
    /// <returns>Each declared label text.</returns>
    private static List<string> LabelTexts(Record term)
    {
        var texts = new List<string>();

        if (term.Raw.ValueKind != JsonValueKind.Object
            || !term.Raw.TryGetProperty(RecordFields.Labels, out var labels)
            || labels.ValueKind != JsonValueKind.Object)
        {
            return texts;
        }

        foreach (var label in labels.EnumerateObject())
        {
            if (label.Value.ValueKind == JsonValueKind.String
                && label.Value.GetString() is { Length: > 0 } text
                && text.Trim().Length > 0)
            {
                texts.Add(text);
            }
        }

        return texts;
    }

    /// <summary>Whether the copy names a phrase outside every shielding wording.</summary>
    /// <param name="copy">The screen copy under inspection.</param>
    /// <param name="phrase">The specialist wording to look for.</param>
    /// <param name="plainLabels">The declared plain wordings shielding the match.</param>
    /// <param name="labels">The declared label wordings shielding the match.</param>
    /// <returns>True when the phrase matches at least once outside every shielding wording; otherwise false.</returns>
    private static bool NamesOutside(string copy, string phrase, IReadOnlyList<string> plainLabels, IReadOnlyList<string> labels)
    {
        var match = WordMatch(phrase);
        var shields = plainLabels.Concat(labels).Select(WordMatch).ToList();

        foreach (Match hit in match.Matches(copy))
        {
            var covered = false;

            foreach (var shield in shields)
            {
                foreach (Match cover in shield.Matches(copy))
                {
                    if (cover.Index <= hit.Index && hit.Index + hit.Length <= cover.Index + cover.Length)
                    {
                        covered = true;
                        break;
                    }
                }

                if (covered)
                {
                    break;
                }
            }

            if (!covered)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A whole-word match for one glossary phrase, case-insensitive.</summary>
    /// <param name="phrase">The term, label or plain label to match.</param>
    /// <returns>The whole-word match for the phrase.</returns>
    private static Regex WordMatch(string phrase) =>
        new(@"\b" + Regex.Escape(phrase) + @"\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The object entries of one navigation group: its items, skipping entries of another shape.</summary>
    /// <param name="group">The navigation group holding the items.</param>
    /// <returns>The object entries of the group's items, or an empty list.</returns>
    private static List<JsonElement> ItemsOf(JsonElement group)
    {
        if (group.ValueKind != JsonValueKind.Object
            || !group.TryGetProperty(ItemsField, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return [.. value.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object)];
    }

    /// <summary>The child navigation entries nested one level under a navigation branch, skipping entries of another shape.</summary>
    /// <param name="item">The navigation item holding the optional children.</param>
    /// <returns>The object entries of the item's children, or an empty list.</returns>
    private static List<JsonElement> ChildrenOf(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("children", out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return [.. value.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object)];
    }

    /// <summary>One string field of an object, or null when the field holds no string.</summary>
    /// <param name="parent">The object holding the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>The string value, or null.</returns>
    private static string? StringOf(JsonElement parent, string field) =>
        parent.ValueKind == JsonValueKind.Object
        && parent.TryGetProperty(field, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The string entries of one object field holding one id or an array of ids.</summary>
    /// <param name="parent">The object holding the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>The single identifier or the array identifiers, or an empty list.</returns>
    private static IReadOnlyList<string> StringsOf(JsonElement parent, string field)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(field, out var value))
        {
            return [];
        }

        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } single)
        {
            return [single];
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            return
            [
                .. value.EnumerateArray()
                    .Where(entry => entry.ValueKind == JsonValueKind.String)
                    .Select(entry => entry.GetString()!),
            ];
        }

        return [];
    }
}
