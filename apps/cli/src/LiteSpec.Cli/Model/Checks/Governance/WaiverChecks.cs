using System.Globalization;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.ProseText;

namespace LiteSpec.Cli.Model.Checks.Governance;

/// <summary>
///     The waiver checks: a waiver names exactly one concrete finding code, an analyzer rule
///     identifier, or an MSBuild layer-claim property, and never a provision, a page, a code
///     the model needs in order to load, or a code no check emits; its paths name exact files;
///     a gap waiver spans at most thirty days; a waiver with no expiry date never holds a
///     placement, naming, or analyzer code; a waiver with an expiry date stops holding once
///     the date passes; two live waivers never cover the same finding on the same subject or path.
///     The lasting ban and the banned-family gap caps (target count and span) are the single
///     rules in <see cref="Suppression" />, read here through
///     <see cref="Suppression.IsLastingBanned(string?)" /> so every check host agrees.
/// </summary>
/// <follows>litespec/core/waivers#record-accepted-gaps-as-waivers</follows>
/// <follows>litespec/core/waivers#cover-each-finding-with-one-waiver</follows>
internal static class WaiverChecks
{

    /// <summary>The MSBuild layer-claim property names a waiver may name as its single item for an analyzer lowering.</summary>
    private static readonly HashSet<string> AnalyzerProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "LiteSpecImplementation",
        "LiteSpecProof",
        "LiteSpecLayer",
    };

    /// <summary>Reports waiver-invalid for each waives list, waives item, path, gap span, or lasting cover that cannot hold findings, waiver-expired for each waiver past its expiry date, and waiver-duplicate for each live waiver sharing a cover and a scope with an earlier live waiver.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var waivers = model.Records.Where(record => record.Type == RecordTypes.Waiver).ToList();

        if (waivers.Count == 0)
        {
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var waiver in waivers)
        {
            var covers = waiver.Strings(RecordFields.Waives).Order(StringComparer.Ordinal).ToList();

            if (covers.Count > 1)
            {
                findings.Add(new Finding("waiver-invalid", $"Waiver '{waiver.Id}' names more than one item in waives ({string.Join(", ", covers)}), so no waiver covers it; name exactly one item.", waiver.File, waiver.Line, SubjectOf(waiver)));
            }

            foreach (var cover in covers)
            {
                if (Refusal(cover) is { } reason)
                {
                    findings.Add(new Finding("waiver-invalid", $"Waiver '{waiver.Id}' names '{cover}', {reason}.", waiver.File, waiver.Line, SubjectOf(waiver)));
                }
                else if (LastingBan(waiver, cover))
                {
                    findings.Add(new Finding("waiver-invalid", $"Waiver '{waiver.Id}' names '{cover}', which no lasting waiver covers, so no waiver covers it; record a dated gap waiver or close the finding.", waiver.File, waiver.Line, SubjectOf(waiver)));
                }
                else if (BannedFamilyViolation(waiver, cover, today) is { } violation)
                {
                    findings.Add(new Finding("waiver-invalid", $"Waiver '{waiver.Id}' names '{cover}', which {violation}, so no waiver covers it; record a narrow dated gap waiver or close the finding.", waiver.File, waiver.Line, SubjectOf(waiver)));
                }
            }

            foreach (var path in waiver.Ids(RecordFields.Paths).Order(StringComparer.Ordinal))
            {
                if (IsGlobPath(path))
                {
                    findings.Add(new Finding("waiver-invalid", $"Waiver '{waiver.Id}' names path '{path}', which holds a glob character, so it names no exact file path and no waiver covers it.", waiver.File, waiver.Line, SubjectOf(waiver)));
                }
                else if (IsFolderPath(path))
                {
                    findings.Add(new Finding("waiver-invalid", $"Waiver '{waiver.Id}' names path '{path}', which names a folder, so it names no exact file path and no waiver covers it.", waiver.File, waiver.Line, SubjectOf(waiver)));
                }
            }

            // A lasting-banned family reports its tighter span and target caps above, so the
            // general thirty-day gap span judges only the families no ban list names.
            var bannedFamily = covers.Any(cover => Suppression.IsLastingBanned(cover));

            if (!bannedFamily
                && waiver.Field(RecordFields.Kind)?.Trim() == "gap"
                && waiver.Field(RecordFields.ExpiresOn) is { } gapExpiresOn
                && IsoDate(gapExpiresOn, out var gapExpires))
            {
                var anchor = waiver.Field(RecordFields.Created) is { } created && IsoDate(created, out var stated) ? stated : today;
                var span = gapExpires.DayNumber - anchor.DayNumber;

                if (span > Suppression.MaximumGapDays)
                {
                    findings.Add(new Finding("waiver-invalid", $"Waiver '{waiver.Id}' is a gap waiver from {anchor} to its expiresOn {gapExpiresOn}, a span of {span} days, more than the {Suppression.MaximumGapDays}-day maximum, so no waiver covers it.", waiver.File, waiver.Line, SubjectOf(waiver)));
                }
            }

            if (waiver.Field(RecordFields.ExpiresOn) is { } expiresOn
                && IsoDate(expiresOn, out var expires)
                && today > expires)
            {
                findings.Add(new Finding("waiver-expired", $"Waiver '{waiver.Id}' stands past its expiresOn {expiresOn}.", waiver.File, waiver.Line, SubjectOf(waiver)));
            }
        }

        CheckOverlap(waivers, today, findings);
    }

    /// <summary>Reports waiver-duplicate for each live waiver sharing a waives item and an appliesTo record or path with an earlier live waiver.</summary>
    /// <param name="waivers">Every waiver record.</param>
    /// <param name="today">Today's date: a waiver past its expiry date no longer holds.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckOverlap(IReadOnlyList<Record> waivers, DateOnly today, List<Finding> findings)
    {
        var live = waivers
            .Where(waiver => Live(waiver, today))
            .OrderBy(waiver => waiver.Id, StringComparer.Ordinal)
            .ToList();

        for (var later = 1; later < live.Count; later++)
        {
            for (var earlier = 0; earlier < later; earlier++)
            {
                if (SharedCover(live[earlier], live[later]) is { } cover
                    && SharedScope(live[earlier], live[later]) is { } scope)
                {
                    findings.Add(new Finding("waiver-duplicate", $"Waiver '{live[later].Id}' overlaps waiver '{live[earlier].Id}': both cover '{cover}' on {scope}.", live[later].File, live[later].Line, SubjectOf(live[later])));
                }
            }
        }
    }

    /// <summary>Whether the waiver holds findings today: it has no expiry date, or its expiry date has not passed.</summary>
    /// <param name="waiver">The waiver record.</param>
    /// <param name="today">Today's date.</param>
    /// <returns>True when the waiver is live today.</returns>
    private static bool Live(Record waiver, DateOnly today) =>
        waiver.Field(RecordFields.ExpiresOn) is not { } expiresOn
        || (IsoDate(expiresOn, out var expires) && today <= expires);

    /// <summary>The first waives item both waivers name, in ordinal order, or null when they share none.</summary>
    /// <param name="first">The earlier live waiver.</param>
    /// <param name="second">The later live waiver.</param>
    /// <returns>The shared covers item, or null.</returns>
    private static string? SharedCover(Record first, Record second) =>
        first.Strings(RecordFields.Waives)
            .Intersect(second.Strings(RecordFields.Waives), StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>The first scope both waivers share: an appliesTo record, else a path glob, or null when they share neither.</summary>
    /// <param name="first">The earlier live waiver.</param>
    /// <param name="second">The later live waiver.</param>
    /// <returns>The shared scope as finding text, or null.</returns>
    private static string? SharedScope(Record first, Record second)
    {
        var subject = first.Ids(RecordFields.AppliesTo)
            .Intersect(second.Ids(RecordFields.AppliesTo), StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();

        if (subject is not null)
        {
            return $"'{subject}'";
        }

        var path = first.Ids(RecordFields.Paths)
            .Intersect(second.Ids(RecordFields.Paths), StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();

        return path is null ? null : $"path '{path}'";
    }

    /// <summary>Why a waives item cannot hold findings, or null when it can.</summary>
    /// <param name="cover">The waives item.</param>
    /// <returns>The reason the item is refused, or null.</returns>
    private static string? Refusal(string cover)
    {
        if (FindingCodes.Load.Contains(cover))
        {
            return "which the model needs in order to load, so no waiver covers it";
        }

        if (cover.Contains('#') || cover.Contains('/'))
        {
            return "which names a provision or page, so no waiver covers it by provision or page";
        }

        if (IsAnalyzerRule(cover) || AnalyzerProperties.Contains(cover))
        {
            return null;
        }

        if (FindingCodes.IsKnown(cover))
        {
            return null;
        }

        return "which no check emits, and which is no analyzer rule or MSBuild property";
    }

    /// <summary>Whether the waiver is a lasting waiver naming a cover no lasting waiver holds: it states the lasting kind, or it carries no expiry date and no gap kind, and its item belongs to a family <see cref="Suppression.IsLastingBanned(string?)" /> bans from lasting waivers, or is an exact analyzer rule or MSBuild layer-claim property.</summary>
    /// <param name="waiver">The waiver record.</param>
    /// <param name="cover">The single waives item the waiver names.</param>
    /// <returns>True when the waiver names the item as a lasting waiver and the item is banned for lasting waivers.</returns>
    private static bool LastingBan(Record waiver, string cover)
    {
        var kind = waiver.Field(RecordFields.Kind)?.Trim();
        var heldAsLasting = kind == "lasting"
            || (waiver.Field(RecordFields.ExpiresOn) is null && kind != "gap");

        return heldAsLasting
            && (Suppression.IsLastingBanned(cover) || IsAnalyzerRule(cover) || AnalyzerProperties.Contains(cover));
    }

    /// <summary>
    ///     Why a waiver on a lasting-banned family holds nothing, or null when it passes: its
    ///     combined <c>appliesTo</c> and <c>paths</c> targets count against
    ///     <see cref="Suppression.MaximumBannedFamilyTargets" />, and its <c>expiresOn</c> date
    ///     must stand present and at most <see cref="Suppression.MaximumBannedFamilyGapDays" />
    ///     days after its <c>created</c> date, or after today when it states no created date.
    ///     Covers outside a banned family, and an expiry date no record parses, state no reason here.
    /// </summary>
    /// <param name="waiver">The waiver record.</param>
    /// <param name="cover">The single waives item the waiver names.</param>
    /// <param name="today">Today's date: the span anchor when the waiver states no created date.</param>
    /// <returns>The reason the waiver holds nothing, or null when the waiver passes every banned-family cap.</returns>
    private static string? BannedFamilyViolation(Record waiver, string cover, DateOnly today)
    {
        if (!Suppression.IsLastingBanned(cover))
        {
            return null;
        }

        var targets = waiver.Ids(RecordFields.AppliesTo).Count + waiver.Ids(RecordFields.Paths).Count;

        if (targets == 0)
        {
            return "names no target in appliesTo or paths, which a gap waiver on a lasting-banned finding family requires";
        }

        if (targets > Suppression.MaximumBannedFamilyTargets)
        {
            return $"names {targets} targets in appliesTo and paths combined, more than the {Suppression.MaximumBannedFamilyTargets}-target maximum for a gap waiver on a lasting-banned finding family";
        }

        if (waiver.Field(RecordFields.ExpiresOn) is not { } expiresOn)
        {
            return "states no expiresOn date, which a gap waiver on a lasting-banned finding family requires";
        }

        if (!IsoDate(expiresOn, out var expires))
        {
            return null;
        }

        var anchor = waiver.Field(RecordFields.Created) is { } created && IsoDate(created, out var stated) ? stated : today;
        var span = expires.DayNumber - anchor.DayNumber;

        if (span < 0)
        {
            return $"expires on {expiresOn} before its start date {anchor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        }

        return span > Suppression.MaximumBannedFamilyGapDays
            ? $"runs from {anchor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} to its expiresOn {expiresOn}, a span of {span} days, more than the {Suppression.MaximumBannedFamilyGapDays}-day maximum for a gap waiver on a lasting-banned finding family"
            : null;
    }

    /// <summary>Whether the item is an exact analyzer rule identifier: LS or LB followed by four digits.</summary>
    /// <param name="item">The waives item.</param>
    /// <returns>True when the item is an analyzer rule identifier.</returns>
    private static bool IsAnalyzerRule(string item) =>
        item.Length == 6
        && char.ToUpperInvariant(item[0]) == 'L'
        && (char.ToUpperInvariant(item[1]) == 'S' || char.ToUpperInvariant(item[1]) == 'B')
        && item[2] >= '0' && item[2] <= '9'
        && item[3] >= '0' && item[3] <= '9'
        && item[4] >= '0' && item[4] <= '9'
        && item[5] >= '0' && item[5] <= '9';

    /// <summary>Whether the path holds a glob character, so it names no one exact file.</summary>
    /// <param name="path">The paths entry the waiver states.</param>
    /// <returns>True when the path holds a glob character.</returns>
    private static bool IsGlobPath(string path) =>
        path.Contains('*') || path.Contains('?') || path.Contains('[') || path.Contains(']');

    /// <summary>Whether the path names a folder, by a trailing slash.</summary>
    /// <param name="path">The paths entry the waiver states.</param>
    /// <returns>True when the path ends in a slash.</returns>
    private static bool IsFolderPath(string path)
    {
        var trimmed = path.Trim();

        return trimmed.EndsWith('/') || trimmed.EndsWith('\\');
    }
}
