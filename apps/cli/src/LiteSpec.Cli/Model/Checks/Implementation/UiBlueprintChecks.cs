using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The screen blueprint checks: the primary action names an offered use case, every screen
///     is led to or starts its entry point, no screen ends with nothing done, each non-hub screen
///     and WorkPage mode stays within the command limit, browser navigation stays within its
///     disclosure limit, interface text uses glossary terms rather than their aliases, every
///     refusal a screen can reach carries its sentence, and every written refusal carries its
///     sentence in each language its entry points declare beside the default.
/// </summary>
/// <follows>litespec/core/ui-ia#declare-each-screen-job-and-archetype</follows>
/// <follows>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</follows>
/// <follows>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</follows>
/// <follows>litespec/core/edges#write-the-sentence-a-person-reads-on-each-refusal</follows>
internal static class UiBlueprintChecks
{
    /// <summary>The field naming the screens a person reaches from a screen in one step.</summary>
    private const string LeadsToField = "leadsTo";

    /// <summary>The field carrying the other spellings of a glossary term.</summary>
    private const string AliasesField = "aliases";

    /// <summary>The field holding the name of a WorkPage mode.</summary>
    private const string ModeNameField = "name";

    /// <summary>The field holding the navigation items of a group.</summary>
    private const string ItemsField = "items";

    /// <summary>The most navigation groups a primary sidebar holds.</summary>
    private const int MaxNavigationGroups = 4;

    /// <summary>The most default navigation groups a primary sidebar holds.</summary>
    private const int MaxDefaultNavigationGroups = 3;

    /// <summary>The most opt-in navigation groups a primary sidebar holds.</summary>
    private const int MaxOptInNavigationGroups = 1;

    /// <summary>The most navigation items visible at first on a primary sidebar.</summary>
    private const int MaxDefaultNavigationItems = 10;

    /// <summary>Reports screen-primary-action-unknown, screen-unreachable, screen-dead-end, screen-command-limit, record-invalid, wording-alias, refusal-sentence-missing and sentence-language-missing.</summary>
    /// <param name="model">The loaded project model that holds every screen, result and glossary term.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        CheckPrimaryActions(model, findings);
        CheckUnreachable(model, findings);
        CheckDeadEnd(model, findings);
        CheckCommandBudget(model, findings);
        CheckNavigationDisclosure(model, findings);
        CheckWordingAliases(model, findings);
        CheckRefusalSentences(model, findings);
        CheckSentenceLanguages(model, findings);
    }

    /// <summary>Reports each non-hub screen whose commands, or whose WorkPage mode's commands, exceed the declared offer limit.</summary>
    /// <param name="model">The loaded project model that holds every screen, use case and configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCommandBudget(ProjectModel model, List<Finding> findings)
    {
        var limit = model.Config.UiLimits.Offers;

        foreach (var screen in ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal))
        {
            var archetype = screen.Field(RecordFields.Archetype);

            if (string.Equals(archetype, "HomePage", StringComparison.Ordinal))
            {
                continue;
            }

            var modes = ArrayObjects(screen.Raw, RecordFields.Modes);
            var isWorkPage = string.Equals(archetype, "WorkPage", StringComparison.Ordinal);

            if (modes.Count > 0 && !isWorkPage)
            {
                findings.Add(new Finding(
                    "record-invalid",
                    $"Screen '{screen.Id}' declares modes but its archetype is '{archetype}', not 'WorkPage'.",
                    screen.File, screen.Line, SubjectOf(screen)));
                continue;
            }

            var offers = screen.Ids(RecordFields.Offers);

            if (modes.Count > 0)
            {
                CheckModeBudget(model, screen, modes, offers, limit, findings);
                continue;
            }

            var commands = CommandCount(model, offers);

            if (commands > limit)
            {
                AddCommandLimitFinding(screen, $"offers {commands} commands", limit, findings);
            }
        }
    }

    /// <summary>Reports a WorkPage whose modes name unoffered use cases or hold more commands than the declared offer limit.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The WorkPage record whose modes are read.</param>
    /// <param name="modes">The mode objects the screen declares.</param>
    /// <param name="offers">The use cases the screen offers.</param>
    /// <param name="limit">The declared offer limit.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModeBudget(
        ProjectModel model,
        Record screen,
        List<JsonElement> modes,
        IReadOnlyList<string> offers,
        int limit,
        List<Finding> findings)
    {
        var namedInModes = new HashSet<string>(StringComparer.Ordinal);
        string? overLimit = null;

        foreach (var mode in modes)
        {
            var name = StringOf(mode, ModeNameField) ?? "";
            var modeOffers = StringArray(mode, RecordFields.Offers);

            foreach (var offerId in modeOffers)
            {
                namedInModes.Add(offerId);

                if (!offers.Contains(offerId, StringComparer.Ordinal))
                {
                    findings.Add(new Finding(
                        "record-invalid",
                        $"Screen '{screen.Id}' mode '{name}' names '{offerId}', which the screen does not offer.",
                        screen.File, screen.Line, SubjectOf(screen)));
                }
            }

            var commands = CommandCount(model, modeOffers);

            if (commands > limit && overLimit is null)
            {
                overLimit = $"mode '{name}' offers {commands} commands";
            }
        }

        var outsideModes = offers.Where(offerId => !namedInModes.Contains(offerId)).ToList();
        var outsideCommands = CommandCount(model, outsideModes);

        if (outsideCommands > limit)
        {
            overLimit = $"offers {outsideCommands} commands outside its modes";
        }

        if (overLimit is not null)
        {
            AddCommandLimitFinding(screen, overLimit, limit, findings);
        }
    }

    /// <summary>Adds one screen-command-limit finding for the part of a screen that exceeds the declared offer limit.</summary>
    /// <param name="screen">The screen record whose commands exceed the limit.</param>
    /// <param name="part">The part of the screen holding too many commands.</param>
    /// <param name="limit">The declared offer limit.</param>
    /// <param name="findings">The list that receives the finding.</param>
    private static void AddCommandLimitFinding(Record screen, string part, int limit, List<Finding> findings) =>
        findings.Add(new Finding(
            "screen-command-limit",
            $"Screen '{screen.Id}' {part}; split it so each non-hub screen or WorkPage mode offers at most {limit} commands.",
            screen.File, screen.Line, SubjectOf(screen)));

    /// <summary>The number of offers that name command use cases: a typed query is a read, not a command.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="offers">The use-case identifiers to count.</param>
    /// <returns>The number of offers that are not typed queries.</returns>
    private static int CommandCount(ProjectModel model, IEnumerable<string> offers) =>
        offers.Count(offerId =>
            !model.ById.TryGetValue(offerId, out var useCase)
            || useCase.Type != RecordTypes.UseCase
            || !string.Equals(useCase.Field(RecordFields.Kind), "query", StringComparison.Ordinal));

    /// <summary>Reports each browser entry point whose declared navigation exceeds the sidebar disclosure limits.</summary>
    /// <param name="model">The loaded project model that holds every entry point.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckNavigationDisclosure(ProjectModel model, List<Finding> findings)
    {
        foreach (var point in model.Records
            .Where(record => record.Type == RecordTypes.EntryPoint
                && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal))
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var groups = ArrayObjects(point.Raw, RecordFields.Navigation);

            if (groups.Count == 0)
            {
                continue;
            }

            var defaultGroups = groups.Count(IsDefaultDisclosure);
            var optInGroups = groups.Count(group => DisclosureOf(group) == "opt-in");
            var defaultItems = groups
                .Where(IsDefaultDisclosure)
                .Sum(group => ArrayObjects(group, ItemsField).Count(IsDefaultDisclosure));
            var breaches = new List<string>();

            if (groups.Count > MaxNavigationGroups)
            {
                breaches.Add($"{groups.Count} groups");
            }

            if (defaultGroups > MaxDefaultNavigationGroups)
            {
                breaches.Add($"{defaultGroups} default groups");
            }

            if (optInGroups > MaxOptInNavigationGroups)
            {
                breaches.Add($"{optInGroups} opt-in groups");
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
                $"Entry point '{point.Id}' declares navigation with {string.Join(", ", breaches)}; keep at most {MaxNavigationGroups} groups, {MaxDefaultNavigationGroups} default groups, {MaxOptInNavigationGroups} opt-in group and {MaxDefaultNavigationItems} default items.",
                point.File, point.Line, SubjectOf(point)));
        }
    }

    /// <summary>The object entries of one array field, skipping entries of another shape.</summary>
    /// <param name="parent">The object holding the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>The object entries of the array field, or an empty list.</returns>
    private static List<JsonElement> ArrayObjects(JsonElement parent, string field)
    {
        if (parent.ValueKind != JsonValueKind.Object
            || !parent.TryGetProperty(field, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return [.. value.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object)];
    }

    /// <summary>The string entries of one array field, skipping entries of another shape.</summary>
    /// <param name="parent">The object holding the field.</param>
    /// <param name="field">The field name to read.</param>
    /// <returns>The string entries of the array field, or an empty list.</returns>
    private static List<string> StringArray(JsonElement parent, string field)
    {
        if (parent.ValueKind != JsonValueKind.Object
            || !parent.TryGetProperty(field, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return
        [
            .. value.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!),
        ];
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

    /// <summary>Whether a navigation group or item shows at first: it names no disclosure or names default.</summary>
    /// <param name="entry">The navigation group or item to read.</param>
    /// <returns>True when the entry shows at first; otherwise false.</returns>
    private static bool IsDefaultDisclosure(JsonElement entry)
    {
        var disclosure = DisclosureOf(entry);

        return disclosure is null || string.Equals(disclosure, "default", StringComparison.Ordinal);
    }

    /// <summary>The disclosure of one navigation group or item.</summary>
    /// <param name="entry">The navigation group or item to read.</param>
    /// <returns>The declared disclosure, or null when none is declared.</returns>
    private static string? DisclosureOf(JsonElement entry) => StringOf(entry, RecordFields.Disclosure);

    /// <summary>Reports each screen no other screen leads to that is not its entry point's start.</summary>
    /// <param name="model">The loaded project model that holds every screen.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUnreachable(ProjectModel model, List<Finding> findings)
    {
        var screens = ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal).ToList();
        var ledTo = new HashSet<string>(screens.SelectMany(screen => screen.Ids(LeadsToField)), StringComparer.Ordinal);

        foreach (var screen in screens)
        {
            if (ledTo.Contains(screen.Id) || screen.Field(RecordFields.Host) is { Length: > 0 })
            {
                continue;
            }

            var point = FrontendRecords.EntryPointOf(screen);

            if (point is null || IsStart(screen))
            {
                continue;
            }

            findings.Add(new Finding(
                "screen-unreachable",
                $"Screen '{screen.Id}' is led to by no other screen and is not the start of entry point '{point}'.",
                screen.File, screen.Line, SubjectOf(screen)));
        }
    }

    /// <summary>Whether the screen starts its entry point: its address is the root or the sign-in route.</summary>
    /// <param name="screen">The screen record whose address is read.</param>
    /// <returns>True when the address is / or its last segment is sign-in; otherwise false.</returns>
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

    /// <summary>Reports each screen that leads nowhere and offers no use case.</summary>
    /// <param name="model">The loaded project model that holds every screen.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDeadEnd(ProjectModel model, List<Finding> findings)
    {
        foreach (var screen in ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal))
        {
            if (screen.Ids(LeadsToField).Count == 0 && screen.Ids(RecordFields.Offers).Count == 0)
            {
                findings.Add(new Finding(
                    "screen-dead-end",
                    $"Screen '{screen.Id}' leads nowhere and offers no use case.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }
    }

    /// <summary>Reports each screen whose primary action names no use case the screen offers.</summary>
    /// <param name="model">The loaded project model that holds every screen.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPrimaryActions(ProjectModel model, List<Finding> findings)
    {
        foreach (var screen in ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal))
        {
            if (screen.Field(RecordFields.PrimaryAction) is not { Length: > 0 } primary)
            {
                continue;
            }

            if (!screen.Ids(RecordFields.Offers).Contains(primary, StringComparer.Ordinal))
            {
                findings.Add(new Finding(
                    "screen-primary-action-unknown",
                    $"Screen '{screen.Id}' names '{primary}' as its primary action, which matches no use case it offers.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }
    }

    /// <summary>Reports each result sentence or glossary label using a glossary alias where no longer term covers the same words.</summary>
    /// <param name="model">The loaded project model that holds every result and glossary term.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckWordingAliases(ProjectModel model, List<Finding> findings)
    {
        var terms = model.Records.Where(record => record.Type == RecordTypes.Term).ToList();
        var titles = new HashSet<string>(
            terms.Select(term => term.Title).Where(title => title.Length > 0),
            StringComparer.OrdinalIgnoreCase);
        var aliases = new List<(string Alias, string Term, Regex Match)>();

        foreach (var term in terms.OrderBy(term => term.Id, StringComparer.Ordinal))
        {
            if (term.Title.Length == 0)
            {
                continue;
            }

            foreach (var alias in term.Strings(AliasesField))
            {
                if (alias.Trim().Length == 0 || titles.Contains(alias))
                {
                    continue;
                }

                aliases.Add((alias, term.Title, WordMatch(alias)));
            }
        }

        if (aliases.Count == 0)
        {
            return;
        }

        var shields = ShieldMatches(terms);

        CheckSentenceWording(model, aliases, shields, findings);
        CheckLabelWording(terms, aliases, shields, findings);
    }

    /// <summary>The whole-word matches of every glossary title, label and plain label: an alias match inside one of them reports nothing.</summary>
    /// <param name="terms">The glossary term records.</param>
    /// <returns>One whole-word match per distinct title, label and plain label, case-insensitive.</returns>
    private static List<Regex> ShieldMatches(List<Record> terms)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var shields = new List<Regex>();

        void Add(string phrase)
        {
            if (phrase.Trim().Length > 0 && seen.Add(phrase))
            {
                shields.Add(WordMatch(phrase));
            }
        }

        foreach (var term in terms.OrderBy(term => term.Id, StringComparer.Ordinal))
        {
            Add(term.Title);

            if (term.Raw.ValueKind != JsonValueKind.Object
                || !term.Raw.TryGetProperty(RecordFields.Labels, out var labels)
                || labels.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var label in labels.EnumerateObject())
            {
                if (label.Value.ValueKind == JsonValueKind.String && label.Value.GetString() is { } text)
                {
                    Add(text);
                }
            }

            if (term.Raw.TryGetProperty(RecordFields.PlainLabels, out var plainLabels)
                && plainLabels.ValueKind == JsonValueKind.Object)
            {
                foreach (var plainLabel in plainLabels.EnumerateObject())
                {
                    if (plainLabel.Value.ValueKind == JsonValueKind.String && plainLabel.Value.GetString() is { } text)
                    {
                        Add(text);
                    }
                }
            }
        }

        return shields;
    }

    /// <summary>A whole-word match for one glossary phrase, case-insensitive.</summary>
    /// <param name="phrase">The term, label or alias to match.</param>
    /// <returns>The whole-word match for the phrase.</returns>
    private static Regex WordMatch(string phrase) =>
        new(@"\b" + Regex.Escape(phrase) + @"\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Whether the alias matches the copy where no glossary term or label covers the same words.</summary>
    /// <param name="copy">The result sentence or glossary label under inspection.</param>
    /// <param name="alias">The whole-word match of the alias.</param>
    /// <param name="shields">The whole-word matches of every glossary title and label.</param>
    /// <returns>True when the alias matches at least once outside every term or label match; otherwise false.</returns>
    private static bool MatchesUncovered(string copy, Regex alias, List<Regex> shields)
    {
        foreach (Match hit in alias.Matches(copy))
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

    /// <summary>Reports each result sentence using a glossary alias where no longer term covers the same words.</summary>
    /// <param name="model">The loaded project model that holds every result.</param>
    /// <param name="aliases">The aliases with the term to use and the match for each.</param>
    /// <param name="shields">The whole-word matches of every glossary title and label.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSentenceWording(ProjectModel model, List<(string Alias, string Term, Regex Match)> aliases, List<Regex> shields, List<Finding> findings)
    {
        foreach (var result in model.Records
            .Where(record => record.Type == RecordTypes.Result && record.Field(RecordFields.Message) is { Length: > 0 })
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var sentence = result.Field(RecordFields.Message)!;

            foreach (var (alias, term, match) in aliases)
            {
                if (MatchesUncovered(sentence, match, shields))
                {
                    findings.Add(new Finding(
                        "wording-alias",
                        $"Result '{result.Id}' carries '{alias}' in its sentence, an alias of glossary term '{term}'.",
                        result.File, result.Line, SubjectOf(result)));
                }
            }
        }
    }

    /// <summary>Reports each glossary label using a glossary alias where no longer term covers the same words.</summary>
    /// <param name="terms">The glossary term records.</param>
    /// <param name="aliases">The aliases with the term to use and the match for each.</param>
    /// <param name="shields">The whole-word matches of every glossary title and label.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckLabelWording(List<Record> terms, List<(string Alias, string Term, Regex Match)> aliases, List<Regex> shields, List<Finding> findings)
    {
        foreach (var term in terms.OrderBy(term => term.Id, StringComparer.Ordinal))
        {
            if (term.Raw.ValueKind != JsonValueKind.Object
                || !term.Raw.TryGetProperty(RecordFields.Labels, out var labels)
                || labels.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var label in labels.EnumerateObject())
            {
                if (label.Value.ValueKind != JsonValueKind.String || label.Value.GetString() is not { } text)
                {
                    continue;
                }

                foreach (var (alias, other, match) in aliases)
                {
                    if (MatchesUncovered(text, match, shields))
                    {
                        findings.Add(new Finding(
                            "wording-alias",
                            $"Glossary term '{term.Id}' carries '{alias}' in its '{label.Name}' label, an alias of glossary term '{other}'.",
                            term.File, term.Line, SubjectOf(term)));
                    }
                }
            }
        }
    }

    /// <summary>Reports each written refusal result of a use case a screen offers that carries no sentence.</summary>
    /// <param name="model">The loaded project model that holds every screen, use case and result.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRefusalSentences(ProjectModel model, List<Finding> findings)
    {
        var offered = new HashSet<string>(ScreenRecords(model).SelectMany(screen => screen.Ids(RecordFields.Offers)), StringComparer.Ordinal);

        foreach (var useCaseId in offered.Order(StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(useCaseId, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            foreach (var result in model.RecordsByHome[name]
                .Where(result => result.Type == RecordTypes.Result && !result.Derived && result.Field(RecordFields.Outcome) == "refusal")
                .OrderBy(result => result.Id, StringComparer.Ordinal))
            {
                if (result.Field(RecordFields.Message) is { Length: > 0 } sentence && sentence.Trim().Length > 0)
                {
                    continue;
                }

                findings.Add(new Finding(
                    "refusal-sentence-missing",
                    $"Result '{result.Id}' is a refusal of use case '{useCaseId}' a screen offers and carries no sentence.",
                    result.File, result.Line, SubjectOf(result)));
            }
        }
    }

    /// <summary>Reports each written refusal result missing a sentence for a language its use case's entry points declare beside the default, one finding per result naming every missing language.</summary>
    /// <param name="model">The loaded project model that holds every use case, entry point and result.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSentenceLanguages(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(useCase.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var required = RequiredLanguages(model, useCase);

            if (required.Count == 0)
            {
                continue;
            }

            foreach (var result in model.RecordsByHome[name]
                .Where(result => result.Type == RecordTypes.Result && !result.Derived && result.Field(RecordFields.Outcome) == "refusal")
                .OrderBy(result => result.Id, StringComparer.Ordinal))
            {
                var present = SentencesOf(result);
                var missing = required.Keys
                    .Where(tag => !present.Contains(tag))
                    .Order(StringComparer.Ordinal)
                    .ToList();

                if (missing.Count == 0)
                {
                    continue;
                }

                findings.Add(new Finding(
                    "sentence-language-missing",
                    SentenceLanguageMessage(useCase, result, required, missing),
                    result.File, result.Line, SubjectOf(result)));
            }
        }
    }

    /// <summary>The message for a refusal result missing sentences: one missing language reads with its entry point, several join with each one's entry point.</summary>
    /// <param name="useCase">The use case record the result refuses.</param>
    /// <param name="result">The refusal result record missing sentences.</param>
    /// <param name="required">Each non-default language tag with the first entry point declaring it.</param>
    /// <param name="missing">The missing language tags in identifier order, holding at least one.</param>
    /// <returns>The finding message naming every missing language.</returns>
    private static string SentenceLanguageMessage(Record useCase, Record result, Dictionary<string, string> required, List<string> missing)
    {
        if (missing.Count == 1)
        {
            return $"Result '{result.Id}' is a refusal of use case '{useCase.Id}' reached through entry point '{required[missing[0]]}' and carries no '{missing[0]}' sentence.";
        }

        var parts = missing.Select(tag => $"'{tag}' through entry point '{required[tag]}'");

        return $"Result '{result.Id}' is a refusal of use case '{useCase.Id}' and carries no sentence in {string.Join(" or ", parts)}.";
    }

    /// <summary>The languages a use case's entry points declare beside each entry point's default, with one entry point naming each.</summary>
    /// <param name="model">The loaded project model that holds every entry point.</param>
    /// <param name="useCase">The use case record whose entry points are read.</param>
    /// <returns>Each non-default language tag with the first entry point declaring it.</returns>
    private static Dictionary<string, string> RequiredLanguages(ProjectModel model, Record useCase)
    {
        var required = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var pointId in useCase.Ids(RecordFields.Via))
        {
            if (!model.ById.TryGetValue(pointId, out var point) || point.Type != RecordTypes.EntryPoint)
            {
                continue;
            }

            var languages = point.Strings(RecordFields.Languages);

            for (var index = 1; index < languages.Count; index++)
            {
                var tag = languages[index].Trim();

                if (tag.Length > 0)
                {
                    required.TryAdd(tag, pointId);
                }
            }
        }

        return required;
    }

    /// <summary>The language tags a result carries a non-empty sentence for.</summary>
    /// <param name="result">The result record whose sentences are read.</param>
    /// <returns>Each tag of sentences holding a non-empty sentence.</returns>
    private static HashSet<string> SentencesOf(Record result)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);

        if (result.Raw.ValueKind != JsonValueKind.Object
            || !result.Raw.TryGetProperty(RecordFields.Translations, out var sentences)
            || sentences.ValueKind != JsonValueKind.Object)
        {
            return present;
        }

        foreach (var entry in sentences.EnumerateObject())
        {
            if (entry.Value.ValueKind == JsonValueKind.String
                && entry.Value.GetString() is { Length: > 0 } text
                && text.Trim().Length > 0)
            {
                present.Add(entry.Name);
            }
        }

        return present;
    }
}
