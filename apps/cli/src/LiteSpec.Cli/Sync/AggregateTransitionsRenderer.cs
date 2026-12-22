using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the aggregate transition matrices the records declare: for every stateful
///     aggregate, the plain row lists of its allowed and disallowed transitions, the
///     declared state codes, the exact refusal code every disallowed row raises when a
///     record maps one to its trigger, and an <c>IsAllowed</c> check, so model based
///     transition tests stay locked to the aggregate record and assert the exact
///     refusal instead of catching any exception.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class AggregateTransitionsRenderer
{
    /// <summary>One transition row of a matrix: its source state code, its target state code, the trigger that moves it, and the refusal code a disallowed movement raises.</summary>
    /// <param name="From">The source state code, or the creation marker <c>-</c>.</param>
    /// <param name="To">The target state code, or empty on a disallowed row that forbids a trigger from a state.</param>
    /// <param name="MovedBy">The trigger identifier, or empty when the transition names none.</param>
    /// <param name="RefusalCode">The exact refusal code a disallowed row raises, or empty when no record maps one to the row.</param>
    public sealed record Row(string From, string To, string MovedBy, string RefusalCode = "");

    /// <summary>The transition matrix of one aggregate: its declared states and its allowed and disallowed rows.</summary>
    /// <param name="Name">The aggregate name in kebab-case, the name segment of its record identifier, such as loan.</param>
    /// <param name="States">Every declared state code in kebab-case, deduplicated in declaration order.</param>
    /// <param name="Allowed">Every declared transition, in declaration order.</param>
    /// <param name="Disallowed">Every state and trigger combination no declared transition allows, each with the refusal code its trigger's records map when exactly one code maps.</param>
    /// <param name="AggregateId">The aggregate record identifier for the transitions implements mark, or null to form it from the aggregate name.</param>
    public sealed record Matrix(
        string Name,
        IReadOnlyList<string> States,
        IReadOnlyList<Row> Allowed,
        IReadOnlyList<Row> Disallowed,
        string? AggregateId = null);

    /// <summary>
    ///     The declared state codes of an aggregate: every state name in kebab-case,
    ///     deduplicated in declaration order. A name with no usable code drops out.
    /// </summary>
    /// <param name="stateNames">The declared state names, such as Active or in-progress.</param>
    /// <returns>The state codes in declaration order, one per code.</returns>
    public static IReadOnlyList<string> StatesOf(IReadOnlyList<string> stateNames)
    {
        var states = new List<string>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var name in stateNames)
        {
            var code = Naming.Kebab(name.Trim());

            if (code.Length > 0 && taken.Add(code))
            {
                states.Add(code);
            }
        }

        return states;
    }

    /// <summary>
    ///     The allowed rows of an aggregate: every declared transition with its state codes
    ///     in kebab-case, the creation marker <c>-</c> preserved, and its trigger as
    ///     declared, empty when the transition names none. Allowed rows carry no refusal
    ///     code.
    /// </summary>
    /// <param name="transitions">The transitions the aggregate declares.</param>
    /// <returns>The allowed rows in declaration order.</returns>
    public static IReadOnlyList<Row> AllowedOf(IReadOnlyList<TransitionFact> transitions) =>
        transitions
            .Select(transition => new Row(
                CodeOf(transition.From, creation: true),
                CodeOf(transition.To, creation: false),
                transition.MovedBy.Trim()))
            .ToList();

    /// <summary>
    ///     The state code of one declared state text: the creation marker stays <c>-</c>,
    ///     and every other text becomes its kebab-case code, empty when no code survives.
    /// </summary>
    /// <param name="text">The declared state text.</param>
    /// <param name="creation">True for a transition source, where <c>-</c> marks creation.</param>
    /// <returns>The state code.</returns>
    private static string CodeOf(string text, bool creation)
    {
        var trimmed = text.Trim();

        return creation && trimmed == "-" ? "-" : Naming.Kebab(trimmed);
    }

    /// <summary>
    ///     The disallowed rows of an aggregate: the complement of its allowed transitions.
    ///     For every trigger a transition names from a real state, one row per declared
    ///     state the trigger does not leave: the row names the state and the trigger and
    ///     leaves the target empty, because the trigger is refused from that state to
    ///     every target. For every target a transition reaches without naming a trigger,
    ///     one row per declared state that does not reach it without a trigger. Creation
    ///     transitions (<c>from: "-"</c>) never contribute a trigger or a target, so an
    ///     aggregate whose transitions are creation and self transitions disallows nothing.
    ///     A named trigger row carries the refusal code the map gives its trigger, empty
    ///     when the map names none, so a test asserts the exact refusal a disallowed
    ///     movement raises.
    /// </summary>
    /// <param name="states">The declared state codes, as <see cref="StatesOf"/> returns them.</param>
    /// <param name="transitions">The transitions the aggregate declares.</param>
    /// <param name="refusalCodesByTrigger">The exact refusal code of each trigger, by trigger identifier, or null for none.</param>
    /// <returns>The disallowed rows: named trigger rows first, then unnamed target rows.</returns>
    public static IReadOnlyList<Row> DisallowedOf(
        IReadOnlyList<string> states,
        IReadOnlyList<TransitionFact> transitions,
        IReadOnlyDictionary<string, string>? refusalCodesByTrigger = null)
    {
        var allowed = AllowedOf(transitions);
        var rows = new List<Row>();

        foreach (var trigger in DistinctInOrder(
            allowed.Where(row => row.From != "-" && row.MovedBy.Length > 0).Select(row => row.MovedBy)))
        {
            foreach (var state in states)
            {
                if (!allowed.Any(row => row.From == state && row.MovedBy == trigger))
                {
                    rows.Add(new Row(state, "", trigger, RefusalCodeOf(refusalCodesByTrigger, trigger)));
                }
            }
        }

        foreach (var target in DistinctInOrder(
            allowed.Where(row => row.From != "-" && row.MovedBy.Length == 0 && row.To.Length > 0).Select(row => row.To)))
        {
            foreach (var state in states)
            {
                if (!allowed.Any(row => row.From == state && row.To == target && row.MovedBy.Length == 0))
                {
                    rows.Add(new Row(state, target, ""));
                }
            }
        }

        return rows;
    }

    /// <summary>
    ///     The transition matrix of one aggregate: its state codes, its allowed rows, and
    ///     the disallowed complement of those rows. Every row endpoint is the exact declared
    ///     state code of <paramref name="stateNames"/> its kebab form names, so rows and the
    ///     state list never drift apart. Disallowed rows carry the refusal code their trigger
    ///     maps, when the map gives one.
    /// </summary>
    /// <param name="name">The aggregate name in kebab-case, the name segment of its record identifier, such as loan.</param>
    /// <param name="stateNames">The declared state names.</param>
    /// <param name="transitions">The transitions the aggregate declares.</param>
    /// <param name="refusalCodesByTrigger">The exact refusal code of each trigger, by trigger identifier, or null for none.</param>
    /// <param name="aggregateId">The aggregate record identifier for the transitions implements mark, or null to form it from the aggregate name.</param>
    /// <returns>The matrix of the aggregate.</returns>
    public static Matrix MatrixOf(
        string name,
        IReadOnlyList<string> stateNames,
        IReadOnlyList<TransitionFact> transitions,
        IReadOnlyDictionary<string, string>? refusalCodesByTrigger = null,
        string? aggregateId = null)
    {
        var states = StatesOf(stateNames);
        var allowed = AllowedOf(transitions)
            .Select(row => new Row(
                CanonicalCodeOf(row.From, states),
                CanonicalCodeOf(row.To, states),
                row.MovedBy,
                row.RefusalCode))
            .ToList();

        return new Matrix(name, states, allowed, DisallowedOf(states, transitions, refusalCodesByTrigger), aggregateId);
    }

    /// <summary>The exact declared state code of one row endpoint: the declared entry its kebab form names, or the endpoint unchanged when no declared state matches.</summary>
    /// <param name="code">The row endpoint code.</param>
    /// <param name="states">The declared state codes.</param>
    /// <returns>The declared state code, or the endpoint unchanged.</returns>
    private static string CanonicalCodeOf(string code, IReadOnlyList<string> states)
    {
        var kebab = Naming.Kebab(code);

        foreach (var state in states)
        {
            if (string.Equals(kebab, state, StringComparison.Ordinal))
            {
                return state;
            }
        }

        return code;
    }

    /// <summary>The refusal code mapped to one trigger, or empty when the map names none.</summary>
    /// <param name="refusalCodesByTrigger">The refusal codes by trigger identifier, or null for none.</param>
    /// <param name="trigger">The trigger identifier.</param>
    /// <returns>The mapped refusal code, or empty.</returns>
    private static string RefusalCodeOf(IReadOnlyDictionary<string, string>? refusalCodesByTrigger, string trigger) =>
        refusalCodesByTrigger is not null && refusalCodesByTrigger.TryGetValue(trigger, out var code) ? code : "";

    /// <summary>The distinct values in first appearance order.</summary>
    /// <param name="values">The values to deduplicate.</param>
    /// <returns>The distinct values in the order they first appear.</returns>
    private static List<string> DistinctInOrder(IEnumerable<string> values)
    {
        var distinct = new List<string>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var value in values)
        {
            if (taken.Add(value))
            {
                distinct.Add(value);
            }
        }

        return distinct;
    }

    /// <summary>
    ///     The declared state names of one aggregate record: the name of every state entry,
    ///     skipping an entry that names none.
    /// </summary>
    /// <param name="entries">The state entries of the record.</param>
    /// <returns>The declared state names in declaration order.</returns>
    public static IReadOnlyList<string> StateNamesOf(IReadOnlyList<JsonElement> entries) =>
        entries
            .Select(entry => NameOf(entry))
            .Where(name => name is not null)
            .Select(name => name!)
            .ToList();

    /// <summary>Reads the name member of one state entry, or null when it is missing or not a string.</summary>
    /// <param name="entry">The state entry object.</param>
    /// <returns>The name text, or null.</returns>
    private static string? NameOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.Name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The aggregate record identifier for the transitions implements mark: the stated identifier stripped of any fragment, else the matrix identifier, else the identifier formed from the matrix name alone, as the typed identifiers render it.</summary>
    /// <param name="aggregateId">The stated aggregate record identifier, or null.</param>
    /// <param name="matrix">The transition matrix of the aggregate.</param>
    /// <returns>The aggregate record identifier.</returns>
    private static string ResolveAggregateId(string? aggregateId, Matrix matrix) =>
        aggregateId is { Length: > 0 }
            ? SyncNaming.StripFragment(aggregateId)
            : matrix.AggregateId is { Length: > 0 }
                ? SyncNaming.StripFragment(matrix.AggregateId)
                : AggregateIdOf(matrix.Name);

    /// <summary>The aggregate name segment of an aggregate name or record identifier: the name segment when the value is a record identifier, otherwise the value unchanged.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case or its full record identifier, such as aggregate/lending.loan.</param>
    /// <returns>The aggregate name in kebab-case.</returns>
    private static string NameOf(string aggregate) =>
        Identifiers.TrySplit(SyncNaming.StripFragment(aggregate), out _, out _, out var name) && name.Length > 0
            ? name
            : aggregate;

    /// <summary>The aggregate record identifier of an aggregate name or record identifier: the bare identifier when the value already is one, otherwise the aggregate identifier formed from the name alone.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case or its full record identifier, such as aggregate/lending.loan.</param>
    /// <returns>The aggregate record identifier for the implements mark.</returns>
    private static string AggregateIdOf(string aggregate)
    {
        var bare = SyncNaming.StripFragment(aggregate);
        return bare.Contains('/') ? bare : $"aggregate/{Naming.Kebab(NameOf(bare))}";
    }

    /// <summary>
    ///     Renders one aggregate's transition matrix as C#: a top-level internal static
    ///     class named for the aggregate and suffixed with Transitions, holding its
    ///     declared state codes, its allowed and disallowed row lists, the refusal
    ///     code each disallowed movement raises, and an <c>IsAllowed</c> check, so model based
    ///     transition tests stay locked to the aggregate record and assert the exact
    ///     refusal instead of catching any exception. The class carries the
    ///     <c>implements</c> mark of its aggregate identifier with the
    ///     <c>transitions</c> facet.
    /// </summary>
    /// <param name="matrix">The transition matrix of the aggregate.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="className">The top-level class name, or null to derive it from the aggregate name.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements mark, or null to use the matrix identifier or form it from the matrix name.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(Matrix matrix, string @namespace, string? className = null, string? aggregateId = null)
    {
        var kebab = Naming.Kebab(matrix.Name);
        var resolvedAggregateId = ResolveAggregateId(aggregateId, matrix);
        var topLevel = className ?? SyncNaming.ModulePascal(matrix.Name) + "Transitions";
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            "using System;",
            "using System.Collections.Generic;",
            "",
            $"namespace {@namespace};",
            "",
            $"/// <summary>The transition matrix of one {SyncNaming.EscapeXml(kebab)}.</summary>",
            SyncNaming.ImplementsLine(resolvedAggregateId, "transitions"),
            $"internal static class {topLevel}",
            "{",
        };

        foreach (var line in MatrixLines(matrix))
        {
            lines.Add(line.Length > 4 ? line[4..] : line);
        }

        lines.Add("}");
        lines.Add("");

        return string.Join('\n', lines);
    }

    /// <summary>Builds the member lines of one aggregate's top-level matrix class.</summary>
    /// <param name="matrix">The transition matrix of the aggregate.</param>
    /// <returns>The member lines of the matrix class, indented one level.</returns>
    private static List<string> MatrixLines(Matrix matrix)
    {
        var kebab = Naming.Kebab(matrix.Name);
        var lines = new List<string>
        {
            "",
            $"        /// <summary>Every declared state code of the {SyncNaming.EscapeXml(kebab)} aggregate, in declaration order.</summary>",
            $"        public static readonly IReadOnlyList<string> States = [{CodesOf(matrix.States)}];",
        };

        lines.AddRange(TableLines(
            "TransitionsTable",
            $"        /// <summary>Every declared transition of the {SyncNaming.EscapeXml(kebab)} aggregate.</summary>",
            matrix.Allowed));
        lines.AddRange(TableLines(
            "DisallowedTable",
            $"        /// <summary>Every state and trigger combination no declared {SyncNaming.EscapeXml(kebab)} transition allows.</summary>",
            matrix.Disallowed));
        lines.AddRange(MethodLines("AllowedTransitions", $"the declared {SyncNaming.EscapeXml(kebab)} transitions"));
        lines.AddRange(MethodLines("DisallowedTransitions", $"the disallowed {SyncNaming.EscapeXml(kebab)} state and trigger combinations"));
        lines.AddRange(RefusalTableLines(
            "DisallowedRefusalsTable",
            $"        /// <summary>Every disallowed {SyncNaming.EscapeXml(kebab)} transition with the exact refusal code it raises.</summary>",
            matrix.Disallowed));
        lines.AddRange(DisallowedRefusalsLines(kebab));
        lines.AddRange(RefusalCodeForLines(kebab));
        lines.AddRange(IsAllowedLines(kebab));

        return lines;
    }

    /// <summary>The comma joined quoted state codes of one States initializer.</summary>
    /// <param name="states">The declared state codes.</param>
    /// <returns>The quoted codes joined with commas, empty when there are none.</returns>
    private static string CodesOf(IReadOnlyList<string> states) =>
        string.Join(", ", states.Select(state => $"\"{SyncNaming.EscapeLiteral(state)}\""));

    /// <summary>Builds the lines of one private transition table of a matrix class.</summary>
    /// <param name="field">The table field name.</param>
    /// <param name="docLine">The documentation line of the field.</param>
    /// <param name="rows">The rows the table holds.</param>
    /// <returns>The lines of the table field.</returns>
    private static List<string> TableLines(string field, string docLine, IReadOnlyList<Row> rows)
    {
        var lines = new List<string> { "", docLine };

        if (rows.Count == 0)
        {
            lines.Add($"        private static readonly (string From, string To, string MovedBy)[] {field} = [];");
            return lines;
        }

        lines.Add($"        private static readonly (string From, string To, string MovedBy)[] {field} =");
        lines.Add("        [");

        foreach (var row in rows)
        {
            lines.Add($"            (\"{SyncNaming.EscapeLiteral(row.From)}\", \"{SyncNaming.EscapeLiteral(row.To)}\", \"{SyncNaming.EscapeLiteral(row.MovedBy)}\"),");
        }

        lines.Add("        ];");

        return lines;
    }

    /// <summary>Builds the lines of one row list method of a matrix class.</summary>
    /// <param name="method">The method name.</param>
    /// <param name="what">What the rows are, in kebab-case words for the documentation.</param>
    /// <returns>The lines of the method.</returns>
    private static List<string> MethodLines(string method, string what)
    {
        var table = method.StartsWith("Disallowed", StringComparison.Ordinal) ? "DisallowedTable" : "TransitionsTable";

        return
        [
            "",
            $"        /// <summary>Gets {what}: one row per transition, each with its source state, target state, and trigger.</summary>",
            "        /// <returns>The transition rows.</returns>",
            $"        public static IReadOnlyList<(string From, string To, string MovedBy)> {method}() => {table};",
        ];
    }

    /// <summary>Builds the lines of one private disallowed transition table with refusal codes.</summary>
    /// <param name="field">The table field name.</param>
    /// <param name="docLine">The documentation line of the field.</param>
    /// <param name="rows">The disallowed rows the table holds.</param>
    /// <returns>The lines of the table field.</returns>
    private static List<string> RefusalTableLines(string field, string docLine, IReadOnlyList<Row> rows)
    {
        var lines = new List<string> { "", docLine };

        if (rows.Count == 0)
        {
            lines.Add($"        private static readonly (string From, string To, string MovedBy, string RefusalCode)[] {field} = [];");
            return lines;
        }

        lines.Add($"        private static readonly (string From, string To, string MovedBy, string RefusalCode)[] {field} =");
        lines.Add("        [");

        foreach (var row in rows)
        {
            lines.Add($"            (\"{SyncNaming.EscapeLiteral(row.From)}\", \"{SyncNaming.EscapeLiteral(row.To)}\", \"{SyncNaming.EscapeLiteral(row.MovedBy)}\", \"{SyncNaming.EscapeLiteral(row.RefusalCode)}\"),");
        }

        lines.Add("        ];");

        return lines;
    }

    /// <summary>Builds the lines of the DisallowedTransitionRefusals method of a matrix class.</summary>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <returns>The lines of the method.</returns>
    private static List<string> DisallowedRefusalsLines(string kebab) =>
    [
        "",
        $"        /// <summary>Gets the disallowed {SyncNaming.EscapeXml(kebab)} transitions with the exact refusal code each one raises: its source state, target state, trigger, and refusal code.</summary>",
        "        /// <returns>The disallowed rows with refusal codes; the code is empty when no record maps one.</returns>",
        "        public static IReadOnlyList<(string From, string To, string MovedBy, string RefusalCode)> DisallowedTransitionRefusals() => DisallowedRefusalsTable;",
    ];

    /// <summary>Builds the lines of the RefusalCodeFor check of a matrix class.</summary>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <returns>The lines of the RefusalCodeFor method.</returns>
    private static List<string> RefusalCodeForLines(string kebab) =>
    [
        "",
        $"        /// <summary>The exact refusal code one disallowed {SyncNaming.EscapeXml(kebab)} movement raises, or empty when no record maps a code to it.</summary>",
        "        /// <param name=\"fromState\">The source state code.</param>",
        "        /// <param name=\"movedBy\">The trigger, empty for a movement that names none.</param>",
        "        /// <returns>The mapped refusal code, or empty when the movement is allowed or no record maps one.</returns>",
        "        public static string RefusalCodeFor(string fromState, string movedBy)",
        "        {",
        "            foreach (var transition in DisallowedRefusalsTable)",
        "            {",
        "                var fromMatches = string.Equals(transition.From, fromState, StringComparison.Ordinal);",
        "                var movedByMatches = string.Equals(transition.MovedBy, movedBy, StringComparison.Ordinal);",
        "",
        "                if (fromMatches && movedByMatches)",
        "                {",
        "                    return transition.RefusalCode;",
        "                }",
        "            }",
        "",
        "            return \"\";",
        "        }",
    ];

    /// <summary>Builds the lines of the IsAllowed check of a matrix class.</summary>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <returns>The lines of the IsAllowed method.</returns>
    private static List<string> IsAllowedLines(string kebab) =>
    [
        "",
        $"        /// <summary>Whether {SyncNaming.IndefiniteArticle(kebab)} {SyncNaming.EscapeXml(kebab)} transition allows one movement.</summary>",
        "        /// <param name=\"fromState\">The source state code, or the creation marker <c>-</c>.</param>",
        "        /// <param name=\"toState\">The target state code, or empty for any target.</param>",
        "        /// <param name=\"movedBy\">The trigger, empty for a transition that names none, or null for any trigger.</param>",
        "        /// <returns>True when a declared transition matches every given part.</returns>",
        "        public static bool IsAllowed(string fromState, string toState, string? movedBy = null)",
        "        {",
        "            foreach (var transition in TransitionsTable)",
        "            {",
        "                var fromMatches = string.Equals(transition.From, fromState, StringComparison.Ordinal);",
        "                var toMatches = string.IsNullOrEmpty(toState) || string.Equals(transition.To, toState, StringComparison.Ordinal);",
        "                var movedByMatches = movedBy is null || string.Equals(transition.MovedBy, movedBy, StringComparison.Ordinal);",
        "",
        "                if (fromMatches && toMatches && movedByMatches)",
        "                {",
        "                    return true;",
        "                }",
        "            }",
        "",
        "            return false;",
        "        }",
    ];
}

/// <summary>The aggregate transitions part of the sync plan: collects one generated transition matrix file per module.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated aggregate transition matrix files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectAggregateTransitions(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is { Length: > 0 })
            .OrderBy(record => record.Module, StringComparer.Ordinal)
            .ThenBy(record => record.Id, StringComparer.Ordinal))
        {
            var module = record.Module!;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var transitions = record.Transitions();

            if (transitions.Count == 0)
            {
                continue;
            }

            var matrix = AggregateTransitionsRenderer.MatrixOf(
                name,
                AggregateTransitionsRenderer.StateNamesOf(record.Objects(RecordFields.States)),
                transitions,
                RefusalCodesByTrigger(model, record, transitions),
                aggregateId: record.Id);

            if (matrix.States.Count == 0)
            {
                continue;
            }

            var pascal = SyncNaming.UniqueName(SyncNaming.ModulePascal(name), taken);
            var plural = Naming.PluralPascal(name);
            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Domain",
                plural,
                "States");
            var fileNamespace = SyncNaming.ResolveModule(target.Namespace, module) + ".Domain." + plural + ".States";
            var typeName = pascal + "Transitions";
            var fileName = typeName + ".generated.cs";
            var targetPath = Path.Combine(folder, fileName);

            if (!CurrentOptions.BypassSuppression
                && HandWrittenTransitionsSuppressorOf(folder, typeName) is { } suppressor)
            {
                RecordAudit(new SyncAuditEntry(
                    target.Kind,
                    module,
                    record.Id,
                    RelativeTo(model.Config.Root, targetPath),
                    "suppressed",
                    RelativeTo(model.Config.Root, suppressor.Path),
                    suppressor.Trigger,
                    $"Hand-written transition matrix '{typeName}' suppresses the generated transition matrix file '{fileName}'."));
                continue;
            }

            files.Add(new SyncedFile(
                targetPath,
                AggregateTransitionsRenderer.RenderDotnet(matrix, fileNamespace, typeName)));
        }
    }

    /// <summary>The hand-written suppressor of one generated transition matrix type: the hand-written file named for the type when it exists, otherwise any non-generated file in the folder declaring the type, or null when no hand-written file declares it. Generated files from an earlier sync are the standard itself, not an override, and files deleted in the active adoption pass never suppress.</summary>
    /// <param name="folder">The States folder the generated transition matrix file lands in.</param>
    /// <param name="typeName">The generated type name, such as LoanTransitions.</param>
    /// <returns>The suppressing file path and trigger, or null.</returns>
    private static (string Path, string Trigger)? HandWrittenTransitionsSuppressorOf(string folder, string typeName)
    {
        var handWrittenFile = Path.Combine(folder, typeName + ".cs");

        if (File.Exists(handWrittenFile) && !IsDeletedPath(handWrittenFile))
        {
            return (handWrittenFile, "hand-written-file");
        }

        if (!Directory.Exists(folder))
        {
            return null;
        }

        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.cs").OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || IsDeletedPath(file))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax
                        || declaration.Identifier.ValueText != typeName)
                    {
                        continue;
                    }

                    var trigger = declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                        ? "partial-companion"
                        : "non-partial-type";

                    return (file, trigger);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>
    ///     The refusal codes the records map to the triggers of one aggregate, by trigger
    ///     identifier: the written refusal results of a trigger use case, the refusal result
    ///     a scenario of that use case ends in, and the refusal code of a rule that governs
    ///     the trigger use case or the aggregate. A trigger maps a code only when exactly
    ///     one distinct code maps to it, so generated metadata never names a code the
    ///     records leave ambiguous.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <param name="transitions">The transitions the aggregate declares.</param>
    /// <returns>The single mapped refusal code of each trigger that maps exactly one.</returns>
    static Dictionary<string, string> RefusalCodesByTrigger(
        ProjectModel model,
        Record aggregate,
        IReadOnlyList<TransitionFact> transitions)
    {
        var byTrigger = new Dictionary<string, string>(StringComparer.Ordinal);
        var triggers = new List<string>();
        var seenTriggers = new HashSet<string>(StringComparer.Ordinal);

        foreach (var transition in transitions)
        {
            var trigger = transition.MovedBy.Trim();

            if (trigger.Length > 0 && seenTriggers.Add(trigger))
            {
                triggers.Add(trigger);
            }
        }

        foreach (var trigger in triggers)
        {
            var codes = new HashSet<string>(StringComparer.Ordinal);

            if (model.ById.TryGetValue(trigger, out var triggerRecord)
                && triggerRecord.Type == RecordTypes.UseCase
                && Identifiers.TrySplit(trigger, out _, out _, out var name)
                && name is not null)
            {
                foreach (var homed in model.RecordsByHome[name])
                {
                    if (homed.Type == RecordTypes.Result
                        && !homed.Derived
                        && homed.Field(RecordFields.Outcome) == "refusal"
                        && RefusalCode.Of(homed) is { Length: > 0 } resultCode)
                    {
                        codes.Add(resultCode);
                    }
                    else if (homed.Type == RecordTypes.Scenario)
                    {
                        var resultIds = homed.Ids(RecordFields.Result);

                        if (resultIds.Count > 0
                            && model.ById.TryGetValue(resultIds[0], out var result)
                            && result.Field(RecordFields.Outcome) == "refusal"
                            && RefusalCode.Of(result) is { Length: > 0 } scenarioCode)
                        {
                            codes.Add(scenarioCode);
                        }
                    }
                }
            }

            foreach (var rule in model.RecordsOfType(RecordTypes.Rule))
            {
                if (RefusalCode.Of(rule) is not { Length: > 0 } ruleCode)
                {
                    continue;
                }

                if (IsNotFoundRefusal(model, ruleCode))
                {
                    continue;
                }

                var governs = rule.Ids(RecordFields.Governs);

                if (governs.Contains(trigger, StringComparer.Ordinal)
                    || governs.Contains(aggregate.Id, StringComparer.Ordinal))
                {
                    codes.Add(ruleCode);
                }
            }

            if (codes.Count == 1)
            {
                byTrigger.Add(trigger, codes.First());
            }
        }

        return byTrigger;
    }

    /// <summary>Returns true when a refusal code represents an absent aggregate rather than a disallowed state transition.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="code">The refusal code under inspection.</param>
    /// <returns>True for a not-found refusal code or a 404 catalog entry; otherwise false.</returns>
    internal static bool IsNotFoundRefusal(ProjectModel model, string code) =>
        code.EndsWith("-not-found", StringComparison.Ordinal)
        || code.EndsWith(".not-found", StringComparison.Ordinal)
        || model.RefusalSets.Any(entry =>
            string.Equals(entry.Code, code, StringComparison.Ordinal) && entry.Status == 404);
}
#pragma warning restore SA1402


