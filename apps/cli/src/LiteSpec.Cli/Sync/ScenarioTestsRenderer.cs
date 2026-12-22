using System.Globalization;
using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the executable scenario tests the scenario records declare: one
///     continuous partial xUnit test class per scenario, driven by the declared
///     HTTP probe with its expected status, refusal and fields, by the typed
///     examples table as theory rows, and by a competing command race that runs
///     both commands against one cloned store and reads one winner, the exact
///     concurrency refusal and the shared final state. Every test method calls a
///     generated scenario runner in the same class, and the hand-written
///     companion partial class supplies only thin <c>partial void</c> arrange
///     hooks that create the run against the cloned store, so the assertions
///     stay record-derived and a wrong ending fails the test. Every generated
///     assertion uses AwesomeAssertions inside an <c>AssertionScope</c>. No
///     declaration-only <c>partial Task</c> method is ever emitted. The sync plan
///     writes one file per scenario class into the <c>{Product}.IntegrationTests</c>
///     module Scenarios folder, plus the clonable store interface in its own file
///     beside them when a race scenario needs it, and each outcome, field, step,
///     request, row and race type the class uses in its own file beside it.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScenarioTestsRenderer
{
    /// <summary>One scenario the generated test classes cover, with everything the records state about it.</summary>
    /// <param name="ScenarioId">The scenario record identifier.</param>
    /// <param name="UseCaseId">The use-case record identifier the scenario drives, or an empty string when it names none.</param>
    /// <param name="Title">The scenario title.</param>
    /// <param name="Given">The scenario given text, or an empty string when it states none.</param>
    /// <param name="When">The scenario when text, or an empty string when it states none.</param>
    /// <param name="Then">The scenario then text, or an empty string when it states none.</param>
    /// <param name="Probe">The declared HTTP probe, or null when the scenario states none.</param>
    /// <param name="Examples">The typed examples table rows in declaration order; empty when it states none.</param>
    /// <param name="CompetesWithId">The competing command use-case identifier of a race scenario, or an empty string.</param>
    /// <param name="ExpectedRefusal">The exact refusal code the scenario states, or an empty string when it states none.</param>
    /// <param name="ExpectedConcurrencyRefusal">The exact concurrency refusal code from the use case conflicts or scenario result, or an empty string when none is stated.</param>
    /// <param name="ExpectedFinalState">The expected persisted final state after a concurrency race, or an empty string when none is stated.</param>
    public sealed record ScenarioTestSpec(
        string ScenarioId,
        string UseCaseId,
        string Title,
        string Given,
        string When,
        string Then,
        ProbeExpectation? Probe,
        IReadOnlyList<JsonElement> Examples,
        string CompetesWithId,
        string ExpectedRefusal,
        string ExpectedConcurrencyRefusal = "",
        string ExpectedFinalState = "");

    /// <summary>One generated scenario tests file: its file name in the Scenarios folder and its full text.</summary>
    /// <param name="FileName">The generated file name, such as BorrowCopyCopyUnavailableScenarioTests.generated.cs or IClonableScenarioStore.generated.cs.</param>
    /// <param name="Content">The full generated file text with LF line endings.</param>
    public sealed record GeneratedFile(string FileName, string Content);

    /// <summary>The HTTP probe one scenario declares: its caller, request line, optional body, expected ending and optional multi-step sequence.</summary>
    /// <param name="Method">The probe HTTP method in upper case.</param>
    /// <param name="Path">The probe request path template.</param>
    /// <param name="ExpectedStatus">The expected HTTP status, or null when the probe states none.</param>
    /// <param name="ExpectedRefusal">The expected refusal code, or null when the probe states none.</param>
    /// <param name="Fields">The expected response fields in declaration order.</param>
    /// <param name="As">The cast person identifier that calls the probe, or null when anonymous.</param>
    /// <param name="BodyJson">The compact JSON request body, or null when the probe sends no body.</param>
    /// <param name="Steps">The ordered steps of a multi-step probe, or null for a single request/expect probe.</param>
    public sealed record ProbeExpectation(
        string Method,
        string Path,
        int? ExpectedStatus,
        string? ExpectedRefusal,
        IReadOnlyList<ProbeFieldExpectation> Fields,
        string? As = null,
        string? BodyJson = null,
        IReadOnlyList<ProbeStepExpectation>? Steps = null);

    /// <summary>One step of a multi-step HTTP probe: its caller, request, expected response and saved response values.</summary>
    /// <param name="As">The cast person identifier for this step (inheriting probe.as), or null when anonymous.</param>
    /// <param name="Method">The HTTP method in upper case.</param>
    /// <param name="Path">The request path template.</param>
    /// <param name="BodyJson">The compact JSON request body, or null when the step sends no body.</param>
    /// <param name="ExpectedStatus">The expected HTTP status, or null when none is stated.</param>
    /// <param name="ExpectedRefusal">The expected refusal code, or null when none is stated.</param>
    /// <param name="Fields">The expected response fields in declaration order.</param>
    /// <param name="Save">Values captured from the response body by placeholder name and JSON pointer.</param>
    public sealed record ProbeStepExpectation(
        string? As,
        string Method,
        string Path,
        string? BodyJson,
        int? ExpectedStatus,
        string? ExpectedRefusal,
        IReadOnlyList<ProbeFieldExpectation> Fields,
        IReadOnlyDictionary<string, string> Save);

    /// <summary>One response field a probe expects: its path, optional exact text and whether the field must be present or absent.</summary>
    /// <param name="Path">The JSON path of the field, such as /state.</param>
    /// <param name="EqualsValue">The exact expected text, or null when only presence or absence is checked.</param>
    /// <param name="Present">True when the field must exist, false when it must be absent.</param>
    public sealed record ProbeFieldExpectation(string Path, string? EqualsValue, bool Present);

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
    ///     Renders the executable scenario tests as one generated file per scenario
    ///     that declares a probe, an examples table or a competing command, in scenario
    ///     identifier order: a file named after its partial xUnit test class holding
    ///     that one class with its scenario and use-case identifiers, the probe request
    ///     line with its expected status, refusal and fields, and the competing command
    ///     of a race, preceded by one standalone file per record the class uses. When
    ///     any scenario declares a race, the render opens with the clonable scenario
    ///     store interface in its own file beside the scenario files. A scenario that
    ///     declares none of the three renders no file.
    /// </summary>
    /// <param name="namespace">The C# namespace of the synced test classes.</param>
    /// <param name="scenarios">The scenarios that declare a probe, examples or a race, in any order.</param>
    /// <returns>The generated files: the clonable store file first when a race needs it, then per scenario in identifier order its record files followed by its test class file.</returns>
    public static IReadOnlyList<GeneratedFile> RenderDotnetFiles(string @namespace, IReadOnlyList<ScenarioTestSpec> scenarios)
    {
        var planned = scenarios
            .Where(scenario => scenario.Probe is not null || scenario.Examples.Count > 0 || scenario.CompetesWithId.Length > 0)
            .OrderBy(scenario => scenario.ScenarioId, StringComparer.Ordinal)
            .ToList();

        var files = new List<GeneratedFile>();

        if (planned.Any(scenario => scenario.CompetesWithId.Length > 0))
        {
            files.Add(ClonableStoreFile(@namespace));
        }

        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var scenario in planned)
        {
            var stem = SyncNaming.UniqueName(StemOf(scenario.ScenarioId), taken);
            var className = stem + "ScenarioTests";
            files.AddRange(RecordFiles(@namespace, scenario, stem));
            files.Add(new GeneratedFile($"{className}.generated.cs", FileText(@namespace, scenario, className, stem)));
        }

        return files;
    }

    /// <summary>Assembles the text of one generated scenario tests file: the sync header, the generated mark, the nullable context, the usings its class needs, the namespace and the one scenario test class.</summary>
    /// <param name="namespace">The C# namespace of the synced test class.</param>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <param name="className">The unique class name of the scenario tests class.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <returns>The full generated file text with LF line endings and exactly one trailing newline.</returns>
    private static string FileText(string @namespace, ScenarioTestSpec scenario, string className, string stem)
    {
        var classLines = ClassLines(scenario, className, stem);
        var usings = SyncNaming.TrimUsings(
            ["System", "System.Collections.Generic", "System.Threading.Tasks", "Xunit", "AwesomeAssertions", "AwesomeAssertions.Execution"],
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

    /// <summary>The clonable scenario store file: the seeded store interface a race scenario clones, in its own generated file beside the scenario test files.</summary>
    /// <param name="namespace">The C# namespace of the synced test classes.</param>
    /// <returns>The generated clonable store file with LF line endings and exactly one trailing newline.</returns>
    private static GeneratedFile ClonableStoreFile(string @namespace)
    {
        var body = new List<string>
        {
            "/// <summary>A seeded test store that clones itself into an isolated instance for a concurrency race.</summary>",
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "public interface IClonableScenarioStore",
            "{",
            "    /// <summary>Creates an isolated clone of the seeded store so competing commands race against one shared starting state.</summary>",
            "    /// <returns>The cloned store instance.</returns>",
            "    Task<IClonableScenarioStore> CloneAsync();",
            "",
            "    /// <summary>Runs one named command use case against this cloned store in an isolated invocation and returns whether it succeeded and any refusal code.</summary>",
            "    /// <param name=\"useCaseId\">The use-case record identifier of the command to run.</param>",
            "    /// <returns>Whether the command won and its refusal code when it lost.</returns>",
            "    Task<(bool Succeeded, string? Refusal)> InvokeCommandAsync(string useCaseId);",
            "",
            "    /// <summary>Reads the persisted final state from this cloned store after the race settles.</summary>",
            "    /// <returns>The persisted final state text.</returns>",
            "    Task<string> ReadFinalStateAsync();",
            "}",
        };
        var usings = SyncNaming.TrimUsings(["System.Threading.Tasks"], string.Join('\n', body), @namespace);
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

        return new GeneratedFile("IClonableScenarioStore.generated.cs", SyncNaming.JoinLines(lines));
    }

    /// <summary>The standalone type files one scenario test class uses: its probe outcome, expected field, probe step or request, example row and race outcome classes, each only when the scenario uses it.</summary>
    /// <param name="namespace">The C# namespace of the synced test classes.</param>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <returns>The type files in declaration order, before the scenario test class file.</returns>
    private static List<GeneratedFile> RecordFiles(string @namespace, ScenarioTestSpec scenario, string stem)
    {
        var files = new List<GeneratedFile>();
        var id = SyncNaming.EscapeXml(scenario.ScenarioId);

        if (scenario.Probe is { } declaredProbe)
        {
            files.Add(RecordFile(
                @namespace,
                $"{stem}ProbeOutcome",
                ["System.Collections.Generic"],
                [.. SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
                    "public",
                    $"{stem}ProbeOutcome",
                    "The outcome one probe run returns: its status, its refusal code and its response fields as text.",
                    [$"/// <proves>{id}#http</proves>"],
                    [
                        new("Status", "status", "int", "The HTTP status the probe run received."),
                        new("Refusal", "refusal", "string?", "The refusal code the probe run received, or null on success."),
                        new("Fields", "fields", "IReadOnlyDictionary<string, string>", "The response fields the probe run received, by JSON path, as text."),
                    ]))]));

            var hasAnyFields = declaredProbe.Fields.Count > 0
                || (declaredProbe.Steps is { Count: > 0 } declaredSteps && declaredSteps.Any(step => step.Fields.Count > 0));

            if (hasAnyFields)
            {
                files.Add(RecordFile(
                    @namespace,
                    $"{stem}ExpectedField",
                    [],
                    [.. SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
                        "public",
                        $"{stem}ExpectedField",
                        "One response field the probe expects, by JSON path.",
                        [$"/// <proves>{id}#http</proves>"],
                        [
                            new("Path", "path", "string", "The JSON path of the field."),
                            new("EqualsValue", "equalsValue", "string?", "The exact expected text, or null when only presence or absence is checked."),
                            new("Present", "present", "bool", "True when the field must exist, false when it must be absent."),
                        ]))]));
            }

            if (declaredProbe.Steps is { Count: > 0 })
            {
                var fieldType = hasAnyFields ? $"{stem}ExpectedField" : "object";
                files.Add(RecordFile(
                    @namespace,
                    $"{stem}ProbeStep",
                    ["System.Collections.Generic"],
                    [.. SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
                        "public",
                        $"{stem}ProbeStep",
                        "One step of a multi-step probe, with its caller, request, expected ending and saved pointers.",
                        [$"/// <proves>{id}#http</proves>"],
                        [
                            new("Index", "index", "int", "The one-based step index."),
                            new("Actor", "actor", "string?", "The cast person identifier for this step, or null when anonymous."),
                            new("Method", "method", "string", "The HTTP method in upper case."),
                            new("Path", "path", "string", "The request path template."),
                            new("BodyJson", "bodyJson", "string?", "The compact JSON request body, or null when omitted."),
                            new("ExpectedStatus", "expectedStatus", "int?", "The expected HTTP status, or null when omitted."),
                            new("ExpectedRefusal", "expectedRefusal", "string?", "The expected refusal code, or null when omitted."),
                            new("ExpectedFields", "expectedFields", $"IReadOnlyList<{fieldType}>", "The expected response fields in declaration order."),
                            new("Save", "save", "IReadOnlyDictionary<string, string>", "Placeholder names mapped to response JSON pointers to capture."),
                        ]))]));
            }
            else
            {
                files.Add(RecordFile(
                    @namespace,
                    $"{stem}ProbeRequest",
                    [],
                    [.. SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
                        "public",
                        $"{stem}ProbeRequest",
                        "The declared probe request passed to the companion runner: actor, method, path and optional JSON body.",
                        [$"/// <proves>{id}#http</proves>"],
                        [
                            new("Actor", "actor", "string?", "The cast person identifier calling the probe, or null when anonymous."),
                            new("Method", "method", "string", "The HTTP method in upper case."),
                            new("Path", "path", "string", "The request path template."),
                            new("BodyJson", "bodyJson", "string?", "The compact JSON request body, or null when omitted."),
                        ]))]));
            }
        }

        if (scenario.Examples.Count > 0)
        {
            var columns = ColumnsOf(scenario.Examples);
            var properties = columns
                .Select(column => new SyncNaming.DataClassProperty(
                    column.PropertyName,
                    ParameterNameOf(column.PropertyName),
                    TypeOf(column),
                    $"The {column.Name} column of scenario {scenario.ScenarioId}."))
                .ToList();
            var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
                "public",
                $"{stem}ExampleRow",
                $"One example row of scenario {scenario.ScenarioId}.",
                [$"/// <proves>{id}#domain</proves>"],
                properties));
            files.Add(RecordFile(@namespace, $"{stem}ExampleRow", ["System"], classLines));
        }

        if (scenario.CompetesWithId.Length > 0)
        {
            files.Add(RecordFile(
                @namespace,
                $"{stem}RaceOutcome",
                [],
                [.. SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
                    "public",
                    $"{stem}RaceOutcome",
                    "One competing command result of the race: whether it won, its refusal code and the final state it observed.",
                    [$"/// <proves>{id}#integration</proves>"],
                    [
                        new("Succeeded", "succeeded", "bool", "Whether the command won the race."),
                        new("Refusal", "refusal", "string?", "The exact refusal code the losing command answered, or null when it won."),
                        new("FinalState", "finalState", "string", "The final persisted state read after the race."),
                    ]))]));
        }

        return files;
    }

    /// <summary>Assembles one standalone type file: the unified sync header, the trimmed usings the type needs, the namespace and the one top-level type.</summary>
    /// <param name="namespace">The C# namespace of the synced type.</param>
    /// <param name="typeName">The type name, matching the file stem.</param>
    /// <param name="candidates">The candidate using namespaces the type may need.</param>
    /// <param name="classLines">The doc comment and declaration lines of the type.</param>
    /// <returns>The generated type file with LF line endings and exactly one trailing newline.</returns>
    private static GeneratedFile RecordFile(string @namespace, string typeName, string[] candidates, IReadOnlyList<string> classLines)
    {
        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), @namespace);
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

        return new GeneratedFile($"{typeName}.generated.cs", SyncNaming.JoinLines(lines));
    }

    /// <summary>The lines of one generated scenario test class.</summary>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <param name="className">The unique class name of the scenario tests class, already claimed by the caller.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <returns>The class lines without a trailing blank line.</returns>
    private static List<string> ClassLines(ScenarioTestSpec scenario, string className, string stem)
    {
        var id = SyncNaming.EscapeXml(scenario.ScenarioId);
        var reason = ReasonOf(scenario);
        var lines = new List<string>();
        lines.Add($"/// <summary>Proves scenario <c>{id}</c>{(scenario.Title.Length > 0 ? ": " + SyncNaming.EscapeXml(scenario.Title) : "")}.</summary>");

        foreach (var plane in PlanesOf(scenario))
        {
            lines.Add($"/// <proves>{id}#{plane}</proves>");
        }

        lines.AddRange(
        [
            $"/// <remarks>{SyncNaming.EscapeXml(reason)} The hand-written companion partial class supplies only thin arrange hooks that create each run against the cloned store; every expected value below comes from the record.</remarks>",
            $"public sealed partial class {className}",
            "{",
        ]);

        lines.Add("    /// <summary>The scenario record this class proves.</summary>");
        lines.Add($"    public const string ScenarioId = \"{SyncNaming.EscapeLiteral(scenario.ScenarioId)}\";");

        if (scenario.UseCaseId.Length > 0)
        {
            lines.Add("");
            lines.Add("    /// <summary>The use case the scenario drives.</summary>");
            lines.Add($"    public const string UseCaseId = \"{SyncNaming.EscapeLiteral(scenario.UseCaseId)}\";");
        }

        if (scenario.CompetesWithId.Length > 0)
        {
            lines.Add("");
            lines.Add("    /// <summary>The competing command the race runs at the same moment against the same cloned store.</summary>");
            lines.Add($"    public const string CompetesWithId = \"{SyncNaming.EscapeLiteral(scenario.CompetesWithId)}\";");
        }

        if (scenario.ExpectedRefusal.Length > 0)
        {
            lines.Add("");
            lines.Add("    /// <summary>The exact refusal code the scenario states for the refused ending.</summary>");
            lines.Add($"    public const string ExpectedRefusal = \"{SyncNaming.EscapeLiteral(scenario.ExpectedRefusal)}\";");
        }

        if (scenario.CompetesWithId.Length > 0
            && scenario.ExpectedConcurrencyRefusal.Length > 0
            && !string.Equals(scenario.ExpectedConcurrencyRefusal, scenario.ExpectedRefusal, StringComparison.Ordinal))
        {
            lines.Add("");
            lines.Add("    /// <summary>The exact concurrency refusal code declared on the command conflicts or scenario result.</summary>");
            lines.Add($"    public const string ExpectedConcurrencyRefusal = \"{SyncNaming.EscapeLiteral(scenario.ExpectedConcurrencyRefusal)}\";");
        }

        if (scenario.CompetesWithId.Length > 0 && scenario.ExpectedFinalState.Length > 0)
        {
            lines.Add("");
            lines.Add("    /// <summary>The expected persisted final state declared for the concurrency race.</summary>");
            lines.Add($"    public const string ExpectedFinalState = \"{SyncNaming.EscapeLiteral(scenario.ExpectedFinalState)}\";");
        }

        lines.AddRange(ProbeConstantLines(scenario, stem));
        lines.AddRange(ProbeTestLines(scenario, stem));
        lines.AddRange(ExampleTestLines(scenario, stem));
        lines.AddRange(RaceTestLines(scenario, stem));
        lines.Add("}");

        return lines;
    }

    /// <summary>The probe request constants and expected fields of one class, or none when it declares no probe.</summary>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <returns>The constant lines, each preceded by a blank line.</returns>
    private static List<string> ProbeConstantLines(ScenarioTestSpec scenario, string stem)
    {
        var lines = new List<string>();

        if (scenario.Probe is not { } probe)
        {
            return lines;
        }

        lines.Add("");
        lines.Add("    /// <summary>The cast person identifier that calls the declared probe, or null when anonymous.</summary>");
        lines.Add(probe.As is { Length: > 0 } actor
            ? $"    public const string ExpectedActor = \"{SyncNaming.EscapeLiteral(actor)}\";"
            : "    public const string? ExpectedActor = null;");
        lines.Add("");
        lines.Add("    /// <summary>The HTTP method of the declared probe request.</summary>");
        lines.Add($"    public const string ProbeMethod = \"{SyncNaming.EscapeLiteral(probe.Method)}\";");
        lines.Add("");
        lines.Add("    /// <summary>The path template of the declared probe request.</summary>");
        lines.Add($"    public const string ProbePath = \"{SyncNaming.EscapeLiteral(probe.Path)}\";");
        lines.Add("");
        lines.Add("    /// <summary>The compact JSON request body of the declared probe request, or null when omitted.</summary>");
        lines.Add(probe.BodyJson is { Length: > 0 } bodyJson
            ? $"    public const string RequestBodyJson = \"{SyncNaming.EscapeLiteral(bodyJson)}\";"
            : "    public const string? RequestBodyJson = null;");

        if (probe.ExpectedStatus is { } status)
        {
            lines.Add("");
            lines.Add("    /// <summary>The HTTP status the probe expects.</summary>");
            lines.Add($"    public const int ExpectedStatus = {status.ToString(CultureInfo.InvariantCulture)};");
        }

        if (probe.ExpectedRefusal is { Length: > 0 } probeRefusal
            && !string.Equals(probeRefusal, scenario.ExpectedRefusal, StringComparison.Ordinal))
        {
            lines.Add("");
            lines.Add("    /// <summary>The exact refusal code the probe expects.</summary>");
            lines.Add($"    public const string ProbeExpectedRefusal = \"{SyncNaming.EscapeLiteral(probeRefusal)}\";");
        }

        if (probe.Fields.Count > 0)
        {
            lines.Add("");
            lines.Add("    /// <summary>The response fields the probe expects, in declaration order.</summary>");
            lines.Add($"    public static readonly IReadOnlyList<{stem}ExpectedField> ExpectedFields =");
            lines.Add("    [");

            foreach (var field in probe.Fields)
            {
                var equals = field.EqualsValue is null ? "null" : $"\"{SyncNaming.EscapeLiteral(field.EqualsValue)}\"";
                var present = field.Present ? "true" : "false";
                lines.Add($"        new {stem}ExpectedField(\"{SyncNaming.EscapeLiteral(field.Path)}\", {equals}, {present}),");
            }

            lines.Add("    ];");
        }

        if (probe.Steps is { Count: > 0 } steps)
        {
            var hasAnyFields = probe.Fields.Count > 0 || steps.Any(step => step.Fields.Count > 0);
            var fieldType = hasAnyFields ? $"{stem}ExpectedField" : "object";

            lines.Add("");
            lines.Add("    /// <summary>The ordered steps of the multi-step probe.</summary>");
            lines.Add($"    public static readonly IReadOnlyList<{stem}ProbeStep> ProbeSteps =");
            lines.Add("    [");

            for (var index = 0; index < steps.Count; index++)
            {
                var step = steps[index];
                var stepActor = step.As is { Length: > 0 } a ? $"\"{SyncNaming.EscapeLiteral(a)}\"" : "null";
                var stepBody = step.BodyJson is { Length: > 0 } b ? $"\"{SyncNaming.EscapeLiteral(b)}\"" : "null";
                var stepStatus = step.ExpectedStatus?.ToString(CultureInfo.InvariantCulture) ?? "null";
                var stepRefusal = step.ExpectedRefusal is { Length: > 0 } r ? $"\"{SyncNaming.EscapeLiteral(r)}\"" : "null";
                var stepFields = step.Fields.Count == 0
                    ? $"System.Array.Empty<{fieldType}>()"
                    : "[" + string.Join(", ", step.Fields.Select(field =>
                    {
                        var equals = field.EqualsValue is null ? "null" : $"\"{SyncNaming.EscapeLiteral(field.EqualsValue)}\"";
                        var present = field.Present ? "true" : "false";
                        return $"new {stem}ExpectedField(\"{SyncNaming.EscapeLiteral(field.Path)}\", {equals}, {present})";
                    })) + "]";
                var stepSave = step.Save.Count == 0
                    ? "new Dictionary<string, string>(StringComparer.Ordinal)"
                    : "new Dictionary<string, string>(StringComparer.Ordinal) { "
                      + string.Join(", ", step.Save
                          .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                          .Select(entry => $"[\"{SyncNaming.EscapeLiteral(entry.Key)}\"] = \"{SyncNaming.EscapeLiteral(entry.Value)}\""))
                      + " }";

                lines.Add($"        new {stem}ProbeStep({(index + 1).ToString(CultureInfo.InvariantCulture)}, {stepActor}, \"{SyncNaming.EscapeLiteral(step.Method)}\", \"{SyncNaming.EscapeLiteral(step.Path)}\", {stepBody}, {stepStatus}, {stepRefusal}, {stepFields}, {stepSave}),");
            }

            lines.Add("    ];");
        }
        else
        {
            lines.Add("");
            lines.Add("    /// <summary>The declared request passed to the companion probe runner.</summary>");
            lines.Add($"    public static readonly {stem}ProbeRequest DeclaredRequest = new(ExpectedActor, ProbeMethod, ProbePath, RequestBodyJson);");
        }

        return lines;
    }

    /// <summary>The probe test of one class: it drives the companion run and asserts every declared expectation.</summary>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <returns>The test lines, or none when it declares no probe.</returns>
    private static List<string> ProbeTestLines(ScenarioTestSpec scenario, string stem)
    {
        var lines = new List<string>();

        if (scenario.Probe is not { } probe)
        {
            return lines;
        }

        if (probe.Steps is { Count: > 0 })
        {
            var id = SyncNaming.EscapeXml(scenario.ScenarioId);
            lines.Add("");
            lines.Add("    /// <summary>Drives every step of the declared probe in order against the cloned store and asserts each step status, refusal, fields and saved pointers.</summary>");
            lines.Add($"    /// <proves>{id}#http</proves>");
            lines.Add("    [Fact]");
            lines.Add("    public async Task ProbeHoldsAsync()");
            lines.Add("    {");

            if (probe.Steps!.Any(step => step.ExpectedStatus is not null
                || step.ExpectedRefusal is { Length: > 0 }
                || step.Fields.Count > 0
                || step.Save.Count > 0)
                || probe.Fields.Count > 0
                || scenario.ExpectedRefusal.Length > 0)
            {
                lines.Add("        using var scope = new AssertionScope();");
            }

            lines.Add("        var saved = new Dictionary<string, string>(StringComparer.Ordinal);");
            lines.Add("");
            lines.Add("        foreach (var step in ProbeSteps)");
            lines.Add("        {");
            lines.Add("            var outcome = await ExecuteProbeStepAsync(step, saved).ConfigureAwait(false);");
            lines.Add("");
            lines.Add("            if (step.ExpectedStatus is { } expectedStatus)");
            lines.Add("            {");
            lines.Add("                outcome.Status.Should().Be(expectedStatus);");
            lines.Add("            }");
            lines.Add("");
            lines.Add("            if (step.ExpectedRefusal is { Length: > 0 } expectedRefusal)");
            lines.Add("            {");
            lines.Add("                outcome.Refusal.Should().Be(expectedRefusal);");
            lines.Add("            }");

            if (scenario.ExpectedRefusal.Length > 0)
            {
                lines.Add("            else if (step.Index == ProbeSteps.Count)");
                lines.Add("            {");
                lines.Add("                outcome.Refusal.Should().Be(ExpectedRefusal);");
                lines.Add("            }");
            }

            if (probe.Fields.Count > 0 || probe.Steps.Any(step => step.Fields.Count > 0))
            {
                lines.Add("");
                lines.Add("            foreach (var field in step.ExpectedFields)");
                lines.Add("            {");
                lines.Add("                var hasField = outcome.Fields.TryGetValue(field.Path, out var actual);");
                lines.Add("");
                lines.Add("                if (!field.Present)");
                lines.Add("                {");
                lines.Add("                    hasField.Should().BeFalse($\"The probe step {step.Index} result omits field '{field.Path}'.\");");
                lines.Add("                    continue;");
                lines.Add("                }");
                lines.Add("");
                lines.Add("                hasField.Should().BeTrue($\"The probe step {step.Index} result carries field '{field.Path}'.\");");
                lines.Add("");
                lines.Add("                if (field.EqualsValue is not null)");
                lines.Add("                {");
                lines.Add("                    actual.Should().Be(field.EqualsValue);");
                lines.Add("                }");
                lines.Add("            }");
            }

            lines.Add("");
            lines.Add("            foreach (var entry in step.Save)");
            lines.Add("            {");
            lines.Add("                (outcome.Fields.TryGetValue(entry.Value, out var savedValue)).Should().BeTrue($\"The probe step {step.Index} result saves '{entry.Key}' from '{entry.Value}'.\");");
            lines.Add("                saved[entry.Key] = savedValue!;");
            lines.Add("            }");
            lines.Add("        }");
            lines.Add("    }");
            lines.Add("");
            lines.Add("    /// <summary>Runs one declared probe step through the generated runner: the companion arranges the step run, and the runner guards that an arrangement exists.</summary>");
            lines.Add("    /// <param name=\"step\">The probe step to execute.</param>");
            lines.Add("    /// <param name=\"saved\">Values saved by earlier probe steps.</param>");
            lines.Add("    /// <returns>The outcome returned by the product for this step.</returns>");
            lines.Add("    /// <exception cref=\"InvalidOperationException\">The companion arranged no probe step run.</exception>");
            lines.Add($"    public async Task<{stem}ProbeOutcome> ExecuteProbeStepAsync({stem}ProbeStep step, IReadOnlyDictionary<string, string> saved)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(step);");
            lines.Add("        ArgumentNullException.ThrowIfNull(saved);");
            lines.Add("");
            lines.Add($"        Task<{stem}ProbeOutcome>? invocation = null;");
            lines.Add("        ArrangeProbeStep(step, saved, ref invocation);");
            lines.Add("");
            lines.Add("        if (invocation is null)");
            lines.Add("        {");
            lines.Add("            throw new InvalidOperationException(\"The hand-written companion partial class arranges no probe step run; implement ArrangeProbeStep to run the declared probe step against the cloned store.\");");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return await invocation.ConfigureAwait(false);");
            lines.Add("    }");
            lines.Add("");
            lines.Add("    /// <summary>Arranges one declared probe step with the accumulated saved values against the cloned store; the hand-written companion implements it and supplies the step invocation.</summary>");
            lines.Add("    /// <param name=\"step\">The probe step to execute.</param>");
            lines.Add("    /// <param name=\"saved\">Values saved by earlier probe steps.</param>");
            lines.Add("    /// <param name=\"invocation\">The probe step invocation the companion supplies.</param>");
            lines.Add($"    partial void ArrangeProbeStep({stem}ProbeStep step, IReadOnlyDictionary<string, string> saved, ref Task<{stem}ProbeOutcome>? invocation);");

            return lines;
        }

        lines.Add("");
        lines.Add("    /// <summary>Drives the declared probe against the cloned store and asserts its status, refusal and fields.</summary>");
        lines.Add($"    /// <proves>{SyncNaming.EscapeXml(scenario.ScenarioId)}#http</proves>");
        lines.Add("    [Fact]");
        lines.Add("    public async Task ProbeHoldsAsync()");
        lines.Add("    {");
        lines.Add("        var outcome = await ExecuteProbeAsync(DeclaredRequest).ConfigureAwait(false);");

        if (probe.ExpectedStatus is not null
            || probe.ExpectedRefusal is { Length: > 0 }
            || scenario.ExpectedRefusal.Length > 0
            || probe.Fields.Count > 0)
        {
            lines.Add("        using var scope = new AssertionScope();");
        }

        if (probe.ExpectedStatus is not null)
        {
            lines.Add("");
            lines.Add("        outcome.Status.Should().Be(ExpectedStatus);");
        }

        if (probe.ExpectedRefusal is { Length: > 0 } probeRefusal)
        {
            var refusalConst = string.Equals(probeRefusal, scenario.ExpectedRefusal, StringComparison.Ordinal)
                ? "ExpectedRefusal"
                : "ProbeExpectedRefusal";
            lines.Add($"        outcome.Refusal.Should().Be({refusalConst});");
        }
        else if (scenario.ExpectedRefusal.Length > 0)
        {
            lines.Add("        outcome.Refusal.Should().Be(ExpectedRefusal);");
        }

        if (probe.Fields.Count > 0)
        {
            lines.Add("");
            lines.Add("        foreach (var field in ExpectedFields)");
            lines.Add("        {");
            lines.Add("            var hasField = outcome.Fields.TryGetValue(field.Path, out var actual);");
            lines.Add("");
            lines.Add("            if (!field.Present)");
            lines.Add("            {");
            lines.Add("                hasField.Should().BeFalse($\"The probe result omits field '{field.Path}'.\");");
            lines.Add("                continue;");
            lines.Add("            }");
            lines.Add("");
            lines.Add("            hasField.Should().BeTrue($\"The probe result carries field '{field.Path}'.\");");
            lines.Add("");
            lines.Add("            if (field.EqualsValue is not null)");
            lines.Add("            {");
            lines.Add("                actual.Should().Be(field.EqualsValue);");
            lines.Add("            }");
            lines.Add("        }");
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Runs the declared probe through the generated runner: the companion arranges the run, and the runner guards that an arrangement exists.</summary>");
        lines.Add("    /// <param name=\"request\">The declared probe request carrying actor, method, path and optional JSON body.</param>");
        lines.Add("    /// <returns>The outcome returned by the product.</returns>");
        lines.Add("    /// <exception cref=\"InvalidOperationException\">The companion arranged no probe run.</exception>");
        lines.Add($"    public async Task<{stem}ProbeOutcome> ExecuteProbeAsync({stem}ProbeRequest request)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(request);");
        lines.Add("");
        lines.Add($"        Task<{stem}ProbeOutcome>? invocation = null;");
        lines.Add("        ArrangeProbeRun(request, ref invocation);");
        lines.Add("");
        lines.Add("        if (invocation is null)");
        lines.Add("        {");
        lines.Add("            throw new InvalidOperationException(\"The hand-written companion partial class arranges no probe run; implement ArrangeProbeRun to run the declared probe against the cloned store.\");");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return await invocation.ConfigureAwait(false);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Arranges the declared probe request against the cloned store and returns what it received; the hand-written companion implements it and supplies the run invocation.</summary>");
        lines.Add("    /// <param name=\"request\">The declared probe request carrying actor, method, path and optional JSON body.</param>");
        lines.Add("    /// <param name=\"invocation\">The probe run invocation the companion supplies.</param>");
        lines.Add($"    partial void ArrangeProbeRun({stem}ProbeRequest request, ref Task<{stem}ProbeOutcome>? invocation);");

        return lines;
    }

    /// <summary>The examples theory of one class: the typed rows, their theory data and one case per row.</summary>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <param name="stem">The PascalCase member stem of the scenario.</param>
    /// <returns>The theory lines, or none when it declares no examples table.</returns>
    private static List<string> ExampleTestLines(ScenarioTestSpec scenario, string stem)
    {
        var lines = new List<string>();

        if (scenario.Examples.Count == 0)
        {
            return lines;
        }

        var rowName = stem + "ExampleRow";
        var columns = ColumnsOf(scenario.Examples);

        lines.Add("");
        lines.Add($"    /// <summary>Every example row of scenario <c>{SyncNaming.EscapeXml(scenario.ScenarioId)}</c>, verbatim.</summary>");
        lines.Add($"    /// <returns>Every row of the examples table, in declaration order.</returns>");
        lines.Add($"    public static IReadOnlyList<{rowName}> Examples() =>");
        lines.Add("    [");

        foreach (var row in scenario.Examples)
        {
            var arguments = string.Join(", ", columns.Select(column => LiteralOf(ValueOf(row, column.Name), column)));
            lines.Add($"        new {rowName}({arguments}),");
        }

        lines.Add("    ];");
        lines.Add("");
        lines.Add("    /// <summary>The theory data of the examples table: one case per example row.</summary>");
        lines.Add("    /// <returns>One single-row case per example row, in declaration order.</returns>");
        lines.Add("    public static IEnumerable<object[]> ExampleRowsData()");
        lines.Add("    {");
        lines.Add("        foreach (var row in Examples())");
        lines.Add("        {");
        lines.Add("            yield return new object[] { row };");
        lines.Add("        }");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Asserts one example row against the ending the row states.</summary>");
        lines.Add($"    /// <param name=\"row\">The example row under proof.</param>");
        lines.Add($"    /// <proves>{SyncNaming.EscapeXml(scenario.ScenarioId)}#domain</proves>");
        lines.Add("    [Theory]");
        lines.Add("    [MemberData(nameof(ExampleRowsData))]");
        lines.Add($"    public async Task ExampleRowHoldsAsync({rowName} row)");
        lines.Add("    {");
        lines.Add("        await ExecuteExampleAsync(row).ConfigureAwait(false);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Runs one example row through the generated runner: the companion arranges the row run, and the runner guards that an arrangement exists.</summary>");
        lines.Add($"    /// <param name=\"row\">The example row under proof.</param>");
        lines.Add("    /// <exception cref=\"InvalidOperationException\">The companion arranged no example run.</exception>");
        lines.Add($"    public async Task ExecuteExampleAsync({rowName} row)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(row);");
        lines.Add("        using var scope = new AssertionScope();");
        lines.Add("");
        lines.Add("        Task? invocation = null;");
        lines.Add("        ArrangeExample(row, ref invocation);");
        lines.Add("");
        lines.Add("        if (invocation is null)");
        lines.Add("        {");
        lines.Add("            throw new InvalidOperationException(\"The hand-written companion partial class arranges no example run; implement ArrangeExample to compute and assert the ending of the example row.\");");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        await invocation.ConfigureAwait(false);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Computes the ending of one example row and asserts it equals the row expectation; the hand-written companion implements it and supplies the run invocation.</summary>");
        lines.Add($"    /// <param name=\"row\">The example row under proof.</param>");
        lines.Add("    /// <param name=\"invocation\">The example run invocation the companion supplies.</param>");
        lines.Add($"    partial void ArrangeExample({rowName} row, ref Task? invocation);");

        return lines;
    }

    /// <summary>The race test of one class: it runs both competing commands and asserts one winner, the exact refusal and the final state.</summary>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <param name="stem">The unique PascalCase member stem of the scenario.</param>
    /// <returns>The race test lines, or none when it declares no competing command.</returns>
    private static List<string> RaceTestLines(ScenarioTestSpec scenario, string stem)
    {
        var lines = new List<string>();

        if (scenario.CompetesWithId.Length == 0)
        {
            return lines;
        }

        var refused = "refused";
        lines.Add("");
        lines.Add("    /// <summary>Runs both competing commands against one cloned store and asserts one winner, the exact concurrency refusal and the final state.</summary>");
        lines.Add($"    /// <proves>{SyncNaming.EscapeXml(scenario.ScenarioId)}#integration</proves>");
        lines.Add("    [Fact]");
        lines.Add("    public async Task RaceHasOneWinnerAsync()");
        lines.Add("    {");
        lines.Add("        var outcomes = await ExecuteRaceAsync().ConfigureAwait(false);");
        lines.Add("        using var scope = new AssertionScope();");
        lines.Add("");
        lines.Add("        outcomes.Count.Should().Be(2);");
        lines.Add("        (outcomes[0].Succeeded != outcomes[1].Succeeded).Should().BeTrue(\"Exactly one competing command wins the race.\");");
        lines.Add("");
        lines.Add($"        var {refused} = outcomes[0].Succeeded ? outcomes[1] : outcomes[0];");

        if (scenario.ExpectedConcurrencyRefusal.Length > 0
            && !string.Equals(scenario.ExpectedConcurrencyRefusal, scenario.ExpectedRefusal, StringComparison.Ordinal))
        {
            lines.Add($"        {refused}.Refusal.Should().Be(ExpectedConcurrencyRefusal);");
        }
        else if (scenario.ExpectedRefusal.Length > 0)
        {
            lines.Add($"        {refused}.Refusal.Should().Be(ExpectedRefusal);");
        }
        else
        {
            lines.Add($"        ({refused}.Refusal is {{ Length: > 0 }}).Should().BeTrue(\"The losing competing command answers with a concurrency refusal.\");");
        }

        if (scenario.ExpectedFinalState.Length > 0)
        {
            lines.Add("        outcomes[0].FinalState.Should().Be(ExpectedFinalState);");
            lines.Add("        outcomes[1].FinalState.Should().Be(ExpectedFinalState);");
        }
        else
        {
            lines.Add("        outcomes[1].FinalState.Should().Be(outcomes[0].FinalState);");
        }

        var primaryCommandExpr = scenario.UseCaseId.Length > 0 ? "UseCaseId" : "\"\"";

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Runs the race through the generated runner: the companion arranges the seeded store, and the runner guards that an arrangement exists.</summary>");
        lines.Add("    /// <returns>The two competing command results, the scenario command first.</returns>");
        lines.Add("    /// <exception cref=\"InvalidOperationException\">The companion arranged no seeded store.</exception>");
        lines.Add($"    public async Task<IReadOnlyList<{stem}RaceOutcome>> ExecuteRaceAsync()");
        lines.Add("    {");
        lines.Add("        IClonableScenarioStore? store = null;");
        lines.Add("        ArrangeRaceStore(ref store);");
        lines.Add("");
        lines.Add("        if (store is null)");
        lines.Add("        {");
        lines.Add("            throw new InvalidOperationException(\"The hand-written companion partial class arranges no seeded store; implement ArrangeRaceStore to supply the store the race clones.\");");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return await RunRaceOnClonedStoreAsync(store).ConfigureAwait(false);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Clones the seeded store, runs both competing commands in isolated invocations, and reads the final state.</summary>");
        lines.Add("    /// <param name=\"store\">The seeded store to clone for the race.</param>");
        lines.Add("    /// <returns>The two competing command results, the scenario command first.</returns>");
        lines.Add($"    public static async Task<IReadOnlyList<{stem}RaceOutcome>> RunRaceOnClonedStoreAsync(IClonableScenarioStore store)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(store);");
        lines.Add("");
        lines.Add("        var cloned = await store.CloneAsync().ConfigureAwait(false);");
        lines.Add($"        var primaryTask = cloned.InvokeCommandAsync({primaryCommandExpr});");
        lines.Add("        var competitorTask = cloned.InvokeCommandAsync(CompetesWithId);");
        lines.Add("        var results = await Task.WhenAll(primaryTask, competitorTask).ConfigureAwait(false);");
        lines.Add("        var finalState = await cloned.ReadFinalStateAsync().ConfigureAwait(false);");
        lines.Add("        return");
        lines.Add("        [");
        lines.Add($"            new {stem}RaceOutcome(results[0].Succeeded, results[0].Refusal, finalState),");
        lines.Add($"            new {stem}RaceOutcome(results[1].Succeeded, results[1].Refusal, finalState),");
        lines.Add("        ];");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Arranges the seeded store the race clones; the hand-written companion implements it and supplies the seeded store.</summary>");
        lines.Add("    /// <param name=\"store\">The seeded store to clone for the race.</param>");
        lines.Add("    partial void ArrangeRaceStore(ref IClonableScenarioStore? store);");

        return lines;
    }

    /// <summary>The doc reason of one class: its given, when and then sentences joined, or its title sentence when it states none.</summary>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <returns>The reason text without markup escaping.</returns>
    private static string ReasonOf(ScenarioTestSpec scenario)
    {
        var parts = new List<string>();

        if (scenario.Given.Length > 0)
        {
            parts.Add("Given " + scenario.Given.Trim());
        }

        if (scenario.When.Length > 0)
        {
            parts.Add("When " + scenario.When.Trim());
        }

        if (scenario.Then.Length > 0)
        {
            parts.Add("Then " + scenario.Then.Trim());
        }

        return parts.Count > 0 ? string.Join(" ", parts) : "The ending the scenario states holds.";
    }

    /// <summary>The closed proof planes one scenario class proves: http for a probe, domain for examples, integration for a race.</summary>
    /// <param name="scenario">The scenario the class proves.</param>
    /// <returns>The proof plane names in declaration order of the kinds, each once.</returns>
    private static IEnumerable<string> PlanesOf(ScenarioTestSpec scenario)
    {
        if (scenario.Probe is not null)
        {
            yield return "http";
        }

        if (scenario.Examples.Count > 0)
        {
            yield return "domain";
        }

        if (scenario.CompetesWithId.Length > 0)
        {
            yield return "integration";
        }
    }

    /// <summary>
    ///     The member stem of a scenario: its home and name segments in PascalCase, such as
    ///     BorrowCopyCopyUnavailable for scenario/borrow-copy.copy-unavailable, or Scenario
    ///     when no usable segment survives.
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

/// <summary>The scenario tests part of the sync plan: collects one generated test file per scenario, plus the clonable store file when a race scenario needs it.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated executable xUnit scenario test files, one per scenario, when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScenarioTests(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors)
    {
        var specs = model.Records
            .Where(record => record.Type == RecordTypes.Scenario
                && !record.Derived
                && record.Module is { Length: > 0 }
                && MatchesModuleFilter(record.Module!))
            .Select(record => (Module: record.Module!, Spec: SpecOf(model, record, errors)))
            .Where(entry => entry.Spec.Probe is not null || entry.Spec.Examples.Count > 0 || entry.Spec.CompetesWithId.Length > 0)
            .OrderBy(entry => entry.Module, StringComparer.Ordinal)
            .ThenBy(entry => entry.Spec.ScenarioId, StringComparer.Ordinal)
            .ToList();

        foreach (var group in specs.GroupBy(entry => entry.Module, StringComparer.Ordinal))
        {
            var module = group.Key;
            var folder = ResolveDotnetFolder(model.Config.Root, target, module);
            var testsNamespace = SyncNaming.ResolveModule(target.Namespace, module);

            foreach (var rendered in ScenarioTestsRenderer.RenderDotnetFiles(
                testsNamespace,
                [.. group.Select(entry => entry.Spec)]))
            {
                files.Add(new SyncedFile(Path.Combine(folder, rendered.FileName), rendered.Content));
            }
        }
    }

    /// <summary>The first identifier of one id list, or null when it holds none.</summary>
    /// <param name="ids">The identifier list to read.</param>
    /// <returns>The first identifier, or null.</returns>
    private static string? FirstIdOf(IReadOnlyList<string> ids) => ids.Count > 0 ? ids[0] : null;

    /// <summary>The test specification of one scenario record: its use case, probe, examples, race and stated refusal.</summary>
    /// <param name="model">The built project model holding the result and use-case records.</param>
    /// <param name="record">The scenario record.</param>
    /// <param name="errors">The target error list a race naming no use case appends to.</param>
    /// <returns>The test specification.</returns>
    private static ScenarioTestsRenderer.ScenarioTestSpec SpecOf(ProjectModel model, Record record, List<string> errors)
    {
        var probe = ProbeOf(record, errors);
        var resultRefusal = ExpectedRefusalOf(model, record);
        var refusal = probe?.ExpectedRefusal is { Length: > 0 } probeRefusal
            ? probeRefusal
            : resultRefusal ?? "";
        var useCaseId = UseCaseIdOf(record);
        var competesWith = FirstIdOf(record.Ids(RecordFields.CompetesWith)) ?? "";

        if (competesWith.Length > 0 && !model.ById.ContainsKey(competesWith))
        {
            errors.Add($"Scenario '{record.Id}' competesWith '{competesWith}' names no use case record.");
            competesWith = "";
        }

        var concurrencyRefusal = ConflictRefusalOf(model, useCaseId, competesWith) ?? resultRefusal ?? "";
        var finalState = ExpectedFinalStateOf(model, record, useCaseId);

        return new ScenarioTestsRenderer.ScenarioTestSpec(
            record.Id,
            useCaseId,
            record.Title,
            record.Field(RecordFields.Given) ?? "",
            record.Field(RecordFields.When) ?? "",
            record.Field(RecordFields.Then) ?? "",
            probe,
            record.Objects(RecordFields.Examples),
            competesWith,
            refusal,
            concurrencyRefusal,
            finalState);
    }

    /// <summary>The use-case identifier a scenario drives: its home segment under its module, or an empty string when it has no home.</summary>
    /// <param name="record">The scenario record.</param>
    /// <returns>The use-case identifier, or an empty string.</returns>
    private static string UseCaseIdOf(Record record) =>
        record.Module is { Length: > 0 } module
        && Identifiers.TrySplit(record.Id, out _, out var home, out _)
        && home is { Length: > 0 }
            ? $"use-case/{module}.{home}"
            : "";

    /// <summary>The exact refusal code the scenario result states, or null when it states none.</summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="record">The scenario record.</param>
    /// <returns>The refusal code, or null.</returns>
    private static string? ExpectedRefusalOf(ProjectModel model, Record record)
    {
        var resultId = FirstIdOf(record.Ids(RecordFields.Result));

        return resultId is not null
            && model.ById.TryGetValue(resultId, out var result)
            && RefusalCode.Of(result) is { Length: > 0 } code
                ? code
                : null;
    }

    /// <summary>The exact concurrency refusal code from the command or competing command conflicts declaration, or null when none is declared.</summary>
    /// <param name="model">The built project model holding use-case records.</param>
    /// <param name="useCaseId">The scenario's own use-case identifier.</param>
    /// <param name="competesWithId">The competing use-case identifier.</param>
    /// <returns>The wire refusal code, or null.</returns>
    private static string? ConflictRefusalOf(ProjectModel model, string useCaseId, string competesWithId)
    {
        foreach (var id in new[] { useCaseId, competesWithId })
        {
            if (id.Length == 0 || !model.ById.TryGetValue(id, out var useCase))
            {
                continue;
            }

            if (useCase.Raw.ValueKind != JsonValueKind.Object
                || !useCase.Raw.TryGetProperty(RecordFields.Conflicts, out var conflicts))
            {
                continue;
            }

            if (conflicts.ValueKind == JsonValueKind.Object
                && RefusalCode.CodeOf(TextMember(conflicts, RecordFields.Refusal)) is { Length: > 0 } objectCode)
            {
                return objectCode;
            }

            if (conflicts.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in conflicts.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.Object
                        && RefusalCode.CodeOf(TextMember(entry, RecordFields.Refusal)) is { Length: > 0 } entryCode)
                    {
                        return entryCode;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>The expected final state declared on the scenario, its result record, or its use case, or an empty string when none is stated.</summary>
    /// <param name="model">The built project model holding result and use-case records.</param>
    /// <param name="record">The scenario record.</param>
    /// <param name="useCaseId">The use-case identifier the scenario drives.</param>
    /// <returns>The expected final state text, or an empty string.</returns>
    private static string ExpectedFinalStateOf(ProjectModel model, Record record, string useCaseId)
    {
        var fromScenario = TextMember(record.Raw, "finalState") ?? TextMember(record.Raw, "expectedFinalState");

        if (fromScenario is { Length: > 0 })
        {
            return fromScenario;
        }

        var resultId = FirstIdOf(record.Ids(RecordFields.Result));

        if (resultId is not null && model.ById.TryGetValue(resultId, out var result))
        {
            var fromResult = TextMember(result.Raw, "finalState") ?? TextMember(result.Raw, "state");

            if (fromResult is { Length: > 0 })
            {
                return fromResult;
            }
        }

        if (useCaseId.Length > 0 && model.ById.TryGetValue(useCaseId, out var useCase))
        {
            var fromUseCase = TextMember(useCase.Raw, "finalState") ?? TextMember(useCase.Raw, "expectedFinalState");

            if (fromUseCase is { Length: > 0 })
            {
                return fromUseCase;
            }
        }

        return "";
    }

    /// <summary>The probe expectation of one scenario record, or null when it declares no probe object.</summary>
    /// <param name="record">The scenario record.</param>
    /// <param name="errors">The target error list a malformed probe step or field entry appends to.</param>
    /// <returns>The probe expectation, or null.</returns>
    private static ScenarioTestsRenderer.ProbeExpectation? ProbeOf(Record record, List<string> errors)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty("probe", out var probe)
            || probe.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var probeAs = TextMember(probe, "as");

        if (probe.TryGetProperty("steps", out var declaredSteps) && declaredSteps.ValueKind != JsonValueKind.Array)
        {
            errors.Add($"Scenario '{record.Id}' probe steps is malformed: steps must be an array of probe step objects.");
        }

        if (probe.TryGetProperty("steps", out var rawSteps) && rawSteps.ValueKind == JsonValueKind.Array)
        {
            var steps = new List<ScenarioTestsRenderer.ProbeStepExpectation>();
            var stepIndex = 0;

            foreach (var rawStep in rawSteps.EnumerateArray())
            {
                stepIndex++;

                if (rawStep.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"Scenario '{record.Id}' probe step {stepIndex} is malformed: each probe step must be a JSON object; the step was skipped and the probe is incomplete.");
                    continue;
                }

                var stepRequest = ObjectMember(rawStep, "request");
                var stepExpect = ObjectMember(rawStep, "expect");
                var stepAs = TextMember(rawStep, "as") ?? probeAs;
                var stepMethod = (TextMember(stepRequest, "method") ?? "GET").Trim().ToUpperInvariant();
                var stepPath = TextMember(stepRequest, "path") ?? "";
                var stepBody = BodyJsonOf(stepRequest);
                var stepStatus = IntMember(stepExpect, "status");
                var stepRefusal = TextMember(stepExpect, "refusal");
                var stepFields = FieldsOf(stepExpect, record.Id, errors, $"probe step {stepIndex}");
                var stepSave = SaveOf(rawStep);

                steps.Add(new ScenarioTestsRenderer.ProbeStepExpectation(
                    stepAs,
                    stepMethod,
                    stepPath,
                    stepBody,
                    stepStatus,
                    stepRefusal,
                    stepFields,
                    stepSave));
            }

            if (steps.Count > 0)
            {
                var final = steps[^1];

                return new ScenarioTestsRenderer.ProbeExpectation(
                    final.Method,
                    final.Path,
                    final.ExpectedStatus,
                    final.ExpectedRefusal,
                    final.Fields,
                    probeAs ?? final.As,
                    final.BodyJson,
                    steps);
            }
        }

        var request = ObjectMember(probe, "request");
        var expect = ObjectMember(probe, "expect");

        return new ScenarioTestsRenderer.ProbeExpectation(
            (TextMember(request, "method") ?? "GET").Trim().ToUpperInvariant(),
            TextMember(request, "path") ?? "",
            IntMember(expect, "status"),
            TextMember(expect, "refusal"),
            FieldsOf(expect, record.Id, errors, "probe"),
            probeAs,
            BodyJsonOf(request));
    }

    /// <summary>The probe expectation of one scenario record, without a target error list for callers that only read the expectation.</summary>
    /// <param name="record">The scenario record.</param>
    /// <returns>The probe expectation, or null.</returns>
    private static ScenarioTestsRenderer.ProbeExpectation? ProbeOf(Record record) => ProbeOf(record, []);

    /// <summary>The JSON pointer field expectations of one probe expect object, in declaration order.</summary>
    /// <param name="expect">The expect JSON object, or null.</param>
    /// <param name="scenarioId">The scenario record identifier a malformed field entry names.</param>
    /// <param name="errors">The target error list a malformed field entry appends to.</param>
    /// <param name="context">The probe context a malformed field entry names, such as the probe or one probe step.</param>
    /// <returns>The parsed field expectations.</returns>
    private static List<ScenarioTestsRenderer.ProbeFieldExpectation> FieldsOf(JsonElement? expect, string scenarioId, List<string> errors, string context)
    {
        var fields = new List<ScenarioTestsRenderer.ProbeFieldExpectation>();

        if (expect is { } expectObject
            && expectObject.TryGetProperty("fields", out var entries))
        {
            if (entries.ValueKind != JsonValueKind.Array)
            {
                errors.Add($"Scenario '{scenarioId}' {context} field entries are malformed: fields must be an array of field entry objects.");
                return fields;
            }

            var entryIndex = 0;

            foreach (var entry in entries.EnumerateArray())
            {
                entryIndex++;

                if (entry.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"Scenario '{scenarioId}' {context} field entry {entryIndex} is malformed: each field entry must be a JSON object with a path; the entry was skipped and the probe is incomplete.");
                    continue;
                }

                var path = TextMember(entry, "path") ?? "";
                var equals = entry.TryGetProperty("equals", out var value) ? ValueTextOf(value) : null;
                var hasPresent = entry.TryGetProperty("present", out var flag)
                    && flag.ValueKind is JsonValueKind.True or JsonValueKind.False;
                var present = hasPresent ? flag.ValueKind == JsonValueKind.True : equals is not null;

                if (path.Length > 0)
                {
                    fields.Add(new ScenarioTestsRenderer.ProbeFieldExpectation(path, present ? equals : null, present));
                }
                else
                {
                    errors.Add($"Scenario '{scenarioId}' {context} field entry {entryIndex} is malformed: each field entry must state a non-empty path; the entry was skipped and the probe is incomplete.");
                }
            }
        }

        return fields;
    }

    /// <summary>The compact JSON text of a probe request body, or null when omitted or null.</summary>
    /// <param name="request">The request JSON object, or null.</param>
    /// <returns>The compact JSON body string, or null.</returns>
    private static string? BodyJsonOf(JsonElement? request)
    {
        if (request is not { } found
            || found.ValueKind != JsonValueKind.Object
            || !found.TryGetProperty("body", out var rawBody)
            || rawBody.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return null;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            rawBody.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The saved placeholder map of one probe step, ordered by placeholder name.</summary>
    /// <param name="step">The step JSON object.</param>
    /// <returns>A dictionary of placeholder name to JSON pointer.</returns>
    private static SortedDictionary<string, string> SaveOf(JsonElement step)
    {
        var saved = new SortedDictionary<string, string>(StringComparer.Ordinal);

        if (step.ValueKind == JsonValueKind.Object
            && step.TryGetProperty("save", out var rawSave)
            && rawSave.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in rawSave.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String
                    && property.Value.GetString() is { Length: > 0 } pointer)
                {
                    saved[property.Name] = pointer;
                }
            }
        }

        return saved;
    }

    /// <summary>Reads one object member of a JSON object, or null when it is missing or not an object.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The member object, or null.</returns>
    private static JsonElement? ObjectMember(JsonElement? entry, string name) =>
        entry is { } found
        && found.ValueKind == JsonValueKind.Object
        && found.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value
            : null;

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextMember(JsonElement? entry, string name) =>
        entry is { } found
        && found.ValueKind == JsonValueKind.Object
        && found.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Reads one integer member of a JSON object, or null when it is missing or not an integer.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The integer value, or null.</returns>
    private static int? IntMember(JsonElement? entry, string name) =>
        entry is { } found
        && found.ValueKind == JsonValueKind.Object
        && found.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var integer)
            ? integer
            : null;

    /// <summary>The text of one JSON value: the string itself, or its compact JSON text for every other kind.</summary>
    /// <param name="value">The value to read.</param>
    /// <returns>The value text.</returns>
    private static string ValueTextOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.GetRawText();
}
#pragma warning restore SA1402
