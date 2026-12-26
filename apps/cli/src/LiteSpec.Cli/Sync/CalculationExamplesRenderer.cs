using System.Globalization;
using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the calculation examples the scenario records declare: per scenario,
///     one top-level strongly typed row class with one property per examples column
///     in its own file, and one top-level static examples class in a sibling file
///     holding the scenario identifier constant and one method that returns every
///     example row verbatim as a plain row list. The sync plan writes these files
///     into the <c>{Product}.{Module}.Verification</c> Calculations folder, beside the
///     hand-written calculation examples tests that read these rows. Numeric
///     columns render as decimal literals, so expected money outputs never pass
///     through binary floats.
///     ISO date columns render as DateOnly values, so date expectations never parse from
///     text at runtime.
/// </summary>
/// <follows>litespec/core/domain-model#tabulate-every-calculation-with-examples</follows>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class CalculationExamplesRenderer
{
    /// <summary>One scenario examples table: the scenario identifier and its example rows.</summary>
    /// <param name="ScenarioId">The scenario record identifier, such as scenario/borrow-copy.late-fee-examples-hold.</param>
    /// <param name="Rows">The example row objects in declaration order.</param>
    public sealed record ScenarioExamples(string ScenarioId, IReadOnlyList<JsonElement> Rows);

    /// <summary>One generated calculation examples file: its file name in the Calculations folder and its full text.</summary>
    /// <param name="FileName">The generated file name, such as BorrowCopyLateFeeExamplesHoldRow.generated.cs or BorrowCopyLateFeeExamplesHoldExamples.generated.cs.</param>
    /// <param name="Content">The full generated file text with LF line endings.</param>
    public sealed record GeneratedFile(string FileName, string Content);

    /// <summary>How every non-null value of one examples column reads, for the row property type.</summary>
    private enum ColumnKind
    {
        /// <summary>Every non-null value is a boolean.</summary>
        Bool,

        /// <summary>Every non-null value is an integer that fits an int.</summary>
        Int,

        /// <summary>Every non-null value is a JSON number, read exactly as a decimal.</summary>
        Decimal,

        /// <summary>Every non-null value is an ISO calendar date text in YYYY-MM-DD form.</summary>
        DateOnly,

        /// <summary>The values are text, or a mix no numeric, boolean or date type holds.</summary>
        Text,
    }

    /// <summary>One examples column: its record key, its row property name, its value kind and whether a row may hold null for it.</summary>
    /// <param name="Name">The column key as written in the record.</param>
    /// <param name="PropertyName">The sanitized PascalCase property name on the row record.</param>
    /// <param name="Kind">How the column values read.</param>
    /// <param name="Nullable">Whether some row holds null for the column, omits it, or every row holds null.</param>
    private sealed record Column(string Name, string PropertyName, ColumnKind Kind, bool Nullable);

    /// <summary>The C# reserved keywords a sanitized name must not take.</summary>
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "record", "ref", "return", "sbyte",
        "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe",
        "ushort", "using", "virtual", "void", "volatile", "while",
    };

    /// <summary>
    ///     Renders one module's calculation examples as C#: per scenario, a file
    ///     holding one top-level public sealed row class whose properties are typed
    ///     from the column values across the table, and a file holding one top-level
    ///     public static examples class with the scenario identifier constant and one
    ///     public static method returning a plain <c>IReadOnlyList</c> of the row
    ///     record with every example row verbatim. Scenarios render in home and
    ///     identifier order, each row file immediately before its examples file. A
    ///     scenario with no rows renders nothing.
    /// </summary>
    /// <param name="module">The record module name in kebab-case, such as lending.</param>
    /// <param name="scenarios">The scenarios that carry an examples table, in any order.</param>
    /// <param name="namespace">The C# namespace of the synced types.</param>
    /// <returns>The generated files, two per scenario in render order.</returns>
    public static IReadOnlyList<GeneratedFile> RenderDotnetFiles(string module, IReadOnlyList<ScenarioExamples> scenarios, string @namespace)
    {
        var kebab = Naming.Kebab(module);
        var planned = scenarios
            .Where(scenario => scenario.Rows.Count > 0)
            .OrderBy(scenario => HomeOf(scenario.ScenarioId), StringComparer.Ordinal)
            .ThenBy(scenario => scenario.ScenarioId, StringComparer.Ordinal)
            .Select(scenario => (Scenario: scenario, Columns: ColumnsOf(scenario.Rows)))
            .ToList();
        var files = new List<GeneratedFile>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in planned)
        {
            var scenario = entry.Scenario;
            var stem = SyncNaming.UniqueName(StemOf(scenario.ScenarioId), taken);
            var rowName = stem + "Row";
            files.Add(new GeneratedFile(
                $"{rowName}.generated.cs",
                RowText(@namespace, scenario, stem, entry.Columns)));
            files.Add(new GeneratedFile(
                $"{stem}Examples.generated.cs",
                ExamplesText(@namespace, kebab, scenario, stem, rowName, entry.Columns)));
        }

        return files;
    }

    /// <summary>Assembles the text of one row file: the unified sync header, the trimmed usings the row class needs, the namespace and the one top-level row class carrying its proves mark.</summary>
    /// <param name="namespace">The C# namespace of the synced row class.</param>
    /// <param name="scenario">The scenario whose examples table the row class holds.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <param name="columns">The examples columns of the scenario in render order.</param>
    /// <returns>The full generated file text with LF line endings and exactly one trailing newline.</returns>
    private static string RowText(string @namespace, ScenarioExamples scenario, string stem, IReadOnlyList<Column> columns)
    {
        var rowName = stem + "Row";
        var properties = columns
            .Select(column => new SyncNaming.DataClassProperty(
                column.PropertyName,
                ParameterNameOf(column.PropertyName),
                TypeOf(column),
                $"The {column.Name} column of scenario {scenario.ScenarioId}."))
            .ToList();
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            rowName,
            $"One example row of scenario {scenario.ScenarioId}.",
            [$"/// <proves>{SyncNaming.EscapeXml(scenario.ScenarioId)}</proves>"],
            properties));
        var usings = SyncNaming.TrimUsings(["System"], string.Join('\n', classLines), @namespace);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Assembles the text of one examples file: the unified sync header, the trimmed usings the examples class needs, the namespace and the one top-level examples class holding the scenario identifier and the verbatim rows method, carrying its proves mark.</summary>
    /// <param name="namespace">The C# namespace of the synced examples class.</param>
    /// <param name="kebab">The record module name in kebab-case.</param>
    /// <param name="scenario">The scenario whose examples table the class returns.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <param name="rowName">The row class name of the scenario.</param>
    /// <param name="columns">The examples columns of the scenario in render order.</param>
    /// <returns>The full generated file text with LF line endings and exactly one trailing newline.</returns>
    private static string ExamplesText(string @namespace, string kebab, ScenarioExamples scenario, string stem, string rowName, IReadOnlyList<Column> columns)
    {
        var id = SyncNaming.EscapeXml(scenario.ScenarioId);
        var body = new List<string>
        {
            $"/// <summary>Calculation examples of scenario <c>{id}</c> in the {SyncNaming.EscapeXml(kebab)} module.</summary>",
            $"/// <proves>{id}</proves>",
            "/// <remarks>Each row class and rows method holds one scenario examples table verbatim from its YAML record. Edit the records, then run litespec sync.</remarks>",
            $"public static class {stem}Examples",
            "{",
            "    /// <summary>The identifier of the scenario whose example rows this class returns.</summary>",
            $"    /// <remarks>Scenario <c>{id}</c>.</remarks>",
            $"    public const string ScenarioId = \"{SyncNaming.EscapeLiteral(scenario.ScenarioId)}\";",
            "",
            $"    /// <summary>The example rows of scenario <c>{id}</c>.</summary>",
            $"    /// <returns>Every row of the examples table of scenario <c>{id}</c>, verbatim.</returns>",
            $"    public static IReadOnlyList<{rowName}> {stem}() =>",
            "    [",
        };

        foreach (var row in scenario.Rows)
        {
            var arguments = string.Join(", ", columns.Select(column => LiteralOf(ValueOf(row, column.Name), column)));
            body.Add($"        new {rowName}({arguments}),");
        }

        body.Add("    ];");
        body.Add("}");

        var usings = SyncNaming.TrimUsings(["System", "System.Collections.Generic"], string.Join('\n', body), @namespace);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(body);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>The owning use-case name of a scenario identifier, or an empty string when it has no home segment.</summary>
    /// <param name="scenarioId">The scenario record identifier.</param>
    /// <returns>The identifier home segment, or an empty string.</returns>
    private static string HomeOf(string scenarioId) =>
        Identifiers.TrySplit(scenarioId, out _, out var home, out _) ? home ?? "" : "";

    /// <summary>
    ///     The member stem of a scenario: its home and name segments in PascalCase, such as
    ///     BorrowCopyLateFeeExamplesHold for scenario/borrow-copy.late-fee-examples-hold, or
    ///     Scenario when no usable segment survives.
    /// </summary>
    /// <param name="scenarioId">The scenario record identifier.</param>
    /// <returns>The PascalCase member stem.</returns>
    private static string StemOf(string scenarioId)
    {
        var stem = Identifiers.TrySplit(scenarioId, out _, out var home, out var name)
            ? PascalPart(home ?? "") + PascalPart(name)
            : PascalPart(scenarioId);

        if (stem is "" or "_")
        {
            stem = "Scenario";
        }

        return Keywords.Contains(stem) ? stem + "Value" : stem;
    }

    /// <summary>One identifier segment in PascalCase: the shared sanitizer, or an empty string for an empty segment.</summary>
    /// <param name="text">The identifier segment.</param>
    /// <returns>The sanitized PascalCase segment.</returns>
    private static string PascalPart(string text) =>
        text.Length == 0 ? "" : SyncNaming.SanitizeConstName(text);

    /// <summary>
    ///     The columns of one examples table: the first row's keys in their written order,
    ///     then every later key in ordinal order. Each column's property name is sanitized
    ///     and deduplicated, its kind is read from every non-null value across the rows,
    ///     and it is nullable when a row holds null, omits the key, or every row holds null.
    /// </summary>
    /// <param name="rows">The example row objects.</param>
    /// <returns>The columns in render order.</returns>
    private static List<Column> ColumnsOf(IReadOnlyList<JsonElement> rows)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (rows.Count > 0 && rows[0].ValueKind == JsonValueKind.Object)
        {
            foreach (var property in rows[0].EnumerateObject())
            {
                if (seen.Add(property.Name))
                {
                    names.Add(property.Name);
                }
            }
        }

        var extra = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (row.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var property in row.EnumerateObject())
            {
                if (!seen.Contains(property.Name))
                {
                    extra.Add(property.Name);
                }
            }
        }

        names.AddRange(extra);

        var taken = new HashSet<string>(StringComparer.Ordinal);
        var columns = new List<Column>();

        foreach (var name in names)
        {
            var values = rows.Select(row => ValueOf(row, name)).ToList();
            var present = values
                .Where(value => value is { } found && found.ValueKind != JsonValueKind.Null)
                .Select(value => value!.Value)
                .ToList();
            var nullable = present.Count == 0
                || values.Any(value => value is not { } found || found.ValueKind == JsonValueKind.Null);

            columns.Add(new Column(name, PropertyNameOf(name, taken), InferKind(present), nullable));
        }

        return columns;
    }

    /// <summary>The value one row holds for one column, or null when the row omits the key or is no object.</summary>
    /// <param name="row">The example row.</param>
    /// <param name="name">The column key.</param>
    /// <returns>The column value, or null when the row holds none.</returns>
    private static JsonElement? ValueOf(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) ? value : null;

    /// <summary>
    ///     How one column reads from its non-null values: bool when every value is a
    ///     boolean, DateOnly when every value is an ISO calendar date in YYYY-MM-DD
    ///     form, int when every value is a number whose exact value fits an int,
    ///     decimal when every value is a number a decimal holds exactly, and text
    ///     otherwise.
    /// </summary>
    /// <param name="values">The non-null values of the column across every row.</param>
    /// <returns>The column kind.</returns>
    private static ColumnKind InferKind(List<JsonElement> values)
    {
        if (values.Count == 0)
        {
            return ColumnKind.Text;
        }

        if (values.All(value => value.ValueKind is JsonValueKind.True or JsonValueKind.False))
        {
            return ColumnKind.Bool;
        }

        if (values.All(value => value.ValueKind == JsonValueKind.String)
            && values.All(value => IsIsoDate(value.GetString())))
        {
            return ColumnKind.DateOnly;
        }

        if (values.All(value => value.ValueKind == JsonValueKind.Number))
        {
            if (!values.All(value => value.TryGetDecimal(out _)))
            {
                return ColumnKind.Text;
            }

            return values.All(IsInt32Like) ? ColumnKind.Int : ColumnKind.Decimal;
        }

        return ColumnKind.Text;
    }

    /// <summary>Whether one text value is one ISO calendar date in YYYY-MM-DD form and a real day.</summary>
    /// <param name="text">The text value.</param>
    /// <returns>True when the text reads as an exact calendar date.</returns>
    private static bool IsIsoDate(string? text)
    {
        if (text is null || text.Length != 10 || text[4] != '-' || text[7] != '-')
        {
            return false;
        }

        for (var index = 0; index < text.Length; index++)
        {
            if (index is not (4 or 7) && !char.IsAsciiDigit(text[index]))
            {
                return false;
            }
        }

        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    /// <summary>Whether a JSON number's exact value is an integer that fits an int.</summary>
    /// <param name="value">The number value.</param>
    /// <returns>True when the value reads as an int without loss.</returns>
    private static bool IsInt32Like(JsonElement value) =>
        value.TryGetInt32(out _)
        || (value.TryGetDecimal(out var number)
            && number == decimal.Truncate(number)
            && number >= int.MinValue
            && number <= int.MaxValue);

    /// <summary>The C# type of one column: its kind, with a question mark when the column is nullable.</summary>
    /// <param name="column">The column.</param>
    /// <returns>The C# type text.</returns>
    private static string TypeOf(Column column)
    {
        var type = column.Kind switch
        {
            ColumnKind.Bool => "bool",
            ColumnKind.Int => "int",
            ColumnKind.Decimal => "decimal",
            ColumnKind.DateOnly => "DateOnly",
            _ => "string",
        };

        return column.Nullable ? type + "?" : type;
    }

    /// <summary>
    ///     The C# literal of one row value in its column's type: null, true or false, an
    ///     invariant integer, an invariant decimal with the m suffix, a DateOnly value built
    ///     from the year, month and day, or an escaped string whose text comes from the
    ///     value itself.
    /// </summary>
    /// <param name="value">The row value, or null when the row omits the column.</param>
    /// <param name="column">The column the value belongs to.</param>
    /// <returns>The literal text.</returns>
    private static string LiteralOf(JsonElement? value, Column column)
    {
        if (value is not { } found || found.ValueKind == JsonValueKind.Null)
        {
            return "null";
        }

        var element = found;

        return column.Kind switch
        {
            ColumnKind.Bool => element.GetBoolean() ? "true" : "false",
            ColumnKind.Int => IntOf(element).ToString(CultureInfo.InvariantCulture),
            ColumnKind.Decimal => element.GetDecimal().ToString(CultureInfo.InvariantCulture) + "m",
            ColumnKind.DateOnly => DateLiteralOf(element),
            _ => "\"" + SyncNaming.EscapeLiteral(TextOf(element)) + "\"",
        };
    }

    /// <summary>The DateOnly literal of one ISO date text value.</summary>
    /// <param name="value">The date text value.</param>
    /// <returns>The literal text.</returns>
    private static string DateLiteralOf(JsonElement value)
    {
        var date = DateOnly.ParseExact(value.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return $"new DateOnly({date.Year.ToString(CultureInfo.InvariantCulture)}, {date.Month.ToString(CultureInfo.InvariantCulture)}, {date.Day.ToString(CultureInfo.InvariantCulture)})";
    }

    /// <summary>The int value of a JSON number whose exact value fits an int.</summary>
    /// <param name="value">The number value.</param>
    /// <returns>The int value.</returns>
    private static int IntOf(JsonElement value) =>
        value.TryGetInt32(out var integer) ? integer : (int)value.GetDecimal();

    /// <summary>
    ///     The text of one value in a text column: the string itself, the invariant JSON
    ///     text of a number or boolean, or the compact JSON text of an array or object.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value text.</returns>
    private static string TextOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
        _ => CompactOf(value),
    };

    /// <summary>The compact JSON text of one array or object value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The compact JSON text.</returns>
    private static string CompactOf(JsonElement value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            value.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    ///     The row property name of one column key: the shared sanitizer in PascalCase,
    ///     with a Value suffix when it would take a C# keyword, deduplicated in column
    ///     order with a numeric suffix.
    /// </summary>
    /// <param name="name">The column key as written in the record.</param>
    /// <param name="taken">The property names already used, appended in place.</param>
    /// <returns>The unique property name.</returns>
    private static string PropertyNameOf(string name, HashSet<string> taken)
    {
        var candidate = SyncNaming.SanitizeConstName(name);

        if (Keywords.Contains(candidate))
        {
            candidate += "Value";
        }

        return SyncNaming.UniqueName(candidate, taken);
    }

    /// <summary>The constructor parameter name of one row property: its camelCase form, prefixed with an underscore when it would open with a digit and escaped when it is a C# keyword.</summary>
    /// <param name="propertyName">The PascalCase property name.</param>
    /// <returns>The constructor parameter name.</returns>
    private static string ParameterNameOf(string propertyName)
    {
        var parameterName = SyncNaming.Camel(propertyName);

        if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
        {
            parameterName = "_" + parameterName;
        }

        return SyncNaming.EscapeIdentifier(parameterName);
    }
}

/// <summary>The calculation examples part of the sync plan: collects one generated row file and one generated examples file per scenario.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated calculation example files, two per scenario, when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectCalculationExamples(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        var scenarios = model.Records
            .Where(record => record.Type == RecordTypes.Scenario
                && !record.Derived
                && record.Module is { Length: > 0 }
                && MatchesModuleFilter(record.Module!))
            .Select(record => (
                Module: record.Module!,
                Scenario: new CalculationExamplesRenderer.ScenarioExamples(
                    record.Id,
                    record.Objects(RecordFields.Examples))))
            .Where(entry => entry.Scenario.Rows.Count > 0)
            .OrderBy(entry => entry.Module, StringComparer.Ordinal)
            .ThenBy(entry => entry.Scenario.ScenarioId, StringComparer.Ordinal)
            .ToList();

        foreach (var group in scenarios.GroupBy(entry => entry.Module, StringComparer.Ordinal))
        {
            var module = group.Key;
            var folder = ResolveDotnetFolder(model.Config.Root, target, module);
            var projectFolder = Directory.GetParent(folder)?.FullName;

            if (projectFolder is null
                || !Directory.Exists(projectFolder)
                || !Directory.EnumerateFiles(projectFolder, "*.csproj", SearchOption.TopDirectoryOnly).Any())
            {
                continue;
            }

            var examplesNamespace = SyncNaming.ResolveModule(target.Namespace, module);

            foreach (var rendered in CalculationExamplesRenderer.RenderDotnetFiles(
                module,
                [.. group.Select(entry => entry.Scenario)],
                examplesNamespace))
            {
                files.Add(new SyncedFile(Path.Combine(folder, rendered.FileName), rendered.Content));
            }
        }
    }
}
#pragma warning restore SA1402
