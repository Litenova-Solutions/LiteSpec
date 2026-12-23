using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace LiteSpec.Model;

/// <summary>
///     Partitions findings from waivers, shared by every check host. A waiver
///     holds a finding only under the closed v7.0 discipline: it names one
///     concrete finding code, it names explicit subject records or exact file
///     paths, a gap waiver ends within thirty days, and a lasting waiver never
///     holds a placement, naming, or analyzer finding.
/// </summary>
/// <follows>litespec/core/agent#apply-guidance-precedence</follows>
/// <follows>litespec/core/waivers#record-accepted-gaps-as-waivers</follows>
public static class Suppression
{
    /// <summary>The longest span, in days, a gap waiver may run from its start to its <c>expiresOn</c> date.</summary>
    public const int MaximumGapDays = 30;

    /// <summary>The longest span, in days, a gap waiver on a lasting-banned finding family may run.</summary>
    public const int MaximumBannedFamilyGapDays = 14;

    /// <summary>The maximum combined appliesTo + paths target count allowed on a banned-family gap waiver.</summary>
    public const int MaximumBannedFamilyTargets = 5;

    /// <summary>
    ///     Gets the placement, naming, analyzer, sync, and parity finding codes no lasting waiver
    ///     holds: a perpetual waiver never sets these aside, so a project closes
    ///     the finding or carries a narrow dated gap waiver instead.
    /// </summary>
    public static IReadOnlyCollection<string> LastingBannedCodes => LastingBanCodes;

    /// <summary>Whether the given finding code belongs to a family banned from lasting waivers.</summary>
    /// <param name="code">The concrete finding code.</param>
    /// <returns>True when lasting waivers cannot hold the code.</returns>
    public static bool IsLastingBanned(string? code) =>
        code is { Length: > 0 }
        && (LastingBanCodes.Contains(code)
            || code.EndsWith("-unimplemented", StringComparison.Ordinal));

    /// <summary>
    ///     The placement, naming, analyzer, sync, and parity finding codes no lasting waiver
    ///     holds: a perpetual waiver never sets these aside, so a project closes
    ///     the finding or carries a dated gap waiver instead.
    /// </summary>
    private static readonly HashSet<string> LastingBanCodes = new(StringComparer.Ordinal)
    {
        "record-placement-invalid",
        "code-placement-drift",
        "shared-type-placement-wide",
        "on-failure-placement-invalid",
        "external-system-placement-wide",
        "folder-ungrouped",
        "workspace-entry-undeclared",
        "solution-file-undeclared",
        "solution-project-unrecorded",
        "solution-entry-missing",
        "generated-orphaned",
        "route-undeclared",
        "extension-unused",
        "folder-unreachable",
        "mark-folder-drift",
        "identifier-invalid",
        "identifier-title-invalid",
        "rule-name-invalid",
        "job-name-invalid",
        "integration-event-name-invalid",
        "template-key-invalid",
        "read-model-key-invalid",
        "use-case-verb-invalid",
        "use-case-verb-unknown",
        "permission-verb-unknown",
        "analyzer-lowering-unrecorded",
        "sync-suppressed",
        "sync-suppression-wide",
        "sync-drift",
        "refusal-catalog-drift",
        "use-case-endpoint-missing",
        "reader-missing",
        "reader-registration-missing",
        "sync-target-unproduced",
        "semantic-read-degraded",
        "hooks-not-activated",
        "storage-access-foreign",
        "cross-module-reader-duplicate",
        "custom-handler-unreasoned",
        "external-client-undeclared",
        "endpoint-contract-drift",
    };

    /// <summary>
    ///     Splits findings into reported and covered. A waiver holds the findings it covers on the
    ///     subjects and paths it names. It covers only the one concrete finding code its single
    ///     <c>waives</c> item names: a waiver naming a provision, a page, several items, or no known
    ///     code holds nothing, except the codes the model needs in order to load, which no waiver
    ///     holds. A waiver targets findings by explicit subject identifier in <c>appliesTo</c> or by
    ///     exact file path in <c>paths</c>; a path holding a glob character or naming a folder holds
    ///     nothing. A gap waiver holds only inside its thirty-day span and until its expiry date; a
    ///     lasting waiver holds until it is changed, except on the placement, naming, and analyzer
    ///     codes above. A waiver naming a use case also covers findings about the scenarios and
    ///     results it holds. A waiver finding is never held.
    /// </summary>
    /// <param name="findings">Every finding, in report order.</param>
    /// <param name="records">Every record.</param>
    /// <param name="root">The project root.</param>
    /// <param name="today">Today's date.</param>
    /// <param name="useCaseOfHome">The id of the use case a home names, when one holds it.</param>
    /// <param name="codesOfProvision">Retained for call-site compatibility. A v7 waiver names its finding code directly, so no provision lookup governs coverage and this lookup is not consulted.</param>
    /// <returns>The reported findings and the covered ones, each in report order.</returns>
    public static (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Partition(
        IReadOnlyList<Finding> findings,
        IReadOnlyList<IRecordFields> records,
        string root,
        DateTime today,
        Func<string, string?> useCaseOfHome,
        Func<string, IReadOnlyList<string>>? codesOfProvision = null)
    {
        _ = codesOfProvision;

        var todayOnly = today.Date;

        // A waiver holds a finding only when it passes the whole discipline: one concrete
        // code, an explicit subject or exact path, and a live span for its kind.
        var live = records
            .Where(record => record.Type == "waiver")
            .Select(waiver => new LiveWaiver(waiver))
            .Where(waiver => waiver.Code is not null && waiver.IsLive(todayOnly))
            .ToList();
        var kept = new List<Finding>();
        var covered = new List<Finding>();

        foreach (var finding in findings)
        {
            if (finding.Code is "waiver-expired" or "waiver-invalid")
            {
                kept.Add(finding);
                continue;
            }

            // A waiver naming a use case also covers findings about the scenarios and results it holds,
            // except on lasting-banned families where unbounded home expansion is disallowed.
            var subjects = new List<string>();

            if (finding.Subject is not null)
            {
                subjects.Add(finding.Subject);

                if (!IsLastingBanned(finding.Code)
                    && (finding.Subject.StartsWith("scenario/", StringComparison.Ordinal) || finding.Subject.StartsWith("result/", StringComparison.Ordinal))
                    && Identifiers.TrySplit(finding.Subject, out _, out var home, out _)
                    && home is not null
                    && useCaseOfHome(home) is string holder)
                {
                    subjects.Add(holder);
                }
            }

            var relative = RootRelative(root, finding.Path);
            var isCovered = live.Any(waiver =>
                string.Equals(waiver.Code, finding.Code, StringComparison.Ordinal)
                && (subjects.Any(subject => waiver.Subjects.Contains(subject))
                    || waiver.Paths.Contains(relative)));

            (isCovered ? covered : kept).Add(finding);
        }

        return (kept, covered);
    }

    /// <summary>The one concrete finding code a waiver names, or null when its <c>waives</c> holds anything else.</summary>
    /// <param name="waiver">The waiver record.</param>
    /// <returns>The single known finding code the waiver names, or null when it names a provision, a page, several items, an unknown code, or a code the model needs in order to load.</returns>
    private static string? SingleCode(IRecordFields waiver)
    {
        var waives = waiver.Ids("waives");

        if (waives.Count != 1)
        {
            return null;
        }

        var item = waives[0].Trim();

        if (!FindingCodes.IsKnown(item) || FindingCodes.Load.Contains(item))
        {
            return null;
        }

        return item;
    }

    /// <summary>Whether the path names one exact file: it holds no glob character and does not end in a folder slash.</summary>
    /// <param name="path">The path text the waiver states.</param>
    /// <returns>The path with forward slashes and no leading slash, or null when the path is not one exact file.</returns>
    private static string? ExactPath(string path)
    {
        var exact = path.Trim().Replace('\\', '/').TrimStart('/');

        if (exact.Length == 0
            || exact.EndsWith("/", StringComparison.Ordinal)
            || exact.Contains('*')
            || exact.Contains('?'))
        {
            return null;
        }

        return exact;
    }

    /// <summary>A disciplined waiver, with the one code it holds, its subjects, its exact paths, and its kind dates.</summary>
    private sealed class LiveWaiver
    {
        /// <summary>Initializes a new instance of the <see cref="LiveWaiver"/> class.</summary>
        /// <param name="waiver">The waiver record.</param>
        public LiveWaiver(IRecordFields waiver)
        {
            Code = SingleCode(waiver);
            Subjects = new HashSet<string>(waiver.Ids("appliesTo"), StringComparer.Ordinal);
            Paths = new HashSet<string>(
                waiver.Ids("paths").Select(ExactPath).Where(path => path is not null).Select(path => path!),
                StringComparer.Ordinal);
            Kind = waiver.Field("kind");
            ExpiresOn = waiver.Field("expiresOn");
            Created = waiver.Field("created");
        }

        /// <summary>Gets the one finding code the waiver holds, or null when it holds no code.</summary>
        public string? Code { get; }

        /// <summary>Gets the subjects the waiver holds.</summary>
        public HashSet<string> Subjects { get; }

        /// <summary>Gets the exact file paths the waiver holds.</summary>
        public HashSet<string> Paths { get; }

        /// <summary>Gets the stated waiver kind, or null when the record states none.</summary>
        public string? Kind { get; }

        /// <summary>Gets the stated expiry date text, or null when the record states none.</summary>
        public string? ExpiresOn { get; }

        /// <summary>Gets the stated start date text, or null when the record states none.</summary>
        public string? Created { get; }

        /// <summary>
        ///     Whether the waiver holds findings on the day. A gap waiver holds only until its
        ///     expiry date and only inside a span of at most thirty days from its start, its
        ///     <c>created</c> date when it states one and today otherwise. A lasting waiver holds
        ///     with no expiry date except on a placement, naming, or analyzer code. A waiver with
        ///     no stated kind reads its expiry date alone, as the record shape check reports the
        ///     missing kind.
        /// </summary>
        /// <param name="today">Today's date.</param>
        /// <returns>True when the waiver holds findings today.</returns>
        public bool IsLive(DateTime today)
        {
            if (Code is null)
            {
                return false;
            }

            var expires = default(DateTime);
            var hasExpiry = ExpiresOn is not null && IsoDate(ExpiresOn, out expires);
            var isBannedFamily = IsLastingBanned(Code);

            switch (Kind?.Trim())
            {
                case "gap":
                {
                    if (!hasExpiry || today > expires)
                    {
                        return false;
                    }

                    if (isBannedFamily && (Subjects.Count + Paths.Count) > MaximumBannedFamilyTargets)
                    {
                        return false;
                    }

                    var anchor = Created is not null && IsoDate(Created, out var created) ? created : today;

                    if (Created is not null && IsoDate(Created, out var stated) && today < stated)
                    {
                        return false;
                    }

                    var maxSpan = isBannedFamily ? MaximumBannedFamilyGapDays : MaximumGapDays;
                    var span = (expires.Date - anchor.Date).Days;

                    return span >= 0 && span <= maxSpan;
                }

                case "lasting":
                    return ExpiresOn is null && !isBannedFamily;

                default:
                    if (ExpiresOn is null)
                    {
                        return !isBannedFamily;
                    }

                    if (!hasExpiry || today > expires)
                    {
                        return false;
                    }

                    if (isBannedFamily)
                    {
                        if ((Subjects.Count + Paths.Count) > MaximumBannedFamilyTargets)
                        {
                            return false;
                        }

                        var span = (expires.Date - today.Date).Days;
                        return span >= 0 && span <= MaximumBannedFamilyGapDays;
                    }

                    return true;
            }
        }
    }

    /// <summary>A finding's file as a forward-slash path from the project root.</summary>
    /// <param name="root">The project root.</param>
    /// <param name="path">The finding's file path.</param>
    /// <returns>The forward-slash path from the project root.</returns>
    private static string RootRelative(string root, string path)
    {
        var relative = Path.IsPathRooted(path) ? RelativeTo(root, path) : path;

        return relative.Replace('\\', '/');
    }

    /// <summary>
    ///     The path from one folder to another, with forward slashes: dot when both name
    ///     the same folder, the path itself when they share no root.
    /// </summary>
    /// <param name="root">The folder to read from.</param>
    /// <param name="path">The path to read.</param>
    /// <returns>The path from the root folder, with forward slashes.</returns>
    private static string RelativeTo(string root, string path)
    {
        var comparison = Path.DirectorySeparatorChar == '\\'
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var from = root.Replace('\\', '/').TrimEnd('/');
        var to = path.Replace('\\', '/');

        if (!string.Equals(RootName(from), RootName(to), comparison))
        {
            return path;
        }

        var fromSegments = from.Split(['/'], StringSplitOptions.RemoveEmptyEntries);
        var toSegments = to.Split(['/'], StringSplitOptions.RemoveEmptyEntries);
        var common = 0;

        while (common < fromSegments.Length
            && common < toSegments.Length
            && string.Equals(fromSegments[common], toSegments[common], comparison))
        {
            common++;
        }

        var parts = new List<string>();

        for (var index = common; index < fromSegments.Length; index++)
        {
            parts.Add("..");
        }

        for (var index = common; index < toSegments.Length; index++)
        {
            parts.Add(toSegments[index]);
        }

        return parts.Count == 0 ? "." : string.Join("/", parts);
    }

    /// <summary>The root two paths must share: a drive, a UNC share, or the filesystem root.</summary>
    /// <param name="value">The path to read.</param>
    /// <returns>The root the path starts from.</returns>
    private static string RootName(string value)
    {
        if (value.StartsWith("//", StringComparison.Ordinal))
        {
            var segments = value.Split(['/'], StringSplitOptions.RemoveEmptyEntries);

            return segments.Length >= 2
                ? "//" + segments[0] + "/" + segments[1]
                : value;
        }

        if (value.Length >= 2 && value[1] == ':')
        {
            return value.Substring(0, 2);
        }

        return value.StartsWith("/", StringComparison.Ordinal) ? "/" : "";
    }

    // Record dates are ISO 8601, so they parse the same under every culture.
    /// <summary>Tries to read an ISO date.</summary>
    /// <param name="text">The date text.</param>
    /// <param name="date">The date read, when one reads.</param>
    /// <returns>True when the text is an ISO date.</returns>
    private static bool IsoDate(string text, out DateTime date) =>
        DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
