using System.Globalization;
using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the withheld proof tests the held-back YAML cases declare: one
///     typed theory data class and one partial test class per withheld file under
///     <c>.litespec/proof/withheld/</c>, plus the <c>ExpectedRuleIds</c>
///     completeness guard. The YAML parses with the shared YAML reader, so no
///     hand-rolled subset parser remains, and the expected rule identifiers are
///     generated from the cases themselves, so no hand-written rule list remains.
///     Each generated test calls a generated runner in the same class, and the
///     hand-written companion supplies only a thin <c>partial void</c> arrange
///     hook; no declaration-only <c>partial Task</c> method is ever emitted.
///     Every generated assertion uses AwesomeAssertions inside an
///     <c>AssertionScope</c>. Each primary type stands in its own generated file
///     in the module folder (or the Platform folder) of the withheld tests
///     project, so the row class of one file is a top-level type the sibling
///     data and test files name directly and no generated file stands at the
///     project root.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class WithheldTestsRenderer
{
    /// <summary>One withheld proof case: the rule it cites and its row as written in the YAML file.</summary>
    /// <param name="RuleId">The rule identifier the case cites.</param>
    /// <param name="Row">The case object as written, holding every case field.</param>
    public sealed record WithheldCaseSpec(string RuleId, JsonElement Row);

    /// <summary>One withheld proof file: its withheld-relative path and its cases in declaration order.</summary>
    /// <param name="FileName">The file path relative to the withheld folder, with forward slashes.</param>
    /// <param name="Cases">The proof cases the file declares.</param>
    public sealed record WithheldFileSpec(string FileName, IReadOnlyList<WithheldCaseSpec> Cases);

    /// <summary>One generated withheld tests file: its project-relative path and its C# text.</summary>
    /// <param name="FileName">The generated file path relative to the withheld tests project folder, with forward slashes, such as Lending/LendingLoanCasesWithheldRow.generated.cs.</param>
    /// <param name="Content">The file text with LF line endings.</param>
    public sealed record GeneratedFile(string FileName, string Content);

    /// <summary>How every non-null value of one case column reads, for the row property type.</summary>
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

    /// <summary>One case column besides the cited rule: its record key, its row property name, its value kind and whether a case may hold null for it.</summary>
    /// <param name="Name">The column key as written in the withheld file.</param>
    /// <param name="PropertyName">The sanitized PascalCase property name on the row class.</param>
    /// <param name="Kind">How the column values read.</param>
    /// <param name="Nullable">Whether some case holds null for the column, omits it, or every case holds null.</param>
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

    /// <summary>The case keys that cite the rule a case proves, in reading order.</summary>
    private static readonly string[] CitationKeys = ["cites", "rule"];

    /// <summary>The folder of the withheld tests project that holds the generated files whose withheld path names no module folder.</summary>
    private const string PlatformFolder = "Platform";

    /// <summary>
    ///     Renders the withheld proof tests as one generated file per primary type
    ///     in the target namespace: the <c>WithheldProofData</c> file holding the
    ///     generated <c>ExpectedRuleIds</c> list, one top-level row class file,
    ///     one typed data file and one theory test file per withheld file in file
    ///     name order, and the completeness guard file that holds the generated
    ///     data to that list. Each per-file triple renders into the folder its
    ///     withheld-relative path names in PascalCase (the module folder, or the
    ///     Platform folder for a platform path), and the two cross-file files
    ///     render into the Platform folder, so no generated file stands at the
    ///     withheld tests project root. The row class is a top-level type, so
    ///     the sibling data and test files name it directly and the set compiles
    ///     without a nested-type lookup.
    /// </summary>
    /// <param name="namespace">The C# namespace of the synced withheld tests.</param>
    /// <param name="files">The withheld proof files, in any order.</param>
    /// <returns>One generated file per primary type, in render order.</returns>
    public static IReadOnlyList<GeneratedFile> RenderDotnetFiles(string @namespace, IReadOnlyList<WithheldFileSpec> files)
    {
        var planned = files
            .OrderBy(file => file.FileName, StringComparer.Ordinal)
            .ToList();
        var expectedRuleIds = planned
            .SelectMany(file => file.Cases)
            .Select(caseSpec => caseSpec.RuleId)
            .Where(ruleId => ruleId.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(ruleId => ruleId, StringComparer.Ordinal)
            .ToList();
        var plans = PlansOf(planned);
        var proofDataBody = ExpectedRuleLines(expectedRuleIds);
        var rendered = new List<GeneratedFile>
        {
            new($"{PlatformFolder}/WithheldProofData.generated.cs", Join(HeaderLines(@namespace, proofDataBody), proofDataBody)),
        };

        foreach (var plan in plans)
        {
            var folder = FolderOf(plan.File.FileName);
            var rowBody = RowLines(plan);
            rendered.Add(new(
                $"{folder}/{plan.RowName}.generated.cs",
                Join(HeaderLines(@namespace, rowBody, "System"), rowBody)));
            var dataBody = DataLines(plan);
            rendered.Add(new(
                $"{folder}/{plan.DataClass}.generated.cs",
                Join(HeaderLines(@namespace, dataBody, "System", "System.Collections.Generic"), dataBody)));
            var testsBody = TestsLines(plan);
            rendered.Add(new(
                $"{folder}/{plan.TestClass}.generated.cs",
                Join(
                    HeaderLines(
                        @namespace,
                        testsBody,
                        "System",
                        "System.Threading.Tasks",
                        "AwesomeAssertions.Execution",
                        "Xunit"),
                    testsBody)));
        }

        var completenessBody = CompletenessLines(plans);
        rendered.Add(new(
            $"{PlatformFolder}/ExpectedRulesWithheldTests.generated.cs",
            Join(
                HeaderLines(
                    @namespace,
                    completenessBody,
                    "System",
                    "System.Collections.Generic",
                    "AwesomeAssertions",
                    "AwesomeAssertions.Execution",
                    "Xunit"),
                completenessBody)));

        return rendered;
    }

    /// <summary>The header lines every generated withheld file opens with: the unified sync header, the trimmed usings its body needs, and the namespace.</summary>
    /// <param name="namespace">The C# namespace of the synced withheld tests.</param>
    /// <param name="body">The body lines of the file, used to trim the candidate usings.</param>
    /// <param name="candidates">The candidate using namespaces the file may need.</param>
    /// <returns>The header lines, ending with a blank line.</returns>
    private static List<string> HeaderLines(string @namespace, IReadOnlyList<string> body, params string[] candidates)
    {
        var lines = new List<string>(SyncNaming.FileHeaderLines());
        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', body), @namespace);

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
        return lines;
    }

    /// <summary>The proves lines of one withheld file or of the whole withheld render: one line per distinct cited rule identifier, in ordinal order.</summary>
    /// <param name="ruleIds">The cited rule identifiers.</param>
    /// <returns>The proves documentation lines.</returns>
    private static List<string> ProvesLinesOf(IEnumerable<string> ruleIds) =>
        ruleIds
            .Where(ruleId => ruleId.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(ruleId => ruleId, StringComparer.Ordinal)
            .Select(ruleId => $"/// <proves>{SyncNaming.EscapeXml(ruleId)}</proves>")
            .ToList();

    /// <summary>Joins the header lines and the body lines of one generated file into its text with LF line endings.</summary>
    /// <param name="header">The header lines of the file.</param>
    /// <param name="body">The body lines of the file, without a trailing blank line.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Join(List<string> header, List<string> body) =>
        string.Join('\n', [.. header, .. body]) + "\n";

    /// <summary>The generated expected rule list of the withheld data class.</summary>
    /// <param name="expectedRuleIds">Every distinct cited rule identifier, in ordinal order.</param>
    /// <returns>The lines of the <c>WithheldProofData</c> class.</returns>
    private static List<string> ExpectedRuleLines(List<string> expectedRuleIds)
    {
        var lines = new List<string>
        {
            "/// <summary>The withheld proof rule identifiers generated from the withheld YAML cases.</summary>",
        };
        lines.AddRange(ProvesLinesOf(expectedRuleIds));
        lines.AddRange(
        [
            "public static class WithheldProofData",
            "{",
            "    /// <summary>Every rule identifier at least one withheld case cites, in ordinal order.</summary>",
        ]);

        if (expectedRuleIds.Count == 0)
        {
            lines.Add("    public static readonly string[] ExpectedRuleIds = [];");
        }
        else
        {
            lines.Add("    public static readonly string[] ExpectedRuleIds =");
            lines.Add("    [");

            foreach (var ruleId in expectedRuleIds)
            {
                lines.Add($"        \"{SyncNaming.EscapeLiteral(ruleId)}\",");
            }

            lines.Add("    ];");
        }

        lines.Add("}");
        return lines;
    }

    /// <summary>One withheld file with the unique type names its generated classes take.</summary>
    /// <param name="File">The withheld proof file.</param>
    /// <param name="DataClass">The typed data class name.</param>
    /// <param name="RowName">The typed case row class name.</param>
    /// <param name="TestClass">The partial theory test class name.</param>
    private sealed record FilePlan(WithheldFileSpec File, string DataClass, string RowName, string TestClass);

    /// <summary>The render plans of the withheld files: one unique stem per file, in file order.</summary>
    /// <param name="files">The withheld proof files in render order.</param>
    /// <returns>The plans in the same order.</returns>
    private static List<FilePlan> PlansOf(IReadOnlyList<WithheldFileSpec> files)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var plans = new List<FilePlan>();

        foreach (var file in files)
        {
            var stem = SyncNaming.UniqueName(SyncNaming.JoinPascalNames(StemOf(file.FileName), "Withheld"), taken);
            plans.Add(new FilePlan(
                file,
                SyncNaming.JoinPascalNames(stem, "Data"),
                SyncNaming.JoinPascalNames(stem, "Row"),
                SyncNaming.JoinPascalNames(stem, "Tests")));
        }

        return plans;
    }

    /// <summary>The lines of the top-level row class of one withheld file.</summary>
    /// <param name="plan">The withheld file with its generated type names.</param>
    /// <returns>The row class lines without a trailing blank line.</returns>
    private static List<string> RowLines(FilePlan plan)
    {
        var fileName = plan.File.FileName;
        var columns = ColumnsOf(plan.File.Cases.Select(caseSpec => caseSpec.Row).ToList());
        var properties = new List<SyncNaming.DataClassProperty>
        {
            new("RuleId", ParameterNameOf("RuleId"), "string", "The rule identifier the case cites."),
        };
        properties.AddRange(columns.Select(column => new SyncNaming.DataClassProperty(
            column.PropertyName,
            ParameterNameOf(column.PropertyName),
            TypeOf(column),
            $"The {column.Name} column of {fileName}.")));

        return SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            plan.RowName,
            $"One withheld case of {fileName}.",
            ProvesLinesOf(plan.File.Cases.Select(caseSpec => caseSpec.RuleId)),
            properties)).ToList();
    }

    /// <summary>The lines of the typed data class of one withheld file.</summary>
    /// <param name="plan">The withheld file with its generated type names.</param>
    /// <returns>The data class lines without a trailing blank line.</returns>
    private static List<string> DataLines(FilePlan plan)
    {
        var file = plan.File;
        var fileName = SyncNaming.EscapeXml(file.FileName);
        var rows = file.Cases.Select(caseSpec => caseSpec.Row).ToList();
        var columns = ColumnsOf(rows);
        var lines = new List<string>
        {
            $"/// <summary>Typed withheld proof data of <c>{fileName}</c>.</summary>",
        };
        lines.AddRange(ProvesLinesOf(file.Cases.Select(caseSpec => caseSpec.RuleId)));
        lines.AddRange(
        [
            $"public static class {plan.DataClass}",
            "{",
            $"    /// <summary>Every withheld case of <c>{fileName}</c>, verbatim.</summary>",
            $"    public static readonly IReadOnlyList<{plan.RowName}> Cases =",
        ]);

        if (file.Cases.Count == 0)
        {
            lines[^1] = $"    public static readonly IReadOnlyList<{plan.RowName}> Cases = [];";
        }
        else
        {
            lines.Add("    [");

            foreach (var caseSpec in file.Cases)
            {
                var arguments = string.Join(", ", columns.Select(column => LiteralOf(ValueOf(caseSpec.Row, column.Name), column)));
                lines.Add($"        new {plan.RowName}(\"{SyncNaming.EscapeLiteral(caseSpec.RuleId)}\"{(arguments.Length > 0 ? ", " : "")}{arguments}),");
            }

            lines.Add("    ];");
        }

        lines.Add("");
        lines.Add($"    /// <summary>The theory data of <c>{fileName}</c>: one case per withheld proof case.</summary>");
        lines.Add("    /// <returns>One single-row case per withheld proof case, in declaration order.</returns>");
        lines.Add("    public static IEnumerable<object[]> CasesData()");
        lines.Add("    {");
        lines.Add("        foreach (var row in Cases)");
        lines.Add("        {");
        lines.Add("            yield return new object[] { row };");
        lines.Add("        }");
        lines.Add("    }");
        lines.Add("}");

        return lines;
    }

    /// <summary>The lines of the theory test class of one withheld file, with its generated runner and its arrange hook.</summary>
    /// <param name="plan">The withheld file with its generated type names.</param>
    /// <returns>The test class lines without a trailing blank line.</returns>
    private static List<string> TestsLines(FilePlan plan)
    {
        var fileName = SyncNaming.EscapeXml(plan.File.FileName);
        var lines = new List<string>
        {
            $"/// <summary>Proves every withheld case of <c>{fileName}</c> through its generated runner.</summary>",
        };
        lines.AddRange(ProvesLinesOf(plan.File.Cases.Select(caseSpec => caseSpec.RuleId)));
        lines.AddRange(
        [
            $"public sealed partial class {plan.TestClass}",
            "{",
        ]);
        lines.Add($"    /// <summary>Asserts one withheld case of <c>{fileName}</c> against the ending the case states.</summary>");
        lines.Add("    /// <param name=\"row\">The withheld case under proof.</param>");
        lines.Add("    [Theory]");
        lines.Add($"    [MemberData(nameof({plan.DataClass}.CasesData), MemberType = typeof({plan.DataClass}))]");
        lines.Add($"    public async Task WithheldCaseHoldsAsync({plan.RowName} row)");
        lines.Add("    {");
        lines.Add("        await ExecuteWithheldCaseAsync(row);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Runs one withheld case through the generated runner: the companion arranges the case run, and the runner guards that an arrangement exists.</summary>");
        lines.Add("    /// <param name=\"row\">The withheld case under proof.</param>");
        lines.Add("    /// <exception cref=\"InvalidOperationException\">The companion arranged no withheld case run.</exception>");
        lines.Add($"    internal async Task ExecuteWithheldCaseAsync({plan.RowName} row)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(row);");
        lines.Add("        using var scope = new AssertionScope();");
        lines.Add("");
        lines.Add("        Task? invocation = null;");
        lines.Add("        ArrangeWithheldCase(row, ref invocation);");
        lines.Add("");
        lines.Add("        if (invocation is null)");
        lines.Add("        {");
        lines.Add("            throw new InvalidOperationException(\"The hand-written companion partial class arranges no withheld case run; implement ArrangeWithheldCase to prove the withheld case.\");");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        await invocation;");
        lines.Add("    }");
        lines.Add("");
        lines.Add($"    /// <summary>Proves one withheld case of <c>{fileName}</c> against the ending the case states; the hand-written companion implements it and supplies the run invocation.</summary>");
        lines.Add("    /// <param name=\"row\">The withheld case under proof.</param>");
        lines.Add("    /// <param name=\"invocation\">The withheld case run invocation the companion supplies.</param>");
        lines.Add($"    partial void ArrangeWithheldCase({plan.RowName} row, ref Task? invocation);");
        lines.Add("}");

        return lines;
    }

    /// <summary>The completeness test lines: the generated data must cite exactly the expected rule identifiers.</summary>
    /// <param name="plans">The withheld files with their generated type names.</param>
    /// <returns>The completeness test class lines.</returns>
    private static List<string> CompletenessLines(IReadOnlyList<FilePlan> plans)
    {
        var lines = new List<string>
        {
            "/// <summary>Completeness guard of the withheld proof cases: the generated data cites exactly the expected rule identifiers.</summary>",
        };
        lines.AddRange(ProvesLinesOf(plans.SelectMany(plan => plan.File.Cases).Select(caseSpec => caseSpec.RuleId)));
        lines.AddRange(
        [
            "public sealed class ExpectedRulesWithheldTests",
            "{",
            "    /// <summary>Asserts every expected rule identifier is cited by at least one withheld case, and no withheld case cites an unexpected or empty rule.</summary>",
            "    [Fact]",
            "    public void EveryExpectedRuleIsCited()",
            "    {",
            "        using var scope = new AssertionScope();",
            "        var cited = new HashSet<string>(StringComparer.Ordinal);",
        ]);

        foreach (var plan in plans)
        {
            lines.Add("");
            lines.Add($"        foreach (var row in {plan.DataClass}.Cases)");
            lines.Add("        {");
            lines.Add("            cited.Add(row.RuleId);");
            lines.Add("        }");
        }

        lines.Add("");
        lines.Add("        cited.Contains(\"\").Should().BeFalse(\"No withheld case cites an empty rule identifier.\");");
        lines.Add("        cited.SetEquals(WithheldProofData.ExpectedRuleIds).Should().BeTrue(");
        lines.Add("            \"Every expected rule identifier is cited by a withheld case, and no withheld case cites an unexpected rule.\");");
        lines.Add("    }");
        lines.Add("}");

        return lines;
    }

    /// <summary>
    ///     The type stem of one withheld file: its folder and file name segments in
    ///     PascalCase without the extension, or Withheld when no usable segment survives.
    /// </summary>
    /// <param name="fileName">The withheld-relative file path.</param>
    /// <returns>The PascalCase stem.</returns>
    private static string StemOf(string fileName)
    {
        var withoutExtension = Path.GetFileNameWithoutExtension(fileName);
        var segments = Path.GetDirectoryName(fileName) is { Length: > 0 } folder
            ? folder.Split('/', '\\').Append(withoutExtension)
            : [withoutExtension];
        var stem = segments
            .Select(segment => SyncNaming.SanitizeConstName(segment))
            .Aggregate("", (accumulated, part) => accumulated.Length == 0 ? part : SyncNaming.JoinPascalNames(accumulated, part));

        if (stem is "" or "_")
        {
            stem = "Withheld";
        }

        return Keywords.Contains(stem) ? stem + "Value" : stem;
    }

    /// <summary>
    ///     The folder inside the withheld tests project one withheld file renders
    ///     into: the first folder segment of its withheld-relative path in
    ///     PascalCase, which is the declared module folder for a proof file in a
    ///     module folder and <c>Platform</c> for a proof file in the platform
    ///     folder. A flat proof file names no folder and renders into
    ///     <c>Platform</c>, so a generated file never stands at the project root.
    ///     A withheld tests project folder segment names no module and is
    ///     skipped, so a proof file read inside the project folder still renders
    ///     into its module folder.
    /// </summary>
    /// <param name="relativePath">The file path relative to the withheld folder, with forward slashes.</param>
    /// <returns>The module folder name, or <c>Platform</c>.</returns>
    private static string FolderOf(string relativePath)
    {
        var segments = relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (!IsWithheldProjectFolderSegment(segments[index]))
            {
                return SyncNaming.ModulePascal(segments[index]);
            }
        }

        return PlatformFolder;
    }

    /// <summary>Whether one withheld-relative folder segment is the withheld tests project folder itself.</summary>
    /// <param name="segment">The folder segment as written in the withheld-relative path.</param>
    /// <returns>True when the segment ends in a withheld tests project name.</returns>
    private static bool IsWithheldProjectFolderSegment(string segment) =>
        segment.EndsWith(".WithheldTests", StringComparison.OrdinalIgnoreCase)
        || segment.EndsWith(".Withheld.Tests", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     The columns of one withheld file besides the cited rule: the first case
    ///     keys in their written order, then every later key in ordinal order. Each
    ///     column kind is read from every non-null value across the cases.
    /// </summary>
    /// <param name="rows">The case row objects.</param>
    /// <returns>The columns in render order.</returns>
    private static List<Column> ColumnsOf(List<JsonElement> rows)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (rows.Count > 0 && rows[0].ValueKind == JsonValueKind.Object)
        {
            foreach (var property in rows[0].EnumerateObject())
            {
                if (!CitationKeys.Contains(property.Name, StringComparer.Ordinal) && seen.Add(property.Name))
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
                if (!CitationKeys.Contains(property.Name, StringComparer.Ordinal) && !seen.Contains(property.Name))
                {
                    extra.Add(property.Name);
                }
            }
        }

        names.AddRange(extra);

        var taken = new HashSet<string>(StringComparer.Ordinal) { "RuleId" };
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

    /// <summary>The value one case holds for one column, or null when the case omits the key or is no object.</summary>
    /// <param name="row">The case row.</param>
    /// <param name="name">The column key.</param>
    /// <returns>The column value, or null when the case holds none.</returns>
    private static JsonElement? ValueOf(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) ? value : null;

    /// <summary>
    ///     How one column reads from its non-null values: bool when every value is a
    ///     boolean, DateOnly when every value is an ISO calendar date, int when every
    ///     value fits an int, decimal when every value is a number a decimal holds
    ///     exactly, and text otherwise.
    /// </summary>
    /// <param name="values">The non-null values of the column across every case.</param>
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

    /// <summary>Whether a JSON number exact value is an integer that fits an int.</summary>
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
    ///     The C# literal of one case value in its column type: null, true or false, an
    ///     invariant integer, an invariant decimal with the m suffix, a DateOnly value,
    ///     or an escaped string whose text comes from the value itself.
    /// </summary>
    /// <param name="value">The case value, or null when the case omits the column.</param>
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
    /// <param name="name">The column key as written in the withheld file.</param>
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

    /// <summary>
    ///     The specification of one withheld YAML file: every case with the rule it
    ///     cites, parsed with the shared YAML reader. A file that is not valid YAML,
    ///     declares no cases, or holds a case that cites no rule reports an error
    ///     naming the file and renders nothing.
    /// </summary>
    /// <param name="relativePath">The file path relative to the withheld folder, with forward slashes.</param>
    /// <param name="text">The withheld file text.</param>
    /// <param name="errors">The target error list.</param>
    /// <returns>The file specification, or null when the file reports an error.</returns>
    internal static WithheldFileSpec? SpecOf(string relativePath, string text, List<string> errors)
    {
        JsonText root;

        try
        {
            root = YamlText.Parse(text);
        }
        catch (JsonTextException exception)
        {
            errors.Add($"Withheld proof file '{relativePath}' is not valid YAML (line {exception.Line}): {exception.Message}");
            return null;
        }

        if (root.Kind != JsonKind.Object)
        {
            errors.Add($"Withheld proof file '{relativePath}' declares no cases; add a cases list or a rules list with cases per rule.");
            return null;
        }

        var specs = new List<WithheldCaseSpec>();

        if (root.TryGetProperty("cases", out var cases)
            && cases.Kind == JsonKind.Array
            && cases.Items.Count > 0)
        {
            for (var index = 0; index < cases.Items.Count; index++)
            {
                var item = cases.Items[index];

                if (item.Kind != JsonKind.Object)
                {
                    errors.Add($"Withheld proof file '{relativePath}' case {index + 1} (line {item.Line}) is not an object citing a rule.");
                    return null;
                }

                string? ruleId = null;

                foreach (var key in CitationKeys)
                {
                    if (item.TryGetProperty(key, out var cited) && cited.GetString() is { Length: > 0 } found)
                    {
                        ruleId = found.Trim();
                        break;
                    }
                }

                if (ruleId is not { Length: > 0 })
                {
                    errors.Add($"Withheld proof file '{relativePath}' case {index + 1} (line {item.Line}) cites no rule; add cites with a rule identifier to the case.");
                    return null;
                }

                specs.Add(new WithheldCaseSpec(ruleId, RecordFile.ElementOf(item)));
            }

            return new WithheldFileSpec(relativePath, specs);
        }

        if (root.TryGetProperty("rules", out var rules)
            && rules.Kind == JsonKind.Array
            && rules.Items.Count > 0)
        {
            for (var ruleIndex = 0; ruleIndex < rules.Items.Count; ruleIndex++)
            {
                var ruleEntry = rules.Items[ruleIndex];

                if (ruleEntry.Kind != JsonKind.Object)
                {
                    errors.Add($"Withheld proof file '{relativePath}' rule {ruleIndex + 1} (line {ruleEntry.Line}) is not an object.");
                    return null;
                }

                string? groupRuleId = null;

                foreach (var key in CitationKeys)
                {
                    if (ruleEntry.TryGetProperty(key, out var cited) && cited.GetString() is { Length: > 0 } found)
                    {
                        groupRuleId = found.Trim();
                        break;
                    }
                }

                if (groupRuleId is not { Length: > 0 })
                {
                    errors.Add($"Withheld proof file '{relativePath}' rule {ruleIndex + 1} (line {ruleEntry.Line}) cites no rule; add rule or cites with a rule identifier.");
                    return null;
                }

                if (!ruleEntry.TryGetProperty("cases", out var ruleCases)
                    || ruleCases.Kind != JsonKind.Array
                    || ruleCases.Items.Count == 0)
                {
                    errors.Add($"Withheld proof file '{relativePath}' rule '{groupRuleId}' (line {ruleEntry.Line}) declares no cases.");
                    return null;
                }

                for (var caseIndex = 0; caseIndex < ruleCases.Items.Count; caseIndex++)
                {
                    var item = ruleCases.Items[caseIndex];

                    if (item.Kind != JsonKind.Object)
                    {
                        errors.Add($"Withheld proof file '{relativePath}' rule '{groupRuleId}' case {caseIndex + 1} (line {item.Line}) is not an object.");
                        return null;
                    }

                    specs.Add(new WithheldCaseSpec(groupRuleId, RecordFile.ElementOf(item)));
                }
            }

            return new WithheldFileSpec(relativePath, specs);
        }

        errors.Add($"Withheld proof file '{relativePath}' declares no cases; add a cases list with one entry per withheld proof case.");
        return null;
    }
}

/// <summary>The withheld tests part of the sync plan: collects the generated withheld tests files per target, one file per primary type.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated withheld YAML proof test files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectWithheldTests(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors)
    {
        var docsRoot = model.Config.RecordRoots.Count > 0
            ? model.Config.RecordRoots[0]
            : Path.Combine(model.Config.Root, ".litespec");
        var withheld = Path.Combine(docsRoot, "proof", "withheld");

        if (!Directory.Exists(withheld))
        {
            return;
        }

        var specs = new List<WithheldTestsRenderer.WithheldFileSpec>();

        foreach (var file in WithheldFiles(withheld).OrderBy(path => path, StringComparer.Ordinal))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                errors.Add($"Withheld proof file '{RelativeOf(withheld, file)}' cannot be read: {exception.Message}");
                continue;
            }

            if (WithheldTestsRenderer.SpecOf(RelativeOf(withheld, file), text, errors) is { } spec)
            {
                specs.Add(spec);
            }
        }

        if (specs.Count == 0)
        {
            return;
        }

        var folder = Combine(model.Config.Root, SyncNaming.ResolveModule(target.Path, ""));
        var testsNamespace = SyncNaming.ResolveModule(target.Namespace, "");
        var projectFolder = ExistingWithheldProjectFolder(withheld);

        if (projectFolder is not null
            && !string.Equals(projectFolder, folder, StringComparison.OrdinalIgnoreCase)
            && !HasProjectFile(folder)
            && IsUnderFolder(withheld, folder))
        {
            folder = projectFolder;
            var folderName = Path.GetFileName(projectFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            if (IsNamespaceName(folderName))
            {
                testsNamespace = folderName;
            }
        }

        foreach (var rendered in WithheldTestsRenderer.RenderDotnetFiles(testsNamespace, specs))
        {
            var fullPath = Path.Combine(folder, rendered.FileName.Replace('/', Path.DirectorySeparatorChar));

            if (ShouldSuppressWithheldRunnerStub(fullPath, rendered.FileName))
            {
                continue;
            }

            files.Add(new SyncedFile(fullPath, rendered.Content));
        }
    }

    /// <summary>
    ///     Returns true when a generated per-file <c>*WithheldTests.generated.cs</c> runner stub should be
    ///     suppressed because its module folder already holds hand-written withheld test files and no partial
    ///     companion implementing <c>ArrangeWithheldCase</c> for that generated class.
    /// </summary>
    /// <param name="fullPath">The target absolute path of the generated file.</param>
    /// <param name="relativeFileName">The generated relative file name.</param>
    /// <returns>True when the un-arranged runner stub is superseded by hand-written withheld tests; otherwise false.</returns>
    private static bool ShouldSuppressWithheldRunnerStub(string fullPath, string relativeFileName)
    {
        var fileName = Path.GetFileName(relativeFileName);

        if (!fileName.EndsWith("WithheldTests.generated.cs", StringComparison.Ordinal)
            || string.Equals(fileName, "ExpectedRulesWithheldTests.generated.cs", StringComparison.Ordinal))
        {
            return false;
        }

        var folder = Path.GetDirectoryName(fullPath);

        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            return false;
        }

        var className = fileName[..^".generated.cs".Length];
        var hasHandWrittenTests = false;

        try
        {
            foreach (var candidate in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                if (candidate.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || IsDeletedPath(candidate))
                {
                    continue;
                }

                var content = File.ReadAllText(candidate);

                if (content.Contains($"partial class {className}", StringComparison.Ordinal))
                {
                    return false;
                }

                if (candidate.EndsWith("Tests.cs", StringComparison.OrdinalIgnoreCase)
                    || content.Contains("[Fact", StringComparison.Ordinal)
                    || content.Contains("[Theory", StringComparison.Ordinal))
                {
                    hasHandWrittenTests = true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return hasHandWrittenTests;
    }

    /// <summary>The existing withheld tests project folder: the withheld folder itself or its first folder in name order that holds a project file directly, or null when none stands there.</summary>
    /// <param name="withheld">The withheld folder holding the held-back proof cases.</param>
    /// <returns>The existing project folder, or null when the withheld folder holds no project folder.</returns>
    private static string? ExistingWithheldProjectFolder(string withheld)
    {
        try
        {
            if (Directory.EnumerateFiles(withheld, "*.csproj", SearchOption.TopDirectoryOnly).Any())
            {
                return withheld;
            }

            foreach (var folder in Directory.EnumerateDirectories(withheld).OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Directory.EnumerateFiles(folder, "*.csproj", SearchOption.TopDirectoryOnly).Any())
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

    /// <summary>Whether one folder sits under another folder, the folder itself included.</summary>
    /// <param name="root">The folder to test against.</param>
    /// <param name="folder">The folder to test.</param>
    /// <returns>True when the folder sits under the root; otherwise false.</returns>
    private static bool IsUnderFolder(string root, string folder)
    {
        var relative = Path.GetRelativePath(root, folder);

        return !string.Equals(relative, "..", StringComparison.Ordinal)
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }

    /// <summary>Whether one folder name reads as a dotted C# namespace name.</summary>
    /// <param name="name">The folder name to test.</param>
    /// <returns>True when every dotted segment opens with a letter or underscore and holds only letters, digits and underscores; otherwise false.</returns>
    private static bool IsNamespaceName(string name)
    {
        if (name.Length == 0)
        {
            return false;
        }

        foreach (var segment in name.Split('.'))
        {
            if (segment.Length == 0 || !(char.IsLetter(segment[0]) || segment[0] == '_'))
            {
                return false;
            }

            if (segment.Any(character => !(char.IsLetterOrDigit(character) || character == '_')))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The withheld YAML proof files under the withheld folder, skipping build output and dependency folders.</summary>
    /// <param name="withheld">The withheld folder holding the held-back proof cases.</param>
    /// <returns>Each withheld YAML file path.</returns>
    private static IEnumerable<string> WithheldFiles(string withheld)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
        };

        foreach (var file in Directory.EnumerateFiles(withheld, "*", options))
        {
            var relative = Path.GetRelativePath(withheld, file);
            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);

            if (segments.Any(segment => segment is "bin" or "obj" or "node_modules"))
            {
                continue;
            }

            if (string.Equals(Path.GetExtension(file), ".yaml", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetExtension(file), ".yml", StringComparison.OrdinalIgnoreCase))
            {
                yield return file;
            }
        }
    }

    /// <summary>The path of one withheld file relative to the withheld folder, with forward slashes.</summary>
    /// <param name="withheld">The withheld folder.</param>
    /// <param name="file">The withheld file path.</param>
    /// <returns>The relative file path.</returns>
    private static string RelativeOf(string withheld, string file) =>
        Path.GetRelativePath(withheld, file).Replace('\\', '/');
}
#pragma warning restore SA1402
