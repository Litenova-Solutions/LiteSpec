using LiteSpec.Cli.Model.Readers.Suppressions;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.ProseText;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The analyzer suppression check, kept in one class so the partial checker holds only the entry point.
/// </summary>
/// <follows>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</follows>
internal static class AnalyzerSuppressionChecks
{
    /// <summary>The LiteBus rules this check watches: a lowering of any other rule is outside this finding code.</summary>
    private static readonly HashSet<string> RequiredLiteBusRules = new(StringComparer.Ordinal)
    {
        "LB1017", "LB1023", "LB1024", "LB1029", "LB1032",
    };

    /// <summary>
    ///     Runs analyzer-lowering-unrecorded: every LiteSpec analyzer rule and the
    ///     required LiteBus rules lowered or suppressed in an .editorconfig, a
    ///     .globalconfig, a NoWarn element, a #pragma warning disable or a
    ///     SuppressMessage, while no live waiver covers the provision the rule
    ///     enforces. A waiver covers the provision when it is live and its waives
    ///     names the provision, its page, or this finding code. A rule the carried
    ///     release names no provision for still reports: only a live waiver naming
    ///     this finding code covers it.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    public static void Run(ProjectModel model, List<Finding> findings)
    {
        var suppressions = SuppressionReader.Read(model.Config.Root);

        if (suppressions.Count == 0)
        {
            return;
        }

        var provisions = AnalyzerRuleProvisions.Read();
        var covered = CoveredProvisions(model, out var codeCovered);

        foreach (var suppression in suppressions)
        {
            if (!IsWatched(suppression.Rule))
            {
                continue;
            }

            var known = provisions.TryGetValue(suppression.Rule, out var provision);

            if (codeCovered || (known && (covered.Contains(provision!) || covered.Contains(provision!.Split('#')[0]))))
            {
                continue;
            }

            findings.Add(new Finding(
                "analyzer-lowering-unrecorded",
                Message(suppression, known ? provision : null),
                suppression.File,
                suppression.Line,
                null)
            {
                Reader = Finding.RoslynReader,
                ReaderIsQualified = true,
            });
        }
    }

    /// <summary>Whether this finding code watches the rule: every LiteSpec rule, and the required LiteBus rules.</summary>
    /// <param name="rule">The analyzer rule identifier the suppression names.</param>
    /// <returns>True when a lowering of the rule reports analyzer-lowering-unrecorded; otherwise false.</returns>
    private static bool IsWatched(string rule) =>
        rule.StartsWith("LS", StringComparison.Ordinal) || RequiredLiteBusRules.Contains(rule);

    /// <summary>
    ///     Every provision a live waiver covers, and whether a live waiver covers
    ///     this finding code itself. A waiver is live when it has no expiresOn date, or its
    ///     expiresOn date is today or later, as the suppression partition reads it.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="codeCovered">Whether a live waiver names analyzer-lowering-unrecorded in its waives.</param>
    /// <returns>The provision and page identifiers the live waivers name in their waives.</returns>
    private static HashSet<string> CoveredProvisions(ProjectModel model, out bool codeCovered)
    {
        var covered = new HashSet<string>(StringComparer.Ordinal);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        codeCovered = false;

        foreach (var record in model.Records.Where(candidate => candidate.Type == RecordTypes.Waiver))
        {
            if (record.Field(RecordFields.ExpiresOn) is { } expiresOn
                && (!IsoDate(expiresOn, out var expires) || today > expires))
            {
                continue;
            }

            foreach (var cover in record.Ids(RecordFields.Waives))
            {
                if (cover.Equals("analyzer-lowering-unrecorded", StringComparison.Ordinal))
                {
                    codeCovered = true;
                }
                else if (cover.StartsWith("litespec/", StringComparison.Ordinal))
                {
                    covered.Add(cover);
                }
            }
        }

        return covered;
    }

    /// <summary>The message one unrecorded lowering or suppression reports: the rule, how it is lowered or suppressed, and the provision no live waiver covers.</summary>
    /// <param name="suppression">The lowering or suppression the finding reports.</param>
    /// <param name="provision">The provision the rule enforces, or null when no release map names one.</param>
    /// <returns>The finding message for the suppression.</returns>
    private static string Message(AnalyzerSuppression suppression, string? provision)
    {
        var lowered = suppression.Kind switch
        {
            ".editorconfig" or ".globalconfig" => $"lowered to '{suppression.Detail}' in '{suppression.Kind}'",
            "NoWarn" => $"suppressed by 'NoWarn' in '{Path.GetFileName(suppression.File)}'",
            "#pragma warning disable" => "suppressed by '#pragma warning disable'",
            "SuppressMessage" => "suppressed by 'SuppressMessage'",
            _ => $"lowered or suppressed in '{suppression.Kind}'",
        };

        return provision is not null
            ? $"Analyzer rule '{suppression.Rule}' is {lowered} with no live waiver covering '{provision}'."
            : $"Analyzer rule '{suppression.Rule}' is {lowered} with no live waiver covering the provision it enforces.";
    }
}
