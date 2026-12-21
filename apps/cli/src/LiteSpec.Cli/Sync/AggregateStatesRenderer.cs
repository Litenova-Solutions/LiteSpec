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
///     Renders the aggregate states the records declare: one abstract record per
///     aggregate, holding the stable code of every state and the <c>TryFromCode</c> /
///     <c>FromCode</c> factories that read a state back from its code, with one sealed
///     record per declared state in its own generated file beside the base file, each
///     one overriding <c>Code</c> with the constant of its state. Payload-bearing
///     state cases emit <c>TryFromCode</c>-only
///     without constructing payload cases from codes alone. Payload fields carry an
///     explicit stable JSON property name and inclusion hook, so the member names in
///     the stored document stay fixed across state transitions under any serializer
///     naming policy and raw JSONB lookups over the document keep reading them.
///     Nested payload records render as standalone top-level sealed classes in the
///     same namespace, one per generated file, and state cases name them unqualified.
///     Every generated type carries the <c>implements</c> mark of its aggregate
///     identifier with the <c>state</c> facet.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class AggregateStatesRenderer
{
    /// <summary>One lifecycle state an aggregate record declares: its name, its meaning, whether it carries payload fields, and the payload fields its record states.</summary>
    /// <param name="Name">The state name, such as Active or OnLoan.</param>
    /// <param name="Meaning">What makes the state true, from the record.</param>
    /// <param name="HasPayload">Whether the state case carries payload data that cannot be constructed from a code string alone.</param>
    /// <param name="Fields">The payload fields the state entry declares in its <c>fields</c> list, in record order, or null when the state carries none.</param>
    public sealed record State(
        string Name,
        string Meaning,
        bool HasPayload = false,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? Fields = null)
    {
        /// <summary>Gets a value indicating whether the state carries payload data, from its declared fields or an explicit payload flag.</summary>
        public bool CarriesPayload => HasPayload || Fields is { Count: > 0 };
    }

    /// <summary>One generated aggregate states file: the type it declares, its file name, and its C# text.</summary>
    /// <param name="TypeName">The single top-level type the file declares, such as LoanState or LoanActiveState.</param>
    /// <param name="FileName">The file name the file lands under, such as LoanState.generated.cs.</param>
    /// <param name="Content">The file text with LF line endings.</param>
    public sealed record GeneratedStateFile(string TypeName, string FileName, string Content);

    /// <summary>One declared state case resolved for rendering: its state, its code constant, its code, and its sealed type name.</summary>
    /// <param name="State">The declared state the arm renders.</param>
    /// <param name="Constant">The base code constant name, such as ActiveCode.</param>
    /// <param name="Code">The stable kebab-case code, such as active.</param>
    /// <param name="SealedName">The sealed case type name, such as LoanActiveState.</param>
    private sealed record StateArm(State State, string Constant, string Code, string SealedName);


    /// <summary>
    ///     Renders one aggregate's states as C#: an abstract record with one public
    ///     const string per state holding the state's code in kebab-case, the abstract
    ///     <c>Code</c> property every sealed state record overrides, <c>TryFromCode</c> and
    ///     optional <c>FromCode</c> factories, and one sealed record per declared state.
    /// </summary>
    /// <param name="aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as expense.</param>
    /// <param name="states">The aggregate's declared states.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier usings for payload fields; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements marks, such as aggregate/lending.loan, or null to form it from the aggregate name alone.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(
        string aggregate,
        IReadOnlyList<State> states,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null,
        string? aggregateId = null)
    {
        var pascal = SyncNaming.ModulePascal(aggregate);
        var kebab = Naming.Kebab(aggregate);
        var resolvedAggregateId = ResolveAggregateId(aggregateId, aggregate);
        var ordered = OrderedStates(states);
        var hasPayload = ordered.Any(state => state.CarriesPayload);
        var emitFromCode = !hasPayload;

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        var usings = new SortedSet<string>(StringComparer.Ordinal);

        if (emitFromCode)
        {
            usings.Add("System");
        }

        usings.Add("System.Diagnostics.CodeAnalysis");

        var allPayloadFields = ordered.SelectMany(state => state.Fields ?? []).ToList();

        if (allPayloadFields.Count > 0)
        {
            usings.Add("System.Text.Json.Serialization");
            usings.UnionWith(model is not null
                ? SyncPlan.FieldUsingsOf(allPayloadFields, @namespace, model, target)
                : SyncPlan.FieldUsingsOf(allPayloadFields, @namespace));
        }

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
        lines.Add($"/// <summary>The lifecycle states of one {SyncNaming.EscapeXml(kebab)}.</summary>");
        lines.Add(SyncNaming.ImplementsLine(resolvedAggregateId, "state"));
        lines.Add($"internal abstract record {pascal}State");
        lines.Add("{");

        lines.Add("    /// <summary>The stable code the store carries for the state.</summary>");
        lines.Add("    public abstract string Code { get; }");

        var arms = StateArmsOf(pascal, ordered);

        foreach (var arm in arms)
        {
            lines.Add("");

            if (arm.State.Meaning.Length > 0)
            {
                lines.AddRange(SyncNaming.XmlDocLines(arm.State.Meaning, "    "));
            }
            else
            {
                lines.Add($"    /// <summary>The \"{SyncNaming.EscapeXml(arm.Code)}\" state.</summary>");
            }

            lines.Add($"    public const string {arm.Constant} = \"{SyncNaming.EscapeLiteral(arm.Code)}\";");
        }

        var constructible = arms.Where(arm => !arm.State.CarriesPayload).ToList();

        lines.Add("");
        lines.Add("    /// <summary>Tries to read a state back from its stored code.</summary>");
        lines.Add("    /// <param name=\"code\">The stored code.</param>");
        lines.Add("    /// <param name=\"result\">The state the code names, or null when the code is unknown or carries a payload.</param>");
        lines.Add($"    /// <returns>True when the code names a constructible {SyncNaming.EscapeXml(kebab)} state.</returns>");
        lines.Add($"    public static bool TryFromCode(string? code, [NotNullWhen(true)] out {pascal}State? result)");
        lines.Add("    {");

        if (constructible.Count == 0)
        {
            lines.Add("        result = null;");
            lines.Add("        return false;");
        }
        else
        {
            lines.Add("        result = code switch");
            lines.Add("        {");

            foreach (var arm in constructible)
            {
                lines.Add($"            {arm.Constant} => new {arm.SealedName}(),");
            }

            lines.Add("            _ => null,");
            lines.Add("        };");
            lines.Add("");
            lines.Add("        return result is not null;");
        }

        lines.Add("    }");

        if (emitFromCode)
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a state back from its stored code.</summary>");
            lines.Add("    /// <param name=\"code\">The stored code.</param>");
            lines.Add("    /// <returns>The state the code names.</returns>");
            lines.Add($"    /// <exception cref=\"ArgumentException\">The code names no {SyncNaming.EscapeXml(kebab)} state.</exception>");
            lines.Add($"    public static {pascal}State FromCode(string code) =>");
            lines.Add("        TryFromCode(code, out var result)");
            lines.Add("            ? result");
            lines.Add($"            : throw new ArgumentException($\"The {SyncNaming.EscapeLiteral(kebab)} state '{{code}}' is unknown.\", nameof(code));");
        }

        lines.Add("}");

        foreach (var arm in arms)
        {
            lines.Add("");
            AddCaseLines(lines, pascal, kebab, arm, "", resolvedAggregateId);

            foreach (var payload in NestedPayloadsOf(arm.State.Fields ?? [], arm.SealedName, arm.SealedName))
            {
                lines.Add("");
                AddStandalonePayloadLines(lines, payload, resolvedAggregateId);
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders one aggregate's state base as C#: an abstract record with one public
    ///     const string per state, the abstract <c>Code</c> property, and the
    ///     <c>TryFromCode</c> and optional <c>FromCode</c> factories. The sealed case
    ///     records render in their own files by <c>RenderCaseDotnet</c>.
    /// </summary>
    /// <param name="aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as expense.</param>
    /// <param name="states">The aggregate's declared states.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements mark, such as aggregate/lending.loan, or null to form it from the aggregate name alone.</param>
    /// <returns>The base file text with LF line endings.</returns>
    public static string RenderBaseDotnet(
        string aggregate,
        IReadOnlyList<State> states,
        string @namespace,
        string? aggregateId = null)
    {
        var pascal = SyncNaming.ModulePascal(aggregate);
        var kebab = Naming.Kebab(aggregate);
        var resolvedAggregateId = ResolveAggregateId(aggregateId, aggregate);
        var ordered = OrderedStates(states);
        var arms = StateArmsOf(pascal, ordered);
        var emitFromCode = !ordered.Any(state => state.CarriesPayload);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        var usings = new SortedSet<string>(StringComparer.Ordinal);

        if (emitFromCode)
        {
            usings.Add("System");
        }

        usings.Add("System.Diagnostics.CodeAnalysis");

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
        lines.Add($"/// <summary>The lifecycle states of one {SyncNaming.EscapeXml(kebab)}.</summary>");
        lines.Add(SyncNaming.ImplementsLine(resolvedAggregateId, "state"));
        lines.Add($"internal abstract record {pascal}State");
        lines.Add("{");

        lines.Add("    /// <summary>The stable code the store carries for the state.</summary>");
        lines.Add("    public abstract string Code { get; }");

        foreach (var arm in arms)
        {
            lines.Add("");

            if (arm.State.Meaning.Length > 0)
            {
                lines.AddRange(SyncNaming.XmlDocLines(arm.State.Meaning, "    "));
            }
            else
            {
                lines.Add($"    /// <summary>The \"{SyncNaming.EscapeXml(arm.Code)}\" state.</summary>");
            }

            lines.Add($"    public const string {arm.Constant} = \"{SyncNaming.EscapeLiteral(arm.Code)}\";");
        }

        var constructible = arms.Where(arm => !arm.State.CarriesPayload).ToList();

        lines.Add("");
        lines.Add("    /// <summary>Tries to read a state back from its stored code.</summary>");
        lines.Add("    /// <param name=\"code\">The stored code.</param>");
        lines.Add("    /// <param name=\"result\">The state the code names, or null when the code is unknown or carries a payload.</param>");
        lines.Add($"    /// <returns>True when the code names a constructible {SyncNaming.EscapeXml(kebab)} state.</returns>");
        lines.Add($"    public static bool TryFromCode(string? code, [NotNullWhen(true)] out {pascal}State? result)");
        lines.Add("    {");

        if (constructible.Count == 0)
        {
            lines.Add("        result = null;");
            lines.Add("        return false;");
        }
        else
        {
            lines.Add("        result = code switch");
            lines.Add("        {");

            foreach (var arm in constructible)
            {
                lines.Add($"            {arm.Constant} => new {arm.SealedName}(),");
            }

            lines.Add("            _ => null,");
            lines.Add("        };");
            lines.Add("");
            lines.Add("        return result is not null;");
        }

        lines.Add("    }");

        if (emitFromCode)
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a state back from its stored code.</summary>");
            lines.Add("    /// <param name=\"code\">The stored code.</param>");
            lines.Add("    /// <returns>The state the code names.</returns>");
            lines.Add($"    /// <exception cref=\"ArgumentException\">The code names no {SyncNaming.EscapeXml(kebab)} state.</exception>");
            lines.Add($"    public static {pascal}State FromCode(string code) =>");
            lines.Add("        TryFromCode(code, out var result)");
            lines.Add("            ? result");
            lines.Add($"            : throw new ArgumentException($\"The {SyncNaming.EscapeLiteral(kebab)} state '{{code}}' is unknown.\", nameof(code));");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders one declared state case as C#: the single sealed record of that case
    ///     deriving from the state base, overriding <c>Code</c> with its constant, and
    ///     carrying its payload fields when it declares any.
    /// </summary>
    /// <param name="aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as expense.</param>
    /// <param name="states">The aggregate's declared states, holding every state so the case constant stays unique.</param>
    /// <param name="state">The declared state to render.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier usings for payload fields; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements marks, such as aggregate/lending.loan, or null to form it from the aggregate name alone.</param>
    /// <returns>The case file text with LF line endings.</returns>
    /// <exception cref="ArgumentException">The state is not one of the declared states.</exception>
    public static string RenderCaseDotnet(
        string aggregate,
        IReadOnlyList<State> states,
        State state,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null,
        string? aggregateId = null)
    {
        var pascal = SyncNaming.ModulePascal(aggregate);
        var kebab = Naming.Kebab(aggregate);
        var resolvedAggregateId = ResolveAggregateId(aggregateId, aggregate);
        var arms = StateArmsOf(pascal, OrderedStates(states));
        var code = Naming.Kebab(state.Name);
        var arm = arms.FirstOrDefault(candidate => string.Equals(candidate.Code, code, StringComparison.Ordinal))
            ?? throw new ArgumentException($"The state '{state.Name}' is not one of the declared states.", nameof(state));

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        var usings = PayloadUsingsOf(arm.State.Fields ?? [], @namespace, model, target);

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
        AddCaseLines(lines, pascal, kebab, arm, "", resolvedAggregateId);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders one aggregate's states as one generated file per type: the base file
    ///     first, then one sealed case file per declared state in code order, each
    ///     followed by one standalone file per nested payload record the case carries,
    ///     recursively, each in the same namespace.
    /// </summary>
    /// <param name="aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as expense.</param>
    /// <param name="states">The aggregate's declared states.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier usings for payload fields; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements marks, such as aggregate/lending.loan, or null to form it from the aggregate name alone.</param>
    /// <returns>The generated files: the base file, then one case file per declared state, each followed by its nested payload files.</returns>
    public static IReadOnlyList<GeneratedStateFile> RenderFiles(
        string aggregate,
        IReadOnlyList<State> states,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null,
        string? aggregateId = null)
    {
        var pascal = SyncNaming.ModulePascal(aggregate);
        var resolvedAggregateId = ResolveAggregateId(aggregateId, aggregate);
        var files = new List<GeneratedStateFile>
        {
            new(pascal + "State", pascal + "State.generated.cs", RenderBaseDotnet(aggregate, states, @namespace, resolvedAggregateId)),
        };

        foreach (var arm in StateArmsOf(pascal, OrderedStates(states)))
        {
            files.Add(new GeneratedStateFile(
                arm.SealedName,
                arm.SealedName + ".generated.cs",
                RenderCaseDotnet(aggregate, states, arm.State, @namespace, model, target, resolvedAggregateId)));

            foreach (var payload in NestedPayloadsOf(arm.State.Fields ?? [], arm.SealedName, arm.SealedName))
            {
                files.Add(RenderStandalonePayloadFile(payload, @namespace, model, target, resolvedAggregateId));
            }
        }

        return files;
    }

    /// <summary>The sealed case type name of one state: the aggregate name and the state stem joined with seam deduplication and the State suffix stated once, such as LoanActiveState.</summary>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="stateStem">The state name in PascalCase.</param>
    /// <returns>The sealed case type name.</returns>
    internal static string SealedNameOf(string pascal, string stateStem) =>
        SyncNaming.AppendSuffixOnce(SyncNaming.JoinPascalNames(pascal, stateStem), "State");

    /// <summary>The rendering arms of the ordered states: one per state, each with its unique code constant and its sealed case type name.</summary>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="ordered">The declared states in code order.</param>
    /// <returns>The rendering arms in code order.</returns>
    private static List<StateArm> StateArmsOf(string pascal, IReadOnlyList<State> ordered)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var arms = new List<StateArm>();

        foreach (var state in ordered)
        {
            var stem = SyncNaming.SanitizeConstName(state.Name);
            var constant = SyncNaming.UniqueName(stem + "Code", taken);
            arms.Add(new StateArm(state, constant, Naming.Kebab(state.Name), SealedNameOf(pascal, stem)));
        }

        return arms;
    }

    /// <summary>Adds one sealed state case: its documentation, then the payload case over its declared fields or the simple record overriding <c>Code</c> with its constant.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="kebab">The aggregate name in kebab-case.</param>
    /// <param name="arm">The case arm to add.</param>
    /// <param name="indent">The indentation of the case declaration.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements mark.</param>
    private static void AddCaseLines(
        List<string> lines,
        string pascal,
        string kebab,
        StateArm arm,
        string indent,
        string aggregateId)
    {
        if (arm.State.Meaning.Length > 0)
        {
            lines.AddRange(SyncNaming.XmlDocLines(arm.State.Meaning, indent));
        }
        else
        {
            lines.Add($"{indent}/// <summary>The \"{SyncNaming.EscapeXml(arm.Code)}\" state of one {SyncNaming.EscapeXml(kebab)}.</summary>");
        }

        lines.Add($"{indent}{SyncNaming.ImplementsLine(aggregateId, "state")}");

        if (arm.State.Fields is { Count: > 0 } payloadFields)
        {
            AddPayloadCase(lines, payloadFields, indent, arm.SealedName, pascal + "State", arm.Constant);
        }
        else
        {
            lines.Add($"{indent}internal sealed record {arm.SealedName} : {pascal}State");
            lines.Add($"{indent}{{");
            lines.Add($"{indent}    /// <inheritdoc />");
            lines.Add($"{indent}    public override string Code => {arm.Constant};");
            lines.Add($"{indent}}}");
        }
    }

    /// <summary>The using namespaces one payload case needs: the JSON serialization namespace beside the field type usings its direct fields resolve to.</summary>
    /// <param name="fields">The payload fields of the one case.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="model">The built project model, or null for the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The using namespace names in sorted order; empty when the case carries no payload fields.</returns>
    private static SortedSet<string> PayloadUsingsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string @namespace,
        ProjectModel? model,
        SyncTarget? target)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        if (fields.Count > 0)
        {
            usings.Add("System.Text.Json.Serialization");
            usings.UnionWith(DirectFieldUsingsOf(fields, @namespace, model, target));
        }

        return usings;
    }

    /// <summary>The using namespaces the direct fields of one record need, without the usings of the nested records they carry: those records render in their own files and carry their own usings.</summary>
    /// <param name="fields">The fields of the one record.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="model">The built project model, or null for the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static SortedSet<string> DirectFieldUsingsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string @namespace,
        ProjectModel? model,
        SyncTarget? target)
    {
        var direct = fields.Select(field => field with { NestedFields = null }).ToList();
        var usings = new SortedSet<string>(StringComparer.Ordinal);
        usings.UnionWith(model is not null
            ? SyncPlan.FieldUsingsOf(direct, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(direct, @namespace));

        return usings;
    }

    /// <summary>Adds one payload-bearing sealed state case: a positional record over its declared fields deriving from the state base, each field under its stable JSON property name with an explicit inclusion hook, overriding <c>Code</c> in its body. The nested records its object and multi-field list fields carry render as standalone top-level records beside the case, and the case names them unqualified.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="fields">The payload fields the case carries, in record order.</param>
    /// <param name="indent">The indentation of the case declaration.</param>
    /// <param name="sealedName">The case type name.</param>
    /// <param name="baseName">The state base type name.</param>
    /// <param name="constant">The code constant the case overrides <c>Code</c> with.</param>
    private static void AddPayloadCase(
        List<string> lines,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string indent,
        string sealedName,
        string baseName,
        string constant)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var takenJsonNames = new HashSet<string>(StringComparer.Ordinal);
        lines.Add($"{indent}internal sealed record {sealedName}(");

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];
            var parameter = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
            var jsonName = SyncNaming.UniqueName(field.Name, takenJsonNames);
            var comma = index + 1 < fields.Count ? "," : $") : {baseName}";
            lines.Add($"{indent}    [property: JsonPropertyName(\"{SyncNaming.EscapeLiteral(jsonName)}\")]");
            lines.Add($"{indent}    [property: JsonInclude]");
            lines.Add($"{indent}    {StandaloneTypeOf(field, sealedName)} {parameter}{comma}");
        }

        lines.Add($"{indent}{{");
        lines.Add($"{indent}    /// <inheritdoc />");
        lines.Add($"{indent}    public override string Code => {constant};");
        lines.Add($"{indent}}}");
    }

    /// <summary>One nested payload record hoisted out of its holding record to a standalone top-level record: its standalone type name, the field carrying it, and the simple name of the record that field declared it under, for its summary fallback.</summary>
    /// <param name="StandaloneName">The standalone type name, the holding record name followed by the nested record name, such as LoanHeldStateHoldDetails.</param>
    /// <param name="Field">The field carrying the nested record.</param>
    /// <param name="OwnerName">The simple name of the record the field declared the nested record under, such as the state case name.</param>
    private sealed record NestedPayloadRecord(
        string StandaloneName,
        DomainEventsRenderer.DomainEventField Field,
        string OwnerName);

    /// <summary>The nested payload records the fields carry, recursively and in field order: each record precedes the records its own fields carry, named by the standalone name of its holding record followed by its nested record name.</summary>
    /// <param name="fields">The fields of the holding record.</param>
    /// <param name="holderName">The standalone name of the holding record, prefixing every nested record name collected here.</param>
    /// <param name="ownerName">The simple name of the holding record, for the summary fallback of its direct nested records.</param>
    /// <returns>The nested payload records in depth-first field order.</returns>
    private static List<NestedPayloadRecord> NestedPayloadsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string holderName,
        string ownerName)
    {
        var payloads = new List<NestedPayloadRecord>();

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            var standaloneName = holderName + field.NestedTypeName;
            payloads.Add(new NestedPayloadRecord(standaloneName, field, ownerName));
            payloads.AddRange(NestedPayloadsOf(field.NestedFields, standaloneName, field.NestedTypeName));
        }

        return payloads;
    }

    /// <summary>The rendered type of one field in its holding record: the unqualified standalone name of the nested record it carries, as a list element when the field is a list of rows, or its declared type unchanged when it carries no nested record.</summary>
    /// <param name="field">The field to render the type of.</param>
    /// <param name="holderName">The standalone name of the record holding the field.</param>
    /// <returns>The rendered field type text.</returns>
    private static string StandaloneTypeOf(DomainEventsRenderer.DomainEventField field, string holderName)
    {
        if (field.NestedFields is null
            || field.NestedTypeName is null
            || !field.CSharpType.Contains(field.NestedTypeName, StringComparison.Ordinal))
        {
            return field.CSharpType;
        }

        var standaloneName = holderName + field.NestedTypeName;
        var nullable = field.CSharpType.EndsWith('?') ? "?" : "";

        return field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal)
            ? $"IReadOnlyList<{standaloneName}>{nullable}"
            : standaloneName + nullable;
    }

    /// <summary>Adds one standalone nested payload sealed class: its summary and its <c>state</c> implements mark, an explicit constructor holding one documented parameter per payload field in field order, and one documented init property per field, each under its stable JSON property name with an explicit inclusion hook on the property, naming any nested record a field carries by its standalone name.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="payload">The nested payload record to add.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements mark.</param>
    private static void AddStandalonePayloadLines(List<string> lines, NestedPayloadRecord payload, string aggregateId)
    {
        var field = payload.Field;
        var summary = field.Meaning is { Length: > 0 } meaning
            ? meaning
            : $"{field.NestedTypeName} of {payload.OwnerName}.";
        var children = field.NestedFields ?? [];

        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            payload.StandaloneName,
            summary,
            [SyncNaming.ImplementsLine(aggregateId, "state")],
            PayloadPropertiesOf(children, payload.StandaloneName)));

        lines.AddRange(classLines);
    }

    /// <summary>The documented properties of one standalone payload sealed class: one init property per payload field in field order, each property name deduped among its siblings, each constructor parameter in camelCase, each meaning taken from the field or composed from its humanized name when the field states none, and each stable JSON name deduped among the properties.</summary>
    /// <param name="fields">The payload fields the class carries, in record order.</param>
    /// <param name="holderName">The standalone name of the record holding the fields, naming any nested record a field carries.</param>
    /// <returns>The data class properties, in field order.</returns>
    private static List<SyncNaming.DataClassProperty> PayloadPropertiesOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string holderName)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var takenJsonNames = new HashSet<string>(StringComparer.Ordinal);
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
            var jsonName = SyncNaming.UniqueName(field.Name, takenJsonNames);
            var meaning = field.Meaning is { Length: > 0 } fieldMeaning
                ? fieldMeaning
                : $"The {Humanized(field.Name)}.";
            properties.Add(new SyncNaming.DataClassProperty(
                propertyName,
                parameterName,
                StandaloneTypeOf(field, holderName),
                meaning,
                Attributes:
                [
                    $"[JsonPropertyName(\"{SyncNaming.EscapeLiteral(jsonName)}\")]",
                    "[JsonInclude]",
                ]));
        }

        return properties;
    }

    /// <summary>The field name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The field name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string Humanized(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>Renders one standalone nested payload sealed class as its own generated file: the single top-level class of that file, in the case namespace, with the usings its direct fields need trimmed against its rendered body.</summary>
    /// <param name="payload">The nested payload record to render.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="model">The built project model, or null for the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <param name="aggregateId">The aggregate record identifier for the implements mark.</param>
    /// <returns>The generated file: the standalone type name, its file name, and its C# text.</returns>
    private static GeneratedStateFile RenderStandalonePayloadFile(
        NestedPayloadRecord payload,
        string @namespace,
        ProjectModel? model,
        SyncTarget? target,
        string aggregateId)
    {
        var children = payload.Field.NestedFields ?? [];
        var payloadLines = new List<string>();
        AddStandalonePayloadLines(payloadLines, payload, aggregateId);

        var candidates = new List<string>();

        if (children.Count > 0)
        {
            candidates.Add("System.Text.Json.Serialization");
            candidates.AddRange(DirectFieldUsingsOf(children, @namespace, model, target));
        }

        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', payloadLines), @namespace);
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
        lines.AddRange(payloadLines);

        return new GeneratedStateFile(
            payload.StandaloneName,
            payload.StandaloneName + ".generated.cs",
            SyncNaming.JoinLines(lines));
    }

    /// <summary>The aggregate record identifier for the implements marks: the stated identifier stripped of any fragment, or the identifier formed from the aggregate name alone, as the typed identifiers render it.</summary>
    /// <param name="aggregateId">The stated aggregate record identifier, or null.</param>
    /// <param name="aggregate">The aggregate name in kebab-case.</param>
    /// <returns>The aggregate record identifier.</returns>
    private static string ResolveAggregateId(string? aggregateId, string aggregate) =>
        aggregateId is { Length: > 0 } ? SyncNaming.StripFragment(aggregateId) : AggregateIdOf(aggregate);

    /// <summary>The aggregate name segment of an aggregate name or record identifier: the name segment when the value is a record identifier, otherwise the value unchanged.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case or its full record identifier, such as aggregate/lending.loan.</param>
    /// <returns>The aggregate name in kebab-case.</returns>
    private static string NameOf(string aggregate) =>
        Identifiers.TrySplit(SyncNaming.StripFragment(aggregate), out _, out _, out var name) && name.Length > 0
            ? name
            : aggregate;

    /// <summary>The aggregate record identifier of an aggregate name or record identifier: the bare identifier when the value already is one, otherwise the aggregate identifier formed from the name alone.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case or its full record identifier, such as aggregate/lending.loan.</param>
    /// <returns>The aggregate record identifier for the implements marks.</returns>
    private static string AggregateIdOf(string aggregate)
    {
        var bare = SyncNaming.StripFragment(aggregate);
        return bare.Contains('/') ? bare : $"aggregate/{Naming.Kebab(NameOf(bare))}";
    }

    /// <summary>
    ///     The declared states in code order, one entry per code: a state with no usable
    ///     name drops out, and names that kebab to one code keep the first in name order,
    ///     so the rendered constants and switch arms stay unique in any declaration order.
    /// </summary>
    /// <param name="states">The aggregate's declared states.</param>
    /// <returns>The states in ordinal code order, one per code.</returns>
    private static List<State> OrderedStates(IReadOnlyList<State> states)
    {
        var ordered = new List<State>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var state in states
            .Where(state => state.Name.Trim().Length > 0)
            .OrderBy(state => Naming.Kebab(state.Name), StringComparer.Ordinal)
            .ThenBy(state => state.Name, StringComparer.Ordinal)
            .ThenBy(state => state.Meaning, StringComparer.Ordinal))
        {
            if (taken.Add(Naming.Kebab(state.Name)))
            {
                ordered.Add(state);
            }
        }

        return ordered;
    }
}

/// <summary>The aggregate state part of the sync plan: collects one generated base file and one generated case file per declared state of each aggregate record in its owning module.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated aggregate state files in each aggregate's owning module: the base file, one case file per declared state, and one standalone file per nested payload record a case carries, each suppressed on its own when a hand-written file declares its type.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectAggregateStates(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is not null)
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

            var entries = record.Objects(RecordFields.States)
                .Where(entry => (StateFieldOf(entry, RecordFields.Name) ?? "").Length > 0)
                .ToList();
            var states = entries
                .Select(entry => new AggregateStatesRenderer.State(
                    StateFieldOf(entry, RecordFields.Name) ?? "",
                    StateFieldOf(entry, RecordFields.Meaning) ?? ""))
                .ToList();

            if (states.Count == 0)
            {
                continue;
            }

            var plural = Naming.PluralPascal(name);
            var pascal = SyncNaming.ModulePascal(name);
            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Domain",
                plural,
                "States");
            var statesNamespace =
                ResolveModuleNamespaceBase(target.Namespace, module) + ".Domain." + plural + ".States";

            var declaredStates = WithDeclaredFields(entries, pascal);
            var stateFiles = AggregateStatesRenderer.RenderFiles(
                name,
                declaredStates,
                statesNamespace,
                model,
                target,
                record.Id);
            var suppressors = CurrentOptions.BypassSuppression
                ? new Dictionary<string, (string Path, string Trigger)>(StringComparer.Ordinal)
                : HandWrittenStateSuppressorsOf(folder, stateFiles.Select(file => file.TypeName));

            foreach (var stateFile in stateFiles)
            {
                var targetPath = Path.Combine(folder, stateFile.FileName);

                if (suppressors.TryGetValue(stateFile.TypeName, out var suppressor))
                {
                    RecordAudit(new SyncAuditEntry(
                        target.Kind,
                        module,
                        record.Id,
                        RelativeTo(model.Config.Root, targetPath),
                        "suppressed",
                        RelativeTo(model.Config.Root, suppressor.Path),
                        suppressor.Trigger,
                        $"Hand-written aggregate state '{stateFile.TypeName}' suppresses the generated state file '{stateFile.FileName}'."));
                    continue;
                }

                files.Add(new SyncedFile(targetPath, stateFile.Content));
            }
        }
    }

    /// <summary>The hand-written suppressor of each generated aggregate state type a non-generated file in its folder declares, keyed by type name: the base type suppresses the base file, each case type suppresses only its own case file, and each standalone nested payload type suppresses only its own payload file, partial or non-partial, since the generated types are non-partial and any second declaration collides. A hand-written file declaring the whole hierarchy suppresses every file. Generated files from an earlier sync are the standard itself, not an override, and files deleted in the active adoption pass never suppress.</summary>
    /// <param name="folder">The folder the generated state files land in.</param>
    /// <param name="typeNames">The generated type names: the state base, every declared case type, and every standalone nested payload type.</param>
    /// <returns>The suppressing file path and trigger per suppressed type name; empty when no hand-written file declares a watched type.</returns>
    private static Dictionary<string, (string Path, string Trigger)> HandWrittenStateSuppressorsOf(
        string folder,
        IEnumerable<string> typeNames)
    {
        var suppressors = new Dictionary<string, (string Path, string Trigger)>(StringComparer.Ordinal);

        if (!Directory.Exists(folder))
        {
            return suppressors;
        }

        var watched = new HashSet<string>(typeNames, StringComparer.Ordinal);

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

                foreach (var declared in DeclaredStateTypesOf(file, watched))
                {
                    suppressors.TryAdd(declared.TypeName, (file, declared.Partial ? "partial-companion" : "non-partial-type"));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new Dictionary<string, (string Path, string Trigger)>(StringComparer.Ordinal);
        }

        return suppressors;
    }

    /// <summary>Every watched top-level type one file declares, one entry per type: a non-partial declaration wins over a partial one, and empty when the file declares no watched type or cannot be read.</summary>
    /// <param name="file">The file to read.</param>
    /// <param name="watched">The state base and case type names the generated files declare.</param>
    /// <returns>The declared type names and whether each declaration is partial.</returns>
    private static List<(string TypeName, bool Partial)> DeclaredStateTypesOf(string file, HashSet<string> watched)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var partialByType = new Dictionary<string, bool>(StringComparer.Ordinal);

        foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !watched.Contains(declaration.Identifier.ValueText))
            {
                continue;
            }

            var partial = declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
            var typeName = declaration.Identifier.ValueText;

            if (!partial)
            {
                partialByType[typeName] = false;
            }
            else
            {
                partialByType.TryAdd(typeName, true);
            }
        }

        return partialByType
            .Select(pair => (TypeName: pair.Key, Partial: pair.Value))
            .ToList();
    }

    /// <summary>Resolves the module namespace root for a target namespace pattern, stripping any trailing Domain or Contracts segment.</summary>
    /// <param name="targetNamespace">The configured sync target namespace pattern.</param>
    /// <param name="module">The module name in kebab-case.</param>
    /// <returns>The resolved module namespace prefix.</returns>
    private static string ResolveModuleNamespaceBase(string targetNamespace, string module)
    {
        var resolved = SyncNaming.HasModulePlaceholder(targetNamespace)
            ? SyncNaming.ResolveModule(targetNamespace, module)
            : targetNamespace.Split('.')[0] + "." + SyncNaming.ModulePascal(module);

        if (resolved.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            return resolved[..^".Contracts".Length];
        }

        if (resolved.EndsWith(".Domain", StringComparison.Ordinal))
        {
            return resolved[..^".Domain".Length];
        }

        return resolved;
    }

    /// <summary>Attaches the payload fields each state entry declares in its <c>fields</c> list, qualified through the top-level case type the generated hierarchy renders.</summary>
    /// <param name="entries">The declared state entry objects, in record order.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <returns>The declared states carrying their payload fields.</returns>
    private static List<AggregateStatesRenderer.State> WithDeclaredFields(
        IReadOnlyList<JsonElement> entries,
        string pascal)
    {
        var states = new List<AggregateStatesRenderer.State>();

        foreach (var entry in entries)
        {
            var stateName = StateFieldOf(entry, RecordFields.Name) ?? "";
            var meaning = StateFieldOf(entry, RecordFields.Meaning) ?? "";
            var stem = SyncNaming.SanitizeConstName(stateName);
            var owner = AggregateStatesRenderer.SealedNameOf(pascal, stem);
            var fields = DomainEventsRenderer.FieldsOf(FieldNodesOf(entry), owner);
            states.Add(new AggregateStatesRenderer.State(
                stateName,
                meaning,
                Fields: fields.Count > 0 ? fields : null));
        }

        return states;
    }

    /// <summary>The payload field nodes of one state entry, in record order; empty when the entry declares no fields list.</summary>
    /// <param name="entry">The state entry object.</param>
    /// <returns>The field nodes.</returns>
    private static List<JsonElement> FieldNodesOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.Fields, out var fields)
        && fields.ValueKind == JsonValueKind.Array
            ? fields.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).ToList()
            : [];

    /// <summary>Reads one string member of a state entry, or null when it is missing or not a string.</summary>
    /// <param name="entry">The state entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>The member text, or null when the member is missing or not a string.</returns>
    private static string? StateFieldOf(JsonElement entry, string field) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(field, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
#pragma warning restore SA1402
