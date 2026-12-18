using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the aggregate states the records declare: one abstract partial record per
///     aggregate, holding the stable code of every state and the <c>TryFromCode</c> /
///     <c>FromCode</c> factories that read a state back from its code, with one sealed
///     partial record per declared state beside or nested inside it, each one overriding
///     <c>Code</c> with the constant of its state. Closed nested hierarchies emit a private
///     parameterless constructor so external subclasses cannot break switch exhaustiveness,
///     payload-bearing state cases emit <c>TryFromCode</c>-only without constructing payload
///     cases from codes alone.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class AggregateStatesRenderer
{
    /// <summary>One lifecycle state an aggregate record declares: its name, its meaning, whether it carries payload fields, any custom nested type name, the payload fields its record states, and any hand-written code constant name to preserve.</summary>
    /// <param name="Name">The state name, such as Active or OnLoan.</param>
    /// <param name="Meaning">What makes the state true, from the record.</param>
    /// <param name="HasPayload">Whether the state case carries payload data that cannot be constructed from a code string alone.</param>
    /// <param name="NestedName">Optional custom nested record name when matching an existing hand-written nested partial case.</param>
    /// <param name="Fields">The payload fields the state entry declares in its <c>fields</c> list, in record order, or null when the state carries none.</param>
    /// <param name="ConstantName">Optional hand-written code constant name, such as OverdueCodeValue, the generated code references instead of declaring its own.</param>
    public sealed record State(
        string Name,
        string Meaning,
        bool HasPayload = false,
        string? NestedName = null,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? Fields = null,
        string? ConstantName = null)
    {
        /// <summary>Gets a value indicating whether the state carries payload data, from its declared fields or an explicit payload flag.</summary>
        public bool CarriesPayload => HasPayload || Fields is { Count: > 0 };
    }

    /// <summary>
    ///     Renders one aggregate's states as C#: an abstract partial record with one public
    ///     const string per state holding the state's code in kebab-case, the abstract
    ///     <c>Code</c> property every sealed state record overrides, <c>TryFromCode</c> and
    ///     optional <c>FromCode</c> factories, and one sealed partial record per declared state.
    /// </summary>
    /// <param name="aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as expense.</param>
    /// <param name="states">The aggregate's declared states.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="visibility">The type accessibility (<c>internal</c> or <c>public</c>); defaults to <c>internal</c>.</param>
    /// <param name="nested">Whether to render a closed nested hierarchy with a private constructor on the base record.</param>
    /// <param name="includeFromCode">Whether to emit <c>FromCode(string)</c> when no state carries a payload; defaults to true.</param>
    /// <param name="includeTryFromCode">Whether to emit <c>TryFromCode(string?, out TState?)</c>; defaults to true.</param>
    /// <param name="includePrivateConstructor">Whether to emit <c>private {Pascal}State() { }</c> when <paramref name="nested"/> is true; defaults to true.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier Contracts usings for payload fields; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(
        string aggregate,
        IReadOnlyList<State> states,
        string @namespace,
        string visibility = "internal",
        bool nested = false,
        bool includeFromCode = true,
        bool includeTryFromCode = true,
        bool includePrivateConstructor = true,
        ProjectModel? model = null,
        SyncTarget? target = null)
    {
        var accessibility = visibility is "public" or "internal"
            ? visibility
            : throw new ArgumentOutOfRangeException(nameof(visibility), visibility, "Visibility must be 'public' or 'internal'.");
        var pascal = SyncNaming.ModulePascal(aggregate);
        var kebab = Naming.Kebab(aggregate);
        var ordered = OrderedStates(states);
        var hasPayload = ordered.Any(state => state.CarriesPayload);
        var emitFromCode = includeFromCode && !hasPayload;
        var emitTryFromCode = includeTryFromCode;

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        var usings = new SortedSet<string>(StringComparer.Ordinal);

        if (emitFromCode)
        {
            usings.Add("System");
        }

        if (emitTryFromCode)
        {
            usings.Add("System.Diagnostics.CodeAnalysis");
        }

        var allPayloadFields = ordered.SelectMany(state => state.Fields ?? []).ToList();

        if (allPayloadFields.Count > 0)
        {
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
        lines.Add($"{accessibility} abstract partial record {pascal}State");
        lines.Add("{");

        if (nested && includePrivateConstructor)
        {
            lines.Add("    /// <summary>Prevents external subtypes from extending the closed state hierarchy.</summary>");
            lines.Add($"    private {pascal}State() {{ }}");
            lines.Add("");
        }

        lines.Add("    /// <summary>The stable code the store carries for the state.</summary>");
        lines.Add("    public abstract string Code { get; }");

        var taken = new HashSet<string>(StringComparer.Ordinal);
        var arms = new List<(string Constant, string Sealed, string Meaning, string Code, bool HasPayload, IReadOnlyList<DomainEventsRenderer.DomainEventField>? Fields, bool SkipConstant)>();

        foreach (var state in ordered)
        {
            var stem = SyncNaming.SanitizeConstName(state.Name);
            var skipConstant = state.ConstantName is { Length: > 0 };
            var constant = skipConstant
                ? state.ConstantName!
                : SyncNaming.UniqueName(stem + "Code", taken);

            if (skipConstant)
            {
                taken.Add(constant);
            }

            var code = Naming.Kebab(state.Name);
            var sealedName = nested
                ? state.NestedName is { Length: > 0 } custom ? custom : stem
                : pascal + stem + "State";

            if (!skipConstant)
            {
                lines.Add("");

                if (state.Meaning.Length > 0)
                {
                    lines.AddRange(SyncNaming.XmlDocLines(state.Meaning, "    "));
                }
                else
                {
                    lines.Add($"    /// <summary>The \"{SyncNaming.EscapeXml(code)}\" state.</summary>");
                }

                lines.Add($"    public const string {constant} = \"{SyncNaming.EscapeLiteral(code)}\";");
            }

            arms.Add((constant, sealedName, state.Meaning, code, state.CarriesPayload, state.Fields, skipConstant));
        }

        var constructible = arms.Where(arm => !arm.HasPayload).ToList();

        if (emitTryFromCode)
        {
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
                    lines.Add($"            {arm.Constant} => new {arm.Sealed}(),");
                }

                lines.Add("            _ => null,");
                lines.Add("        };");
                lines.Add("");
                lines.Add("        return result is not null;");
            }

            lines.Add("    }");
        }

        if (emitFromCode)
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a state back from its stored code.</summary>");
            lines.Add("    /// <param name=\"code\">The stored code.</param>");
            lines.Add("    /// <returns>The state the code names.</returns>");
            lines.Add($"    /// <exception cref=\"ArgumentException\">The code names no {SyncNaming.EscapeXml(kebab)} state.</exception>");

            if (emitTryFromCode)
            {
                lines.Add($"    public static {pascal}State FromCode(string code) =>");
                lines.Add("        TryFromCode(code, out var result)");
                lines.Add("            ? result");
                lines.Add($"            : throw new ArgumentException($\"The {SyncNaming.EscapeLiteral(kebab)} state '{{code}}' is unknown.\", nameof(code));");
            }
            else
            {
                lines.Add($"    public static {pascal}State FromCode(string code) =>");
                lines.Add("        code switch");
                lines.Add("        {");

                foreach (var arm in constructible)
                {
                    lines.Add($"            {arm.Constant} => new {arm.Sealed}(),");
                }

                lines.Add($"            _ => throw new ArgumentException($\"The {SyncNaming.EscapeLiteral(kebab)} state '{{code}}' is unknown.\", nameof(code)),");
                lines.Add("        };");
            }
        }

        if (nested)
        {
            foreach (var arm in arms)
            {
                lines.Add("");

                if (arm.Meaning.Length > 0)
                {
                    lines.AddRange(SyncNaming.XmlDocLines(arm.Meaning, "    "));
                }
                else
                {
                    lines.Add($"    /// <summary>The \"{SyncNaming.EscapeXml(arm.Code)}\" state of one {SyncNaming.EscapeXml(kebab)}.</summary>");
                }

                if (arm.Fields is { Count: > 0 } payloadFields)
                {
                    AddPayloadCase(lines, payloadFields, "    ", arm.Sealed, pascal + "State", arm.Constant, accessibility);
                }
                else
                {
                    lines.Add($"    {accessibility} sealed partial record {arm.Sealed} : {pascal}State");
                    lines.Add("    {");
                    lines.Add("        /// <inheritdoc />");
                    lines.Add($"        public override string Code => {arm.Constant};");
                    lines.Add("    }");
                }
            }

            lines.Add("}");
        }
        else
        {
            lines.Add("}");

            foreach (var arm in arms)
            {
                lines.Add("");

                if (arm.Meaning.Length > 0)
                {
                    lines.AddRange(SyncNaming.XmlDocLines(arm.Meaning, ""));
                }
                else
                {
                    lines.Add($"/// <summary>The \"{SyncNaming.EscapeXml(arm.Code)}\" state of one {SyncNaming.EscapeXml(kebab)}.</summary>");
                }

                if (arm.Fields is { Count: > 0 } payloadFields)
                {
                    AddPayloadCase(lines, payloadFields, "", arm.Sealed, pascal + "State", arm.Constant, accessibility);
                }
                else
                {
                    lines.Add($"{accessibility} sealed partial record {arm.Sealed} : {pascal}State");
                    lines.Add("{");
                    lines.Add("    /// <inheritdoc />");
                    lines.Add($"    public override string Code => {arm.Constant};");
                    lines.Add("}");
                }
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Adds one payload-bearing sealed state case: a positional record over its declared fields deriving from the state base, overriding <c>Code</c> in its body, with one nested record per object or multi-field list field it carries.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="fields">The payload fields the case carries, in record order.</param>
    /// <param name="indent">The indentation of the case declaration.</param>
    /// <param name="sealedName">The case type name.</param>
    /// <param name="baseName">The state base type name.</param>
    /// <param name="constant">The code constant the case overrides <c>Code</c> with.</param>
    /// <param name="accessibility">The type accessibility (<c>internal</c> or <c>public</c>).</param>
    private static void AddPayloadCase(
        List<string> lines,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string indent,
        string sealedName,
        string baseName,
        string constant,
        string accessibility)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var hasNested = fields.Any(field => field.NestedFields is not null);
        lines.Add($"{indent}{accessibility} sealed partial record {sealedName}(");

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];
            var parameter = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
            var comma = index + 1 < fields.Count ? "," : $") : {baseName}";
            lines.Add($"{indent}    {field.CSharpType} {parameter}{comma}");
        }

        lines.Add($"{indent}{{");
        lines.Add($"{indent}    /// <inheritdoc />");
        lines.Add($"{indent}    public override string Code => {constant};");

        if (hasNested)
        {
            lines.Add("");
            SyncPlan.AddNestedFieldRecords(lines, fields, indent + "    ", sealedName, accessibility);
        }

        lines.Add($"{indent}}}");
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

/// <summary>The aggregate state part of the sync plan: collects one generated states file per aggregate record in its owning module.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Hand-written state inspection facts for one target folder: collision, nested cases, existing constructors/factories, and payload-bearing cases.</summary>
    private sealed record HandWrittenStateFacts(
        bool Collides,
        bool HasNestedCases,
        bool HasParameterlessConstructor,
        bool HasFromCode,
        bool HasTryFromCode,
        HashSet<string> PayloadCodes,
        Dictionary<string, string> NestedNamesByCode,
        Dictionary<string, string> CodeConstantsByCode,
        Dictionary<string, HashSet<string>> HandMemberNamesByCode,
        string? CollidingFile);

    /// <summary>Collects generated aggregate state base files in each aggregate's owning module.</summary>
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

            var handWritten = InspectHandWrittenStates(folder, pascal, states);
            var bypassSuppression = CurrentOptions.BypassSuppression;
            var targetPath = Path.Combine(folder, $"{pascal}State.generated.cs");

            if (handWritten.Collides && !bypassSuppression)
            {
                RecordAudit(
                    model,
                    target.Kind,
                    module,
                    record.Id,
                    targetPath,
                    "suppressed",
                    handWritten.CollidingFile,
                    "non-partial-type",
                    $"Hand-written {pascal}State suppresses the generated states file.");
                continue;
            }

            var declaredStates = WithDeclaredFields(
                entries,
                handWritten,
                bypassSuppression,
                pascal);
            var effectiveStates = bypassSuppression
                ? declaredStates
                : ApplyHandWrittenFacts(declaredStates, handWritten);

            files.Add(new SyncedFile(
                targetPath,
                AggregateStatesRenderer.RenderDotnet(
                    name,
                    effectiveStates,
                    statesNamespace,
                    visibility: "internal",
                    nested: !bypassSuppression && handWritten.HasNestedCases,
                    includeFromCode: bypassSuppression || !handWritten.HasFromCode,
                    includeTryFromCode: bypassSuppression || !handWritten.HasTryFromCode,
                    includePrivateConstructor: bypassSuppression || !handWritten.HasParameterlessConstructor,
                    model: model,
                    target: target)));
        }
    }

    /// <summary>Applies hand-written payload and nested-name facts to the declared states.</summary>
    /// <param name="states">The aggregate's declared states.</param>
    /// <param name="handWritten">The facts read from hand-written partial files.</param>
    /// <returns>The states enriched with payload and nested-name flags.</returns>
    private static List<AggregateStatesRenderer.State> ApplyHandWrittenFacts(
        IReadOnlyList<AggregateStatesRenderer.State> states,
        HandWrittenStateFacts handWritten) =>
        states
            .Select(state =>
            {
                var code = Naming.Kebab(state.Name);
                handWritten.NestedNamesByCode.TryGetValue(code, out var nestedName);
                handWritten.CodeConstantsByCode.TryGetValue(code, out var constantName);
                handWritten.HandMemberNamesByCode.TryGetValue(code, out var handMembers);
                var fields = state.Fields;

                if (fields is not null && handMembers is not null)
                {
                    fields = fields
                        .Where(field => !handMembers.Contains(SyncNaming.SanitizeConstName(field.Name)))
                        .ToList();
                }

                return state with
                {
                    HasPayload = state.HasPayload || handWritten.PayloadCodes.Contains(code),
                    NestedName = nestedName ?? state.NestedName,
                    Fields = fields,
                    ConstantName = constantName ?? state.ConstantName,
                };
            })
            .ToList();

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

    /// <summary>Inspects non-generated C# files in the States folder and its parent aggregate folder for non-partial collisions, nested cases, existing constructors/factories, and payload-bearing cases.</summary>
    /// <param name="statesFolder">The States folder the generated file lands in.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="states">The aggregate's declared states.</param>
    /// <returns>The inspected hand-written state facts.</returns>
    private static HandWrittenStateFacts InspectHandWrittenStates(string statesFolder, string pascal, IReadOnlyList<AggregateStatesRenderer.State> states)
    {
        var baseName = pascal + "State";
        var topLevelCaseToCode = new Dictionary<string, string>(StringComparer.Ordinal);
        var validCodes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var state in states)
        {
            var code = Naming.Kebab(state.Name);
            validCodes.Add(code);
            topLevelCaseToCode.TryAdd(pascal + SyncNaming.SanitizeConstName(state.Name) + "State", code);
        }

        var hasNestedCases = false;
        var hasParameterlessCtor = false;
        var hasFromCode = false;
        var hasTryFromCode = false;
        var payloadCodes = new HashSet<string>(StringComparer.Ordinal);
        var nestedNamesByCode = new Dictionary<string, string>(StringComparer.Ordinal);
        var codeConstantsByCode = new Dictionary<string, string>(StringComparer.Ordinal);
        var handMemberNamesByCode = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var stemByCode = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var state in states)
        {
            stemByCode.TryAdd(Naming.Kebab(state.Name), SyncNaming.SanitizeConstName(state.Name));
        }

        var aggregateFolder = Path.GetDirectoryName(statesFolder);
        var folders = new[] { statesFolder, aggregateFolder };

        foreach (var folder in folders)
        {
            if (folder is null || !Directory.Exists(folder))
            {
                continue;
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
                        if (declaration.Parent is TypeDeclarationSyntax)
                        {
                            continue;
                        }

                        var id = declaration.Identifier.ValueText;
                        var isBase = string.Equals(id, baseName, StringComparison.Ordinal);
                        var isTopLevelCase = topLevelCaseToCode.TryGetValue(id, out var topLevelCode);

                        if (!isBase && !isTopLevelCase)
                        {
                            continue;
                        }

                        if (!declaration.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword))
                        {
                            return new HandWrittenStateFacts(true, false, false, false, false, payloadCodes, nestedNamesByCode, codeConstantsByCode, handMemberNamesByCode, file);
                        }

                        if (isBase)
                        {
                            foreach (var ctor in declaration.Members.OfType<ConstructorDeclarationSyntax>())
                            {
                                if (ctor.ParameterList.Parameters.Count == 0)
                                {
                                    hasParameterlessCtor = true;
                                }
                            }

                            foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                            {
                                if (string.Equals(method.Identifier.ValueText, "FromCode", StringComparison.Ordinal))
                                {
                                    hasFromCode = true;
                                }
                                else if (string.Equals(method.Identifier.ValueText, "TryFromCode", StringComparison.Ordinal))
                                {
                                    hasTryFromCode = true;
                                }
                            }

                            foreach (var member in declaration.Members.OfType<FieldDeclarationSyntax>())
                            {
                                foreach (var variable in member.Declaration.Variables)
                                {
                                    var constName = variable.Identifier.ValueText;

                                    foreach (var (code, stem) in stemByCode)
                                    {
                                        if (string.Equals(constName, stem + "CodeValue", StringComparison.Ordinal))
                                        {
                                            codeConstantsByCode.TryAdd(code, constName);
                                        }
                                    }
                                }
                            }

                            foreach (var nestedType in declaration.Members.OfType<TypeDeclarationSyntax>())
                            {
                                if (nestedType.BaseList is null
                                    || !nestedType.BaseList.Types.Any(b => b.Type.ToString().EndsWith(baseName, StringComparison.Ordinal)))
                                {
                                    continue;
                                }

                                if (!nestedType.Modifiers.Any(modifier => modifier.RawKind == (int)SyntaxKind.PartialKeyword))
                                {
                                    return new HandWrittenStateFacts(true, false, false, false, false, payloadCodes, nestedNamesByCode, codeConstantsByCode, handMemberNamesByCode, file);
                                }

                                hasNestedCases = true;
                                var nestedId = nestedType.Identifier.ValueText;
                                var nestedSegment = ExtractNestedSegment(nestedId, pascal);
                                var nestedCode = Naming.Kebab(nestedSegment);

                                if (validCodes.Contains(nestedCode))
                                {
                                    nestedNamesByCode.TryAdd(nestedCode, nestedId);

                                    if (TypeHasPayload(nestedType))
                                    {
                                        payloadCodes.Add(nestedCode);
                                    }

                                    AddHandMemberNames(handMemberNamesByCode, nestedCode, nestedType);
                                }
                            }
                        }
                        else if (topLevelCode is not null)
                        {
                            if (TypeHasPayload(declaration))
                            {
                                payloadCodes.Add(topLevelCode);
                            }

                            AddHandMemberNames(handMemberNamesByCode, topLevelCode, declaration);
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }
        }

        return new HandWrittenStateFacts(
            false,
            hasNestedCases,
            hasParameterlessCtor,
            hasFromCode,
            hasTryFromCode,
            payloadCodes,
            nestedNamesByCode,
            codeConstantsByCode,
            handMemberNamesByCode,
            null);

        static void AddHandMemberNames(Dictionary<string, HashSet<string>> byCode, string code, TypeDeclarationSyntax type)
        {
            if (!byCode.TryGetValue(code, out var names))
            {
                names = [];
                byCode.Add(code, names);
            }

            foreach (var property in type.Members.OfType<PropertyDeclarationSyntax>())
            {
                names.Add(property.Identifier.ValueText);
            }

            foreach (var member in type.Members.OfType<FieldDeclarationSyntax>())
            {
                foreach (var variable in member.Declaration.Variables)
                {
                    names.Add(variable.Identifier.ValueText);
                }
            }
        }

        static string ExtractNestedSegment(string nestedId, string aggregatePascal)
        {
            if (nestedId.StartsWith(aggregatePascal, StringComparison.Ordinal)
                && nestedId.EndsWith("State", StringComparison.Ordinal)
                && nestedId.Length > aggregatePascal.Length + "State".Length)
            {
                return nestedId[aggregatePascal.Length..^"State".Length];
            }

            if (nestedId.EndsWith("State", StringComparison.Ordinal) && nestedId.Length > "State".Length)
            {
                return nestedId[..^"State".Length];
            }

            return nestedId;
        }

        static bool TypeHasPayload(TypeDeclarationSyntax type)
        {
            if (type is RecordDeclarationSyntax record && record.ParameterList is { Parameters.Count: > 0 })
            {
                return true;
            }

            var ctors = type.Members.OfType<ConstructorDeclarationSyntax>().ToList();

            if (ctors.Any(c => c.ParameterList.Parameters.Count > 0)
                && !ctors.Any(c => c.ParameterList.Parameters.Count == 0))
            {
                return true;
            }

            if (type.Members.OfType<PropertyDeclarationSyntax>()
                .Any(prop => prop.Modifiers.Any(m => m.RawKind == (int)SyntaxKind.RequiredKeyword)))
            {
                return true;
            }

            return type.Members.OfType<FieldDeclarationSyntax>()
                .Any(field => field.Modifiers.Any(m => m.RawKind == (int)SyntaxKind.RequiredKeyword));
        }
    }

    /// <summary>Attaches the payload fields each state entry declares in its <c>fields</c> list, qualified through the case type the generated hierarchy renders: the nested case name inside a closed hierarchy, the top-level case name otherwise.</summary>
    /// <param name="entries">The declared state entry objects, in record order.</param>
    /// <param name="handWritten">The facts read from hand-written partial files.</param>
    /// <param name="bypassSuppression">Whether the active build bypasses hand-written suppression facts.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <returns>The declared states carrying their payload fields.</returns>
    private static List<AggregateStatesRenderer.State> WithDeclaredFields(
        IReadOnlyList<JsonElement> entries,
        HandWrittenStateFacts handWritten,
        bool bypassSuppression,
        string pascal)
    {
        var states = new List<AggregateStatesRenderer.State>();

        foreach (var entry in entries)
        {
            var stateName = StateFieldOf(entry, RecordFields.Name) ?? "";
            var meaning = StateFieldOf(entry, RecordFields.Meaning) ?? "";
            var code = Naming.Kebab(stateName);
            var stem = SyncNaming.SanitizeConstName(stateName);
            string? nestedName = null;

            if (!bypassSuppression && handWritten.NestedNamesByCode.TryGetValue(code, out var handNested))
            {
                nestedName = handNested;
            }

            var nested = !bypassSuppression && handWritten.HasNestedCases;
            var owner = nested
                ? nestedName ?? stem
                : pascal + stem + "State";
            var fields = DomainEventsRenderer.FieldsOf(FieldNodesOf(entry), owner);
            states.Add(new AggregateStatesRenderer.State(
                stateName,
                meaning,
                NestedName: nestedName,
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

    /// <summary>Records one audit entry for an aggregate-states file when the active build carries an audit sink.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The aggregate identifier.</param>
    /// <param name="absoluteTargetPath">The absolute generated file path.</param>
    /// <param name="status">One of generated, suppressed, shape-refused, or unconfigured.</param>
    /// <param name="absoluteSuppressorPath">The absolute hand-written suppressor path, or null.</param>
    /// <param name="trigger">The suppression trigger.</param>
    /// <param name="reason">Optional detail explaining the status.</param>
    private static void RecordAudit(
        ProjectModel model,
        string kind,
        string module,
        string recordId,
        string absoluteTargetPath,
        string status,
        string? absoluteSuppressorPath,
        string? trigger,
        string? reason = null)
    {
        if (CurrentOptions.AuditSink is null)
        {
            return;
        }

        RecordAudit(new SyncAuditEntry(
            kind,
            module,
            recordId,
            RelativePathOf(model, absoluteTargetPath),
            status,
            absoluteSuppressorPath is null ? null : RelativePathOf(model, absoluteSuppressorPath),
            trigger,
            reason));
    }

    /// <summary>The consumer-root-relative path of one absolute path with forward slashes, as audit entries state it.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="absolutePath">The absolute file path.</param>
    /// <returns>The relative path with forward slashes.</returns>
    private static string RelativePathOf(ProjectModel model, string absolutePath) =>
        Path.GetRelativePath(model.Config.Root, absolutePath).Replace('\\', '/');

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
