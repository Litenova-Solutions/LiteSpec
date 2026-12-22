using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The setting flag checks: a feature-flag setting past its expiry date is reported unless an active waiver holds it.</summary>
/// <follows>litespec/core/waivers#record-accepted-gaps-as-waivers</follows>
/// <follows>litespec/core/scopes#set-a-rule-aside-only-through-a-recorded-waiver</follows>
internal static class SettingFlagChecks
{
    /// <summary>The rollout field carrying a feature flag's kind, expiry date and owner.</summary>
    const string RolloutField = "rollout";

    /// <summary>The rollout kind of a feature flag.</summary>
    const string FeatureFlagKind = "feature-flag";

    /// <summary>Reports a feature-flag setting whose expiry date has passed with no active waiver covering it.</summary>
    /// <param name="model">The loaded project model that holds every setting and waiver record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var waived = WaivedSubjects(model, today);

        foreach (var setting in model.RecordsOfType(RecordTypes.Setting))
        {
            if (setting.Raw.ValueKind != JsonValueKind.Object
                || !setting.Raw.TryGetProperty(RolloutField, out var rollout)
                || rollout.ValueKind != JsonValueKind.Object
                || Str(rollout, RecordFields.Kind) != FeatureFlagKind
                || Str(rollout, RecordFields.ExpiresOn) is not { Length: > 0 } expiresOn
                || !DateOnly.TryParseExact(expiresOn, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expires)
                || expires >= today
                || waived.Contains(setting.Id))
            {
                continue;
            }

            findings.Add(new Finding("setting-flag-expired", $"Setting '{setting.Id}' is a feature flag that expired on {expiresOn} with no active waiver.", setting.File, setting.Line, SubjectOf(setting)));
        }
    }

    /// <summary>The setting subjects an active waiver holds for this check's finding code.</summary>
    /// <param name="model">The loaded project model that holds every waiver record.</param>
    /// <param name="today">The current date a waiver expiry is judged against.</param>
    /// <returns>The appliesTo subjects of each live waiver waiving setting-flag-expired.</returns>
    private static HashSet<string> WaivedSubjects(ProjectModel model, DateOnly today)
    {
        var subjects = new HashSet<string>(StringComparer.Ordinal);

        foreach (var waiver in model.RecordsOfType(RecordTypes.Waiver))
        {
            if (!waiver.Strings(RecordFields.Waives).Contains("setting-flag-expired", StringComparer.Ordinal))
            {
                continue;
            }

            // A waiver holds until its expiry day; one with no expiry date holds until it is changed.
            if (waiver.Field(RecordFields.ExpiresOn) is { Length: > 0 } expiresOn
                && !(DateOnly.TryParseExact(expiresOn, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry)
                    && today <= expiry))
            {
                continue;
            }

            subjects.UnionWith(waiver.Strings(RecordFields.AppliesTo));
        }

        return subjects;
    }
}
