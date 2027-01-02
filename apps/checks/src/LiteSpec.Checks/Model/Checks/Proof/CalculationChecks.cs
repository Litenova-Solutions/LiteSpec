using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Proof;

/// <summary>The calculation checks: every calculation rule is shown by a scenario with an examples table, and every examples table shares one column key set with an expected-output column.</summary>
internal static class CalculationChecks
{
    /// <summary>Reports a calculation rule shown by no scenario examples table.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var useCasesByAggregate = model.RecordsOfType(RecordTypes.UseCase)
            .Select(record => (Record: record, Aggregate: ModelBuilder.AggregateOf(model, record)))
            .Where(entry => entry.Aggregate is not null)
            .ToLookup(entry => entry.Aggregate!.Id, entry => entry.Record, StringComparer.Ordinal);

        var homesWithExamples = new HashSet<string>(StringComparer.Ordinal);

        foreach (var scenario in model.RecordsOfType(RecordTypes.Scenario))
        {
            if (!HasExamples(scenario))
            {
                continue;
            }

            CheckExamplesTable(model, scenario, findings);

            if (Identifiers.TrySplit(scenario.Id, out _, out var home, out _)
                && home is not null)
            {
                homesWithExamples.Add(home);
            }
        }

        var formalProvedRules = new HashSet<string>(StringComparer.Ordinal);
        var anyClaimedRules = new HashSet<string>(StringComparer.Ordinal);
        foreach (var test in model.Tests)
        {
            var effectiveKind = test.VerificationKind;
            var effectiveRuns = test.DeclaredRuns;
            if (model.TestRun is not null && model.TestRun.LiteVerifyByMethod.TryGetValue(test.Name, out var report))
            {
                if (report.Kind.Length > 0)
                {
                    effectiveKind = report.Kind;
                }

                if (report.Runs > 0)
                {
                    effectiveRuns = report.Runs;
                }
            }

            var isFormalOrProperty = string.Equals(effectiveKind, "Theorem", StringComparison.Ordinal)
                || (string.Equals(effectiveKind, "Property", StringComparison.Ordinal) && effectiveRuns >= 100);

            foreach (var rawClaim in test.Claims)
            {
                var claim = Identifiers.TrySplitFacet(rawClaim, MarkVerb.Proves, out var bare, out _) ? bare : rawClaim;
                if (!claim.StartsWith("rule/", StringComparison.Ordinal))
                {
                    continue;
                }

                anyClaimedRules.Add(claim);
                if (isFormalOrProperty)
                {
                    formalProvedRules.Add(claim);
                }
            }
        }

        foreach (var rule in model.RecordsOfType(RecordTypes.Rule).Where(record => record.Field(RecordFields.Kind) == "calculation"))
        {
            if (formalProvedRules.Contains(rule.Id) || anyClaimedRules.Contains(rule.Id))
            {
                continue;
            }

            var covered = GovernedUseCases(model, rule, useCasesByAggregate)
                .Any(useCase => Identifiers.TrySplit(useCase.Id, out _, out _, out var name)
                    && name is not null
                    && homesWithExamples.Contains(name));

            if (!covered)
            {
                findings.Add(new Finding("calculation-table-missing", $"Rule '{rule.Id}' is a calculation with no [Theorem]/[Property] proof and no scenario examples table.", rule.File, rule.Line, SubjectOf(rule)));
            }
        }
    }

    /// <summary>The use cases a rule governs: directly, or through the aggregate that holds them.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="rule">The calculation rule whose governed use cases are collected.</param>
    /// <param name="useCasesByAggregate">The use cases by the id of the aggregate whose folder holds them, in model order.</param>
    /// <returns>The governed use cases in the order the rule lists them.</returns>
    private static List<Record> GovernedUseCases(ProjectModel model, Record rule, ILookup<string, Record> useCasesByAggregate)
    {
        var found = new List<Record>();

        foreach (var target in rule.Ids(RecordFields.Governs))
        {
            if (!model.ById.TryGetValue(target, out var governed))
            {
                continue;
            }

            if (governed.Type == RecordTypes.UseCase)
            {
                found.Add(governed);
            }
            else if (governed.Type == RecordTypes.Aggregate)
            {
                found.AddRange(useCasesByAggregate[governed.Id]);
            }
        }

        return found;
    }

    /// <summary>
    ///     Checks one scenario examples table: every row is an object, every row shares the
    ///     column key set of the first row, and the table holds at least one expected-output
    ///     column, meaning a column that names an output of the owning use case, an
    ///     <c>expected-</c> expectation, or a value no input of the use case carries.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="scenario">The scenario record whose examples table is checked.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckExamplesTable(ProjectModel model, Record scenario, List<Finding> findings)
    {
        var rows = ExampleRows(scenario);
        var columns = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        List<string>? reference = null;

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];

            if (row.ValueKind != JsonValueKind.Object)
            {
                findings.Add(new Finding(
                    "record-invalid",
                    $"Scenario '{scenario.Id}' examples row {index + 1} is not an object.",
                    scenario.File,
                    scenario.Line,
                    SubjectOf(scenario)));
                continue;
            }

            var keys = KeySetOf(row);

            foreach (var key in keys)
            {
                if (seen.Add(key))
                {
                    columns.Add(key);
                }
            }

            if (reference is null)
            {
                reference = keys;
                continue;
            }

            var missing = reference
                .Where(key => !keys.Contains(key, StringComparer.Ordinal))
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToList();
            var extra = keys
                .Where(key => !reference.Contains(key, StringComparer.Ordinal))
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToList();

            if (missing.Count + extra.Count > 0)
            {
                var parts = new List<string>();

                if (missing.Count > 0)
                {
                    parts.Add($"missing {string.Join(", ", missing.Select(key => $"'{key}'"))}");
                }

                if (extra.Count > 0)
                {
                    parts.Add($"extra {string.Join(", ", extra.Select(key => $"'{key}'"))}");
                }

                findings.Add(new Finding(
                    "record-invalid",
                    $"Scenario '{scenario.Id}' examples row {index + 1} does not share the column key set of row 1 ({string.Join("; ", parts)}).",
                    scenario.File,
                    scenario.Line,
                    SubjectOf(scenario)));
            }
        }

        if (!HasExpectedOutputColumn(model, scenario, columns))
        {
            findings.Add(new Finding(
                "record-invalid",
                $"Scenario '{scenario.Id}' examples table has no expected-output column.",
                scenario.File,
                scenario.Line,
                SubjectOf(scenario)));
        }
    }

    /// <summary>The example rows of one scenario, in declaration order.</summary>
    /// <param name="scenario">The scenario record whose rows are read.</param>
    /// <returns>The rows of its examples array, or an empty list when it holds none.</returns>
    private static List<JsonElement> ExampleRows(Record scenario) =>
        scenario.Raw.ValueKind == JsonValueKind.Object
        && scenario.Raw.TryGetProperty(RecordFields.Examples, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().ToList()
            : [];

    /// <summary>The distinct keys of one examples row object, in written order.</summary>
    /// <param name="row">The row object.</param>
    /// <returns>The row keys, each once.</returns>
    private static List<string> KeySetOf(JsonElement row)
    {
        var keys = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in row.EnumerateObject())
        {
            if (seen.Add(property.Name))
            {
                keys.Add(property.Name);
            }
        }

        return keys;
    }

    /// <summary>
    ///     Whether one examples table holds an expected-output column: a column that names an
    ///     output of the owning use case (under its own name or an <c>expected-</c> form), or a
    ///     column no input of the use case carries. A table with no columns holds none; a
    ///     scenario whose use case the model does not hold passes on any column.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="scenario">The scenario record whose table is judged.</param>
    /// <param name="columns">The column keys of the table, in first appearance order.</param>
    /// <returns>True when at least one column reads as an expected output.</returns>
    private static bool HasExpectedOutputColumn(ProjectModel model, Record scenario, List<string> columns)
    {
        if (columns.Count == 0)
        {
            return false;
        }

        var useCase = OwningUseCase(model, scenario);

        if (useCase is null)
        {
            return true;
        }

        var inputs = FieldNamesOf(useCase.Objects(RecordFields.Inputs));
        var outputs = OutputNamesOf(useCase);

        foreach (var column in columns)
        {
            var normalized = Naming.Kebab(column);
            var bare = BareOf(normalized);

            if (outputs.Contains(normalized) || outputs.Contains(bare))
            {
                return true;
            }

            if (!inputs.Contains(normalized) && !inputs.Contains(bare))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The column name without its <c>expected-</c> prefix, in kebab-case.</summary>
    /// <param name="normalized">The column key in kebab-case.</param>
    /// <returns>The bare column name.</returns>
    private static string BareOf(string normalized) =>
        normalized.StartsWith("expected-", StringComparison.Ordinal)
            ? normalized["expected-".Length..]
            : normalized;

    /// <summary>The use case whose folder holds one scenario, or null when the model holds none.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="scenario">The scenario record.</param>
    /// <returns>The owning use case record, or null.</returns>
    private static Record? OwningUseCase(ProjectModel model, Record scenario)
    {
        if (!Identifiers.TrySplit(scenario.Id, out _, out var home, out _) || home is null)
        {
            return null;
        }

        return model.RecordsByHome[home].FirstOrDefault(record => record.Type == RecordTypes.UseCase);
    }

    /// <summary>The kebab-case names of one list of input or output entries.</summary>
    /// <param name="entries">The field entries, each counted by its <c>name</c>.</param>
    /// <returns>The field names in kebab-case.</returns>
    private static HashSet<string> FieldNamesOf(IReadOnlyList<JsonElement> entries)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            if (NameOf(entry) is { Length: > 0 } name)
            {
                names.Add(Naming.Kebab(name));
            }
        }

        return names;
    }

    /// <summary>The kebab-case output names one use case declares, in array or include-group form.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The output names in kebab-case.</returns>
    private static HashSet<string> OutputNamesOf(Record useCase)
    {
        var names = FieldNamesOf(useCase.Objects(RecordFields.Outputs));

        if (useCase.Raw.ValueKind == JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            && outputs.ValueKind == JsonValueKind.Object
            && outputs.TryGetProperty(RecordFields.Include, out var include)
            && include.ValueKind == JsonValueKind.Object)
        {
            foreach (var group in include.EnumerateObject())
            {
                if (group.Value.ValueKind == JsonValueKind.Object
                    && group.Value.TryGetProperty(RecordFields.Fields, out var listed)
                    && listed.ValueKind == JsonValueKind.Array)
                {
                    foreach (var entry in listed.EnumerateArray())
                    {
                        if (entry.ValueKind == JsonValueKind.Object && NameOf(entry) is { Length: > 0 } name)
                        {
                            names.Add(Naming.Kebab(name));
                        }
                    }
                }
            }
        }

        return names;
    }

    /// <summary>The <c>name</c> member of one field entry, or null when it is missing or not a string.</summary>
    /// <param name="entry">The field entry object.</param>
    /// <returns>The name text, or null.</returns>
    private static string? NameOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.Name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Whether the scenario carries a non-empty examples table.</summary>
    /// <param name="scenario">The scenario record whose examples table is inspected.</param>
    /// <returns>True when the scenario holds a non-empty examples array; otherwise false.</returns>
    private static bool HasExamples(Record scenario) =>
        scenario.Raw.ValueKind == JsonValueKind.Object
        && scenario.Raw.TryGetProperty(RecordFields.Examples, out var value)
        && value.ValueKind == JsonValueKind.Array
        && value.GetArrayLength() > 0;
}
