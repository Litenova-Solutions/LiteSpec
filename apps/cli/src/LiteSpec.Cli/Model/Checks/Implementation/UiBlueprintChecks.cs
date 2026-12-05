using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The screen blueprint checks: every screen states why it uses no standard page type,
///     every shared page type is declared in the project file, every screen
///     is led to or starts its entry point, no screen ends with nothing done, each non-hub screen
///     and WorkPage decision stays within the command limit,
///     interface text uses glossary terms rather than their aliases, every refusal a screen can
///     reach carries its sentence, and every written refusal carries its sentence in each language
///     its entry points declare beside the default.
/// </summary>
/// <follows>litespec/core/ui-ia#declare-each-screen-job-and-page-type</follows>
/// <follows>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</follows>
/// <follows>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</follows>
/// <follows>litespec/core/ui-page-types#state-why-for-each-non-standard-page-type</follows>
/// <follows>litespec/core/ui-page-types#keep-why-off-each-standard-page-type</follows>
/// <follows>litespec/core/ui-page-types#declare-each-custom-layout-where-it-belongs</follows>
/// <follows>litespec/core/edges#write-the-sentence-a-person-reads-on-each-refusal</follows>
internal static class UiBlueprintChecks
{
    /// <summary>The field naming the screens a person reaches from a screen in one step.</summary>
    private const string LeadsToField = "leadsTo";

    /// <summary>The field carrying the other spellings of a glossary term.</summary>
    private const string AliasesField = "aliases";

    /// <summary>The field holding the name of one decision branch.</summary>
    private const string ModeNameField = "name";

    /// <summary>Reports screen-reason-missing, screen-reason-written, screen-custom-invalid, screen-unreachable, screen-dead-end, screen-command-limit, record-invalid, wording-alias, refusal-sentence-missing and sentence-language-missing.</summary>
    /// <param name="model">The loaded project model that holds every screen, result and glossary term.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        CheckPageTypeReason(model, findings);
        CheckCustomPageType(model, findings);
        CheckUnreachable(model, findings);
        CheckDeadEnd(model, findings);
        CheckCommandBudget(model, findings);
        CheckWordingAliases(model, findings);
        CheckRefusalSentences(model, findings);
        CheckSentenceLanguages(model, findings);
    }

    /// <summary>Reports each screen on a non-standard page type with no reason in why, and each screen on a standard page type carrying a why.</summary>
    /// <param name="model">The loaded project model that holds every screen.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPageTypeReason(ProjectModel model, List<Finding> findings)
    {
        foreach (var screen in ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal))
        {
            if (screen.Field(RecordFields.PageType) is not { Length: > 0 } pageType)
            {
                continue;
            }

            var hasWhy = screen.Field(RecordFields.Why) is { Length: > 0 } why && why.Trim().Length > 0;
            var standard = PageTypeCatalog.StandardNames.Contains(pageType);

            if (standard && hasWhy)
            {
                findings.Add(new Finding(
                    "screen-reason-written",
                    $"Screen '{screen.Id}' uses standard page type '{pageType}' and states a reason in why; remove why from the screen of the standard page type.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
            else if (!standard && !hasWhy)
            {
                findings.Add(new Finding(
                    "screen-reason-missing",
                    $"Screen '{screen.Id}' uses non-standard page type '{pageType}' with no reason in why; state in why why no standard page type fits.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }
    }

    /// <summary>Reports each screen naming custom without its own regions, and each screen reusing a page type the project file does not declare.</summary>
    /// <param name="model">The loaded project model that holds every screen and the project page types.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCustomPageType(ProjectModel model, List<Finding> findings)
    {
        var catalog = PageTypeCatalog.ForProject(model.Config);

        foreach (var screen in ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal))
        {
            if (screen.Field(RecordFields.PageType) is not { Length: > 0 } pageType)
            {
                continue;
            }

            if (!string.Equals(pageType, "custom", StringComparison.Ordinal))
            {
                if (!catalog.ContainsKey(pageType))
                {
                    findings.Add(new Finding(
                        "screen-custom-invalid",
                        $"Screen '{screen.Id}' reuses page type '{pageType}', which the project file does not declare under ui.pageTypes.custom.",
                        screen.File, screen.Line, SubjectOf(screen)));
                }

                continue;
            }

            if (!HasCustomRegions(screen))
            {
                findings.Add(new Finding(
                    "screen-custom-invalid",
                    $"Screen '{screen.Id}' names page type 'custom' without regions in custom; declare the local layout in custom.regions.",
                    screen.File, screen.Line, SubjectOf(screen)));
            }
        }
    }

    /// <summary>Whether the screen declares its own local layout: a custom object holding at least one region.</summary>
    /// <param name="screen">The screen record whose custom entry is read.</param>
    /// <returns>True when custom holds a regions array with at least one entry; otherwise false.</returns>
    private static bool HasCustomRegions(Record screen) =>
        screen.Raw.ValueKind == JsonValueKind.Object
        && screen.Raw.TryGetProperty(RecordFields.Custom, out var custom)
        && custom.ValueKind == JsonValueKind.Object
        && custom.TryGetProperty("regions", out var regions)
        && regions.ValueKind == JsonValueKind.Array
        && regions.EnumerateArray().Any();

    /// <summary>Reports each non-hub screen whose commands, or whose decision branch commands, exceed the declared offer limit.</summary>
    /// <param name="model">The loaded project model that holds every screen, use case and configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCommandBudget(ProjectModel model, List<Finding> findings)
    {
        var limit = model.Config.UiLimits.Offers;

        foreach (var screen in ScreenRecords(model).OrderBy(screen => screen.Id, StringComparer.Ordinal))
        {
            var pageType = screen.Field(RecordFields.PageType);

            if (string.Equals(pageType, "HomePage", StringComparison.Ordinal))
            {
                continue;
            }

            // A decision branches one choice, and a record page offers the commands its
            // state allows; both name those branches in their modes slots. A modes slot
            // on a page type without one is an unknown slot key, reported beside this check.
            var modes = SlotModes(model, screen);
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

    /// <summary>The decision branch entries a screen fills in the slots whose region holds modes.</summary>
    /// <param name="model">The loaded project model that holds the project page types.</param>
    /// <param name="screen">The screen record whose slots are read.</param>
    /// <returns>Each branch object of the modes slots, in slot order.</returns>
    private static List<JsonElement> SlotModes(ProjectModel model, Record screen)
    {
        var found = new List<JsonElement>();

        foreach (var name in ModeSlotNames(model, screen))
        {
            if (screen.Raw.ValueKind == JsonValueKind.Object
                && screen.Raw.TryGetProperty(RecordFields.Slots, out var slots)
                && slots.ValueKind == JsonValueKind.Object
                && slots.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.Array)
            {
                found.AddRange(value.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object));
            }
        }

        return found;
    }

    /// <summary>The slot names holding decision branches: the regions of the screen's page type whose holds is modes.</summary>
    /// <param name="model">The loaded project model that holds the project page types.</param>
    /// <param name="screen">The screen record whose page type decides the slot names.</param>
    /// <returns>The modes slot names in region order.</returns>
    private static List<string> ModeSlotNames(ProjectModel model, Record screen)
    {
        if (screen.Field(RecordFields.PageType) is not { Length: > 0 } pageType)
        {
            return [];
        }

        if (string.Equals(pageType, "custom", StringComparison.Ordinal))
        {
            return CustomModeSlotNames(screen);
        }

        if (!PageTypeCatalog.ForProject(model.Config).TryGetValue(pageType, out var definition))
        {
            return [];
        }

        return
        [
            .. definition.Regions
                .Where(region => string.Equals(region.Holds, "modes", StringComparison.Ordinal))
                .Select(region => region.Name),
        ];
    }

    /// <summary>The slot names a custom screen fills with decision branches: its own regions whose holds is modes.</summary>
    /// <param name="screen">The screen record whose custom regions are read.</param>
    /// <returns>The modes region names in declaration order.</returns>
    private static List<string> CustomModeSlotNames(Record screen)
    {
        if (screen.Raw.ValueKind != JsonValueKind.Object
            || !screen.Raw.TryGetProperty(RecordFields.Custom, out var custom)
            || custom.ValueKind != JsonValueKind.Object
            || !custom.TryGetProperty("regions", out var regions)
            || regions.ValueKind != JsonValueKind.Array)
        {
            return ["modes", "decision"];
        }

        var names = new List<string>();

        foreach (var entry in regions.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(ModeNameField, out var name)
                && name.ValueKind == JsonValueKind.String
                && name.GetString() is { Length: > 0 } region
                && entry.TryGetProperty(RecordFields.Holds, out var holds)
                && holds.ValueKind == JsonValueKind.String
                && string.Equals(holds.GetString(), "modes", StringComparison.Ordinal))
            {
                names.Add(region);
            }
        }

        return names;
    }

    /// <summary>Reports a decision whose branches hold more commands than the declared offer limit. A branch naming a use case the screen does not offer is the slot checker's finding, not this check's.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="screen">The screen record whose branch entries are read.</param>
    /// <param name="modes">The branch objects the screen fills in its modes slots.</param>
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
            $"Screen '{screen.Id}' {part}; split it so each non-hub screen or decision branch offers at most {limit} commands.",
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
