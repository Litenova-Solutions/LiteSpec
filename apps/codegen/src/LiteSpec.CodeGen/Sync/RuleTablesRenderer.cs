using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the rule tables the records declare: one static data table per
///     rule-table record (or per variant of it), holding every dated row as one
///     row class literal with its key, role, effective dates, value and source
///     exactly as the YAML record states them.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class RuleTablesRenderer
{
    /// <summary>One dated row of a rule table, as its YAML record states it.</summary>
    /// <param name="Key">The stable key of the row, or null when the row states none.</param>
    /// <param name="Role">The role the row plays, or null when the row states none.</param>
    /// <param name="RefersTo">The rule-table row this row reads, or null when the row states none.</param>
    /// <param name="ValueKind">The kind of the row value as written: string, number or boolean.</param>
    /// <param name="ValueText">The row value as written, without quotes for a string value.</param>
    /// <param name="EffectiveFrom">The date the value takes effect.</param>
    /// <param name="EffectiveTo">The date the value stops applying, or null while it still applies.</param>
    /// <param name="Source">The constraint, research or decision identifier behind the value.</param>
    public sealed record RuleTableRow(
        string? Key,
        string? Role,
        string? RefersTo,
        string ValueKind,
        string ValueText,
        DateOnly EffectiveFrom,
        DateOnly? EffectiveTo,
        string Source);

    /// <summary>One rule table the records determine: its rows for one variant scope, or all of its rows when it varies by nothing.</summary>
    /// <param name="RecordId">The rule-table identifier the table implements.</param>
    /// <param name="Name">The table name in kebab-case, the name segment of its record identifier.</param>
    /// <param name="Summary">The meaning the rule-table record states.</param>
    /// <param name="Unit">The unit of each row value, or null when the record states none.</param>
    /// <param name="Visibility">The visibility of the generated types: internal for a module-private table, public for a variant-set table.</param>
    /// <param name="Rows">The dated rows in record order.</param>
    public sealed record RuleTable(
        string RecordId,
        string Name,
        string Summary,
        string? Unit,
        string Visibility,
        IReadOnlyList<RuleTableRow> Rows);

    /// <summary>One generated rule table file: its file name and its C# text.</summary>
    /// <param name="FileName">The generated file name, such as LoanPeriodTable.generated.cs.</param>
    /// <param name="Content">The file text with LF line endings.</param>
    public sealed record GeneratedFile(string FileName, string Content);

    /// <summary>
    ///     Renders the row class of one rule table as C#: the header and the
    ///     sealed row class holding every dated row field exactly as the YAML
    ///     record states it, with an explicit constructor and one documented
    ///     <c>{ get; init; }</c> property per field. The value type comes from
    ///     the row values: boolean when every value is boolean, decimal when
    ///     every value is a number, and string otherwise.
    /// </summary>
    /// <param name="table">The rule table and its dated rows.</param>
    /// <param name="namespace">The C# namespace of the synced row class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRowDotnet(RuleTable table, string @namespace)
    {
        var pascal = SyncNaming.ModulePascal(table.Name);
        var valueType = ValueTypeOf(table.Rows);
        var summary = table.Summary.Length > 0
            ? table.Summary
            : $"One dated row of the {SyncNaming.Kebab(table.Name)} rule table.";
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            table.Visibility,
            $"{pascal}TableRow",
            summary,
            [SyncNaming.ImplementsLine(table.RecordId, "row")],
            [
                new SyncNaming.DataClassProperty("Key", "key", "string?", "The stable key of the row, or null when the row states none."),
                new SyncNaming.DataClassProperty("Role", "role", "string?", "The role the row plays, or null when the row states none."),
                new SyncNaming.DataClassProperty("EffectiveFrom", "effectiveFrom", "DateOnly", "The date the value takes effect."),
                new SyncNaming.DataClassProperty("EffectiveTo", "effectiveTo", "DateOnly?", "The date the value stops applying, or null while it still applies."),
                new SyncNaming.DataClassProperty("Value", "value", valueType, "The row value as written in the record: a boolean, a number, or text."),
                new SyncNaming.DataClassProperty("Source", "source", "string", "The constraint, research or decision identifier behind the value."),
                new SyncNaming.DataClassProperty("RefersTo", "refersTo", "string?", "The rule-table row this row reads, or null when the row states none."),
            ]));

        var usings = SyncNaming.TrimUsings(
            ["System"],
            string.Join('\n', classLines),
            @namespace);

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

    /// <summary>
    ///     Renders one rule table as C#: the header and a static class holding
    ///     the unit when the record states one and the dated rows as literals
    ///     in record order, with the effective-date and reference helpers. The
    ///     row class stands in its sibling row file in the same namespace.
    /// </summary>
    /// <param name="table">The rule table and its dated rows.</param>
    /// <param name="namespace">The C# namespace of the synced table.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTableDotnet(RuleTable table, string @namespace)
    {
        var pascal = SyncNaming.ModulePascal(table.Name);
        var valueType = ValueTypeOf(table.Rows);
        var lines = new List<string>();

        lines.Add($"/// <summary>The dated rows of the {SyncNaming.EscapeXml(Naming.Kebab(table.Name))} rule table ({SyncNaming.EscapeXml(table.RecordId)}).</summary>");
        lines.Add(SyncNaming.ImplementsLine(table.RecordId));
        lines.Add($"{table.Visibility} static class {pascal}Table");
        lines.Add("{");

        if (table.Unit is { Length: > 0 } unit)
        {
            lines.Add("    /// <summary>The unit of each row value.</summary>");
            lines.Add($"    public const string Unit = \"{SyncNaming.EscapeLiteral(unit)}\";");
            lines.Add("");
        }

        lines.Add("    /// <summary>The dated rows of the table, in record order.</summary>");
        lines.Add($"    public static IReadOnlyList<{pascal}TableRow> Rows {{ get; }} =");

        if (table.Rows.Count == 0)
        {
            lines.Add("    [];");
        }
        else
        {
            lines.Add("    [");

            foreach (var row in table.Rows)
            {
                lines.Add($"        new {pascal}TableRow({LiteralOf(row.Key)}, {LiteralOf(row.Role)}, {DateOf(row.EffectiveFrom)}, {DateOf(row.EffectiveTo)}, {ValueLiteralOf(row, valueType)}, \"{SyncNaming.EscapeLiteral(row.Source)}\", {LiteralOf(row.RefersTo)}),");
            }

            lines.Add("    ];");
        }

        lines.Add("");
        lines.Add("    /// <summary>The rule-table record identifier.</summary>");
        lines.Add($"    public const string RecordId = \"{SyncNaming.EscapeLiteral(table.RecordId)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Returns all rows effective on <paramref name=\"asOf\"/> in record order.</summary>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <returns>The effective rows in record order.</returns>");
        lines.Add($"    public static IReadOnlyList<{pascal}TableRow> EffectiveOn(DateOnly asOf)");
        lines.Add("    {");
        lines.Add($"        var matches = new List<{pascal}TableRow>();");
        lines.Add("");
        lines.Add("        foreach (var row in Rows)");
        lines.Add("        {");
        lines.Add("            if (IsEffectiveOn(row, asOf))");
        lines.Add("            {");
        lines.Add("                matches.Add(row);");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return matches;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Finds the first row effective on <paramref name=\"asOf\"/> matching the optional key and role.</summary>");
        lines.Add("    /// <param name=\"key\">The stable row key to match, or null to match any key.</param>");
        lines.Add("    /// <param name=\"role\">The row role to match, or null to match any role.</param>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <returns>The matching row in record order, or null when no row matches.</returns>");
        lines.Add($"    public static {pascal}TableRow? TryFind(string? key, string? role, DateOnly asOf)");
        lines.Add("    {");
        lines.Add("        foreach (var row in Rows)");
        lines.Add("        {");
        lines.Add("            if (!IsEffectiveOn(row, asOf))");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            if (key is not null && !string.Equals(row.Key, key, StringComparison.Ordinal))");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            if (role is not null && !string.Equals(row.Role, role, StringComparison.Ordinal))");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            return row;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return null;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Resolves a <c>RefersTo</c> chain within this table starting from the matching row effective on <paramref name=\"asOf\"/>.</summary>");
        lines.Add("    /// <param name=\"key\">The stable row key to match, or null to match any key.</param>");
        lines.Add("    /// <param name=\"role\">The row role to match, or null to match any role.</param>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <returns>The terminal row in this table, or null when no row matches, a target is missing or external, or a cycle occurs.</returns>");
        lines.Add($"    public static {pascal}TableRow? TryResolve(string? key, string? role, DateOnly asOf) =>");
        lines.Add("        TryResolve(TryFind(key, role, asOf), asOf);");
        lines.Add("");
        lines.Add("    /// <summary>Resolves a <c>RefersTo</c> chain within this table starting from <paramref name=\"row\"/> on <paramref name=\"asOf\"/>.</summary>");
        lines.Add("    /// <param name=\"row\">The starting row, or null.</param>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <returns>The terminal row in this table, or null when <paramref name=\"row\"/> is null or not effective, a target is missing or external, or a cycle occurs.</returns>");
        lines.Add($"    public static {pascal}TableRow? TryResolve({pascal}TableRow? row, DateOnly asOf)");
        lines.Add("    {");
        lines.Add("        if (row is null || !IsEffectiveOn(row, asOf))");
        lines.Add("        {");
        lines.Add("            return null;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        var current = row;");
        lines.Add("        var visited = new HashSet<string>(StringComparer.Ordinal);");
        lines.Add("");
        lines.Add("        if (current.Key is { Length: > 0 } startKey)");
        lines.Add("        {");
        lines.Add("            visited.Add(RecordId + \"#\" + startKey);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        while (current.RefersTo is { Length: > 0 } target)");
        lines.Add("        {");
        lines.Add("            if (!visited.Add(target)");
        lines.Add("                || !TryParseRefersTo(target, out var tableId, out var targetKey)");
        lines.Add("                || !string.Equals(tableId, RecordId, StringComparison.Ordinal))");
        lines.Add("            {");
        lines.Add("                return null;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            current = TryFind(targetKey, null, asOf);");
        lines.Add("");
        lines.Add("            if (current is null)");
        lines.Add("            {");
        lines.Add("                return null;");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return current;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Resolves the <c>RefersTo</c> chain starting from the matching row effective on <paramref name=\"asOf\"/>, across this table and optional external tables.</summary>");
        lines.Add("    /// <param name=\"key\">The stable row key to match, or null to match any key.</param>");
        lines.Add("    /// <param name=\"role\">The row role to match, or null to match any role.</param>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <param name=\"chain\">The resolved chain steps in traversal order, or empty when resolution fails.</param>");
        lines.Add("    /// <param name=\"resolveExternal\">Optional lookup for references targeting other tables, returning the target value and next <c>RefersTo</c> reference.</param>");
        lines.Add("    /// <returns>True when the chain resolves to a terminal row without cycles or missing targets; otherwise false.</returns>");
        lines.Add("    public static bool TryResolveChain(");
        lines.Add("        string? key,");
        lines.Add("        string? role,");
        lines.Add("        DateOnly asOf,");
        lines.Add("        out IReadOnlyList<(string TableId, string? Key, object? Value, string? RefersTo)> chain,");
        lines.Add("        Func<string, string, DateOnly, (object? Value, string? RefersTo)?>? resolveExternal = null) =>");
        lines.Add("        TryResolveChain(TryFind(key, role, asOf), asOf, out chain, resolveExternal);");
        lines.Add("");
        lines.Add("    /// <summary>Resolves the <c>RefersTo</c> chain starting from <paramref name=\"row\"/> on <paramref name=\"asOf\"/>, across this table and optional external tables.</summary>");
        lines.Add("    /// <param name=\"row\">The starting row, or null.</param>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <param name=\"chain\">The resolved chain steps in traversal order, or empty when resolution fails.</param>");
        lines.Add("    /// <param name=\"resolveExternal\">Optional lookup for references targeting other tables, returning the target value and next <c>RefersTo</c> reference.</param>");
        lines.Add("    /// <returns>True when the chain resolves to a terminal row without cycles or missing targets; otherwise false.</returns>");
        lines.Add("    public static bool TryResolveChain(");
        lines.Add($"        {pascal}TableRow? row,");
        lines.Add("        DateOnly asOf,");
        lines.Add("        out IReadOnlyList<(string TableId, string? Key, object? Value, string? RefersTo)> chain,");
        lines.Add("        Func<string, string, DateOnly, (object? Value, string? RefersTo)?>? resolveExternal = null)");
        lines.Add("    {");
        lines.Add("        chain = [];");
        lines.Add("");
        lines.Add("        if (row is null || !IsEffectiveOn(row, asOf))");
        lines.Add("        {");
        lines.Add("            return false;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        var steps = new List<(string TableId, string? Key, object? Value, string? RefersTo)>");
        lines.Add("        {");
        lines.Add("            (RecordId, row.Key, row.Value, row.RefersTo),");
        lines.Add("        };");
        lines.Add("        var visited = new HashSet<string>(StringComparer.Ordinal);");
        lines.Add("");
        lines.Add("        if (row.Key is { Length: > 0 } startKey)");
        lines.Add("        {");
        lines.Add("            visited.Add(RecordId + \"#\" + startKey);");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        var nextRefersTo = row.RefersTo;");
        lines.Add("");
        lines.Add("        while (nextRefersTo is { Length: > 0 } target)");
        lines.Add("        {");
        lines.Add("            if (!visited.Add(target) || !TryParseRefersTo(target, out var tableId, out var targetKey))");
        lines.Add("            {");
        lines.Add("                return false;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            if (string.Equals(tableId, RecordId, StringComparison.Ordinal))");
        lines.Add("            {");
        lines.Add("                var local = TryFind(targetKey, null, asOf);");
        lines.Add("");
        lines.Add("                if (local is null)");
        lines.Add("                {");
        lines.Add("                    return false;");
        lines.Add("                }");
        lines.Add("");
        lines.Add("                steps.Add((RecordId, local.Key, local.Value, local.RefersTo));");
        lines.Add("                nextRefersTo = local.RefersTo;");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            (object? Value, string? RefersTo)? external = resolveExternal?.Invoke(tableId, targetKey, asOf);");
        lines.Add("");

        lines.Add("            if (external is not { } found)");
        lines.Add("            {");
        lines.Add("                return false;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            steps.Add((tableId, targetKey, found.Value, found.RefersTo));");
        lines.Add("            nextRefersTo = found.RefersTo;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        chain = steps;");
        lines.Add("        return true;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Resolves the terminal value of the <c>RefersTo</c> chain starting from the matching row effective on <paramref name=\"asOf\"/>.</summary>");
        lines.Add("    /// <param name=\"key\">The stable row key to match, or null to match any key.</param>");
        lines.Add("    /// <param name=\"role\">The row role to match, or null to match any role.</param>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <param name=\"resolveExternal\">Optional lookup for references targeting other tables, returning the target value and next <c>RefersTo</c> reference.</param>");
        lines.Add("    /// <returns>The terminal resolved value, or null when no row matches, a target is missing, or a cycle occurs.</returns>");
        lines.Add("    public static object? TryResolveValue(");
        lines.Add("        string? key,");
        lines.Add("        string? role,");
        lines.Add("        DateOnly asOf,");
        lines.Add("        Func<string, string, DateOnly, (object? Value, string? RefersTo)?>? resolveExternal = null) =>");
        lines.Add("        TryResolveChain(key, role, asOf, out var chain, resolveExternal) ? chain[chain.Count - 1].Value : null;");
        lines.Add("");
        lines.Add("    /// <summary>Splits a <c>RefersTo</c> reference into its target rule-table identifier and row key.</summary>");
        lines.Add("    /// <param name=\"refersTo\">The reference text as <c>rule-table/&lt;home&gt;.&lt;table&gt;#&lt;key&gt;</c>.</param>");
        lines.Add("    /// <param name=\"tableId\">The target rule-table identifier when parsed, or empty.</param>");
        lines.Add("    /// <param name=\"key\">The target row key when parsed, or empty.</param>");
        lines.Add("    /// <returns>True when the reference carries a valid rule-table identifier and non-empty key; otherwise false.</returns>");
        lines.Add("    public static bool TryParseRefersTo(string? refersTo, out string tableId, out string key)");
        lines.Add("    {");
        lines.Add("        tableId = \"\";");
        lines.Add("        key = \"\";");
        lines.Add("");
        lines.Add("        if (string.IsNullOrWhiteSpace(refersTo))");
        lines.Add("        {");
        lines.Add("            return false;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        var hash = refersTo.IndexOf('#');");
        lines.Add("");
        lines.Add("        if (hash <= 0 || hash >= refersTo.Length - 1 || refersTo.IndexOf('#', hash + 1) >= 0)");
        lines.Add("        {");
        lines.Add("            return false;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        var candidateTable = refersTo.Substring(0, hash);");
        lines.Add("        var candidateKey = refersTo.Substring(hash + 1);");
        lines.Add("");
        lines.Add("        if (!candidateTable.StartsWith(\"rule-table/\", StringComparison.Ordinal)");
        lines.Add("            || candidateTable.Length <= \"rule-table/\".Length)");
        lines.Add("        {");
        lines.Add("            return false;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        var dot = candidateTable.IndexOf('.', \"rule-table/\".Length);");
        lines.Add("");
        lines.Add("        if (dot <= \"rule-table/\".Length");
        lines.Add("            || dot >= candidateTable.Length - 1");
        lines.Add("            || candidateTable.IndexOf('.', dot + 1) >= 0");
        lines.Add("            || candidateKey.Length == 0)");
        lines.Add("        {");
        lines.Add("            return false;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        for (var index = 0; index < candidateTable.Length; index++)");
        lines.Add("        {");
        lines.Add("            if (char.IsWhiteSpace(candidateTable[index]))");
        lines.Add("            {");
        lines.Add("                return false;");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        for (var index = 0; index < candidateKey.Length; index++)");
        lines.Add("        {");
        lines.Add("            if (char.IsWhiteSpace(candidateKey[index]))");
        lines.Add("            {");
        lines.Add("                return false;");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        tableId = candidateTable;");
        lines.Add("        key = candidateKey;");
        lines.Add("        return true;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Whether <paramref name=\"row\"/> is in force on <paramref name=\"asOf\"/>.</summary>");
        lines.Add("    /// <param name=\"row\">The rule-table row to check.</param>");
        lines.Add("    /// <param name=\"asOf\">The calendar date to evaluate.</param>");
        lines.Add("    /// <returns>True when <paramref name=\"asOf\"/> falls within the row's inclusive effective window; otherwise false.</returns>");
        lines.Add($"    private static bool IsEffectiveOn({pascal}TableRow row, DateOnly asOf) =>");
        lines.Add("        row.EffectiveFrom <= asOf && (row.EffectiveTo is null || asOf <= row.EffectiveTo);");

        lines.Add("}");

        var usings = SyncNaming.TrimUsings(
            ["System", "System.Collections.Generic"],
            string.Join('\n', lines),
            @namespace);

        var fileLines = new List<string>(SyncNaming.FileHeaderLines());
        foreach (var usingName in usings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.Add($"namespace {@namespace};");
        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>Renders one rule table as its row file and its table file in the same folder and namespace.</summary>
    /// <param name="table">The rule table and its dated rows.</param>
    /// <param name="namespace">The C# namespace of the synced file set.</param>
    /// <returns>The row file and the table file, in that order.</returns>
    public static IReadOnlyList<GeneratedFile> RenderDotnetFiles(RuleTable table, string @namespace)
    {
        var pascal = SyncNaming.ModulePascal(table.Name);

        return
        [
            new($"{pascal}TableRow.generated.cs", RenderRowDotnet(table, @namespace)),
            new($"{pascal}Table.generated.cs", RenderTableDotnet(table, @namespace)),
        ];
    }

    /// <summary>The C# type of the row values: bool when every row value is boolean, decimal when every row value is a number, and string for every mixed or text table.</summary>
    /// <param name="rows">The dated rows of the table.</param>
    /// <returns>The row value type name.</returns>
    private static string ValueTypeOf(IReadOnlyList<RuleTableRow> rows)
    {
        if (rows.Count > 0 && rows.All(row => row.ValueKind == "boolean"))
        {
            return "bool";
        }

        if (rows.Count > 0
            && rows.All(row => row.ValueKind == "number"
                && decimal.TryParse(row.ValueText, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out _)))
        {
            return "decimal";
        }

        return "string";
    }

    /// <summary>The C# literal of one row value under the table value type.</summary>
    /// <param name="row">The dated row carrying the value.</param>
    /// <param name="valueType">The row value type name.</param>
    /// <returns>The literal text.</returns>
    private static string ValueLiteralOf(RuleTableRow row, string valueType) => valueType switch
    {
        "bool" => row.ValueText,
        "decimal" => decimal.TryParse(row.ValueText, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var number)
            ? number.ToString(CultureInfo.InvariantCulture) + "m"
            : "\"" + SyncNaming.EscapeLiteral(row.ValueText) + "\"",
        _ => "\"" + SyncNaming.EscapeLiteral(row.ValueText) + "\"",
    };

    /// <summary>The C# literal of an optional row text: null when the row states none, else the escaped string literal.</summary>
    /// <param name="text">The row text, or null.</param>
    /// <returns>The literal text.</returns>
    private static string LiteralOf(string? text) => text is null ? "null" : "\"" + SyncNaming.EscapeLiteral(text) + "\"";

    /// <summary>The C# literal of one effective date: a DateOnly construction, or null for an open end.</summary>
    /// <param name="date">The effective date, or null while it still applies.</param>
    /// <returns>The literal text.</returns>
    private static string DateOf(DateOnly? date) =>
        date is { } value ? $"new DateOnly({value.Year}, {value.Month}, {value.Day})" : "null";

    /// <summary>Reads one dated row entry of a rule-table record into its row fact.</summary>
    /// <param name="entry">The row entry object.</param>
    /// <returns>The row fact, with an unset effective date when the entry states none parseable.</returns>
    internal static RuleTableRow RowOf(JsonElement entry)
    {
        var kind = "string";
        var text = "";

        if (entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(RecordFields.Value, out var value))
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.True:
                    kind = "boolean";
                    text = "true";
                    break;
                case JsonValueKind.False:
                    kind = "boolean";
                    text = "false";
                    break;
                case JsonValueKind.Number:
                    kind = "number";
                    text = value.GetRawText();
                    break;
                case JsonValueKind.String:
                    text = value.GetString() ?? "";
                    break;
                default:
                    text = value.GetRawText();
                    break;
            }
        }

        return new RuleTableRow(
            NullOf(entry, RecordFields.Key),
            NullOf(entry, RecordFields.Role),
            NullOf(entry, RecordFields.RefersTo),
            kind,
            text,
            DateOnlyOf(entry, RecordFields.EffectiveFrom),
            SyncPlan.EntryText(entry, RecordFields.EffectiveTo) is { Length: > 0 } ? DateOnlyOf(entry, RecordFields.EffectiveTo) : null,
            SyncPlan.EntryText(entry, RecordFields.Source));
    }

    /// <summary>Reads one optional string member of a row entry, or null when it is missing, not a string or empty.</summary>
    /// <param name="entry">The row entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>The member text, or null.</returns>
    private static string? NullOf(JsonElement entry, string field) =>
        SyncPlan.EntryText(entry, field) is { Length: > 0 } text ? text : null;

    /// <summary>Reads one ISO calendar date member of a row entry.</summary>
    /// <param name="entry">The row entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>The parsed date, or the unset date when the member states none parseable.</returns>
    private static DateOnly DateOnlyOf(JsonElement entry, string field) =>
        DateOnly.TryParseExact(SyncPlan.EntryText(entry, field), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : default;
}

/// <summary>The rule-table part of the sync plan: collects the generated row and table files per rule-table record and variant.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated rule-table data files when linked: the row file and the table file of one table are suppressed independently, each by a hand-written file of its own type name in the target folder, so a hand-written row never blocks the generated table and a hand-written table never blocks the generated row. A suppressed file is recorded on the active audit sink, and a bypassed build renders it anyway.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectRuleTables(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.RuleTable && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var moduleFolder = ResolveDotnetFolder(model.Config.Root, target, module);
            var entries = record.Objects(RecordFields.Rows);
            var variants = new List<string>();

            foreach (var entry in entries)
            {
                var variant = EntryText(entry, RecordFields.Variant);

                if (!variants.Contains(variant, StringComparer.Ordinal))
                {
                    variants.Add(variant);
                }
            }

            foreach (var variant in variants)
            {
                var rows = entries
                    .Where(entry => string.Equals(EntryText(entry, RecordFields.Variant), variant, StringComparison.Ordinal))
                    .Select(RuleTablesRenderer.RowOf)
                    .ToList();
                var table = new RuleTablesRenderer.RuleTable(
                    record.Id,
                    name,
                    record.Field(RecordFields.Summary) ?? record.Title,
                    record.Field(RecordFields.Unit),
                    variant.Length > 0 ? "public" : "internal",
                    rows);
                string folder;
                string tableNamespace;

                if (variant.Length > 0)
                {
                    var modelName = SyncNaming.ModulePascal(home ?? module);
                    var variantName = SyncNaming.ModulePascal(variant);
                    folder = VariantRulebookFolder(model, moduleFolder, moduleNamespace, modelName, variantName);
                    tableNamespace = moduleNamespace.Split('.')[0] + ".Rulebooks." + modelName + "." + variantName;
                }
                else
                {
                    folder = Path.Combine(moduleFolder, "Domain", "Rulebooks");
                    tableNamespace = moduleNamespace + ".Domain.Rulebooks";
                }

                var pascal = SyncNaming.ModulePascal(name);

                AddRuleTableFile(
                    files,
                    model,
                    target,
                    module,
                    record.Id,
                    folder,
                    $"{pascal}TableRow.generated.cs",
                    $"{pascal}TableRow",
                    RuleTablesRenderer.RenderRowDotnet(table, tableNamespace),
                    $"Hand-written rule table row '{pascal}TableRow' suppresses the generated row file.");
                AddRuleTableFile(
                    files,
                    model,
                    target,
                    module,
                    record.Id,
                    folder,
                    $"{pascal}Table.generated.cs",
                    $"{pascal}Table",
                    RuleTablesRenderer.RenderTableDotnet(table, tableNamespace),
                    $"Hand-written rule table '{pascal}Table' suppresses the generated table file.");
            }
        }
    }

    /// <summary>Adds one rendered rule-table file to the plan, or records it as suppressed when a hand-written file of its type name stands in the target folder and suppression is not bypassed.</summary>
    /// <param name="files">The output list to append the generated file to.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The kebab-case module name of the record.</param>
    /// <param name="recordId">The rule-table identifier the file implements.</param>
    /// <param name="folder">The folder the generated file lands in.</param>
    /// <param name="fileName">The generated file name, such as LoanPeriodTableRow.generated.cs.</param>
    /// <param name="typeName">The one top-level type the generated file holds.</param>
    /// <param name="content">The rendered file text.</param>
    /// <param name="suppressionReason">The audit detail recorded when a hand-written file suppresses the file.</param>
    private static void AddRuleTableFile(
        List<SyncedFile> files,
        ProjectModel model,
        SyncTarget target,
        string module,
        string recordId,
        string folder,
        string fileName,
        string typeName,
        string content,
        string suppressionReason)
    {
        var targetPath = Path.Combine(folder, fileName);

        if (!CurrentOptions.BypassSuppression
            && HandWrittenRuleTableSuppressorOf(folder, typeName) is { } suppressor)
        {
            RecordAudit(new SyncAuditEntry(
                target.Kind,
                module,
                recordId,
                RelativeTo(model.Config.Root, targetPath),
                "suppressed",
                RelativeTo(model.Config.Root, suppressor.Path),
                suppressor.Trigger,
                suppressionReason));
            return;
        }

        files.Add(new SyncedFile(targetPath, content));
    }

    /// <summary>The hand-written file that suppresses one generated rule-table file, if one stands in its folder: the file named for the generated type, or any non-generated file declaring that type, partial or non-partial. A generated file from an earlier sync is the standard itself, not an override, and files deleted in the active adoption pass never suppress.</summary>
    /// <param name="folder">The folder the generated file lands in.</param>
    /// <param name="typeName">The generated type name in PascalCase.</param>
    /// <returns>The suppressor path and its trigger, or null when no hand-written file suppresses the generated file.</returns>
    private static (string Path, string Trigger)? HandWrittenRuleTableSuppressorOf(string folder, string typeName)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var named = Path.Combine(folder, typeName + ".cs");

        if (File.Exists(named) && !IsDeletedPath(named))
        {
            // The file named for the type claims the generated file on its own; a partial
            // declaration of the type in it is a companion suppressor.
            return DeclaresType(named, typeName) is true
                ? (named, "partial-companion")
                : (named, "file-name");
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly)
                         .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || IsDeletedPath(file))
                {
                    continue;
                }

                if (DeclaresType(file, typeName) is { } verdict)
                {
                    return (file, verdict ? "partial-companion" : "non-partial-type");
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>The folder one variant rule table writes into: the matching rulebook set project folder under the rulebooks root when that root stands on disk, else the module rulebooks folder.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFolder">The resolved module folder.</param>
    /// <param name="moduleNamespace">The resolved module namespace.</param>
    /// <param name="modelName">The rulebook model name in PascalCase.</param>
    /// <param name="variantName">The variant name in PascalCase.</param>
    /// <returns>The absolute folder the variant files go in.</returns>
    private static string VariantRulebookFolder(ProjectModel model, string moduleFolder, string moduleNamespace, string modelName, string variantName)
    {
        var rulebookRoot = SourceRoots.RulebookRoot(model.Config);

        if (rulebookRoot.Length == 0)
        {
            return Path.Combine(moduleFolder, "Rulebooks", modelName + "." + variantName);
        }

        var existing = ExistingVariantFolder(rulebookRoot, modelName, variantName);

        if (existing is not null)
        {
            return existing;
        }

        var product = SourceRoots.ProductName(model.Config);

        if (product.Length == 0)
        {
            product = moduleNamespace.Split('.')[0];
        }

        return Path.Combine(rulebookRoot, product + "." + modelName + "." + variantName);
    }

    /// <summary>The existing rulebook set project folder for one model and variant under the rulebooks root, or null when none stands there.</summary>
    /// <param name="rulebookRoot">The rulebooks root holding the model and set projects.</param>
    /// <param name="modelName">The rulebook model name in PascalCase.</param>
    /// <param name="variantName">The variant name in PascalCase.</param>
    /// <returns>The matching set project folder, or null when no folder matches.</returns>
    private static string? ExistingVariantFolder(string rulebookRoot, string modelName, string variantName)
    {
        try
        {
            foreach (var folder in Directory.EnumerateDirectories(rulebookRoot).OrderBy(path => path, StringComparer.Ordinal))
            {
                var segments = SourceRoots.FolderName(folder).Split('.');

                if (segments.Length >= 3
                    && string.Equals(SyncNaming.ModulePascal(segments[1]), modelName, StringComparison.Ordinal)
                    && string.Equals(SyncNaming.ModulePascal(segments[^1]), variantName, StringComparison.Ordinal))
                {
                    return folder;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }
}
#pragma warning restore SA1402
