using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;
using static LiteSpec.Cli.Model.Checks.Behavior.RuleTable.RuleTableKeys;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The rule-table checks: every row value stays within its closed set, every cross-reference names a row key its table holds, every required role is played by a row, the rows leave no date uncovered, each overlap finding names the shared range, and the use cases computing one value agree on its sign.</summary>
/// <follows>litespec/core/domain-model#state-what-an-empty-table-will-hold</follows>
/// <follows>litespec/core/domain-model#close-the-value-set-of-every-meaning-column</follows>
/// <follows>litespec/core/rulebooks#name-a-role-not-a-row</follows>
/// <follows>litespec/core/rulebooks#validate-rule-tables-before-serving</follows>
/// <follows>litespec/core/domain-model#cover-every-date-in-use</follows>
/// <follows>litespec/core/domain-model#state-the-sign-of-every-amount</follows>
/// <follows>litespec/core/rulebooks#localize-explained-rule-table-rows</follows>
internal static class RuleTableChecks
{
    /// <summary>Reports a rule-table row whose value is outside the closed set its table lists in choices.</summary>
    /// <param name="model">The loaded project model that holds every rule-table record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunValueClosedSet(ProjectModel model, List<Finding> findings)
    {
        foreach (var table in model.Records
            .Where(record => record.Type == RecordTypes.RuleTable)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (table.Raw.ValueKind != JsonValueKind.Object
                || !table.Raw.TryGetProperty(RecordFields.Choices, out var choices))
            {
                continue;
            }

            if (choices.ValueKind != JsonValueKind.Array)
            {
                findings.Add(new Finding("record-invalid", $"Rule tables '{table.Id}' holds choices that are not a list.", table.File, table.Line, SubjectOf(table)));
                continue;
            }

            var allowed = choices.EnumerateArray().ToList();

            if (allowed.Count == 0)
            {
                findings.Add(new Finding("record-invalid", $"Rule tables '{table.Id}' holds an empty closed set.", table.File, table.Line, SubjectOf(table)));
                continue;
            }

            var index = 0;

            foreach (var row in RowsOf(table))
            {
                if (row.TryGetProperty(RecordFields.Value, out var value)
                    && !allowed.Any(candidate => ValueEquals(candidate, value)))
                {
                    findings.Add(new Finding(
                        "rule-table-value-invalid",
                        $"Rule table '{table.Id}' holds row {index} with value {Show(value)} outside its choices.",
                        table.File,
                        table.Line,
                        SubjectOf(table)));
                }

                index++;
            }
        }
    }

    /// <summary>Reports a rule-table row whose cross-reference names a key no row of the named table holds.</summary>
    /// <param name="model">The loaded project model that holds every rule-table record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunKeyResolves(ProjectModel model, List<Finding> findings) =>
        RuleTable.RuleTableKeys.RunKeyResolves(model, findings);

    /// <summary>Reports a rule table whose required role is played by no row of a variant. Each variant answers lookups on its own, so each plays every required role.</summary>
    /// <param name="model">The loaded project model that holds every rule-table record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunRolePlayed(ProjectModel model, List<Finding> findings) =>
        RuleTable.RuleTableRoles.RunRolePlayed(model, findings);

    /// <summary>Reports a rule table whose rows of one variant leave dates with no row in force, or cover no row on the date the cast declares as today. Each variant covers its own dates.</summary>
    /// <param name="model">The loaded project model that holds every rule-table record and the cast.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunCoverage(ProjectModel model, List<Finding> findings) =>
        RuleTable.RuleTableCoverage.RunCoverage(model, findings);

    /// <summary>Reports a rule-table row whose explanations leave out a language an entry point declares for a screen reading the table.</summary>
    /// <param name="model">The loaded project model that holds every rule table, screen and entry point.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunExplanationLanguages(ProjectModel model, List<Finding> findings)
    {
        var required = RequiredLanguages(model);

        foreach (var table in model.Records
            .Where(record => record.Type == RecordTypes.RuleTable)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!required.TryGetValue(table.Id, out var languages) || languages.Count == 0)
            {
                continue;
            }

            var index = 0;

            foreach (var row in RowsOf(table))
            {
                if (row.TryGetProperty(RecordFields.Explanations, out var explanations)
                    && explanations.ValueKind == JsonValueKind.Object)
                {
                    var missing = languages
                        .Where(tag => !CarriesExplanation(explanations, tag))
                        .Order(StringComparer.Ordinal)
                        .ToList();

                    if (missing.Count > 0)
                    {
                        findings.Add(new Finding(
                            "rule-table-explanation-language-missing",
                            $"Rule table '{table.Id}' holds row {RowLabel(row, index)} with explanations missing {MissingLanguages(missing)}.",
                            table.File,
                            table.Line,
                            SubjectOf(table)));
                    }
                }

                index++;
            }
        }
    }

    /// <summary>Reports amount fields one calculation rule computes whose sign conventions differ or are missing.</summary>
    /// <param name="model">The loaded project model that holds every use case and rule.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunAmountSign(ProjectModel model, List<Finding> findings) =>
        RuleTable.RuleTableAmounts.RunAmountSign(model, findings);

    /// <summary>Reports a rule table with no rows yet that states no summary: the summary states what rows the table will hold.</summary>
    /// <param name="model">The loaded project model that holds every rule-table record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunEmptySummary(ProjectModel model, List<Finding> findings)
    {
        foreach (var table in model.Records
            .Where(record => record.Type == RecordTypes.RuleTable)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (RowsOf(table).Count == 0 && table.Field(RecordFields.Summary) is not { Length: > 0 })
            {
                findings.Add(new Finding(
                    "record-invalid",
                    $"Rule tables '{table.Id}' holds no rows and states no summary; state in `summary` what rows the table will hold.",
                    table.File,
                    table.Line,
                    SubjectOf(table)));
            }
        }
    }

    /// <summary>The languages each rule table must explain, unioned over the entry points of the screens reading it.</summary>
    /// <param name="model">The loaded project model that holds every screen and entry point.</param>
    /// <returns>Every declared language tag by table identifier, in the order the screens declare them.</returns>
    private static Dictionary<string, List<string>> RequiredLanguages(ProjectModel model)
    {
        var required = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var screen in model.Records
            .Where(record => record.Type == RecordTypes.Screen)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var pointId = FrontendRecords.EntryPointOf(screen);

            if (pointId is null
                || !model.ById.TryGetValue(pointId, out var point)
                || point.Type != RecordTypes.EntryPoint)
            {
                continue;
            }

            var languages = point.Strings(RecordFields.Languages)
                .Select(tag => tag.Trim())
                .Where(tag => tag.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (languages.Count == 0)
            {
                continue;
            }

            foreach (var tableId in screen.Ids(RecordFields.RuleTable))
            {
                if (!required.TryGetValue(tableId, out var held))
                {
                    held = [];
                    required[tableId] = held;
                }

                foreach (var language in languages.Where(candidate => !held.Contains(candidate, StringComparer.Ordinal)))
                {
                    held.Add(language);
                }
            }
        }

        return required;
    }

    /// <summary>Whether a row's explanations hold a non-empty string for one language tag.</summary>
    /// <param name="explanations">The explanations object of one row.</param>
    /// <param name="tag">The language tag whose explanation is wanted.</param>
    /// <returns>True when the tag names a non-blank string.</returns>
    private static bool CarriesExplanation(JsonElement explanations, string tag) =>
        Str(explanations, tag) is { } text && !string.IsNullOrWhiteSpace(text);

    /// <summary>The row a finding names: its written index, with its key when the row carries one.</summary>
    /// <param name="row">The row that draws the finding.</param>
    /// <param name="index">The row's written index.</param>
    /// <returns>The row label.</returns>
    private static string RowLabel(JsonElement row, int index) =>
        Str(row, RecordFields.Key) is { Length: > 0 } key
            ? $"{index} (key '{key}')"
            : $"{index}";

    /// <summary>The missing language tags as finding text, one tag alone and several in identifier order.</summary>
    /// <param name="missing">The missing tags in identifier order.</param>
    /// <returns>The tags as text.</returns>
    private static string MissingLanguages(List<string> missing) =>
        missing.Count == 1
            ? $"'{missing[0]}'"
            : string.Join(", ", missing.Select(tag => $"'{tag}'"));

    /// <summary>Whether two row values are equal: strings by ordinal comparison, numbers by decimal value, and anything else by raw text.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns>True when the values are equal.</returns>
    private static bool ValueEquals(JsonElement left, JsonElement right)
    {
        if (left.ValueKind != right.ValueKind)
        {
            return false;
        }

        return left.ValueKind switch
        {
            JsonValueKind.String => left.GetString() == right.GetString(),
            JsonValueKind.Number => left.TryGetDecimal(out var a) && right.TryGetDecimal(out var b) && a == b,
            JsonValueKind.True or JsonValueKind.False => true,
            _ => left.GetRawText() == right.GetRawText(),
        };
    }

    /// <summary>One row value as finding text: a string in quotes, anything else as written.</summary>
    /// <param name="value">The row value.</param>
    /// <returns>The value text.</returns>
    private static string Show(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? $"'{value.GetString()}'" : value.GetRawText();
}
