using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the partial aggregate root companions the records determine: one internal
///     sealed partial class per stateful aggregate beside its hand-written part, holding
///     one typed property per typed <c>data</c> entry, the lifecycle <c>State</c> property
///     initialized to the creation target, and one guard method per declared act. A guard
///     refuses every state its transitions do not allow with the exact mapped domain
///     exception, calls the hand-written <c>partial void {Act}Body</c> hook, and only then
///     moves the root into the declared target state, so transition knowledge stays in the
///     records while business behavior stays hand-written.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class AggregateTransitionGuardsRenderer
{
    /// <summary>One typed property of the generated root companion: one <c>data</c> entry whose record states a type.</summary>
    /// <param name="Name">The data entry name as the record writes it, such as borrowerId.</param>
    /// <param name="CSharpType">The C# type the entry renders as, such as Guid or a typed identifier.</param>
    /// <param name="Required">Whether the record marks the entry required; an optional entry renders nullable.</param>
    /// <param name="Meaning">What the entry means, from the record.</param>
    /// <param name="NestedFields">The fields of the nested record an object or row-list entry carries, or null when the entry carries no nested record.</param>
    /// <param name="NestedTypeName">The hoisted top-level name of the standalone record the entry carries, or null.</param>
    public sealed record DataProperty(
        string Name,
        string CSharpType,
        bool Required,
        string Meaning,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? NestedFields = null,
        string? NestedTypeName = null);

    /// <summary>One argument of a transition guard: its name, its C# type, and what it means.</summary>
    /// <param name="Name">The argument name as the moving use case writes it.</param>
    /// <param name="CSharpType">The C# type of the argument.</param>
    /// <param name="Meaning">What the argument means, from the moving use case record.</param>
    /// <param name="Identifies">The identifies value behind a typed identifier argument, or null when it identifies nothing.</param>
    public sealed record ActArgument(string Name, string CSharpType, string Meaning, string? Identifies = null);

    /// <summary>One declared movement of a guard: the state it leaves and the state it enters, each by its PascalCase stem.</summary>
    /// <param name="FromState">The PascalCase stem of the source state, such as Active, or the creation marker <c>-</c> for a creation move.</param>
    /// <param name="ToState">The PascalCase stem of the target state, such as Returned.</param>
    public sealed record StateMove(string FromState, string ToState);

    /// <summary>One transition guard of the generated companion: its act, its arguments, its allowed movements, and the refusal it raises.</summary>
    /// <param name="Act">The guard method name in PascalCase, such as ReturnCopy.</param>
    /// <param name="Creation">Whether the act creates the aggregate, so its guard is a static factory.</param>
    /// <param name="MovedBy">The trigger identifier, or empty when the transition names none.</param>
    /// <param name="Arguments">The act arguments the moving use case states, in record order.</param>
    /// <param name="AllowedFromStates">The PascalCase stems of every source state the act may leave, in declaration order.</param>
    /// <param name="Moves">Every declared movement of the act, in declaration order.</param>
    /// <param name="RefusalException">The exact mapped domain exception class name a disallowed movement raises, or null when no record maps one.</param>
    /// <param name="IdExpression">The identity expression a creation factory passes to the root constructor: the identity argument, its fallback, or a minted identifier.</param>
    public sealed record Guard(
        string Act,
        bool Creation,
        string MovedBy,
        IReadOnlyList<ActArgument> Arguments,
        IReadOnlyList<string> AllowedFromStates,
        IReadOnlyList<StateMove> Moves,
        string? RefusalException,
        string IdExpression);

    /// <summary>The generated companion of one aggregate root: its identity, title, initial state, typed properties, and guards.</summary>
    /// <param name="AggregateId">The aggregate identifier, such as aggregate/lending.loan.</param>
    /// <param name="Name">The aggregate name in kebab-case, the name segment of its record identifier, such as loan.</param>
    /// <param name="Title">The aggregate title, or an empty string when the record states none.</param>
    /// <param name="InitialState">The PascalCase stem of the state a new root starts in, or null when the aggregate declares no states.</param>
    /// <param name="Data">Exactly the typed <c>data</c> entries of the aggregate, in declaration order.</param>
    /// <param name="Guards">One guard per declared act, in declaration order, creation acts kept over instance acts of the same name.</param>
    public sealed record Root(
        string AggregateId,
        string Name,
        string Title,
        string? InitialState,
        IReadOnlyList<DataProperty> Data,
        IReadOnlyList<Guard> Guards);

    /// <summary>
    ///     Renders one aggregate root companion as C#: an internal sealed partial class
    ///     deriving from the kernel aggregate root over the typed identifier, holding the
    ///     identity constructor a creation factory calls, the lifecycle state initialized
    ///     to the creation target, one typed property per typed data entry, and one guard
    ///     method per act followed by its hand-written body declaration. Every generated
    ///     member carries a documentation comment, so a consumer with documentation
    ///     generation and warnings as errors compiles the file without warnings.
    /// </summary>
    /// <param name="root">The aggregate root to render.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="usings">The using namespaces the file needs, in any order.</param>
    /// <param name="bodyAccessibilities">The accessibility text of each hand-written <c>partial void {Act}Body</c> implementation beside the companion, by body method name, or null when no hand-written root part stands beside the companion. A body the map names keeps its hand-written accessibility, a body the map omits declares no accessibility so its declaration may omit an implementation, and a null map declares every body <c>private</c> as before.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(
        Root root,
        string @namespace,
        IReadOnlyList<string> usings,
        IReadOnlyDictionary<string, string>? bodyAccessibilities = null)
    {
        var pascal = SyncNaming.ModulePascal(root.Name);
        var kebab = Naming.Kebab(root.Name);
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal))
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add($"/// <summary>{RootSummaryOf(root, pascal, kebab)}</summary>");
        lines.Add(SyncNaming.ImplementsLine(root.AggregateId));
        lines.Add($"internal sealed partial class {pascal} : AggregateRoot<{pascal}Id>");
        lines.Add("{");
        lines.AddRange(ConstructorLines(root, pascal, kebab));
        lines.AddRange(StateLines(root, pascal, kebab));
        lines.AddRange(DataLines(root, pascal, kebab));

        foreach (var guard in root.Guards)
        {
            lines.AddRange(GuardLines(root, pascal, kebab, guard));
            lines.AddRange(BodyDeclarationLines(kebab, guard, bodyAccessibilities));
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The type summary of the generated root companion: the authored aggregate title as one sentence when the title states more than the bare aggregate name, otherwise the literal aggregate-root sentence, so the summary never reads as the bare type name.</summary>
    /// <param name="root">The aggregate root being rendered.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <returns>The escaped summary text with its closing period.</returns>
    private static string RootSummaryOf(Root root, string pascal, string kebab)
    {
        var bare = root.Title.Trim().TrimEnd('.', ' ');

        if (bare.Length > 0
            && !string.Equals(bare, pascal, StringComparison.Ordinal)
            && !string.Equals(bare, kebab, StringComparison.Ordinal)
            && !string.Equals(bare, root.Name, StringComparison.Ordinal))
        {
            return SyncNaming.EscapeXml(bare) + ".";
        }

        return $"The {SyncNaming.EscapeXml(kebab)} aggregate root.";
    }

    /// <summary>
    ///     Renders one hoisted nested data class as its own standalone top-level file:
    ///     an internal sealed class named for the root and the nested shape it carries,
    ///     with an explicit constructor holding one documented parameter per nested
    ///     field and one documented <c>{ get; init; }</c> property per nested field,
    ///     carrying the <c>#data</c> trace mark of its aggregate record when that
    ///     record is stated, and the sync provision trace mark otherwise. A field
    ///     that itself carries a nested record names the hoisted standalone class
    ///     for that shape, so every emitted file holds exactly one top-level type
    ///     and no nested types.
    /// </summary>
    /// <param name="typeName">The hoisted top-level type name, such as LoanPickupNoticeData.</param>
    /// <param name="fields">The nested fields the class carries, in record order.</param>
    /// <param name="summary">The documentation summary of the class, or empty or the bare type name for a composed summary.</param>
    /// <param name="namespace">The C# namespace of the synced file.</param>
    /// <param name="usings">The using namespaces the file needs, in any order.</param>
    /// <param name="aggregateId">The aggregate identifier, such as aggregate/lending.loan, or null when unstated.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderNestedRecordDotnet(
        string typeName,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string summary,
        string @namespace,
        IReadOnlyList<string> usings,
        string? aggregateId = null)
    {
        var effectiveSummary = SummaryOf(typeName, summary);
        IReadOnlyList<string> traceMarks = !string.IsNullOrWhiteSpace(aggregateId)
            ? [SyncNaming.ImplementsLine(aggregateId, "data")]
            : ["/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>"];
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            typeName,
            effectiveSummary,
            traceMarks,
            PropertiesOf(fields)));
        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', classLines), @namespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            lines.Add($"using {usingName};");
        }

        if (trimmedUsings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>The documented properties of one hoisted data class: one property per field in field order, each property name deduped among its siblings, each constructor parameter in camelCase, and each meaning taken from the field or composed from its humanized name when the field states none or names the property bare.</summary>
    /// <param name="fields">The nested fields the class carries, in record order.</param>
    /// <returns>The data class properties, in field order.</returns>
    private static List<SyncNaming.DataClassProperty> PropertiesOf(IReadOnlyList<DomainEventsRenderer.DomainEventField> fields)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var properties = new List<SyncNaming.DataClassProperty>(fields.Count);

        foreach (var field in fields)
        {
            var propertyName = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
            var parameterName = SyncNaming.Camel(propertyName);

            if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
            {
                parameterName = "_" + parameterName;
            }

            parameterName = SyncNaming.EscapeIdentifier(parameterName);
            var statedMeaning = field.Meaning?.Trim().TrimEnd('.', ' ') ?? "";
            var meaning = statedMeaning.Length > 0
                && !string.Equals(statedMeaning, propertyName, StringComparison.Ordinal)
                ? field.Meaning!
                : $"The {Humanized(field.Name)}.";
            properties.Add(new SyncNaming.DataClassProperty(
                propertyName,
                parameterName,
                field.CSharpType,
                meaning));
        }

        return properties;
    }

    /// <summary>The summary of one hoisted data class: the stated summary, or a composed sentence naming its shape in spaced lowercase words when the stated summary is empty or a bare type name.</summary>
    /// <param name="typeName">The hoisted top-level type name.</param>
    /// <param name="summary">The stated documentation summary, or empty or the bare type name.</param>
    /// <returns>The class summary text.</returns>
    private static string SummaryOf(string typeName, string summary)
    {
        var stated = summary.Trim();

        if (stated.Length > 0
            && !string.Equals(stated, typeName, StringComparison.Ordinal)
            && !string.Equals(stated, $"{typeName}.", StringComparison.Ordinal)
            && !stated.StartsWith($"{typeName} of ", StringComparison.Ordinal))
        {
            return stated;
        }

        var stem = typeName;

        if (stem.Length > "Data".Length && stem.EndsWith("Data", StringComparison.Ordinal))
        {
            stem = stem[..^"Data".Length];
        }
        else if (stem.Length > "Row".Length && stem.EndsWith("Row", StringComparison.Ordinal))
        {
            stem = stem[..^"Row".Length];
        }

        var words = SyncNaming.SplitPascalWords(stem);
        var humanized = words.Count > 0
            ? string.Join(' ', words.Select(word => word.ToLowerInvariant()))
            : "value";

        return $"One {humanized} entry.";
    }

    /// <summary>The field name as spaced lowercase words, such as pickup notice for pickupNotice, or value when no word survives.</summary>
    /// <param name="name">The field name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string Humanized(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>Builds the lines of the identity constructor a creation factory calls, or no lines when no act creates the root.</summary>
    /// <param name="root">The aggregate root being rendered.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <returns>The lines of the constructor, or an empty list.</returns>
    private static List<string> ConstructorLines(Root root, string pascal, string kebab)
    {
        if (!root.Guards.Any(guard => guard.Creation))
        {
            return [];
        }

        return
        [
            "",
            $"    /// <summary>Initializes a new instance of the <see cref=\"{pascal}\"/> class with its identity.</summary>",
            $"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>",
            $"    private {pascal}({pascal}Id id)",
            "        : base(id)",
            "    {",
            "    }",
        ];
    }

    /// <summary>Builds the lines of the lifecycle state property, initialized to the creation target state, or no lines when the aggregate declares no states.</summary>
    /// <param name="root">The aggregate root being rendered.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <returns>The lines of the state property, or an empty list.</returns>
    private static List<string> StateLines(Root root, string pascal, string kebab)
    {
        if (root.InitialState is null)
        {
            return [];
        }

        return
        [
            "",
            $"    /// <summary>The lifecycle state of the {SyncNaming.EscapeXml(kebab)}.</summary>",
            $"    public {pascal}State State {{ get; private set; }} = new {pascal}{root.InitialState}State();",
        ];
    }

    /// <summary>Builds the lines of the typed data properties of the root, one per typed data entry in declaration order.</summary>
    /// <param name="root">The aggregate root being rendered.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <returns>The lines of the data properties.</returns>
    private static List<string> DataLines(Root root, string pascal, string kebab)
    {
        var lines = new List<string>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        if (root.InitialState is not null)
        {
            taken.Add("State");
        }

        foreach (var data in root.Data)
        {
            var property = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(data.Name), taken);
            var statedMeaning = data.Meaning.Trim().TrimEnd('.', ' ');
            var summary = statedMeaning.Length > 0
                && !string.Equals(statedMeaning, property, StringComparison.Ordinal)
                && !string.Equals(statedMeaning, pascal, StringComparison.Ordinal)
                ? data.Meaning
                : $"The {Naming.Kebab(data.Name)} of one {kebab}.";
            var nullable = data.Required ? "" : "?";

            lines.Add("");
            lines.AddRange(SyncNaming.XmlDocLines(summary, "    "));
            lines.Add($"    public {data.CSharpType}{nullable} {property} {{ get; private set; }}{InitializerOf(data)}");
        }

        return lines;
    }

    /// <summary>The property initializer one required data entry needs so a factory-pattern root compiles without CS8618: an empty string for a required string, an empty collection expression for a required list, collection, set, or array, a new dictionary for a required dictionary, and a null forgiving initializer for a required nested record type; empty when the entry is optional or its type is a value type that needs none.</summary>
    /// <param name="data">The data entry the property renders.</param>
    /// <returns>The initializer text with its leading space, or empty.</returns>
    private static string InitializerOf(DataProperty data)
    {
        if (!data.Required)
        {
            return "";
        }

        var type = data.CSharpType.Trim();

        if (type == "string")
        {
            return " = string.Empty;";
        }

        if (type.StartsWith("IReadOnlyDictionary<", StringComparison.Ordinal)
            || type.StartsWith("Dictionary<", StringComparison.Ordinal))
        {
            var arguments = type[(type.IndexOf('<') + 1)..^1].Trim();

            return $" = new Dictionary<{arguments}>();";
        }

        if (type.StartsWith("IReadOnlySet<", StringComparison.Ordinal))
        {
            var arguments = type[(type.IndexOf('<') + 1)..^1].Trim();

            return $" = new HashSet<{arguments}>();";
        }

        if (type.StartsWith("IReadOnlyList<", StringComparison.Ordinal)
            || type.StartsWith("IReadOnlyCollection<", StringComparison.Ordinal)
            || type.StartsWith("ICollection<", StringComparison.Ordinal)
            || type.StartsWith("IEnumerable<", StringComparison.Ordinal)
            || type.StartsWith("List<", StringComparison.Ordinal)
            || type.StartsWith("HashSet<", StringComparison.Ordinal)
            || type.EndsWith("[]", StringComparison.Ordinal))
        {
            return " = [];";
        }

        if (data.NestedTypeName is not null || type.Contains('.') || type == "object")
        {
            return " = null!;";
        }

        return "";
    }

    /// <summary>Normalizes a guard argument name (including dotted nested input paths such as <c>binding.capacityId</c>) into a valid camelCase C# parameter identifier without leading <c>@</c>.</summary>
    /// <param name="name">The raw argument name from the use-case input.</param>
    /// <returns>A valid camelCase identifier.</returns>
    private static string ArgumentIdentifierOf(string name)
    {
        var normalized = name.Replace('.', '-');
        var camel = SyncNaming.Camel(normalized);
        return camel.Length > 0 ? camel : "value";
    }

    /// <summary>The parameter documentation lines of one guard, one per argument.</summary>
    /// <param name="guard">The guard whose arguments are documented.</param>
    /// <returns>The documentation lines, indented one level.</returns>
    private static List<string> ParamLines(Guard guard)
    {
        var lines = new List<string>();

        foreach (var argument in guard.Arguments)
        {
            var meaning = argument.Meaning.Length > 0 ? argument.Meaning : $"The {argument.Name}.";
            lines.Add($"    /// <param name=\"{ArgumentIdentifierOf(argument.Name)}\">{SyncNaming.EscapeXml(meaning)}</param>");
        }

        return lines;
    }

    /// <summary>The parameter list text of one guard signature.</summary>
    /// <param name="guard">The guard to sign.</param>
    /// <returns>The comma joined typed parameters.</returns>
    private static string ParametersOf(Guard guard) =>
        string.Join(", ", guard.Arguments.Select(argument => $"{argument.CSharpType} {SyncNaming.EscapeIdentifier(ArgumentIdentifierOf(argument.Name))}"));

    /// <summary>The argument list text of one guard body call.</summary>
    /// <param name="guard">The guard whose arguments are passed.</param>
    /// <returns>The comma joined argument names.</returns>
    private static string ArgumentsOf(Guard guard) =>
        string.Join(", ", guard.Arguments.Select(argument => SyncNaming.EscapeIdentifier(ArgumentIdentifierOf(argument.Name))));

    /// <summary>The local variable name a creation factory uses for the new root: the camelCase root name unless an argument takes it, then the first fallback name no argument takes.</summary>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="arguments">The creation guard arguments.</param>
    /// <returns>The first candidate name that no argument camelCase name equals, escaped when it is a C# reserved keyword.</returns>
    private static string CreationLocalNameOf(string pascal, IReadOnlyList<ActArgument> arguments)
    {
        var taken = new HashSet<string>(
            arguments.Select(argument => ArgumentIdentifierOf(argument.Name)),
            StringComparer.Ordinal);

        foreach (var candidate in new[] { SyncNaming.Camel(pascal), "instance", "created", "createdRoot" })
        {
            if (!taken.Contains(candidate))
            {
                return SyncNaming.EscapeIdentifier(candidate);
            }
        }

        for (var suffix = 1; ; suffix++)
        {
            var candidate = "createdRoot" + suffix;

            if (!taken.Contains(candidate))
            {
                return SyncNaming.EscapeIdentifier(candidate);
            }
        }
    }

    /// <summary>
    ///     Builds the lines of one guard method: a static factory for a creation act, an
    ///     instance method otherwise. An instance guard first refuses every state its
    ///     declared transitions do not allow, then calls the hand-written body, then
    ///     moves the root into the declared target state.
    /// </summary>
    /// <param name="root">The aggregate root being rendered.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <param name="guard">The guard to render.</param>
    /// <returns>The lines of the guard method, preceded by one blank line.</returns>
    private static List<string> GuardLines(Root root, string pascal, string kebab, Guard guard)
    {
        var lines = new List<string> { "" };
        var summary = guard.Creation && guard.Moves.Count > 0
            ? $"Creates a new {kebab} and enters the {Naming.Kebab(guard.Moves[0].ToState)} state."
            : guard.Moves.Count == 1
                ? $"Moves the {kebab} from {Naming.Kebab(guard.Moves[0].FromState)} to {Naming.Kebab(guard.Moves[0].ToState)}."
                : $"Moves the {kebab} through its declared transitions.";

        lines.Add($"    /// <summary>{SyncNaming.EscapeXml(summary)}</summary>");
        lines.AddRange(ParamLines(guard));

        if (guard.Creation)
        {
            lines.Add($"    /// <returns>The new {SyncNaming.EscapeXml(kebab)}.</returns>");
        }
        else if (root.InitialState is not null && guard.AllowedFromStates.Count > 0)
        {
            lines.Add(guard.RefusalException is not null
                ? $"    /// <exception cref=\"{guard.RefusalException}\">The {SyncNaming.EscapeXml(kebab)} refuses the transition from its current state.</exception>"
                : $"    /// <exception cref=\"InvalidOperationException\">The {SyncNaming.EscapeXml(kebab)} is not in a state this transition allows.</exception>");
        }

        if (guard.MovedBy.Length > 0)
        {
            lines.Add("    " + SyncNaming.ImplementsLine(guard.MovedBy));
        }

        if (guard.Creation)
        {
            var variable = CreationLocalNameOf(pascal, guard.Arguments);

            lines.Add($"    public static {pascal} {guard.Act}({ParametersOf(guard)})");
            lines.Add("    {");
            lines.Add($"        var {variable} = new {pascal}({guard.IdExpression});");
            lines.Add("");
            lines.Add($"        {variable}.{guard.Act}Body({ArgumentsOf(guard)});");

            if (root.InitialState is not null && guard.Moves.Count > 0)
            {
                lines.Add($"        {variable}.State = new {pascal}{guard.Moves[0].ToState}State();");
            }

            lines.Add("");
            lines.Add($"        return {variable};");
            lines.Add("    }");

            return lines;
        }

        lines.Add($"    public void {guard.Act}({ParametersOf(guard)})");
        lines.Add("    {");

        if (root.InitialState is not null && guard.AllowedFromStates.Count > 0)
        {
            var allowed = string.Join(" or ", guard.AllowedFromStates.Select(state => $"{pascal}{state}State"));
            var pattern = guard.AllowedFromStates.Count == 1 ? allowed : $"({allowed})";

            lines.Add($"        if (State is not {pattern})");
            lines.Add("        {");
            lines.Add(guard.RefusalException is not null
                ? $"            throw new {guard.RefusalException}();"
                : $"            throw new InvalidOperationException($\"The {SyncNaming.EscapeLiteral(kebab)} transition {SyncNaming.EscapeLiteral(Naming.Kebab(guard.Act))} is not allowed from the {{State.Code}} state.\");");
            lines.Add("        }");
            lines.Add("");
        }

        lines.Add($"        {guard.Act}Body({ArgumentsOf(guard)});");

        if (root.InitialState is not null)
        {
            lines.AddRange(AssignmentLines(pascal, guard));
        }

        lines.Add("    }");

        return lines;
    }

    /// <summary>Builds the lines that move the root into the target state of one guard, after its body ran.</summary>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="guard">The guard whose declared movements assign the state.</param>
    /// <returns>The assignment lines, or no lines when the guard declares no movement.</returns>
    private static List<string> AssignmentLines(string pascal, Guard guard)
    {
        var targets = guard.Moves.Select(move => move.ToState).Distinct(StringComparer.Ordinal).ToList();

        if (targets.Count == 0)
        {
            return [];
        }

        if (targets.Count == 1)
        {
            return [$"        State = new {pascal}{targets[0]}State();"];
        }

        var lines = new List<string>
        {
            "        State = State switch",
            "        {",
        };
        var seenFrom = new HashSet<string>(StringComparer.Ordinal);

        foreach (var move in guard.Moves)
        {
            if (seenFrom.Add(move.FromState))
            {
                lines.Add($"            {pascal}{move.FromState}State => new {pascal}{move.ToState}State(),");
            }
        }

        lines.Add("            _ => State,");
        lines.Add("        };");

        return lines;
    }

    /// <summary>Builds the lines of the hand-written body declaration of one guard: the partial method the hand-written part implements, carrying the accessibility its implementation states, or no accessibility when the hand-written part implements no body for the guard, so the declaration needs no implementation part to compile.</summary>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <param name="guard">The guard whose body is declared.</param>
    /// <param name="bodyAccessibilities">The accessibility text of each hand-written body implementation by body method name, or null when no hand-written root part stands beside the companion.</param>
    /// <returns>The lines of the body declaration, preceded by one blank line.</returns>
    private static List<string> BodyDeclarationLines(string kebab, Guard guard, IReadOnlyDictionary<string, string>? bodyAccessibilities)
    {
        var lines = new List<string>
        {
            "",
            $"    /// <summary>The hand-written body of the {SyncNaming.EscapeXml(kebab)} {SyncNaming.EscapeXml(Naming.Kebab(guard.Act))} transition.</summary>",
        };

        var accessibility = bodyAccessibilities is null
            ? "private"
            : bodyAccessibilities.TryGetValue(guard.Act + "Body", out var implemented)
                ? implemented
                : "";

        lines.AddRange(ParamLines(guard));
        lines.Add($"    {(accessibility.Length > 0 ? accessibility + " " : "")}partial void {guard.Act}Body({ParametersOf(guard)});");

        return lines;
    }
}

/// <summary>The aggregate transition guard part of the sync plan: collects one generated root companion file per aggregate record.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>
    ///     Collects generated aggregate transition guard files when linked: one partial
    ///     root companion per aggregate with states, typed data, or transitions, in the
    ///     Domain folder of the aggregate. A disallowed transition whose trigger maps
    ///     more than one refusal code reports a non-blocking warning and writes no guard
    ///     for that transition, so no guard ever throws a guessed exception; every
    ///     unambiguous transition of the aggregate still gets its guard. A transition
    ///     that states its refusal explicitly in its <c>refusal</c> field overrides the
    ///     inferred mapping for its trigger, so an ambiguous inference resolves to the
    ///     stated code and writes its guard. A hand-written
    ///     root that already owns its lifecycle and declares no partial body hook writes
    ///     no companion and reports no error, whether or not it is partial, because the
    ///     companion would duplicate the lifecycle and data the hand-written root owns.
    ///     A guard body the hand-written part beside the companion does not implement
    ///     declares no accessibility, so its declaration compiles without an
    ///     implementation part while the guard still enforces its declared transition.
    ///     A non-partial hand-written root of the same name in the folder that does not
    ///     own its lifecycle reports an error and writes no companion, because a partial
    ///     declaration beside it would not compile.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list that receives sync-time contract errors.</param>
    /// <param name="warnings">The non-blocking warning list that receives sync-time shape-gate warnings.</param>
    static partial void CollectAggregateTransitionGuards(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors, List<string> warnings)
    {
        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is { Length: > 0 })
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module!;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var pascal = SyncNaming.ModulePascal(name);
            var transitions = record.Transitions();
            var stateNames = AggregateTransitionsRenderer.StateNamesOf(record.Objects(RecordFields.States));
            var (dataProperties, dataFields) = DataOf(record, pascal, stateNames.Count > 0);

            if (transitions.Count == 0 && stateNames.Count == 0 && dataProperties.Count == 0)
            {
                continue;
            }

            var codesByTrigger = RefusalCodesByTriggerOf(model, record, transitions);

            foreach (var (trigger, code) in ExplicitRefusalsByTriggerOf(record))
            {
                codesByTrigger[trigger] = [code];
            }
            var singleByTrigger = codesByTrigger
                .Where(pair => pair.Value.Count == 1)
                .ToDictionary(pair => pair.Key, pair => pair.Value[0], StringComparer.Ordinal);
            var matrix = AggregateTransitionsRenderer.MatrixOf(name, stateNames, transitions, singleByTrigger);

            var ambiguousTriggers = new HashSet<string>(StringComparer.Ordinal);

            foreach (var trigger in matrix.Disallowed
                .Where(row => row.MovedBy.Length > 0)
                .Select(row => row.MovedBy)
                .Distinct(StringComparer.Ordinal))
            {
                if (codesByTrigger.TryGetValue(trigger, out var codes) && codes.Count > 1)
                {
                    warnings.Add(
                        $"Aggregate '{record.Id}' transition '{trigger}' has ambiguous refusal mapping ({string.Join(", ", codes)}); "
                        + "map exactly one refusal code to the trigger, then run sync again.");
                    ambiguousTriggers.Add(trigger);
                }
            }

            var plural = Naming.PluralPascal(name);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var folder = Path.Combine(ResolveDotnetFolder(model.Config.Root, target, module), "Domain", plural);

            if (!CurrentOptions.BypassSuppression
                && HandWrittenLifecycleSuppressorOf(folder, pascal) is { } lifecycleSuppressor)
            {
                RecordAudit(new SyncAuditEntry(
                    target.Kind,
                    module,
                    record.Id,
                    RelativeTo(model.Config.Root, Path.Combine(folder, $"{pascal}.generated.cs")),
                    "suppressed",
                    RelativeTo(model.Config.Root, lifecycleSuppressor.Path),
                    lifecycleSuppressor.Trigger,
                    $"Hand-written root '{pascal}' owns its lifecycle and suppresses the generated companion."));
                continue;
            }

            if (CollidesWithHandWrittenRoot(folder, pascal))
            {
                errors.Add(
                    $"Aggregate '{record.Id}' hand-written root '{pascal}' is not partial; declare it partial so the generated companion can join it, then run sync again.");
                continue;
            }

            var initialState = InitialStateOf(matrix);
            var guards = GuardsOf(model, matrix, codesByTrigger, ambiguousTriggers, name, pascal);
            var root = new AggregateTransitionGuardsRenderer.Root(
                record.Id, name, record.Title, initialState, dataProperties, guards);
            var usings = UsingsOf(model, target, module, name, moduleNamespace, plural, dataFields, guards, initialState);
            var bodyAccessibilities = HandWrittenBodyAccessibilities(folder, pascal)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{pascal}.generated.cs"),
                AggregateTransitionGuardsRenderer.RenderDotnet(root, moduleNamespace + ".Domain." + plural, usings, bodyAccessibilities)));
            AddStandaloneDataRecords(
                dataFields,
                pascal,
                record.Id,
                module,
                moduleNamespace,
                plural,
                Path.Combine(folder, "Values"),
                model,
                target,
                files,
                new HashSet<string>(StringComparer.Ordinal));
        }
    }

    /// <summary>The initial state stem of one aggregate: the creation target when a creation transition declares one, otherwise its first declared state, or null when it declares none.</summary>
    /// <param name="matrix">The transition matrix of the aggregate.</param>
    /// <returns>The PascalCase stem of the initial state, or null.</returns>
    private static string? InitialStateOf(AggregateTransitionsRenderer.Matrix matrix)
    {
        var creation = matrix.Allowed.FirstOrDefault(row => row.From == "-");
        var code = creation is not null && creation.To.Length > 0
            ? creation.To
            : matrix.States.Count > 0 ? matrix.States[0] : "";

        return code.Length > 0 ? SyncNaming.SanitizeConstName(code) : null;
    }

    /// <summary>The PascalCase stem of one state code, as the sealed state record names it.</summary>
    /// <param name="code">The state code in kebab-case.</param>
    /// <returns>The PascalCase stem.</returns>
    private static string StemOf(string code) => SyncNaming.SanitizeConstName(code);

    /// <summary>The refusal name of one refusal code: the part after its module home, or the code itself when it names none.</summary>
    /// <param name="code">The refusal code, such as lending.loan-not-active.</param>
    /// <returns>The refusal name, such as loan-not-active.</returns>
    private static string RefusalNameOf(string code) =>
        code.Contains('.', StringComparison.Ordinal)
            ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
            : code;

    /// <summary>
    ///     The typed data entries of one aggregate: one property per entry whose record
    ///     states a type, with the rendered field beside it for using resolution and any
    ///     hoisted standalone classes for object or row-list entries. An entry with no type
    ///     is untyped data and writes no property.
    /// </summary>
    /// <param name="record">The aggregate record.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <param name="hasStates">Whether the aggregate declares states, reserving the <c>State</c> member name.</param>
    /// <returns>The data properties and their rendered fields, each in declaration order.</returns>
    private static (List<AggregateTransitionGuardsRenderer.DataProperty> Properties, List<DomainEventsRenderer.DomainEventField> Fields) DataOf(
        Record record,
        string pascal,
        bool hasStates)
    {
        var entries = record.Objects(RecordFields.Data)
            .Where(entry => EntryText(entry, RecordFields.Name).Length > 0
                && EntryText(entry, RecordFields.Type).Length > 0)
            .ToList();
        var takenNested = new HashSet<string>(StringComparer.Ordinal) { pascal };

        if (hasStates)
        {
            takenNested.Add("State");
        }

        var properties = new List<AggregateTransitionGuardsRenderer.DataProperty>();
        var fields = new List<DomainEventsRenderer.DomainEventField>();

        foreach (var entry in entries)
        {
            var field = DataFieldOf(entry, pascal, takenNested, topLevel: true);
            fields.Add(field);
            properties.Add(new AggregateTransitionGuardsRenderer.DataProperty(
                field.Name,
                field.CSharpType.TrimEnd('?'),
                EntryFlag(entry, RecordFields.Required),
                EntryText(entry, RecordFields.Meaning),
                field.NestedFields,
                field.NestedTypeName));
        }

        return (properties, fields);
    }

    /// <summary>
    ///     The typed fields of nested object or list-row entries, named by their holding
    ///     record: a scalar field as <see cref="DomainEventsRenderer.FieldTypeOf" /> states it,
    ///     an object field as its hoisted standalone <c>Data</c> record under the holding
    ///     record, and a list of object rows as a list of its hoisted standalone <c>Row</c>
    ///     record under the holding record.
    /// </summary>
    /// <param name="nodes">The field nodes as written, in record order.</param>
    /// <param name="ownerPrefix">The hoisted top-level name prefix of the record holding these fields.</param>
    /// <returns>The typed fields, in record order, with nameless nodes left out.</returns>
    private static List<DomainEventsRenderer.DomainEventField> NestedDataFieldsOf(
        IEnumerable<JsonElement> nodes,
        string ownerPrefix)
    {
        var entries = nodes
            .Where(node => EntryText(node, RecordFields.Name).Length > 0)
            .ToList();
        var takenNested = new HashSet<string>(StringComparer.Ordinal) { ownerPrefix };

        var fields = new List<DomainEventsRenderer.DomainEventField>();

        foreach (var entry in entries)
        {
            fields.Add(DataFieldOf(entry, ownerPrefix, takenNested, topLevel: false));
        }

        return fields;
    }

    /// <summary>
    ///     One typed data field for an aggregate property or nested record member: a hoisted
    ///     standalone <c>Data</c> record for an object entry, a hoisted standalone <c>Row</c>
    ///     record for a list of multi-field or object rows, or a scalar/scalar-list field
    ///     otherwise. The hoisted name joins the holding prefix to the nested segment, so a
    ///     grandchild record carries the full path from the root and stays unique.
    /// </summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="ownerPrefix">The hoisted top-level name prefix of the holding class or record.</param>
    /// <param name="takenNested">The nested type names already reserved in the holding type.</param>
    /// <param name="topLevel">Whether the field sits directly on the aggregate root rather than inside a nested record.</param>
    /// <returns>The typed field.</returns>
    private static DomainEventsRenderer.DomainEventField DataFieldOf(
        JsonElement node,
        string ownerPrefix,
        HashSet<string> takenNested,
        bool topLevel)
    {
        var name = EntryText(node, RecordFields.Name);
        var type = EntryText(node, RecordFields.Type);
        var meaning = EntryText(node, RecordFields.Meaning);
        var meaningOrNull = meaning.Length > 0 ? meaning : null;
        var optional = topLevel
            ? !EntryFlag(node, RecordFields.Required)
            : node.TryGetProperty(RecordFields.Required, out var required) && required.ValueKind == JsonValueKind.False;
        var suffix = optional ? "?" : "";

        if (type == "object")
        {
            var nestedName = SyncNaming.UniqueName(
                SyncNaming.AppendSuffixOnce(SyncNaming.SanitizeConstName(name), "Data"),
                takenNested);
            var hoistedName = SyncNaming.JoinPascalNames(ownerPrefix, nestedName);
            var children = NestedDataFieldsOf(DataChildFieldNodesOf(node) ?? [], hoistedName);

            return new DomainEventsRenderer.DomainEventField(
                name,
                $"{hoistedName}{suffix}",
                null,
                children,
                hoistedName,
                meaningOrNull);
        }

        if (type == "list"
            && node.TryGetProperty(RecordFields.Items, out var item)
            && item.ValueKind == JsonValueKind.Object
            && DataChildFieldNodesOf(item) is { } rows
            && (rows.Count != 1 || EntryText(rows[0], RecordFields.Type) is "object" or "list"))
        {
            var nestedName = SyncNaming.UniqueName(
                SyncNaming.AppendSuffixOnce(SyncNaming.SanitizeConstName(ScaffoldNaming.Singular(name)), "Row"),
                takenNested);
            var hoistedName = SyncNaming.JoinPascalNames(ownerPrefix, nestedName);
            var children = NestedDataFieldsOf(rows, hoistedName);

            return new DomainEventsRenderer.DomainEventField(
                name,
                $"IReadOnlyList<{hoistedName}>{suffix}",
                null,
                children,
                hoistedName,
                meaningOrNull);
        }

        return new DomainEventsRenderer.DomainEventField(
            name,
            DomainEventsRenderer.FieldTypeOf(node) + suffix,
            DomainEventsRenderer.IdentifiesOf(node),
            null,
            null,
            meaningOrNull);
    }

    /// <summary>The object entries in the <c>fields</c> array of one node, or null when the node declares no fields array.</summary>
    /// <param name="node">The object or list-item node as written.</param>
    /// <returns>The child field nodes in record order, or null.</returns>
    private static List<JsonElement>? DataChildFieldNodesOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return fields.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>
    ///     The guards of one aggregate: one per act its allowed transitions name, in
    ///     declaration order, a creation act kept over instance acts of the same name.
    ///     The mapped exception of an act is the one refusal code its trigger maps, when
    ///     exactly one code maps to it. An act whose trigger maps more than one refusal
    ///     code writes no guard, because no record pins the one code it would throw.
    /// </summary>
    /// <param name="model">The built project model holding the moving use case records.</param>
    /// <param name="matrix">The transition matrix of the aggregate.</param>
    /// <param name="codesByTrigger">Every distinct refusal code each trigger maps, by trigger identifier.</param>
    /// <param name="ambiguousTriggers">The triggers whose refusal mapping is ambiguous and whose guard is skipped.</param>
    /// <param name="name">The aggregate name in kebab-case.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <returns>The guards in declaration order.</returns>
    private static List<AggregateTransitionGuardsRenderer.Guard> GuardsOf(
        ProjectModel model,
        AggregateTransitionsRenderer.Matrix matrix,
        Dictionary<string, List<string>> codesByTrigger,
        HashSet<string> ambiguousTriggers,
        string name,
        string pascal)
    {
        var order = new List<string>();
        var rowsByAct = new Dictionary<string, List<AggregateTransitionsRenderer.Row>>(StringComparer.Ordinal);
        var movedByByAct = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var row in matrix.Allowed)
        {
            var movedBy = Naming.StripFragment(row.MovedBy.Trim());
            var act = movedBy.Length > 0
                ? Naming.Pascal(Naming.UseCaseStem(movedBy))
                : "MoveTo" + Naming.Pascal(row.To);

            if (!rowsByAct.TryGetValue(act, out var rows))
            {
                rows = [];
                rowsByAct.Add(act, rows);
                movedByByAct.Add(act, movedBy);
                order.Add(act);
            }

            rows.Add(row);
        }

        var guards = new List<AggregateTransitionGuardsRenderer.Guard>();

        foreach (var act in order)
        {
            var rows = rowsByAct[act];
            var movedBy = movedByByAct[act];
            var creationRow = rows.FirstOrDefault(row => row.From == "-");
            var creation = creationRow is not null;

            if (!creation && ambiguousTriggers.Contains(rows[0].MovedBy.Trim()))
            {
                continue;
            }

            var arguments = ActArgumentsOf(model, movedBy, pascal, creation);
            string? exception = null;

            if (!creation
                && codesByTrigger.TryGetValue(rows[0].MovedBy.Trim(), out var codes)
                && codes.Count == 1)
            {
                exception = DomainExceptionsRenderer.NameOf(name, RefusalNameOf(codes[0]));
            }

            guards.Add(new AggregateTransitionGuardsRenderer.Guard(
                act,
                creation,
                movedBy,
                arguments,
                creation
                    ? []
                    : rows.Where(row => row.From != "-").Select(row => StemOf(row.From)).Distinct(StringComparer.Ordinal).ToList(),
                creation
                    ? [new AggregateTransitionGuardsRenderer.StateMove("-", StemOf(creationRow!.To))]
                    : rows.Where(row => row.From != "-")
                        .Select(row => new AggregateTransitionGuardsRenderer.StateMove(StemOf(row.From), StemOf(row.To)))
                        .Distinct()
                        .ToList(),
                exception,
                creation ? IdExpressionOf(arguments, pascal) : ""));
        }

        return guards;
    }

    /// <summary>The identity expression a creation factory passes to the root constructor: the identity argument when the moving use case states one for this aggregate, otherwise a minted identifier.</summary>
    /// <param name="arguments">The act arguments of the creation.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <returns>The identity expression text.</returns>
    private static string IdExpressionOf(IReadOnlyList<AggregateTransitionGuardsRenderer.ActArgument> arguments, string pascal)
    {
        var identity = arguments.FirstOrDefault(argument =>
            string.Equals(argument.CSharpType, pascal + "Id", StringComparison.Ordinal)
            || string.Equals(argument.CSharpType, pascal + "Id?", StringComparison.Ordinal));

        if (identity is null)
        {
            return $"{pascal}Id.New()";
        }

        var camel = SyncNaming.EscapeIdentifier(SyncNaming.Camel(identity.Name));

        return identity.CSharpType.EndsWith('?')
            ? $"{camel} ?? {pascal}Id.New()"
            : camel;
    }

    /// <summary>The act arguments a moving use case states: every input of a creation, or every input but the loaded identity of an instance act.</summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="movedBy">The moving use case identifier, or empty when the transition names none.</param>
    /// <param name="root">The aggregate root type name.</param>
    /// <param name="creation">Whether the transition creates the aggregate.</param>
    /// <returns>The act arguments in record order; empty when no use case record names them.</returns>
    private static List<AggregateTransitionGuardsRenderer.ActArgument> ActArgumentsOf(ProjectModel model, string movedBy, string root, bool creation)
    {
        if (movedBy.Length == 0
            || !model.ById.TryGetValue(movedBy, out var useCase)
            || useCase.Derived
            || useCase.Type != RecordTypes.UseCase)
        {
            return [];
        }

        var inputs = ScaffoldPlan.ReadInputs(useCase);

        if (!creation)
        {
            var loader = inputs.FirstOrDefault(input => input.Type == "id" && input.Origin == "caller" && ScaffoldNaming.IdType(input.Identifies) == root + "Id")
                ?? inputs.FirstOrDefault(input => input.Type == "id" && ScaffoldNaming.IdType(input.Identifies) == root + "Id");

            inputs = inputs.Where(input => !ReferenceEquals(input, loader)).ToList();
        }

        return inputs
            .Select(input => new AggregateTransitionGuardsRenderer.ActArgument(
                input.Name, ArgumentTypeOf(input), input.Meaning, input.Identifies))
            .ToList();
    }

    /// <summary>The C# type of one act argument, with identities as typed identifiers.</summary>
    /// <param name="argument">The argument to type.</param>
    /// <returns>The C# type name.</returns>
    private static string ArgumentTypeOf(ScaffoldPlan.ScaffoldInput argument)
    {
        if (argument.Type == "id")
        {
            var id = ScaffoldNaming.IdType(argument.Identifies);

            return argument.Required ? id : id + "?";
        }

        if (argument.Type == "list")
        {
            var item = ScaffoldNaming.FieldType(argument.ScalarItem ?? "string", true);

            return ScaffoldNaming.FieldType("list", argument.Required, item);
        }

        return ScaffoldNaming.FieldType(argument.Type, argument.Required);
    }

    /// <summary>
    ///     Every distinct refusal code each trigger of one aggregate maps, by trigger
    ///     identifier: the written refusal results of a trigger use case, the refusal
    ///     result a scenario of that use case ends in, and the refusal code of a rule
    ///     that governs the trigger use case or the aggregate. A trigger with no mapped
    ///     code is absent, so an unmapped trigger stays distinct from an ambiguous one.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <param name="transitions">The transitions the aggregate declares.</param>
    /// <returns>The distinct mapped refusal codes of each trigger that maps at least one.</returns>
    private static Dictionary<string, List<string>> RefusalCodesByTriggerOf(
        ProjectModel model,
        Record aggregate,
        IReadOnlyList<TransitionFact> transitions)
    {
        var byTrigger = new Dictionary<string, List<string>>(StringComparer.Ordinal);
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
            var codes = new List<string>();
            var seenCodes = new HashSet<string>(StringComparer.Ordinal);

            void Add(string? code)
            {
                if (code is { Length: > 0 } && seenCodes.Add(code))
                {
                    codes.Add(code);
                }
            }

            if (model.ById.TryGetValue(trigger, out var triggerRecord)
                && triggerRecord.Type == RecordTypes.UseCase
                && Identifiers.TrySplit(trigger, out _, out _, out var name)
                && name is not null)
            {
                foreach (var homed in model.RecordsByHome[name])
                {
                    if (homed.Type == RecordTypes.Result
                        && !homed.Derived
                        && homed.Field(RecordFields.Outcome) == "refusal")
                    {
                        Add(RefusalCode.Of(homed));
                    }
                    else if (homed.Type == RecordTypes.Scenario)
                    {
                        var resultIds = homed.Ids(RecordFields.Result);

                        if (resultIds.Count > 0
                            && model.ById.TryGetValue(resultIds[0], out var result)
                            && result.Field(RecordFields.Outcome) == "refusal")
                        {
                            Add(RefusalCode.Of(result));
                        }
                    }
                }
            }

            foreach (var rule in model.RecordsOfType(RecordTypes.Rule))
            {
                if (RefusalCode.Of(rule) is { Length: > 0 } ruleCode
                    && IsNotFoundRefusal(model, ruleCode))
                {
                    continue;
                }

                var governs = rule.Ids(RecordFields.Governs);

                if (governs.Contains(trigger, StringComparer.Ordinal)
                    || governs.Contains(aggregate.Id, StringComparer.Ordinal))
                {
                    Add(RefusalCode.Of(rule));
                }
            }

            if (codes.Count > 0)
            {
                byTrigger.Add(trigger, codes);
            }
        }

        return byTrigger;
    }

    /// <summary>
    ///     The refusal code each trigger states explicitly on its transitions, when every
    ///     row for the trigger that states one agrees on one code: the <c>refusal</c> field
    ///     of a transition entry, as a refusal identifier such as
    ///     <c>refusal/lending.copy-not-available</c> or as the bare code such as
    ///     <c>lending.copy-not-available</c>. A trigger whose rows state conflicting codes
    ///     stays absent, so its inferred mapping (and any ambiguity warning) stands.
    /// </summary>
    /// <param name="aggregate">The aggregate record holding the transitions.</param>
    /// <returns>The one explicitly stated refusal code of each trigger that states one unambiguously.</returns>
    private static Dictionary<string, string> ExplicitRefusalsByTriggerOf(Record aggregate)
    {
        var codesByTrigger = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var entry in aggregate.Objects(RecordFields.Transitions))
        {
            var trigger = EntryText(entry, RecordFields.MovedBy).Trim();
            var refusal = SyncNaming.StripFragment(EntryText(entry, RecordFields.Refusal).Trim());

            if (trigger.Length == 0 || refusal.Length == 0)
            {
                continue;
            }

            var code = RefusalCode.CodeOf(refusal);

            if (code is not { Length: > 0 })
            {
                continue;
            }

            if (!codesByTrigger.TryGetValue(trigger, out var codes))
            {
                codes = new HashSet<string>(StringComparer.Ordinal);
                codesByTrigger.Add(trigger, codes);
            }

            codes.Add(code);
        }

        var resolved = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (trigger, codes) in codesByTrigger)
        {
            if (codes.Count == 1)
            {
                resolved.Add(trigger, codes.First());
            }
        }

        return resolved;
    }

    /// <summary>Whether a hand-written non-partial root collides with the generated partial companion: a top-level non-generated type in the aggregate folder carries the root name without <c>partial</c>, so the companion is left to the hand-written type.</summary>
    /// <param name="folder">The Domain folder of the aggregate the companion lands in.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <returns>True when a hand-written non-partial root of the same name stands in the folder.</returns>
    private static bool CollidesWithHandWrittenRoot(string folder, string pascal)
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }

        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.cs"))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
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
                        || declaration.Identifier.ValueText != pascal
                        || declaration.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword))
                    {
                        continue;
                    }

                    return true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }

    /// <summary>
    ///     The hand-written file whose root already owns its lifecycle without declaring a
    ///     guard body hook, when one stands: a top-level part in the aggregate folder
    ///     declares a <c>State</c> property or a constructor, and no part declares a
    ///     partial method whose name ends with <c>Body</c>, so a generated companion would
    ///     duplicate the lifecycle and data the hand-written root owns. Generated files
    ///     from an earlier sync are the standard itself, not an override, and files
    ///     deleted in the active adoption pass never suppress.
    /// </summary>
    /// <param name="folder">The Domain folder of the aggregate the companion lands in.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <returns>The first file declaring the lifecycle the hand-written root owns and its trigger, or null when no hand-written root owns its lifecycle without a body hook.</returns>
    private static (string Path, string Trigger)? HandWrittenLifecycleSuppressorOf(string folder, string pascal)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        string? lifecyclePath = null;
        var lifecyclePartial = false;
        var hasBodyHook = false;

        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.cs"))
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
                        || declaration.Identifier.ValueText != pascal)
                    {
                        continue;
                    }

                    if (lifecyclePath is null
                        && (declaration.Members.OfType<PropertyDeclarationSyntax>()
                                .Any(property => property.Identifier.ValueText == "State")
                            || declaration.Members.OfType<ConstructorDeclarationSyntax>().Any()))
                    {
                        lifecyclePath = file;
                        lifecyclePartial = declaration.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword);
                    }

                    if (!hasBodyHook
                        && declaration.Members.OfType<MethodDeclarationSyntax>()
                            .Any(method => method.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword)
                                && method.Identifier.ValueText.EndsWith("Body", StringComparison.Ordinal)))
                    {
                        hasBodyHook = true;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return hasBodyHook || lifecyclePath is null
            ? null
            : (lifecyclePath, lifecyclePartial ? "partial-companion" : "non-partial-type");
    }

    /// <summary>
    ///     The accessibility text of every hand-written partial body implementation beside
    ///     the companion: a top-level part of the root in the aggregate folder declares a
    ///     partial method whose name ends with <c>Body</c> and carries a body, so the
    ///     generated declaration repeats exactly the accessibility its implementation
    ///     states. A hand-written root that implements its own domain methods without a
    ///     body hook for a guard leaves that guard out of the map, and its generated
    ///     declaration states no accessibility, because an accessibility-modified partial
    ///     method without an implementation part does not compile.
    /// </summary>
    /// <param name="folder">The Domain folder of the aggregate the companion lands in.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <returns>The body implementations by method name, or null when no non-generated part in the folder declares the root.</returns>
    private static Dictionary<string, string>? HandWrittenBodyAccessibilities(string folder, string pascal)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        Dictionary<string, string>? accessibilities = null;

        try
        {
            foreach (var file in Directory.GetFiles(folder, "*.cs"))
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
                        || declaration.Identifier.ValueText != pascal)
                    {
                        continue;
                    }

                    accessibilities ??= new Dictionary<string, string>(StringComparer.Ordinal);

                    foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                    {
                        if (!method.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword)
                            || (method.Body is null && method.ExpressionBody is null)
                            || !method.Identifier.ValueText.EndsWith("Body", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var accessibility = string.Join(
                            " ",
                            method.Modifiers
                                .Select(modifier => modifier.Text)
                                .Where(textOfModifier => textOfModifier is "public" or "private" or "protected" or "internal"));

                        accessibilities[method.Identifier.ValueText] = accessibility;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return accessibilities;
        }

        return accessibilities;
    }

    /// <summary>
    ///     Adds one standalone generated file per hoisted nested data class the typed
    ///     fields carry, recursively: each nested <c>Data</c> or <c>Row</c> class lands in
    ///     its own top-level file in the Values folder of the aggregate, unless a
    ///     hand-written type of the same name already stands there. A field inside a
    ///     hoisted class names the hoisted class of its own nested shape, so every
    ///     generated file holds exactly one top-level type.
    /// </summary>
    /// <param name="fields">The typed fields to walk, in record order.</param>
    /// <param name="pascal">The root type name in PascalCase, for fall-back summaries.</param>
    /// <param name="aggregateId">The aggregate identifier, such as aggregate/lending.loan, carried as the <c>#data</c> trace mark of every hoisted class.</param>
    /// <param name="module">The kebab-case module of the aggregate.</param>
    /// <param name="moduleNamespace">The namespace of the module the root belongs to.</param>
    /// <param name="plural">The plural aggregate folder name in PascalCase.</param>
    /// <param name="valuesFolder">The Values folder the standalone classes land in.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emitted">The hoisted type names already emitted for this aggregate.</param>
    private static void AddStandaloneDataRecords(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string pascal,
        string aggregateId,
        string module,
        string moduleNamespace,
        string plural,
        string valuesFolder,
        ProjectModel model,
        SyncTarget target,
        List<SyncedFile> files,
        HashSet<string> emitted)
    {
        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            var typeName = field.NestedTypeName;

            if (emitted.Add(typeName))
            {
                if (!CurrentOptions.BypassSuppression
                    && HandWrittenValuesSuppressorOf(valuesFolder, typeName) is { } valuesSuppressor)
                {
                    RecordAudit(new SyncAuditEntry(
                        target.Kind,
                        module,
                        aggregateId,
                        RelativeTo(model.Config.Root, Path.Combine(valuesFolder, $"{typeName}.generated.cs")),
                        "suppressed",
                        RelativeTo(model.Config.Root, valuesSuppressor),
                        "non-partial-type",
                        $"Hand-written value record '{typeName}' suppresses the generated standalone record."));
                }
                else
                {
                    var summary = DataRecordSummaryOf(field, pascal);
                    var shallow = field.NestedFields
                        .Select(child => new DomainEventsRenderer.DomainEventField(child.Name, child.CSharpType, child.Identifies))
                        .ToList();
                    var usings = FieldUsingsOf(shallow, moduleNamespace, model, target);

                    files.Add(new SyncedFile(
                        Path.Combine(valuesFolder, $"{typeName}.generated.cs"),
                        AggregateTransitionGuardsRenderer.RenderNestedRecordDotnet(
                            typeName,
                            field.NestedFields,
                            summary,
                            moduleNamespace + ".Domain." + plural + ".Values",
                            usings,
                            aggregateId)));
                }
            }

            AddStandaloneDataRecords(field.NestedFields, pascal, aggregateId, module, moduleNamespace, plural, valuesFolder, model, target, files, emitted);
        }
    }

    /// <summary>The summary of one hoisted data class: the meaning its field states, or a composed sentence naming its singular field entry and the aggregate root carrying it when the field states no meaning.</summary>
    /// <param name="field">The field carrying the hoisted class.</param>
    /// <param name="pascal">The root type name in PascalCase.</param>
    /// <returns>The class summary text.</returns>
    private static string DataRecordSummaryOf(DomainEventsRenderer.DomainEventField field, string pascal) =>
        field.Meaning is { Length: > 0 } meaning
            ? meaning
            : $"One {HumanizedSingularDataField(field.Name)} entry carried by {pascal}.";

    /// <summary>The field name as spaced lowercase words, such as pickup notice for pickupNotice, or value when no word survives.</summary>
    /// <param name="name">The data field name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string HumanizedDataField(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>The singular field name as spaced lowercase words, such as hold history for holdHistories, or value when no word survives.</summary>
    /// <param name="name">The data field name as written.</param>
    /// <returns>The humanized singular name text.</returns>
    private static string HumanizedSingularDataField(string name) => HumanizedDataField(SyncNaming.Singular(name));

    /// <summary>The hand-written file suppressing one hoisted standalone class, when a hand-written type with the hoisted name already stands in the Values folder, so the generated standalone class must not duplicate it.</summary>
    /// <param name="valuesFolder">The Values folder of the aggregate.</param>
    /// <param name="typeName">The hoisted top-level type name.</param>
    /// <returns>The first non-generated file under the folder declaring a top-level type of that name, or null when none stands.</returns>
    private static string? HandWrittenValuesSuppressorOf(string valuesFolder, string typeName)
    {
        if (!Directory.Exists(valuesFolder))
        {
            return null;
        }

        try
        {
            foreach (var file in Directory.GetFiles(valuesFolder, "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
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
                    if (declaration.Parent is not TypeDeclarationSyntax
                        && declaration.Identifier.ValueText == typeName)
                    {
                        return file;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>The using namespaces one root companion needs, in sorted order: the kernel domain contract, the identifier folder of the root, its states and exceptions folders when it uses them, its Values folder when a hoisted standalone class is referenced, and the namespaces its typed fields and act arguments need.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <param name="name">The aggregate name in kebab-case.</param>
    /// <param name="moduleNamespace">The namespace of the module the root belongs to.</param>
    /// <param name="plural">The plural aggregate folder name in PascalCase.</param>
    /// <param name="dataFields">The rendered typed data fields of the root.</param>
    /// <param name="guards">The guards of the root.</param>
    /// <param name="initialState">The initial state stem, or null when the aggregate declares no states.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static List<string> UsingsOf(
        ProjectModel model,
        SyncTarget target,
        string module,
        string name,
        string moduleNamespace,
        string plural,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> dataFields,
        IReadOnlyList<AggregateTransitionGuardsRenderer.Guard> guards,
        string? initialState)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            moduleNamespace.Split('.')[0] + ".Kernel.Domain",
            TypedIdNamespaceOf(model, target, module, name),
        };

        if (initialState is not null)
        {
            usings.Add(moduleNamespace + ".Domain." + plural + ".States");
        }

        var active = guards;

        if (active.Any(guard => guard.RefusalException is not null))
        {
            usings.Add(moduleNamespace + ".Domain." + plural + ".Exceptions");
        }

        if (active.Any(guard => !guard.Creation && guard.RefusalException is null && guard.AllowedFromStates.Count > 0 && initialState is not null))
        {
            usings.Add("System");
        }

        if (dataFields.Any(field => field.NestedFields is not null))
        {
            usings.Add(moduleNamespace + ".Domain." + plural + ".Values");
        }

        var shallowDataFields = dataFields
            .Select(field => new DomainEventsRenderer.DomainEventField(field.Name, field.CSharpType, field.Identifies))
            .ToList();
        var fields = shallowDataFields
            .Concat(active.SelectMany(guard => guard.Arguments)
                .Select(argument => new DomainEventsRenderer.DomainEventField(
                    argument.Name,
                    argument.CSharpType.TrimEnd('?'),
                    argument.Identifies)))
            .ToList();
        usings.UnionWith(FieldUsingsOf(fields, moduleNamespace, model, target));

        return [.. usings];
    }
}
#pragma warning restore SA1402
