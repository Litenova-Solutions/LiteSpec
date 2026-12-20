using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior
{

/// <summary>
///     The hold duration and job kind checks: a consistency hold waits a strictly positive duration,
///     and a job declares the schedule and dispatch its kind requires.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
internal static class HoldAndJobKindChecks
{
    /// <summary>How one declared hold duration reads against the strictly positive rule.</summary>
    private enum HoldReading
    {
        /// <summary>The value states a duration with a positive length.</summary>
        Positive,

        /// <summary>The value states a duration with no positive length.</summary>
        NonPositive,

        /// <summary>The value states a TimeSpan expression whose length only the generated code settles.</summary>
        Expression,

        /// <summary>The value states no readable duration.</summary>
        Unreadable,
    }

    /// <summary>Reports each consistency patience or holdDuration that reads as no duration or as zero or a negative duration, and each recurring-command or fan-out-worker job whose schedule or dispatch contradicts its kind.</summary>
    /// <param name="model">The loaded project model that holds every use case and job record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        RunHoldDurations(model, findings);
        RunJobKinds(model, findings);
    }

    /// <summary>Reports each use case whose consistency patience or holdDuration reads as no duration or as zero or a negative duration.</summary>
    /// <param name="model">The loaded project model that holds every use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void RunHoldDurations(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.Records.Where(record => record.Type == RecordTypes.UseCase))
        {
            if (useCase.Raw.ValueKind != JsonValueKind.Object
                || !useCase.Raw.TryGetProperty(RecordFields.Consistency, out var consistency)
                || consistency.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            CheckHoldMember(useCase, consistency, RecordFields.Patience, findings);
            CheckHoldMember(useCase, consistency, RecordFields.HoldDuration, findings);
        }
    }

    /// <summary>Reports one consistency hold member that declares no readable duration, or a duration with no positive length.</summary>
    /// <param name="useCase">The use case record whose consistency hold is judged.</param>
    /// <param name="consistency">The consistency object of the use case.</param>
    /// <param name="member">The hold member to judge: patience or holdDuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckHoldMember(Record useCase, JsonElement consistency, string member, List<Finding> findings)
    {
        if (!consistency.TryGetProperty(member, out var value))
        {
            return;
        }

        switch (ClassifyHold(value))
        {
            case HoldReading.Positive:
            case HoldReading.Expression:
                return;
            case HoldReading.NonPositive:
                findings.Add(new Finding("hold-duration-invalid",
                    $"Use case '{useCase.Id}' declares consistency.{member} '{Shown(value)}', which parses to zero or a negative duration; declare a strictly positive duration.",
                    useCase.File, useCase.Line, SubjectOf(useCase)));
                return;
            default:
                var words = value.ValueKind == JsonValueKind.String
                    ? $"'{Shown(value)}' as no readable duration"
                    : "with no duration text";

                findings.Add(new Finding("hold-duration-invalid",
                    $"Use case '{useCase.Id}' declares consistency.{member} {words}; declare a strictly positive duration.",
                    useCase.File, useCase.Line, SubjectOf(useCase)));
                return;
        }
    }

    /// <summary>The declared hold value as written, for finding words.</summary>
    /// <param name="value">The declared hold value.</param>
    /// <returns>The string text, or the raw JSON text of a non-string value.</returns>
    private static string Shown(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.GetRawText();

    /// <summary>Reads one declared hold value the way the patience renderer states it: a number of seconds, an ISO 8601 duration, a whole number of seconds as text, or a TimeSpan expression written as generated code.</summary>
    /// <param name="value">The declared hold value of one consistency member.</param>
    /// <returns>Positive for a duration with a positive length, NonPositive for zero or a negative length, Expression for a TimeSpan expression, and Unreadable for no readable duration.</returns>
    private static HoldReading ClassifyHold(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                if (value.TryGetInt64(out var seconds))
                {
                    return seconds > 0 ? HoldReading.Positive : HoldReading.NonPositive;
                }

                return value.TryGetDouble(out var fractional)
                    ? (fractional > 0 ? HoldReading.Positive : HoldReading.NonPositive)
                    : HoldReading.Unreadable;
            case JsonValueKind.String:
                var text = value.GetString()?.Trim() ?? "";

                if (text.Length == 0)
                {
                    return HoldReading.Unreadable;
                }

                if (TryDurationTicks(text, out var ticks))
                {
                    return ticks > 0 ? HoldReading.Positive : HoldReading.NonPositive;
                }

                if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var wholeSeconds))
                {
                    return wholeSeconds > 0 ? HoldReading.Positive : HoldReading.NonPositive;
                }

                return IsTimeSpanExpression(text) ? HoldReading.Expression : HoldReading.Unreadable;
            default:
                return HoldReading.Unreadable;
        }
    }

    /// <summary>Whether one patience text reads as a C# TimeSpan expression: a qualified member access or factory call with no literal, separator, or line break.</summary>
    /// <param name="text">The patience text as written, trimmed.</param>
    /// <returns>True when the text is a plain dotted expression.</returns>
    private static bool IsTimeSpanExpression(string text) =>
        text.Length > 0
        && char.IsLetter(text[0])
        && text.Contains('.', StringComparison.Ordinal)
        && text.All(ch => char.IsLetterOrDigit(ch) || ch is '.' or '_' or '(' or ')' or ',' or ' ');

    /// <summary>Reports each job whose declared kind is recurring-command or fan-out-worker and whose schedule or dispatch contradicts that kind.</summary>
    /// <param name="model">The loaded project model that holds every job and use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void RunJobKinds(ProjectModel model, List<Finding> findings)
    {
        foreach (var job in model.Records.Where(record => record.Type == RecordTypes.Job))
        {
            var kind = job.Field(RecordFields.Kind);

            if (kind == "recurring-command")
            {
                CheckRecurringCommand(model, job, findings);
            }
            else if (kind == "fan-out-worker")
            {
                CheckFanOutWorker(job, findings);
            }
        }
    }

    /// <summary>Reports a recurring-command job with no recurring schedule, an every interval with no positive length, no single command dispatch, or a dispatch that names no command use case.</summary>
    /// <param name="model">The loaded project model that resolves the use case the job runs.</param>
    /// <param name="job">The recurring-command job record to judge.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRecurringCommand(ProjectModel model, Record job, List<Finding> findings)
    {
        ScheduleOf(job, out var every, out var cron, out _);

        if (!HasText(every) && !HasText(cron))
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'recurring-command' with no recurring schedule; declare schedule.every or schedule.cron.",
                job.File, job.Line, SubjectOf(job)));
        }
        else
        {
            CheckEveryInterval(job, "recurring-command", every, findings);
        }

        var runs = DispatchTargets(job, RecordFields.Runs);
        var queries = DispatchTargets(job, RecordFields.Queries);

        if (runs.Count == 0 && queries.Count == 0)
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'recurring-command' with no command effect; declare one effect running one command use case.",
                job.File, job.Line, SubjectOf(job)));
            return;
        }

        if (runs.Count != 1 || queries.Count > 0)
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'recurring-command' dispatching '{string.Join("', '", runs.Concat(queries).Order(StringComparer.Ordinal))}'; a recurring-command job dispatches a single command.",
                job.File, job.Line, SubjectOf(job)));
            return;
        }

        var target = runs[0];

        if (!model.ById.TryGetValue(Identifiers.BaseId(target), out var resolved))
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'recurring-command' running '{target}', which no record holds; a recurring-command job dispatches a single command.",
                job.File, job.Line, SubjectOf(job)));
        }
        else if (resolved.Type != RecordTypes.UseCase)
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'recurring-command' running '{target}', which is a {resolved.Type}; a recurring-command job dispatches a single command.",
                job.File, job.Line, SubjectOf(job)));
        }
        else if (resolved.Field(RecordFields.Kind) != "command")
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'recurring-command' running '{target}', which is no command; a recurring-command job dispatches a single command.",
                job.File, job.Line, SubjectOf(job)));
        }
    }

    /// <summary>Reports a fan-out-worker job with no schedule constants, an every interval with no positive length, or a single dispatch where the hand-written worker fans out across records.</summary>
    /// <param name="job">The fan-out-worker job record to judge.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFanOutWorker(Record job, List<Finding> findings)
    {
        if (!AutomationChecks.StructuredSchedule(job))
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'fan-out-worker' with no schedule; declare schedule constants with every, cron, or startup.",
                job.File, job.Line, SubjectOf(job)));
        }

        ScheduleOf(job, out var every, out _, out _);
        CheckEveryInterval(job, "fan-out-worker", every, findings);

        var dispatched = DispatchTargets(job, RecordFields.Runs)
            .Concat(DispatchTargets(job, RecordFields.Queries))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (dispatched.Count == 1)
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind 'fan-out-worker' dispatching only '{dispatched[0]}'; a fan-out-worker job is hand-written and fans out across records, so it declares no single dispatch.",
                job.File, job.Line, SubjectOf(job)));
        }
    }

    /// <summary>The use case identifiers a job dispatches under one effect member, each once by base identifier, in first-written form.</summary>
    /// <param name="job">The job record whose effects are read.</param>
    /// <param name="member">The effect member to read: runs or queries.</param>
    /// <returns>The dispatched identifiers, each once, in the order first written.</returns>
    private static List<string> DispatchTargets(Record job, string member)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var targets = new List<string>();

        foreach (var effect in EffectEntries(job))
        {
            foreach (var target in LinkStrings(effect, member))
            {
                if (seen.Add(Identifiers.BaseId(target)))
                {
                    targets.Add(target);
                }
            }
        }

        return targets;
    }

    /// <summary>Reads the schedule members of one job record as written.</summary>
    /// <param name="job">The job record whose schedule field is inspected.</param>
    /// <param name="every">The schedule every value when the schedule holds one, otherwise null.</param>
    /// <param name="cron">The schedule cron value when the schedule holds one, otherwise null.</param>
    /// <param name="at">The schedule at value when the schedule holds one, otherwise null.</param>
    /// <returns>True when the job carries a schedule object; otherwise false.</returns>
    private static bool ScheduleOf(Record job, out string? every, out string? cron, out string? at)
    {
        every = null;
        cron = null;
        at = null;

        if (job.Raw.ValueKind != JsonValueKind.Object
            || !job.Raw.TryGetProperty(RecordFields.Schedule, out var schedule)
            || schedule.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        every = Str(schedule, RecordFields.Every);
        cron = Str(schedule, RecordFields.Cron);
        at = Str(schedule, RecordFields.At);

        return true;
    }

    /// <summary>Decides whether schedule text states anything once trimmed.</summary>
    /// <param name="text">The schedule text to judge, or null when the member is absent.</param>
    /// <returns>True when the trimmed text is non-empty; otherwise false.</returns>
    private static bool HasText(string? text) => text?.Trim().Length > 0;

    /// <summary>Reports one declared schedule every interval that reads as nothing, or as a duration with no positive length.</summary>
    /// <param name="job">The job record whose interval is judged.</param>
    /// <param name="kind">The declared job kind, for the finding words.</param>
    /// <param name="every">The schedule every value as written, or null when the job declares none.</param>
    /// <param name="findings">The list that receives the finding this check raises.</param>
    private static void CheckEveryInterval(Record job, string kind, string? every, List<Finding> findings)
    {
        if (every is null)
        {
            return;
        }

        var trimmed = every.Trim();

        if (trimmed.Length == 0)
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind '{kind}' with schedule.every reading as nothing; declare a strictly positive interval.",
                job.File, job.Line, SubjectOf(job)));
            return;
        }

        if (!LooksLikeDuration(trimmed))
        {
            return;
        }

        if (!TryDurationTicks(trimmed, out var ticks) || ticks <= 0)
        {
            findings.Add(new Finding("job-kind-invalid",
                $"Job '{job.Id}' declares kind '{kind}' with schedule.every '{every}' as no positive interval; declare a strictly positive interval.",
                job.File, job.Line, SubjectOf(job)));
        }
    }

    /// <summary>Decides whether a schedule interval text reads as a duration literal rather than a setting reference.</summary>
    /// <param name="text">The schedule every value to judge.</param>
    /// <returns>True when the trimmed text opens with P, +P, or -P, as an ISO 8601 duration does; otherwise false.</returns>
    private static bool LooksLikeDuration(string text)
    {
        var trimmed = text.Trim();

        return trimmed.StartsWith('P')
            || trimmed.StartsWith("+P", StringComparison.Ordinal)
            || trimmed.StartsWith("-P", StringComparison.Ordinal);
    }

    /// <summary>Reads an ISO 8601 duration as ticks: an optional sign, then P, week, day and time components in order, with the sign applied at the end.</summary>
    /// <param name="text">The duration text to read.</param>
    /// <param name="ticks">The duration in ticks when the text reads as a duration, with the sign applied; zero when it does not.</param>
    /// <returns>True when the text is one ISO 8601 duration with at least one component a TimeSpan can state; otherwise false.</returns>
    private static bool TryDurationTicks(string text, out long ticks)
    {
        ticks = 0;
        var trimmed = text.Trim();

        if (trimmed.Length < 2)
        {
            return false;
        }

        var negative = false;
        var index = 0;

        if (trimmed[0] is '-' or '+')
        {
            negative = trimmed[0] == '-';
            index = 1;
        }

        if (index >= trimmed.Length || trimmed[index] != 'P')
        {
            return false;
        }

        index++;
        var inTime = false;
        var any = false;
        decimal total = 0;

        while (index < trimmed.Length)
        {
            if (trimmed[index] == 'T')
            {
                if (inTime)
                {
                    return false;
                }

                inTime = true;
                index++;
                continue;
            }

            var start = index;

            while (index < trimmed.Length && (char.IsDigit(trimmed[index]) || trimmed[index] == '.'))
            {
                index++;
            }

            if (start == index || index >= trimmed.Length
                || !decimal.TryParse(trimmed[start..index], NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            var unit = trimmed[index++];
            long unitTicks;

            switch (unit)
            {
                case 'W' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay * 7;
                    break;
                case 'D' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay;
                    break;
                case 'H' when inTime:
                    unitTicks = TimeSpan.TicksPerHour;
                    break;
                case 'M' when inTime:
                    unitTicks = TimeSpan.TicksPerMinute;
                    break;
                case 'S' when inTime:
                    unitTicks = TimeSpan.TicksPerSecond;
                    break;
                default:
                    return false;
            }

            try
            {
                total += value * unitTicks;
            }
            catch (OverflowException)
            {
                return false;
            }

            any = true;
        }

        if (!any || total > long.MaxValue)
        {
            return false;
        }

        ticks = (long)decimal.Round(total);

        if (negative)
        {
            ticks = -ticks;
        }

        return true;
    }
}

}

#pragma warning disable SA1402 // The partial checker hook lives beside its check in this file.
namespace LiteSpec.Cli.Model
{

/// <summary>The hold duration and job kind part of the checker.</summary>
static partial class Checker
{
    /// <summary>Runs the hold duration and job kind checks when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="findings">The findings list to append to.</param>
    static partial void RunHoldAndJobKindChecks(ProjectModel model, List<Finding> findings) =>
        LiteSpec.Cli.Model.Checks.Behavior.HoldAndJobKindChecks.Run(model, findings);
}
}
#pragma warning restore SA1402
