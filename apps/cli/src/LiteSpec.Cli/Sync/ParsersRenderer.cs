using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders inbound message parsers and parsed payload records the use case records
///     determine: one <c>internal sealed class {UseCase}Parsed</c> (kept even when a
///     hand-written parser suppresses the generated parser, unless the hand-written
///     code declares <c>{UseCase}Parsed</c> itself) and one
///     <c>internal sealed class {UseCase}Parser</c> implementing
///     <c>ICommandParser&lt;{Message}, {UseCase}Parsed&gt;</c> or
///     <c>IQueryParser&lt;{Message}, {UseCase}Parsed&gt;</c> under
///     <c>Application/UseCases/{Aggregates}/{Stem}/</c> or
///     <c>Application/UseCases/Module/{Stem}/</c> whenever inputs carry closed-set codes,
///     typed identifiers, dates, months, decimals, or <c>shape</c> references.
///     The parser is the explicit LiteBus parsing stage: it converts raw untrusted
///     inputs into strongly typed domain values and typed identifiers and reports only
///     conversion failures (a required value left blank, an unparsable value, a value
///     outside its closed choice set, or a decimal outside its declared sign). It never
///     repeats the validator stage declarative checks, never emits per-element loops
///     for list or object pass-through fields, and never conversion-fails a server-bound
///     field (<c>source: session</c>, <c>source: clock</c>, or <c>source: system</c>)
///     that server binding already typed.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ParsersRenderer
{
    /// <summary>One declared input field resolved for parsing into <c>{UseCase}Parsed</c>.</summary>
    /// <param name="Name">The YAML input name.</param>
    /// <param name="PropertyName">The PascalCase C# property name.</param>
    /// <param name="YamlType">The LiteSpec field type.</param>
    /// <param name="SourceType">The C# type on the inbound message.</param>
    /// <param name="TargetType">The strongly typed C# type on <c>{UseCase}Parsed</c>.</param>
    /// <param name="Required">Whether the input is required; false when the record declares <c>optional: true</c>.</param>
    /// <param name="Identifies">The optional <c>identifies</c> target.</param>
    /// <param name="Choices">The declared choice values, if any.</param>
    /// <param name="Shape">The optional <c>shape</c> identifier.</param>
    /// <param name="Sign">The optional <c>sign</c> constraint (<c>positive</c>, <c>non-negative</c>).</param>
    /// <param name="NeedsParsing">Whether this field triggers parser generation.</param>
    /// <param name="IsMonth">Whether this field parses a <c>yyyy-MM</c> month value.</param>
    /// <param name="ClosedSetType">Optional closed-set type name when a closed-set type exists in source.</param>
    /// <param name="ClosedSetNamespace">Optional namespace declaring <paramref name="ClosedSetType"/>.</param>
    /// <param name="Optional">Whether the record declares <c>optional: true</c> for this input.</param>
    /// <param name="Source">The declared <c>source</c> binding (<c>body</c>, <c>route</c>, <c>query</c>, <c>session</c>, <c>header</c>, <c>clock</c>, or <c>system</c>), or null when omitted.</param>
    /// <param name="PreservedIdNamespaces">The import namespaces of the hand-written message property types carried into <c>{UseCase}Parsed</c> (a preserved strongly typed identifier or every custom type token of a generic, array, nullable, or object property type), or null when no hand-written property type is preserved.</param>
    /// <param name="Meaning">The authored YAML <c>meaning:</c> of the input, propagated to the <c>{UseCase}Parsed</c> constructor parameter and property documentation, or null when the record states none.</param>
    /// <param name="AllowEmptyIdentity">Whether an empty identity value should pass through to the handler so its domain identity-required refusal runs instead of structural validation.</param>
    internal sealed record ParserField(
        string Name,
        string PropertyName,
        string YamlType,
        string SourceType,
        string TargetType,
        bool Required,
        string? Identifies,
        IReadOnlyList<string> Choices,
        string? Shape,
        string? Sign,
        bool NeedsParsing,
        bool IsMonth = false,
        string? ClosedSetType = null,
        string? ClosedSetNamespace = null,
        bool Optional = false,
        string? Source = null,
        IReadOnlyList<string>? PreservedIdNamespaces = null,
        string? Meaning = null,
        bool AllowEmptyIdentity = false)
    {
        /// <summary>Gets a value indicating whether server binding already supplies this field typed (<c>source: session</c>, <c>source: clock</c>, or <c>source: system</c>).</summary>
        public bool IsServerBound => Source is "session" or "clock" or "system";
    }

    /// <summary>Resolved parser generation specification for one command or query use case.</summary>
    /// <param name="UseCaseId">The use case record identifier.</param>
    /// <param name="Title">The use case title.</param>
    /// <param name="Kind">The use case kind: <c>command</c> or <c>query</c>.</param>
    /// <param name="MessageName">The inbound message type name.</param>
    /// <param name="ParsedTypeName">The parsed payload record type name (<c>{UseCase}Parsed</c>).</param>
    /// <param name="ParserClassName">The parser class name (<c>{UseCase}Parser</c>).</param>
    /// <param name="AppNamespace">The Application use-case namespace.</param>
    /// <param name="InputsNamespace">The namespace declaring the inbound message and its input part records.</param>
    /// <param name="Fields">The non-derived input fields in declaration order.</param>
    /// <param name="ExtraUsings">Additional namespaces needed by typed identifiers, closed sets, or kernel values.</param>
    public sealed record ParserSpec(
        string UseCaseId,
        string Title,
        string Kind,
        string MessageName,
        string ParsedTypeName,
        string ParserClassName,
        string AppNamespace,
        string InputsNamespace,
        IReadOnlyList<ParserField> Fields,
        IReadOnlyList<string> ExtraUsings);

    /// <summary>Inspection findings for hand-written parser files in one use-case folder.</summary>
    /// <param name="OverridesAll">Whether a hand-written parser replaces the generated parser.</param>
    /// <param name="ParsedSuppressed">Whether a hand-written type declares <c>{UseCase}Parsed</c>.</param>
    /// <param name="SuppressorPath">The path of the suppressing parser file, or null.</param>
    /// <param name="SuppressionTrigger">The audit suppression trigger, or null.</param>
    /// <param name="ParsedSuppressorPath">The path of the file suppressing <c>{UseCase}Parsed</c>, or null.</param>
    private sealed record FolderInspection(
        bool OverridesAll,
        bool ParsedSuppressed,
        string? SuppressorPath,
        string? SuppressionTrigger,
        string? ParsedSuppressorPath);

    /// <summary>The namespace and using directives of the file declaring one hand-written message type.</summary>
    /// <param name="Namespace">The namespace enclosing the type declaration, or null when none wraps it.</param>
    /// <param name="Usings">The non-alias, non-static using namespaces in scope at the declaration.</param>
    private sealed record MessageFileImports(string? Namespace, IReadOnlyList<string> Usings);

    /// <summary>Hand-written message property types, declared type namespaces, and declaring-file imports scanned under one module folder pair.</summary>
    /// <param name="PropertiesByType">Each declared type name mapped to its property name to declared C# type map.</param>
    /// <param name="NamespacesByType">Each top-level declared type name mapped to the distinct namespaces declaring it, in scan order.</param>
    /// <param name="ImportsByType">Each top-level declared type name mapped to the imports of its first declaring file.</param>
    /// <param name="GlobalUsings">The global using namespaces declared in any scanned file.</param>
    private sealed record MessagePropertiesIndex(
        Dictionary<string, Dictionary<string, string>> PropertiesByType,
        Dictionary<string, List<string>> NamespacesByType,
        Dictionary<string, MessageFileImports> ImportsByType,
        IReadOnlyList<string> GlobalUsings);

    /// <summary>
    ///     Collects generated <c>{UseCase}Parsed.generated.cs</c> and <c>{UseCase}Parser.generated.cs</c>
    ///     files for every command or query use case whose inputs declare closed-set codes,
    ///     typed IDs, dates/months/decimals, or <c>shape</c> references, respecting hand-written
    ///     non-partial suppressors, <see cref="SyncPlan.SyncBuildOptions.BypassSuppression"/>, and
    ///     <see cref="SyncPlan.SyncBuildOptions.DeletedPaths"/>.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated <c>parsers</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        _ = errors;

        var sourceTreeLookup = SyncPlan.GetNormalizedSourceTrees(model).Lookup;
        var treesByPath = new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase);
        var propertiesByModule = new Dictionary<string, MessagePropertiesIndex>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var kind = record.Field(RecordFields.Kind);

            if (kind is not ("command" or "query"))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(record.Id))
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = UseCaseMessagesRenderer.MessageNameOf(stem, kind);
            var parsedTypeName = stem + "Parsed";
            var parserClassName = stem + "Parser";
            var segment = AggregateSegmentOf(model, record);
            var layerSegment = segment ?? "Module";
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = $"{moduleNamespace}.Application.UseCases.{layerSegment}.{stem}";
            var (inputsNamespace, _) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", layerSegment, stem);

            var declaredMessage = SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true);

            if (declaredMessage is not null)
            {
                messageName = declaredMessage.Value.TypeName;
                inputsNamespace = declaredMessage.Value.Namespace;
            }

            if (!SyncPlan.UseCaseMessageExists(model, record, module, moduleFolder, contractsFolder, messageName, includeGeneratedOnDisk: true))
            {
                continue;
            }

            var inspection = InspectHandWrittenParser(useCaseFolder, parserClassName, parsedTypeName, messageName, treesByPath, sourceTreeLookup);
            var sourceTypes = ReadHandWrittenMessageProperties(moduleFolder, contractsFolder, messageName, treesByPath, sourceTreeLookup, propertiesByModule);
            var fields = ReadParserFields(model, target, module, record, messageName, sourceTypes);
            var hasShapeRefs = record.Ids("usesShapes").Count > 0;
            var needsParser = fields.Count > 0
                && (fields.Any(field => field.NeedsParsing) || hasShapeRefs);

            if (!needsParser)
            {
                continue;
            }

            var extraUsings = CollectExtraUsings(model, target, module, fields);
            var spec = new ParserSpec(
                record.Id,
                record.Title,
                kind,
                messageName,
                parsedTypeName,
                parserClassName,
                appNamespace,
                inputsNamespace,
                fields,
                extraUsings);

            var parsedPath = Path.Combine(useCaseFolder, $"{parsedTypeName}.generated.cs");
            var parserPath = Path.Combine(useCaseFolder, $"{parserClassName}.generated.cs");
            var emitParsed = !inspection.ParsedSuppressed || SyncPlan.CurrentOptions.BypassSuppression;

            if (inspection.OverridesAll && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                RecordAudit(
                    model,
                    target.Kind,
                    module,
                    record.Id,
                    parserPath,
                    "suppressed",
                    inspection.SuppressorPath ?? Path.Combine(useCaseFolder, $"{parserClassName}.cs"),
                    inspection.SuppressionTrigger ?? "non-partial-type",
                    $"Hand-written {parserClassName} suppresses the generated parser.");

                // A hand-written parser still needs its {UseCase}Parsed payload unless
                // the hand-written code declares that record itself: dropping the
                // generated payload here would leave the hand-written parser
                // referencing a type nothing declares.
                if (emitParsed)
                {
                    files.Add(new SyncPlan.SyncedFile(parsedPath, RenderParsedDotnet(spec)));
                }
                else
                {
                    RecordParsedSuppressedAudit(model, target.Kind, module, record.Id, parsedPath, inspection, parsedTypeName, useCaseFolder);
                }

                continue;
            }

            if (emitParsed)
            {
                files.Add(new SyncPlan.SyncedFile(parsedPath, RenderParsedDotnet(spec)));
            }
            else
            {
                RecordParsedSuppressedAudit(model, target.Kind, module, record.Id, parsedPath, inspection, parsedTypeName, useCaseFolder);
            }

            files.Add(new SyncPlan.SyncedFile(parserPath, RenderParserDotnet(spec)));
        }
    }

    /// <summary>Renders the strongly typed <c>{UseCase}Parsed</c> class as C#: an internal sealed class with an explicit constructor holding one documented parameter per parsed field in field order, one documented <c>{ get; init; }</c> property per field, and the <c>#parsed</c> trace mark of its use case record.</summary>
    /// <param name="spec">The resolved parser specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderParsedDotnet(ParserSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var candidates = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var field in spec.Fields)
        {
            AddTypeUsings(candidates, field.TargetType, spec.InputsNamespace);

            if (field.ClosedSetNamespace is { Length: > 0 } closedSetNs)
            {
                candidates.Add(closedSetNs);
            }

            if (field.PreservedIdNamespaces is not null)
            {
                foreach (var preservedNs in field.PreservedIdNamespaces)
                {
                    if (preservedNs.Length > 0)
                    {
                        candidates.Add(preservedNs);
                    }
                }
            }
        }

        foreach (var extraUsing in spec.ExtraUsings)
        {
            candidates.Add(extraUsing);
        }

        var title = spec.Title.Length > 0 ? spec.Title : spec.UseCaseId;
        var properties = new List<SyncNaming.DataClassProperty>(spec.Fields.Count);

        foreach (var field in spec.Fields)
        {
            var parameterName = SyncNaming.Camel(field.PropertyName);

            if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
            {
                parameterName = "_" + parameterName;
            }

            parameterName = SyncNaming.EscapeIdentifier(parameterName);
            properties.Add(new SyncNaming.DataClassProperty(
                field.PropertyName,
                parameterName,
                field.TargetType,
                field.Meaning is { } meaning && !string.IsNullOrWhiteSpace(meaning)
                    ? meaning
                    : $"The parsed {LabelOf(field.Name)} value."));
        }

        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            spec.ParsedTypeName,
            $"The parsed, strongly typed inputs of {title}.",
            [SyncNaming.ImplementsLine(spec.UseCaseId, "parsed")],
            properties));

        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), spec.AppNamespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders the <c>{UseCase}Parser</c> class implementing <c>ICommandParser</c> or <c>IQueryParser</c> as C#.</summary>
    /// <param name="spec">The resolved parser specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderParserDotnet(ParserSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var contractInterface = spec.Kind == "command"
            ? $"ICommandParser<{spec.MessageName}, {spec.ParsedTypeName}>"
            : $"IQueryParser<{spec.MessageName}, {spec.ParsedTypeName}>";
        var contractUsing = spec.Kind == "command"
            ? "LiteBus.Commands.Abstractions"
            : "LiteBus.Queries.Abstractions";

        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            contractUsing,
            "LiteBus.Messaging.Abstractions",
            "System",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
            spec.InputsNamespace,
        };

        foreach (var extraUsing in spec.ExtraUsings)
        {
            usings.Add(extraUsing);
        }

        foreach (var field in spec.Fields)
        {
            if (field.ClosedSetNamespace is { Length: > 0 } closedSetNs)
            {
                usings.Add(closedSetNs);
            }

            if (field.PreservedIdNamespaces is not null)
            {
                foreach (var preservedNs in field.PreservedIdNamespaces)
                {
                    if (preservedNs.Length > 0)
                    {
                        usings.Add(preservedNs);
                    }
                }
            }

            // A hand-written source or target type carried into the parser (for
            // example a list of a custom record or of a typed identifier from
            // another module) may name types the parser body or the parsed
            // constructor call needs in scope even when no preserved namespace
            // was recorded for the field.
            AddTypeUsings(usings, field.TargetType, spec.InputsNamespace);
            AddTypeUsings(usings, field.SourceType, spec.InputsNamespace);
        }

        var staticMembers = new List<string>();
        var bodyLines = new List<string>();
        var ctorArgs = new List<string>(spec.Fields.Count);
        var state = new EmitState();

        foreach (var field in spec.Fields)
        {
            var argExpr = EmitFieldParse(field, staticMembers, bodyLines, state, usings);
            ctorArgs.Add(argExpr);
        }

        usings.Remove(spec.AppNamespace);

        var lines = new List<string>
        {
            $"namespace {spec.AppNamespace};",
        };
        lines.Add("");
        var title = spec.Title.Length > 0 ? spec.Title : spec.UseCaseId;
        lines.AddRange(SyncNaming.XmlDocLines($"Parses and converts raw inputs of {title} before Domain runs.", ""));
        lines.Add(SyncNaming.ImplementsLine(spec.UseCaseId, "parser"));
        lines.Add($"internal sealed class {spec.ParserClassName} : {contractInterface}");
        lines.Add("{");

        if (staticMembers.Count > 0)
        {
            lines.AddRange(staticMembers);
            lines.Add("");
        }

        // The failures list exists only when a field can actually fail conversion:
        // a parser whose fields all pass through (server-bound values, list and
        // object payloads) never declares it and returns the parsed value directly.
        var needsFailures = bodyLines.Any(line => line.Contains("failures.Add", StringComparison.Ordinal));

        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public Task<ParseResult<{spec.ParsedTypeName}>> ParseAsync({spec.MessageName} message, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(message);");
        lines.Add("        cancellationToken.ThrowIfCancellationRequested();");

        if (needsFailures)
        {
            lines.Add("        var failures = new List<ValidationFailure>();");
        }

        if (bodyLines.Count > 0)
        {
            lines.Add("");
            lines.AddRange(bodyLines);
        }

        if (needsFailures)
        {
            lines.Add("");
            lines.Add("        if (failures.Count > 0)");
            lines.Add("        {");
            lines.Add($"            return Task.FromResult<ParseResult<{spec.ParsedTypeName}>>(ParseResult.Invalid<{spec.ParsedTypeName}>(failures));");
            lines.Add("        }");
        }

        lines.Add("");

        if (ctorArgs.Count == 0)
        {
            lines.Add($"        var parsed = new {spec.ParsedTypeName}();");
        }
        else if (ctorArgs.Count == 1)
        {
            lines.Add($"        var parsed = new {spec.ParsedTypeName}({ctorArgs[0]});");
        }
        else
        {
            lines.Add($"        var parsed = new {spec.ParsedTypeName}(");

            for (var index = 0; index < ctorArgs.Count; index++)
            {
                var suffix = index + 1 < ctorArgs.Count ? "," : ");";
                lines.Add($"            {ctorArgs[index]}{suffix}");
            }
        }

        lines.Add("");
        lines.Add($"        return Task.FromResult<ParseResult<{spec.ParsedTypeName}>>(ParseResult.Valid(parsed));");
        lines.Add("    }");
        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), spec.AppNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (trimmedUsings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>Emits parsing statements for one input field and returns the expression bound into <c>{UseCase}Parsed</c>.</summary>
    /// <param name="field">The parser field descriptor.</param>
    /// <param name="staticMembers">Class-level static choice sets.</param>
    /// <param name="bodyLines">The <c>ParseAsync</c> body lines.</param>
    /// <param name="state">Local variable and static member naming state.</param>
    /// <param name="usings">The collected using namespaces.</param>
    /// <returns>The C# expression passing the parsed value to <c>{UseCase}Parsed</c>.</returns>
    private static string EmitFieldParse(
        ParserField field,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state,
        SortedSet<string> usings)
    {
        var expr = $"message.{field.PropertyName}";
        var nameofExpr = $"nameof(message.{field.PropertyName})";
        var label = LabelOf(field.Name);
        var sourceBase = StripNullable(field.SourceType);
        var sourceSimpleName = SimpleTypeName(field.SourceType);
        var targetBase = StripNullable(field.TargetType);

        // 0. Server-bound fields (session, clock, system) arrive already typed from
        // server binding, so the parser carries them into {UseCase}Parsed unchanged
        // and never conversion-fails them. When the message property still carries a
        // raw type that differs from the target, the conversion branches below apply.
        if (field.IsServerBound
            && string.Equals(sourceBase, targetBase, StringComparison.Ordinal)
            && IsNullableSource(field.SourceType) == IsNullableSource(field.TargetType))
        {
            return expr;
        }

        // 1. Closed-set type with TryFromCode
        if (field.ClosedSetType is { Length: > 0 } closedSetType)
        {
            if (string.Equals(sourceSimpleName, closedSetType, StringComparison.Ordinal))
            {
                // The source already carries the closed-set type: re-validate its
                // code through TryFromCode so a forged instance outside the closed
                // set fails as invalid-choice instead of passing silently.
                AppendLineGap(bodyLines);

                if (field.Required)
                {
                    bodyLines.Add($"        if ({expr} is null)");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    bodyLines.Add($"        else if (!{closedSetType}.TryFromCode({expr}.Code, out _))");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
                    bodyLines.Add("        }");
                }
                else if (IsNullableSource(field.SourceType))
                {
                    var rawVar = state.NextLocal("raw" + field.PropertyName);
                    bodyLines.Add($"        if ({expr} is {{ }} {rawVar} && !{closedSetType}.TryFromCode({rawVar}.Code, out _))");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
                    bodyLines.Add("        }");
                }
                else
                {
                    bodyLines.Add($"        if (!{closedSetType}.TryFromCode({expr}.Code, out _))");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
                    bodyLines.Add("        }");
                }

                return field.Required ? $"{expr}!" : expr;
            }

            if (!string.Equals(sourceSimpleName, "string", StringComparison.OrdinalIgnoreCase))
            {
                // The source already carries a typed value that is not spelled as
                // the closed-set type (an alias, for example): string APIs cannot
                // apply to it, so only a missing required value fails here.
                if (field.Required && IsNullableSource(field.SourceType))
                {
                    AppendLineGap(bodyLines);
                    bodyLines.Add($"        if ({expr} is null)");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    return $"{expr}!";
                }

                return expr;
            }

            var parsedVar = state.NextLocal(field.PropertyName);
            var tempVar = state.NextLocal("parsed" + field.PropertyName);
            AppendLineGap(bodyLines);

            if (field.Required)
            {
                bodyLines.Add($"        {closedSetType} {parsedVar} = default!;");
                bodyLines.Add($"        if (string.IsNullOrWhiteSpace({expr}))");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                bodyLines.Add("        }");
                bodyLines.Add($"        else if ({closedSetType}.TryFromCode({expr}, out var {tempVar}) && {tempVar} is not null)");
                bodyLines.Add("        {");
                bodyLines.Add($"            {parsedVar} = {tempVar};");
                bodyLines.Add("        }");
                bodyLines.Add("        else");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
                bodyLines.Add("        }");
                return parsedVar;
            }

            bodyLines.Add($"        {closedSetType}? {parsedVar} = null;");
            bodyLines.Add($"        if (!string.IsNullOrWhiteSpace({expr}))");
            bodyLines.Add("        {");
            bodyLines.Add($"            if ({closedSetType}.TryFromCode({expr}, out var {tempVar}) && {tempVar} is not null)");
            bodyLines.Add("            {");
            bodyLines.Add($"                {parsedVar} = {tempVar};");
            bodyLines.Add("            }");
            bodyLines.Add("            else");
            bodyLines.Add("            {");
            bodyLines.Add($"                failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
            bodyLines.Add("            }");
            bodyLines.Add("        }");
            return parsedVar;
        }

        // 2. Typed identifier parsing (from string, Guid, or already-typed struct)
        if (field.YamlType == "id" && !string.Equals(targetBase, "Guid", StringComparison.Ordinal))
        {
            if (string.Equals(sourceSimpleName, "string", StringComparison.OrdinalIgnoreCase))
            {
                var parsedVar = state.NextLocal(field.PropertyName);
                var tempVar = state.NextLocal("parsed" + field.PropertyName);
                AppendLineGap(bodyLines);

                if (field.Required)
                {
                    bodyLines.Add($"        {targetBase} {parsedVar} = default;");
                    bodyLines.Add($"        if (string.IsNullOrWhiteSpace({expr}))");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    bodyLines.Add($"        else if ({targetBase}.TryParse({expr}, null, out var {tempVar}))");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            {parsedVar} = {tempVar};");
                    bodyLines.Add("        }");
                    bodyLines.Add("        else");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} is not a valid identifier.\", {nameofExpr}, \"invalid-id\"));");
                    bodyLines.Add("        }");
                    return parsedVar;
                }

                bodyLines.Add($"        {targetBase}? {parsedVar} = null;");
                bodyLines.Add($"        if (!string.IsNullOrWhiteSpace({expr}))");
                bodyLines.Add("        {");
                bodyLines.Add($"            if ({targetBase}.TryParse({expr}, null, out var {tempVar}))");
                bodyLines.Add("            {");
                bodyLines.Add($"                {parsedVar} = {tempVar};");
                bodyLines.Add("            }");
                bodyLines.Add("            else");
                bodyLines.Add("            {");
                bodyLines.Add($"                failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} is not a valid identifier.\", {nameofExpr}, \"invalid-id\"));");
                bodyLines.Add("            }");
                bodyLines.Add("        }");
                return parsedVar;
            }

            if (string.Equals(sourceSimpleName, "Guid", StringComparison.Ordinal))
            {
                var parsedVar = state.NextLocal(field.PropertyName);
                var rawVar = state.NextLocal("raw" + field.PropertyName);
                AppendLineGap(bodyLines);

                if (field.Required)
                {
                    if (field.AllowEmptyIdentity)
                    {
                        var accessExpr = IsNullableSource(field.SourceType) ? $"{rawVar}" : expr;
                        bodyLines.Add($"        {targetBase} {parsedVar} = default;");
                        if (IsNullableSource(field.SourceType))
                        {
                            bodyLines.Add($"        if ({expr} is {{ }} {rawVar} && {rawVar} != Guid.Empty)");
                        }
                        else
                        {
                            bodyLines.Add($"        if ({expr} != Guid.Empty)");
                        }

                        bodyLines.Add("        {");
                        bodyLines.Add($"            {parsedVar} = {targetBase}.From({accessExpr});");
                        bodyLines.Add("        }");
                        return parsedVar;
                    }

                    var accessExprReq = IsNullableSource(field.SourceType) ? $"{rawVar}" : expr;
                    bodyLines.Add($"        {targetBase} {parsedVar} = default;");
                    if (IsNullableSource(field.SourceType))
                    {
                        bodyLines.Add($"        if ({expr} is not {{ }} {rawVar} || {rawVar} == Guid.Empty)");
                    }
                    else
                    {
                        bodyLines.Add($"        if ({expr} == Guid.Empty)");
                    }

                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    bodyLines.Add("        else");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            {parsedVar} = {targetBase}.From({accessExprReq});");
                    bodyLines.Add("        }");
                    return parsedVar;
                }

                bodyLines.Add($"        {targetBase}? {parsedVar} = null;");
                if (IsNullableSource(field.SourceType))
                {
                    bodyLines.Add($"        if ({expr} is {{ }} {rawVar})");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            if ({rawVar} == Guid.Empty)");
                    bodyLines.Add("            {");
                    bodyLines.Add($"                failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} identifier cannot be empty.\", {nameofExpr}, \"invalid-id\"));");
                    bodyLines.Add("            }");
                    bodyLines.Add("            else");
                    bodyLines.Add("            {");
                    bodyLines.Add($"                {parsedVar} = {targetBase}.From({rawVar});");
                    bodyLines.Add("            }");
                    bodyLines.Add("        }");
                }
                else
                {
                    bodyLines.Add($"        if ({expr} != Guid.Empty)");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            {parsedVar} = {targetBase}.From({expr});");
                    bodyLines.Add("        }");
                }

                return parsedVar;
            }

            // Source is already the typed ID struct
            if (field.Required)
            {
                if (field.AllowEmptyIdentity)
                {
                    if (IsNullableSource(field.SourceType))
                    {
                        return $"{expr} ?? default";
                    }

                    return expr;
                }

                AppendLineGap(bodyLines);
                if (IsNullableSource(field.SourceType))
                {
                    var reqVar = state.NextLocal(field.PropertyName);
                    bodyLines.Add($"        {targetBase} {reqVar} = default;");
                    bodyLines.Add($"        if ({expr} is not {{ }} {state.NextLocal("raw" + field.PropertyName)} || {expr} == default)");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    bodyLines.Add("        else");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            {reqVar} = {expr}.Value;");
                    bodyLines.Add("        }");
                    return reqVar;
                }

                bodyLines.Add($"        if ({expr} == default)");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                bodyLines.Add("        }");
                return expr;
            }

            if (IsNullableSource(field.SourceType))
            {
                var optVar = state.NextLocal("raw" + field.PropertyName);
                AppendLineGap(bodyLines);
                bodyLines.Add($"        if ({expr} is {{ }} {optVar} && {optVar} == default)");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} identifier cannot be empty.\", {nameofExpr}, \"invalid-id\"));");
                bodyLines.Add("        }");
                return expr;
            }

            return $"{expr} == default ? null : {expr}";
        }

        // 3. Inline closed-set choices
        if (field.YamlType == "choice" || field.Choices.Count > 0)
        {
            if (!string.Equals(sourceSimpleName, "string", StringComparison.OrdinalIgnoreCase))
            {
                // The source already carries a typed choice value: its membership
                // was established when the typed value was constructed, and the
                // string choice APIs below cannot apply to it. Only a missing
                // required value fails here.
                if (field.Required && IsNullableSource(field.SourceType))
                {
                    AppendLineGap(bodyLines);
                    bodyLines.Add($"        if ({expr} is null)");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    return $"{expr}!";
                }

                return expr;
            }

            if (field.Choices.Count > 0)
            {
                var setName = state.NextStatic("Allowed" + field.PropertyName + "Choices");
                var literals = string.Join(", ", field.Choices.Select(choice => $"\"{SyncNaming.EscapeLiteral(choice)}\""));
                staticMembers.Add($"    /// <summary>The allowed choice values for {SyncNaming.EscapeXml(label)}.</summary>");
                staticMembers.Add($"    private static readonly HashSet<string> {setName} = new(StringComparer.Ordinal) {{ {literals} }};");
                AppendLineGap(bodyLines);

                if (field.Required)
                {
                    bodyLines.Add($"        if (string.IsNullOrWhiteSpace({expr}))");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    bodyLines.Add($"        else if (!{setName}.Contains({expr}))");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
                    bodyLines.Add("        }");
                    return IsNullableSource(field.SourceType) ? $"{expr}!" : expr;
                }

                bodyLines.Add($"        if (!string.IsNullOrWhiteSpace({expr}) && !{setName}.Contains({expr}))");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
                bodyLines.Add("        }");
                return expr;
            }

            if (field.Required)
            {
                AppendLineGap(bodyLines);
                bodyLines.Add($"        if (string.IsNullOrWhiteSpace({expr}))");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                bodyLines.Add("        }");
                return IsNullableSource(field.SourceType) ? $"{expr}!" : expr;
            }

            return expr;
        }

        // 4. Month strings (yyyy-MM) -> DateOnly
        if (field.IsMonth)
        {
            if (!string.Equals(sourceSimpleName, "string", StringComparison.OrdinalIgnoreCase))
            {
                // Already a DateOnly: the typed temporal source rules apply.
                return EmitTemporalOrDecimalParse(field, expr, nameofExpr, label, sourceBase, targetBase, bodyLines, state, usings);
            }

            usings.Add("System.Globalization");
            var parsedVar = state.NextLocal(field.PropertyName);
            var tempVar = state.NextLocal("parsed" + field.PropertyName);
            AppendLineGap(bodyLines);

            if (field.Required)
            {
                bodyLines.Add($"        DateOnly {parsedVar} = default;");
                bodyLines.Add($"        if (string.IsNullOrWhiteSpace({expr}))");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                bodyLines.Add("        }");
                bodyLines.Add($"        else if (DateOnly.TryParseExact({expr}, \"yyyy-MM\", CultureInfo.InvariantCulture, DateTimeStyles.None, out var {tempVar}))");
                bodyLines.Add("        {");
                bodyLines.Add($"            {parsedVar} = {tempVar};");
                bodyLines.Add("        }");
                bodyLines.Add("        else");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} must use yyyy-MM format.\", {nameofExpr}, \"invalid-month\"));");
                bodyLines.Add("        }");
                return parsedVar;
            }

            bodyLines.Add($"        DateOnly? {parsedVar} = null;");
            bodyLines.Add($"        if (!string.IsNullOrWhiteSpace({expr}))");
            bodyLines.Add("        {");
            bodyLines.Add($"            if (DateOnly.TryParseExact({expr}, \"yyyy-MM\", CultureInfo.InvariantCulture, DateTimeStyles.None, out var {tempVar}))");
            bodyLines.Add("            {");
            bodyLines.Add($"                {parsedVar} = {tempVar};");
            bodyLines.Add("            }");
            bodyLines.Add("            else");
            bodyLines.Add("            {");
            bodyLines.Add($"                failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} must use yyyy-MM format.\", {nameofExpr}, \"invalid-month\"));");
            bodyLines.Add("            }");
            bodyLines.Add("        }");
            return parsedVar;
        }

        // 5. DateOnly / DateTimeOffset / decimal (from string or already-typed)
        if (field.YamlType is "date" or "date-time" or "decimal")
        {
            return EmitTemporalOrDecimalParse(field, expr, nameofExpr, label, sourceBase, targetBase, bodyLines, state, usings);
        }

        // 6. Shape-referenced text or nullable-to-non-nullable narrowing. Plain pass-through
        // string -> string fields without a shape belong to the validator stage so the parser
        // never short-circuits validator-owned error codes. List and object fields reach here
        // unchanged: their items carry no raw-to-typed conversion.
        if (field.Required && string.Equals(sourceSimpleName, "string", StringComparison.OrdinalIgnoreCase)
            && (IsNullableSource(field.SourceType) || field.Shape is { Length: > 0 }))
        {
            AppendLineGap(bodyLines);
            bodyLines.Add($"        if (string.IsNullOrWhiteSpace({expr}))");
            bodyLines.Add("        {");
            bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
            bodyLines.Add("        }");
            return IsNullableSource(field.SourceType) ? $"{expr}!" : expr;
        }

        return expr;
    }

    /// <summary>Emits parsing or range validation for <c>date</c>, <c>date-time</c>, and <c>decimal</c> inputs.</summary>
    /// <param name="field">The parser field specification.</param>
    /// <param name="expr">The source expression reading the raw input value.</param>
    /// <param name="nameofExpr">The <c>nameof(...)</c> expression for failure reporting.</param>
    /// <param name="label">The human-readable input label.</param>
    /// <param name="sourceBase">The stripped source C# type name.</param>
    /// <param name="targetBase">The stripped target C# type name.</param>
    /// <param name="bodyLines">The method body lines list to append to.</param>
    /// <param name="state">The per-parser variable naming state.</param>
    /// <param name="usings">The collected using directives set.</param>
    /// <returns>The expression producing the parsed value.</returns>
    private static string EmitTemporalOrDecimalParse(
        ParserField field,
        string expr,
        string nameofExpr,
        string label,
        string sourceBase,
        string targetBase,
        List<string> bodyLines,
        EmitState state,
        SortedSet<string> usings)
    {
        if (string.Equals(SimpleTypeName(sourceBase), "string", StringComparison.OrdinalIgnoreCase))
        {
            usings.Add("System.Globalization");
            var parsedVar = state.NextLocal(field.PropertyName);
            var tempVar = state.NextLocal("parsed" + field.PropertyName);
            var (tryParseExpr, errorCode, errorMessage) = field.YamlType switch
            {
                "date" => (
                    $"DateOnly.TryParse({expr}, CultureInfo.InvariantCulture, DateTimeStyles.None, out var {tempVar})",
                    "invalid-date",
                    $"The {SyncNaming.EscapeLiteral(label)} is not a valid date."),
                "date-time" => (
                    $"DateTimeOffset.TryParse({expr}, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var {tempVar})",
                    "invalid-datetime",
                    $"The {SyncNaming.EscapeLiteral(label)} is not a valid timestamp."),
                _ => (
                    $"decimal.TryParse({expr}, NumberStyles.Number, CultureInfo.InvariantCulture, out var {tempVar})",
                    "invalid-decimal",
                    $"The {SyncNaming.EscapeLiteral(label)} is not a valid decimal number."),
            };

            AppendLineGap(bodyLines);

            if (field.Required)
            {
                bodyLines.Add($"        {targetBase} {parsedVar} = default;");
                bodyLines.Add($"        if (string.IsNullOrWhiteSpace({expr}))");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                bodyLines.Add("        }");
                bodyLines.Add($"        else if ({tryParseExpr})");
                bodyLines.Add("        {");
                bodyLines.Add($"            {parsedVar} = {tempVar};");
                EmitSignCheck(field, parsedVar, nameofExpr, label, bodyLines, "            ");
                bodyLines.Add("        }");
                bodyLines.Add("        else");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"{errorMessage}\", {nameofExpr}, \"{errorCode}\"));");
                bodyLines.Add("        }");
                return parsedVar;
            }

            bodyLines.Add($"        {targetBase}? {parsedVar} = null;");
            bodyLines.Add($"        if (!string.IsNullOrWhiteSpace({expr}))");
            bodyLines.Add("        {");
            bodyLines.Add($"            if ({tryParseExpr})");
            bodyLines.Add("            {");
            bodyLines.Add($"                {parsedVar} = {tempVar};");
            EmitSignCheck(field, tempVar, nameofExpr, label, bodyLines, "                ");
            bodyLines.Add("            }");
            bodyLines.Add("            else");
            bodyLines.Add("            {");
            bodyLines.Add($"                failures.Add(new ValidationFailure(\"{errorMessage}\", {nameofExpr}, \"{errorCode}\"));");
            bodyLines.Add("            }");
            bodyLines.Add("        }");
            return parsedVar;
        }

        // Source is already DateOnly / DateTimeOffset / decimal. A required
        // typed temporal value left at its default (DateOnly.MinValue or the
        // default DateTimeOffset) is the absent sentinel on a non-nullable
        // source and fails as required, like a blank raw string.
        if ((field.YamlType is "date" or "date-time" || field.IsMonth) && field.Required)
        {
            AppendLineGap(bodyLines);
            if (IsNullableSource(field.SourceType))
            {
                var reqVar = state.NextLocal(field.PropertyName);
                var rawVar = state.NextLocal("raw" + field.PropertyName);
                bodyLines.Add($"        {targetBase} {reqVar} = default;");
                bodyLines.Add($"        if ({expr} is not {{ }} {rawVar} || {rawVar} == default)");
                bodyLines.Add("        {");
                bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                bodyLines.Add("        }");
                bodyLines.Add("        else");
                bodyLines.Add("        {");
                bodyLines.Add($"            {reqVar} = {rawVar};");
                bodyLines.Add("        }");
                return reqVar;
            }

            bodyLines.Add($"        if ({expr} == default)");
            bodyLines.Add("        {");
            bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
            bodyLines.Add("        }");
            return expr;
        }

        // An optional typed temporal value on a non-nullable source carries
        // absence as its default, so the absent default passes into
        // {UseCase}Parsed as null instead of a year-one date. This mirrors
        // the optional decimal and typed identifier defaults above.
        if ((field.YamlType is "date" or "date-time" || field.IsMonth)
            && !field.Required
            && !IsNullableSource(field.SourceType)
            && IsNullableSource(field.TargetType))
        {
            return $"{expr} == default ? null : {expr}";
        }

        if (field.YamlType == "decimal")
        {
            if (IsNullableSource(field.SourceType))
            {
                var decVar = state.NextLocal("raw" + field.PropertyName);
                if (field.Required)
                {
                    var reqVar = state.NextLocal(field.PropertyName);
                    AppendLineGap(bodyLines);
                    bodyLines.Add($"        decimal {reqVar} = default;");
                    bodyLines.Add($"        if ({expr} is not {{ }} {decVar})");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            failures.Add(new ValidationFailure(\"{RequiredMessageOf(label)}\", {nameofExpr}, \"required\"));");
                    bodyLines.Add("        }");
                    bodyLines.Add("        else");
                    bodyLines.Add("        {");
                    bodyLines.Add($"            {reqVar} = {decVar};");
                    EmitSignCheck(field, reqVar, nameofExpr, label, bodyLines, "            ");
                    bodyLines.Add("        }");
                    return reqVar;
                }

                if (field.Sign is "positive" or "non-negative")
                {
                    AppendLineGap(bodyLines);
                    bodyLines.Add($"        if ({expr} is {{ }} {decVar})");
                    bodyLines.Add("        {");
                    EmitSignCheck(field, decVar, nameofExpr, label, bodyLines, "            ");
                    bodyLines.Add("        }");
                }

                return expr;
            }

            if (field.Sign is "positive" or "non-negative")
            {
                AppendLineGap(bodyLines);

                if (field.Required)
                {
                    EmitSignCheck(field, expr, nameofExpr, label, bodyLines, "        ");
                }
                else
                {
                    // An optional input on a non-nullable decimal source carries
                    // absence as the default 0: only a present non-zero value is
                    // sign-checked, and the absent default passes into {UseCase}Parsed
                    // as null instead of conversion-failing the sign constraint.
                    bodyLines.Add($"        if ({expr} != 0m)");
                    bodyLines.Add("        {");
                    EmitSignCheck(field, expr, nameofExpr, label, bodyLines, "            ");
                    bodyLines.Add("        }");

                    if (IsNullableSource(field.TargetType))
                    {
                        return $"{expr} == 0m ? null : {expr}";
                    }
                }
            }
        }

        return expr;
    }

    /// <summary>Emits sign bounds checks for decimal inputs declaring <c>sign: positive</c> or <c>non-negative</c>.</summary>
    /// <param name="field">The parser field specification.</param>
    /// <param name="valueExpr">The expression holding the numeric value.</param>
    /// <param name="nameofExpr">The <c>nameof(...)</c> expression for failure reporting.</param>
    /// <param name="label">The human-readable input label.</param>
    /// <param name="bodyLines">The method body lines list to append to.</param>
    /// <param name="indent">The indentation prefix for emitted lines.</param>
    private static void EmitSignCheck(
        ParserField field,
        string valueExpr,
        string nameofExpr,
        string label,
        List<string> bodyLines,
        string indent)
    {
        if (field.Sign == "positive")
        {
            bodyLines.Add($"{indent}if ({valueExpr} <= 0m)");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} must be positive.\", {nameofExpr}, \"out-of-range\"));");
            bodyLines.Add($"{indent}}}");
        }
        else if (field.Sign == "non-negative")
        {
            bodyLines.Add($"{indent}if ({valueExpr} < 0m)");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(\"The {SyncNaming.EscapeLiteral(label)} cannot be negative.\", {nameofExpr}, \"out-of-range\"));");
            bodyLines.Add($"{indent}}}");
        }
    }

    /// <summary>Reads all non-derived inputs of a use case record and resolves source/target parser field types.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="fallbackModule">The module name resolved for the use case.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="messageName">The inbound message type name.</param>
    /// <param name="handWrittenProps">Optional hand-written message index read from the message files on disk.</param>
    /// <returns>The ordered list of resolved parser fields.</returns>
    private static List<ParserField> ReadParserFields(
        ProjectModel model,
        SyncTarget target,
        string fallbackModule,
        Record record,
        string messageName,
        MessagePropertiesIndex? handWrittenProps)
    {
        var fields = new List<ParserField>();
        var takenProps = new HashSet<string>(StringComparer.Ordinal);
        var takenNested = new HashSet<string>(StringComparer.Ordinal);
        var closedSetsTarget = model.Config.Sync.FirstOrDefault(item =>
            item.Kind == "closed-sets" && item.Stack == "dotnet");
        var declaresIdentityRequired = DeclaresIdentityRequiredRefusal(record);

        foreach (var node in record.Objects(RecordFields.Inputs))
        {
            var name = TextOf(node, RecordFields.Name);

            if (!SyncPlan.IsTopLevelFieldName(name)
                || string.Equals(TextOf(node, RecordFields.Origin), "derived", StringComparison.Ordinal))
            {
                continue;
            }

            var propName = SyncNaming.UniqueName(ScaffoldNaming.PropertyName(name), takenProps);
            var yamlType = TextOf(node, RecordFields.Type) ?? "text";
            var optional = node.ValueKind == JsonValueKind.Object
                && node.TryGetProperty(RecordFields.Optional, out var optionalFlag)
                && optionalFlag.ValueKind == JsonValueKind.True;
            var statedRequired = node.ValueKind == JsonValueKind.Object
                && node.TryGetProperty(RecordFields.Required, out var flag)
                && flag.ValueKind == JsonValueKind.True;

            // optional: true always wins: an optional input is never over-validated
            // as required, whatever the legacy required flag beside it states.
            var required = statedRequired && !optional;
            var meaning = TextOf(node, RecordFields.Meaning);
            var source = TextOf(node, RecordFields.Source);
            var opaque = IsHeldOpaque(node);
            var identifies = opaque ? null : TextOf(node, RecordFields.Identifies);
            var choices = SyncPlan.EntryStrings(node, RecordFields.Choices);
            var shape = TextOf(node, "shape");
            var sign = TextOf(node, "sign");

            var defaultType = ResolveMessageInputType(node, yamlType, name, messageName, required, identifies, takenNested);
            var handWrittenMessageProps = handWrittenProps is not null
                && handWrittenProps.PropertiesByType.TryGetValue(messageName, out var messageProps)
                    ? messageProps
                    : null;
            string? foundHandWrittenType = null;
            var hasHandWrittenSource = handWrittenMessageProps is not null
                && handWrittenMessageProps.TryGetValue(propName, out foundHandWrittenType)
                && foundHandWrittenType is { Length: > 0 };
            var sourceType = hasHandWrittenSource ? foundHandWrittenType! : defaultType;

            var isTypedId = yamlType == "id"
                && !opaque
                && !string.Equals(ScaffoldNaming.IdType(identifies), "Guid", StringComparison.Ordinal);
            var isMonth = yamlType == "text"
                && (IsMonthReference(name) || IsMonthReference(shape));
            var (closedSetType, closedSetNs) = ResolveClosedSetHierarchy(model, closedSetsTarget, fallbackModule, yamlType, name, shape);

            string targetType;
            if (closedSetType is not null)
            {
                targetType = required ? closedSetType : closedSetType + "?";
            }
            else if (isTypedId)
            {
                var idName = ScaffoldNaming.IdType(identifies);
                targetType = required ? idName : idName + "?";
            }
            else if (isMonth)
            {
                targetType = required ? "DateOnly" : "DateOnly?";
            }
            else if (yamlType is "date" or "date-time" or "decimal")
            {
                targetType = ScaffoldNaming.FieldType(yamlType, required);
            }
            else
            {
                targetType = sourceType;
            }

            // A hand-written message property that already carries a strongly typed
            // identifier keeps that identifier on {UseCase}Parsed instead of the
            // parent aggregate identifier from identifies: the generated parser
            // passes the message property through unchanged, so replacing its type
            // would not compile. The preserved type keeps the required or optional
            // nullability the record states for the field.
            IReadOnlyList<string>? preservedIdNamespaces = null;

            if ((isTypedId || yamlType == "id") && closedSetType is null && hasHandWrittenSource && handWrittenProps is not null)
            {
                if (ResolvePreservedTypedId(model, handWrittenProps, messageName, sourceType, required) is { } preserved)
                {
                    targetType = preserved.TargetType;
                    preservedIdNamespaces = preserved.Namespaces;
                }
            }

            // A hand-written property type carried verbatim into {UseCase}Parsed
            // (a list, object, value object, or typed identifier type such as
            // IReadOnlyList&lt;ProductVariantId&gt; or a custom record type) names
            // types through the namespaces the hand-written message file imports.
            // Resolve every custom type token of the carried source and target
            // types so {UseCase}Parsed and {UseCase}Parser import those namespaces
            // instead of only the inputs namespace.
            if (hasHandWrittenSource
                && handWrittenProps is not null
                && (preservedIdNamespaces is not null
                    || string.Equals(targetType, sourceType, StringComparison.Ordinal)))
            {
                var resolvedNamespaces = ResolveHandWrittenTypeNamespaces(
                    model,
                    handWrittenProps,
                    messageName,
                    targetType,
                    sourceType);

                if (resolvedNamespaces.Count > 0)
                {
                    var merged = new List<string>();

                    if (preservedIdNamespaces is not null)
                    {
                        merged.AddRange(preservedIdNamespaces);
                    }

                    foreach (var resolvedNamespace in resolvedNamespaces)
                    {
                        if (!merged.Contains(resolvedNamespace, StringComparer.Ordinal))
                        {
                            merged.Add(resolvedNamespace);
                        }
                    }

                    preservedIdNamespaces = merged;
                }
            }

            var needsParsing = isTypedId
                || yamlType == "choice"
                || choices.Count > 0
                || yamlType is "date" or "date-time" or "decimal"
                || shape is { Length: > 0 }
                || isMonth
                || closedSetType is not null;

            var allowEmptyIdentity = declaresIdentityRequired
                && isTypedId
                && source is not ("session" or "clock" or "system")
                && TextOf(node, RecordFields.Origin) is not ("verified-claim" or "derived");

            fields.Add(new ParserField(
                name,
                propName,
                yamlType,
                sourceType,
                targetType,
                required,
                identifies,
                choices,
                shape,
                sign,
                needsParsing,
                isMonth,
                closedSetType,
                closedSetNs,
                optional,
                source,
                preservedIdNamespaces,
                meaning,
                allowEmptyIdentity));
        }

        return fields;
    }

    /// <summary>Whether the use case declares an identity-required refusal whose domain rule handles empty identifiers.</summary>
    /// <param name="record">The owning use case record.</param>
    /// <returns>True when any refusal code ends with <c>-identity-required</c>.</returns>
    private static bool DeclaresIdentityRequiredRefusal(Record record)
    {
        foreach (var entry in record.Objects(RecordFields.Results))
        {
            var code = TextOf(entry, RecordFields.Refusal) ?? TextOf(entry, RecordFields.Code);
            if (code is { Length: > 0 }
                && code.EndsWith("-identity-required", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves a matching closed-set type when a <c>closed-sets</c> target is configured and the type exists in source.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="closedSetsTarget">The <c>closed-sets</c> sync target, or null.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="yamlType">The input field YAML type.</param>
    /// <param name="fieldName">The input field YAML name.</param>
    /// <param name="shape">The optional referenced shape identifier.</param>
    /// <returns>The closed-set hierarchy type name and namespace when matched, or nulls.</returns>
    private static (string? TypeName, string? Namespace) ResolveClosedSetHierarchy(
        ProjectModel model,
        SyncTarget? closedSetsTarget,
        string module,
        string yamlType,
        string fieldName,
        string? shape)
    {
        if (closedSetsTarget is null || (yamlType != "choice" && string.IsNullOrWhiteSpace(shape)))
        {
            return (null, null);
        }

        var candidateStem = shape is { Length: > 0 }
            ? Naming.UseCaseStem(SyncNaming.StripFragment(shape))
            : Naming.Kebab(fieldName);

        foreach (var candidate in model.Records.Where(r => !r.Derived && r.Module is not null))
        {
            if (candidate.Type is not (RecordTypes.RuleTable or RecordTypes.Setting))
            {
                continue;
            }

            if (!string.Equals(candidate.Module, module, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!Identifiers.TrySplit(candidate.Id, out _, out _, out var recName)
                || !string.Equals(recName, candidateStem, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var typeName = SyncNaming.ConstName(recName);

            if (candidate.Strings(RecordFields.Choices).Count > 0)
            {
                var ns = SyncNaming.ResolveModule(closedSetsTarget.Namespace, candidate.Module!);
                return (typeName, ns);
            }

            if (candidate.Type == RecordTypes.Setting && HasSettingChoices(candidate))
            {
                if (PlatformTypeLocator.ResolveAnyTypeNamespace(model, typeName) is { Length: > 0 } declaredNs)
                {
                    return (typeName, declaredNs);
                }

                var closedSetsFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, closedSetsTarget, candidate.Module!);

                if (SyncPlan.FindDeclaredType(model, closedSetsFolder, null, typeName, ignoreCase: false) is { } declaredInTarget)
                {
                    return (declaredInTarget.TypeName, declaredInTarget.Namespace);
                }

                return (null, null);
            }
        }

        return (null, null);
    }

    /// <summary>Whether a setting record declares <c>value.choices</c>.</summary>
    /// <param name="setting">The candidate setting record.</param>
    /// <returns>True when the setting defines one or more choices; otherwise false.</returns>
    private static bool HasSettingChoices(Record setting) =>
        setting.Raw.ValueKind == JsonValueKind.Object
        && setting.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
        && valueNode.ValueKind == JsonValueKind.Object
        && SyncPlan.EntryStrings(valueNode, RecordFields.Choices).Count > 0;

    /// <summary>Whether a field name or shape identifier denotes a calendar month value.</summary>
    /// <param name="value">The field name or shape reference.</param>
    /// <returns>True when the identifier represents a calendar month; otherwise false.</returns>
    private static bool IsMonthReference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var clean = Naming.UseCaseStem(SyncNaming.StripFragment(value));
        return clean.EndsWith("month", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("-month", StringComparison.OrdinalIgnoreCase)
            || string.Equals(clean, "year-month", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Resolves the default C# property type matching <see cref="UseCaseMessagesRenderer"/> for an input node.</summary>
    /// <param name="node">The YAML input object element.</param>
    /// <param name="yamlType">The YAML input type.</param>
    /// <param name="name">The YAML input name.</param>
    /// <param name="ownerTypeName">The owning message type name.</param>
    /// <param name="required">Whether the input is required.</param>
    /// <param name="identifies">The optional <c>identifies</c> target.</param>
    /// <param name="takenNested">The set of already allocated nested part type names.</param>
    /// <returns>The resolved C# property type string.</returns>
    private static string ResolveMessageInputType(
        JsonElement node,
        string yamlType,
        string name,
        string ownerTypeName,
        bool required,
        string? identifies,
        HashSet<string> takenNested)
    {
        if (yamlType == "object")
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + ScaffoldNaming.PropertyName(name), takenNested);
            return required ? nestedName : nestedName + "?";
        }

        if (yamlType == "list"
            && node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty(RecordFields.Items, out var itemNode)
            && itemNode.ValueKind == JsonValueKind.Object)
        {
            if (itemNode.TryGetProperty(RecordFields.Fields, out var rowFields)
                && rowFields.ValueKind == JsonValueKind.Array)
            {
                var nestedName = SyncNaming.UniqueName(ownerTypeName + RowNameOf(name), takenNested);
                return ScaffoldNaming.FieldType("list", required, nestedName);
            }

            var itemType = TextOf(itemNode, RecordFields.Type);
            var scalarItemType = itemType == "id"
                ? (IsHeldOpaque(itemNode) ? "Guid" : ScaffoldNaming.FieldType(itemType, required: true))
                : itemType is { Length: > 0 }
                    ? ScaffoldNaming.FieldType(itemType, required: true)
                    : "string";
            return ScaffoldNaming.FieldType("list", required, scalarItemType);
        }

        if (yamlType == "id")
        {
            var idType = IsHeldOpaque(node) ? "Guid" : ScaffoldNaming.IdType(identifies);
            return required ? idType : idType + "?";
        }

        return ScaffoldNaming.FieldType(yamlType, required);
    }

    /// <summary>Whether a field node declares <c>held: opaque</c>, keeping its identifier as a raw <see cref="Guid" />.</summary>
    /// <param name="node">The field node as written.</param>
    /// <returns>True when the node states <c>held: opaque</c>.</returns>
    private static bool IsHeldOpaque(JsonElement node) =>
        string.Equals(TextOf(node, "held"), "opaque", StringComparison.Ordinal);

    /// <summary>Collects typed identifier, kernel value, and collection usings needed by <c>{UseCase}Parsed</c> and <c>{UseCase}Parser</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="currentTarget">The active <c>parsers</c> sync target.</param>
    /// <param name="fallbackModule">The module name resolved for the use case.</param>
    /// <param name="fields">The resolved parser fields.</param>
    /// <returns>A sorted list of additional using namespaces.</returns>
    private static List<string> CollectExtraUsings(
        ProjectModel model,
        SyncTarget currentTarget,
        string fallbackModule,
        IReadOnlyList<ParserField> fields)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal);
        var pattern = SyncPlan.TypedIdsNamespacePatternOf(model, currentTarget);
        var root = pattern.Length > 0 ? pattern.Split('.')[0] : currentTarget.Namespace.Split('.')[0];

        foreach (var field in fields)
        {
            if (field.PreservedIdNamespaces is not null)
            {
                foreach (var preservedNs in field.PreservedIdNamespaces)
                {
                    if (preservedNs.Length > 0)
                    {
                        usings.Add(preservedNs);
                    }
                }
            }
            else if (field.YamlType == "id" && !string.Equals(ScaffoldNaming.IdType(field.Identifies), "Guid", StringComparison.Ordinal))
            {
                var idType = ScaffoldNaming.IdType(field.Identifies);

                if (PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
                {
                    usings.Add(kernelNamespace);
                }
                else if (SyncNaming.TrySplitAggregateIdentifies(field.Identifies, out var home, out var aggregateName))
                {
                    if (home is null)
                    {
                        var bare = SyncNaming.StripFragment(field.Identifies!);
                        home = model.Records
                            .FirstOrDefault(r => r.Type == RecordTypes.Aggregate && string.Equals(r.Id, bare, StringComparison.Ordinal))
                            ?.Module ?? fallbackModule;
                    }

                    usings.Add(SyncPlan.TypedIdNamespaceOf(model, currentTarget, home, aggregateName));
                }
                else if (field.Identifies is { Length: > 0 } actorId && actorId.StartsWith("actor/", StringComparison.Ordinal))
                {
                    var actorName = Naming.UseCaseStem(SyncNaming.StripFragment(actorId));
                    if (actorName.Length > 0)
                    {
                        usings.Add(SyncPlan.TypedIdNamespaceOf(model, currentTarget, fallbackModule, actorName));
                    }
                }
                else if (PlatformTypeLocator.ResolveAnyTypeNamespace(model, idType) is { Length: > 0 } locatedNamespace)
                {
                    usings.Add(locatedNamespace);
                }
            }

            if (HoldsType(field.TargetType, "Money") || HoldsType(field.SourceType, "Money"))
            {
                usings.Add(root + ".Kernel.Values");
            }

            AddKernelTypeUsings(model, usings, field.TargetType);
            AddKernelTypeUsings(model, usings, field.SourceType);
        }

        return [.. usings];
    }

    /// <summary>Reads declared property/parameter C# types when a hand-written message file exists on disk, reusing the property index built once per module and contracts folder pair for this collect pass.</summary>
    /// <param name="moduleFolder">The module root folder on disk.</param>
    /// <param name="contractsFolder">The optional sibling Contracts folder on disk.</param>
    /// <param name="messageName">The message class/record name to locate.</param>
    /// <param name="treesByPath">The syntax trees already parsed in this collect pass, by full file path.</param>
    /// <param name="sourceTreeLookup">The model's normalized source trees by full file path.</param>
    /// <param name="propertiesByModule">The hand-written message property indexes built so far in this collect pass, by module and contracts folder pair.</param>
    /// <returns>The scanned message index when the message type was found, or null if no hand-written message was found.</returns>
    private static MessagePropertiesIndex? ReadHandWrittenMessageProperties(
        string moduleFolder,
        string? contractsFolder,
        string messageName,
        Dictionary<string, SyntaxTree> treesByPath,
        Dictionary<string, SyntaxTree> sourceTreeLookup,
        Dictionary<string, MessagePropertiesIndex> propertiesByModule)
    {
        var key = MessagePropertiesCacheKey(moduleFolder, contractsFolder);

        if (!propertiesByModule.TryGetValue(key, out var index))
        {
            index = BuildMessagePropertiesIndex(moduleFolder, contractsFolder, treesByPath, sourceTreeLookup);
            propertiesByModule[key] = index;
        }

        return index.PropertiesByType.ContainsKey(messageName) ? index : null;
    }

    /// <summary>Builds the property index of every type declared in non-generated C# files under the module folder and then the contracts folder, keeping the first declaration of each type name in file-path order.</summary>
    /// <param name="moduleFolder">The module root folder on disk.</param>
    /// <param name="contractsFolder">The optional sibling Contracts folder on disk.</param>
    /// <param name="treesByPath">The syntax trees already parsed in this collect pass, by full file path.</param>
    /// <param name="sourceTreeLookup">The model's normalized source trees by full file path.</param>
    /// <returns>The declared C# types of the folders by type name, case-insensitively, each mapped to its property name to declared C# type map, with the declared namespaces and declaring-file imports of every top-level type.</returns>
    private static MessagePropertiesIndex BuildMessagePropertiesIndex(
        string moduleFolder,
        string? contractsFolder,
        Dictionary<string, SyntaxTree> treesByPath,
        Dictionary<string, SyntaxTree> sourceTreeLookup)
    {
        var propertiesByType = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var namespacesByType = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var importsByType = new Dictionary<string, MessageFileImports>(StringComparer.OrdinalIgnoreCase);
        var globalUsings = new SortedSet<string>(StringComparer.Ordinal);
        var roots = new List<string>();
        if (Directory.Exists(moduleFolder))
        {
            roots.Add(moduleFolder);
        }

        if (contractsFolder is { Length: > 0 } && Directory.Exists(contractsFolder)
            && !string.Equals(moduleFolder, contractsFolder, StringComparison.OrdinalIgnoreCase))
        {
            roots.Add(contractsFolder);
        }

        foreach (var root in roots)
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                    .OrderBy(path => path, StringComparer.Ordinal);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                if (file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                var tree = GetSyntaxTree(file, treesByPath, sourceTreeLookup);

                if (tree is null)
                {
                    continue;
                }

                var fileRoot = tree.GetRoot();

                if (fileRoot is CompilationUnitSyntax compilationUnit)
                {
                    foreach (var directive in compilationUnit.Usings)
                    {
                        if (directive.Alias is null
                            && !directive.GlobalKeyword.IsKind(SyntaxKind.None)
                            && directive.Name is not null)
                        {
                            globalUsings.Add(directive.Name.ToString());
                        }
                    }
                }

                foreach (var declaration in fileRoot.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    var typeName = declaration.Identifier.ValueText;

                    if (typeName.Length == 0)
                    {
                        continue;
                    }

                    if (declaration.Parent is not TypeDeclarationSyntax)
                    {
                        var declaredNamespace = NamespaceOfDeclaration(declaration);

                        if (declaredNamespace is { Length: > 0 })
                        {
                            if (!namespacesByType.TryGetValue(typeName, out var declaredNamespaces))
                            {
                                declaredNamespaces = [];
                                namespacesByType[typeName] = declaredNamespaces;
                            }

                            if (!declaredNamespaces.Contains(declaredNamespace, StringComparer.Ordinal))
                            {
                                declaredNamespaces.Add(declaredNamespace);
                            }
                        }

                        if (!importsByType.ContainsKey(typeName))
                        {
                            importsByType[typeName] = new MessageFileImports(declaredNamespace, UsingsOfDeclaration(declaration));
                        }
                    }

                    if (propertiesByType.ContainsKey(typeName))
                    {
                        continue;
                    }

                    propertiesByType[typeName] = ExtractMessageProperties(declaration);
                }
            }
        }

        return new MessagePropertiesIndex(propertiesByType, namespacesByType, importsByType, [.. globalUsings]);
    }

    /// <summary>The dotted namespace enclosing one type declaration, or null when none wraps it.</summary>
    /// <param name="declaration">The type declaration to locate.</param>
    /// <returns>The enclosing namespace text, or null.</returns>
    private static string? NamespaceOfDeclaration(SyntaxNode declaration)
    {
        var parts = declaration.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Select(namespaceNode => namespaceNode.Name.ToString())
            .Reverse()
            .Where(name => name.Length > 0)
            .ToList();

        return parts.Count > 0 ? string.Join('.', parts) : null;
    }

    /// <summary>Collects the non-alias, non-static, non-global using namespaces in scope at one declaration from its enclosing compilation unit and namespace declarations.</summary>
    /// <param name="declaration">The declaration whose in-scope usings are read.</param>
    /// <returns>The distinct using namespace texts in ancestor order.</returns>
    private static List<string> UsingsOfDeclaration(SyntaxNode declaration)
    {
        var usings = new List<string>();

        foreach (var ancestor in declaration.Ancestors())
        {
            IEnumerable<UsingDirectiveSyntax>? declared = ancestor switch
            {
                CompilationUnitSyntax compilationUnit => compilationUnit.Usings,
                BaseNamespaceDeclarationSyntax namespaceDeclaration => namespaceDeclaration.Usings,
                _ => null,
            };

            if (declared is null)
            {
                continue;
            }

            foreach (var directive in declared)
            {
                if (directive.Alias is not null
                    || !directive.StaticKeyword.IsKind(SyntaxKind.None)
                    || !directive.GlobalKeyword.IsKind(SyntaxKind.None)
                    || directive.Name is null)
                {
                    continue;
                }

                var name = directive.Name.ToString();

                if (name.Length > 0 && !usings.Contains(name, StringComparer.Ordinal))
                {
                    usings.Add(name);
                }
            }
        }

        return usings;
    }

    /// <summary>Resolves the preserved target type when a hand-written message property already carries a strongly typed identifier: a simple type name ending in <c>Id</c> that is not a primitive, <c>string</c>, or <c>Guid</c> and matches a declared identifier type reachable through the message file imports, the message file namespace, or the model type locator.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="index">The scanned hand-written message index of the module folder pair.</param>
    /// <param name="messageName">The inbound message type name.</param>
    /// <param name="sourceType">The declared C# type of the hand-written message property.</param>
    /// <param name="required">Whether the record states the input as required, fixing the preserved nullability.</param>
    /// <returns>The preserved target type text and its import namespaces, or null when the property type is a raw value the parser must convert.</returns>
    private static (string TargetType, IReadOnlyList<string> Namespaces)? ResolvePreservedTypedId(
        ProjectModel model,
        MessagePropertiesIndex index,
        string messageName,
        string sourceType,
        bool required)
    {
        var sourceBase = StripNullable(sourceType.Trim()).Replace(" ", "");

        if (sourceBase.Length == 0
            || sourceBase.Contains('<')
            || sourceBase.Contains('[')
            || sourceBase.Contains(']')
            || sourceBase.Contains('('))
        {
            return null;
        }

        var dot = sourceBase.LastIndexOf('.');
        var simple = dot >= 0 ? sourceBase[(dot + 1)..] : sourceBase;

        if (simple.Length <= 2
            || !simple.EndsWith("Id", StringComparison.Ordinal)
            || simple is "string" or "Guid" or "int" or "long" or "short" or "byte" or "sbyte"
                or "uint" or "ushort" or "ulong" or "bool" or "decimal" or "double" or "float"
                or "char" or "object" or "DateTime" or "DateOnly" or "DateTimeOffset" or "TimeSpan")
        {
            return null;
        }

        var suffix = required ? "" : "?";
        var targetType = sourceBase + suffix;

        // A fully qualified spelling needs no using in {UseCase}Parsed: the
        // qualification the hand-written message already carries is preserved as is.
        if (dot >= 0)
        {
            return (targetType, []);
        }

        var imports = index.ImportsByType.TryGetValue(messageName, out var messageImports) ? messageImports : null;
        var ownNamespace = imports?.Namespace;
        var importNamespaces = new List<string>();

        if (imports is not null)
        {
            importNamespaces.AddRange(imports.Usings);
        }

        foreach (var globalUsing in index.GlobalUsings)
        {
            if (!importNamespaces.Contains(globalUsing, StringComparer.Ordinal))
            {
                importNamespaces.Add(globalUsing);
            }
        }

        List<string> declaredNamespaces = [];

        if (index.NamespacesByType.TryGetValue(simple, out var declared))
        {
            declaredNamespaces = declared;
        }

        var ownMatches = declaredNamespaces
            .Where(ns => string.Equals(ns, ownNamespace, StringComparison.Ordinal))
            .ToList();

        if (ownMatches.Count > 0)
        {
            return (targetType, ownMatches);
        }

        var importMatches = declaredNamespaces
            .Where(ns => importNamespaces.Contains(ns, StringComparer.Ordinal))
            .ToList();

        if (importMatches.Count > 0)
        {
            return (targetType, [importMatches[0]]);
        }

        if (declaredNamespaces.Count == 1)
        {
            return (targetType, declaredNamespaces);
        }

        if (PlatformTypeLocator.ResolveAnyTypeNamespace(model, simple) is { Length: > 0 } locatedNamespace)
        {
            return (targetType, [locatedNamespace]);
        }

        // No scanned declaration and no located type: the identifier can only reach
        // {UseCase}Parsed through the namespaces the message file itself imports.
        var fallbackNamespaces = new List<string>();

        if (ownNamespace is { Length: > 0 })
        {
            fallbackNamespaces.Add(ownNamespace);
        }

        foreach (var ns in importNamespaces)
        {
            if (ns.StartsWith("System", StringComparison.Ordinal)
                || ns.Contains("LiteBus", StringComparison.Ordinal)
                || fallbackNamespaces.Contains(ns, StringComparer.Ordinal))
            {
                continue;
            }

            fallbackNamespaces.Add(ns);
        }

        return fallbackNamespaces.Count > 0 ? (targetType, fallbackNamespaces) : null;
    }

    /// <summary>Resolves the import namespaces of every custom type token named by hand-written message property types carried into <c>{UseCase}Parsed</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="index">The scanned hand-written message index of the module folder pair.</param>
    /// <param name="messageName">The inbound message type name whose declaring file imports are read.</param>
    /// <param name="typeTexts">The C# type texts to extract custom type tokens from.</param>
    /// <returns>The distinct resolved import namespaces in token order.</returns>
    private static List<string> ResolveHandWrittenTypeNamespaces(
        ProjectModel model,
        MessagePropertiesIndex index,
        string messageName,
        params string[] typeTexts)
    {
        var imports = index.ImportsByType.TryGetValue(messageName, out var messageImports) ? messageImports : null;
        var ownNamespace = imports?.Namespace;
        var importNamespaces = new List<string>();

        if (imports is not null)
        {
            importNamespaces.AddRange(imports.Usings);
        }

        foreach (var globalUsing in index.GlobalUsings)
        {
            if (!importNamespaces.Contains(globalUsing, StringComparer.Ordinal))
            {
                importNamespaces.Add(globalUsing);
            }
        }

        var resolved = new List<string>();

        void AddNamespace(string? candidate)
        {
            if (candidate is { Length: > 0 } && !resolved.Contains(candidate, StringComparer.Ordinal))
            {
                resolved.Add(candidate);
            }
        }

        foreach (var typeText in typeTexts)
        {
            foreach (var token in ExtractSimpleTypeTokens(typeText))
            {
                if (IsFrameworkTypeName(token))
                {
                    continue;
                }

                List<string> declaredNamespaces = [];

                if (index.NamespacesByType.TryGetValue(token, out var declared))
                {
                    declaredNamespaces = declared;
                }

                string? tokenNamespace = null;

                foreach (var declaredNamespace in declaredNamespaces)
                {
                    if (string.Equals(declaredNamespace, ownNamespace, StringComparison.Ordinal))
                    {
                        tokenNamespace = declaredNamespace;
                        break;
                    }
                }

                if (tokenNamespace is null)
                {
                    foreach (var declaredNamespace in declaredNamespaces)
                    {
                        if (importNamespaces.Contains(declaredNamespace, StringComparer.Ordinal))
                        {
                            tokenNamespace = declaredNamespace;
                            break;
                        }
                    }
                }

                if (tokenNamespace is null && declaredNamespaces.Count == 1)
                {
                    tokenNamespace = declaredNamespaces[0];
                }

                if (tokenNamespace is null
                    && PlatformTypeLocator.ResolveAnyTypeNamespace(model, token) is { Length: > 0 } locatedNamespace)
                {
                    tokenNamespace = locatedNamespace;
                }

                if (tokenNamespace is not null)
                {
                    AddNamespace(tokenNamespace);
                    continue;
                }

                // No scanned declaration and no located type (for example a type
                // owned by another module's Contracts or Outputs folder that the
                // current module scan does not reach): the type can only reach
                // {UseCase}Parsed through the namespaces the message file itself
                // imports, plus the message file's own namespace.
                AddNamespace(ownNamespace);

                foreach (var importNamespace in importNamespaces)
                {
                    if (importNamespace.StartsWith("System", StringComparison.Ordinal)
                        || importNamespace.Contains("LiteBus", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    AddNamespace(importNamespace);
                }
            }
        }

        return resolved;
    }

    /// <summary>Extracts the distinct unqualified simple type tokens of one C# type text, unwrapping generics, arrays, and nullable markers.</summary>
    /// <param name="typeText">The C# type text to read.</param>
    /// <returns>The simple type tokens in order, excluding namespace qualifiers, fully qualified names, and element names that follow a type word.</returns>
    private static List<string> ExtractSimpleTypeTokens(string typeText)
    {
        var words = new List<(int Start, int End, string Text)>();
        var index = 0;

        while (index < typeText.Length)
        {
            if (!char.IsLetter(typeText[index]) && typeText[index] != '_')
            {
                index++;
                continue;
            }

            var start = index;

            while (index < typeText.Length && (char.IsLetterOrDigit(typeText[index]) || typeText[index] == '_'))
            {
                index++;
            }

            words.Add((start, index, typeText[start..index]));
        }

        var tokens = new List<string>();

        for (var position = 0; position < words.Count; position++)
        {
            var (start, end, text) = words[position];

            var next = end;

            while (next < typeText.Length && typeText[next] == ' ')
            {
                next++;
            }

            // A word followed by a dot is a namespace qualifier, not a type.
            if (next < typeText.Length && typeText[next] == '.')
            {
                continue;
            }

            var previous = start - 1;

            while (previous >= 0 && typeText[previous] == ' ')
            {
                previous--;
            }

            // A word preceded by a dot ends a qualified name and needs no using.
            if (previous >= 0 && typeText[previous] == '.')
            {
                continue;
            }

            // A word that only whitespace separates from the preceding word is a
            // tuple element or parameter name following its type word.
            if (position > 0)
            {
                var gapStart = words[position - 1].End;
                var isNameAfterType = true;

                for (var gap = gapStart; gap < start; gap++)
                {
                    if (typeText[gap] != ' ')
                    {
                        isNameAfterType = false;
                        break;
                    }
                }

                if (isNameAfterType)
                {
                    continue;
                }
            }

            if (!tokens.Contains(text, StringComparer.Ordinal))
            {
                tokens.Add(text);
            }
        }

        return tokens;
    }

    /// <summary>Whether a simple type token is a framework primitive, collection abstraction, or Kernel value that hand-written namespace resolution must not chase.</summary>
    /// <param name="token">The simple type token to test.</param>
    /// <returns>True when the token names a framework or Kernel type handled elsewhere; otherwise false.</returns>
    private static bool IsFrameworkTypeName(string token) =>
        token is "string" or "int" or "long" or "short" or "byte" or "sbyte" or "uint" or "ushort"
            or "ulong" or "bool" or "decimal" or "double" or "float" or "char" or "object" or "dynamic"
            or "Guid" or "DateTime" or "DateOnly" or "DateTimeOffset" or "TimeSpan"
            or "Money" or "Uri" or "Version" or "Task" or "ValueTask" or "global"
            or "IReadOnlyList" or "IEnumerable" or "IReadOnlyCollection" or "IReadOnlySet"
            or "ICollection" or "IList" or "ISet" or "List" or "HashSet" or "IHashSet"
            or "Dictionary" or "IDictionary" or "IReadOnlyDictionary" or "Nullable"
            or "ICommand" or "IQuery";

    /// <summary>Records the audit entry for a generated parsed payload suppressed by a hand-written <c>{UseCase}Parsed</c> declaration.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The source record identifier.</param>
    /// <param name="parsedPath">The absolute generated parsed payload path.</param>
    /// <param name="inspection">The hand-written parser inspection of the use-case folder.</param>
    /// <param name="parsedTypeName">The generated parsed payload record name.</param>
    /// <param name="useCaseFolder">The absolute use-case folder path.</param>
    private static void RecordParsedSuppressedAudit(
        ProjectModel model,
        string kind,
        string module,
        string recordId,
        string parsedPath,
        FolderInspection inspection,
        string parsedTypeName,
        string useCaseFolder)
    {
        RecordAudit(
            model,
            kind,
            module,
            recordId,
            parsedPath,
            "suppressed",
            inspection.ParsedSuppressorPath ?? Path.Combine(useCaseFolder, $"{parsedTypeName}.cs"),
            "non-partial-type",
            $"Hand-written {parsedTypeName} suppresses the generated parsed payload.");
    }

    /// <summary>Extracts the declared property and primary-constructor parameter C# types of one type declaration.</summary>
    /// <param name="declaration">The type declaration to read.</param>
    /// <returns>A map of property name to declared C# type, case-insensitively.</returns>
    private static Dictionary<string, string> ExtractMessageProperties(TypeDeclarationSyntax declaration)
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (declaration.ParameterList is not null)
        {
            foreach (var parameter in declaration.ParameterList.Parameters)
            {
                if (parameter.Type is not null)
                {
                    props[Naming.Pascal(parameter.Identifier.ValueText)] = parameter.Type.ToString();
                }
            }
        }

        foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
        {
            props[property.Identifier.ValueText] = property.Type.ToString();
        }

        return props;
    }

    /// <summary>Gets the parsed syntax tree of one file in this collect pass: the tree already parsed for the file, then the model's normalized source tree for the file, then a fresh parse of the file text, recorded for the rest of the pass.</summary>
    /// <param name="file">The path of the C# file as enumerated on disk.</param>
    /// <param name="treesByPath">The syntax trees already parsed in this collect pass, by full file path.</param>
    /// <param name="sourceTreeLookup">The model's normalized source trees by full file path.</param>
    /// <returns>The parsed syntax tree of the file, or null when the file cannot be read.</returns>
    private static SyntaxTree? GetSyntaxTree(
        string file,
        Dictionary<string, SyntaxTree> treesByPath,
        Dictionary<string, SyntaxTree> sourceTreeLookup)
    {
        var fullPath = Path.GetFullPath(file);

        if (treesByPath.TryGetValue(fullPath, out var cachedTree))
        {
            return cachedTree;
        }

        SyntaxTree? sourceTree = null;

        if (sourceTreeLookup.TryGetValue(fullPath, out var treeByFullPath))
        {
            sourceTree = treeByFullPath;
        }
        else if (sourceTreeLookup.TryGetValue(file, out var treeByFile))
        {
            sourceTree = treeByFile;
        }

        if (sourceTree is not null)
        {
            treesByPath[fullPath] = sourceTree;
            return sourceTree;
        }

        string text;
        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var tree = CSharpSyntaxTree.ParseText(text);
        treesByPath[fullPath] = tree;
        return tree;
    }

    /// <summary>Builds the cache key of the hand-written message property index of one module folder and contracts folder pair.</summary>
    /// <param name="moduleFolder">The module root folder on disk.</param>
    /// <param name="contractsFolder">The optional sibling Contracts folder on disk.</param>
    /// <returns>The normalized full folder paths joined by a separator.</returns>
    private static string MessagePropertiesCacheKey(string moduleFolder, string? contractsFolder)
    {
        var module = string.IsNullOrWhiteSpace(moduleFolder)
            ? moduleFolder
            : Path.GetFullPath(moduleFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var contracts = string.IsNullOrWhiteSpace(contractsFolder)
            ? ""
            : Path.GetFullPath(contractsFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return module + "|" + contracts;
    }

    /// <summary>Inspects non-generated C# files in a use-case folder for hand-written parsers or companions.</summary>
    /// <param name="useCaseFolder">The absolute use-case folder path.</param>
    /// <param name="parserClassName">The expected generated parser class name.</param>
    /// <param name="parsedTypeName">The expected generated parsed payload record name.</param>
    /// <param name="messageName">The inbound message type name.</param>
    /// <param name="treesByPath">The syntax trees already parsed in this collect pass, by full file path.</param>
    /// <param name="sourceTreeLookup">The model's normalized source trees by full file path.</param>
    /// <returns>The inspection summary describing any suppressing hand-written parser.</returns>
    private static FolderInspection InspectHandWrittenParser(
        string useCaseFolder,
        string parserClassName,
        string parsedTypeName,
        string messageName,
        Dictionary<string, SyntaxTree> treesByPath,
        Dictionary<string, SyntaxTree> sourceTreeLookup)
    {
        if (!Directory.Exists(useCaseFolder))
        {
            return new FolderInspection(false, false, null, null, null);
        }

        var overridesAll = false;
        var parsedSuppressed = false;
        string? suppressorPath = null;
        string? suppressionTrigger = null;
        string? parsedSuppressorPath = null;

        try
        {
            foreach (var file in Directory.EnumerateFiles(useCaseFolder, "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                var tree = GetSyntaxTree(file, treesByPath, sourceTreeLookup);

                if (tree is null)
                {
                    continue;
                }

                var root = tree.GetRoot();

                foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (type.Parent is TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    var isPartial = type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
                    var typeName = type.Identifier.ValueText;

                    if (string.Equals(typeName, parsedTypeName, StringComparison.OrdinalIgnoreCase))
                    {
                        parsedSuppressed = true;
                        parsedSuppressorPath ??= file;
                    }

                    var isExpectedParserName = string.Equals(typeName, parserClassName, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(typeName, messageName + "Parser", StringComparison.OrdinalIgnoreCase);

                    if (type.BaseList is not null)
                    {
                        foreach (var baseType in type.BaseList.Types)
                        {
                            if (ImplementsParserFor(baseType.Type, messageName) && !isExpectedParserName)
                            {
                                overridesAll = true;
                                suppressorPath ??= file;
                                suppressionTrigger ??= "interface-impl";
                            }
                        }
                    }

                    if (!isExpectedParserName)
                    {
                        continue;
                    }

                    if (!isPartial)
                    {
                        overridesAll = true;
                        suppressorPath ??= file;
                        suppressionTrigger ??= "non-partial-type";
                    }

                    // A partial declaration alone does not suppress the sealed generated
                    // parser; one declaring ParseAsync suppresses it through the method
                    // check below and records a suppressed audit entry.

                    foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
                    {
                        if (string.Equals(method.Identifier.ValueText, "ParseAsync", StringComparison.Ordinal))
                        {
                            overridesAll = true;
                            suppressorPath ??= file;
                            suppressionTrigger ??= "method-decl";
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new FolderInspection(overridesAll, parsedSuppressed, suppressorPath, suppressionTrigger, parsedSuppressorPath);
        }

        return new FolderInspection(overridesAll, parsedSuppressed, suppressorPath, suppressionTrigger, parsedSuppressorPath);
    }

    /// <summary>Whether <paramref name="type"/> names <c>ICommandParser</c>, <c>IQueryParser</c>, or <c>IMessageParser</c> matching <paramref name="messageName"/>.</summary>
    /// <param name="type">The base type syntax node.</param>
    /// <param name="messageName">The inbound message type name.</param>
    /// <returns>True when the base type implements a matching LiteBus parser interface; otherwise false.</returns>
    private static bool ImplementsParserFor(TypeSyntax type, string messageName)
    {
        var generic = type switch
        {
            GenericNameSyntax direct => direct,
            QualifiedNameSyntax qualified => qualified.Right as GenericNameSyntax,
            _ => null,
        };

        if (generic is null
            || generic.Identifier.ValueText is not ("ICommandParser" or "IQueryParser" or "IMessageParser")
            || generic.TypeArgumentList.Arguments.Count < 1)
        {
            return false;
        }

        if (generic.TypeArgumentList.Arguments.Count == 1)
        {
            return true;
        }

        var arg = generic.TypeArgumentList.Arguments[0] switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => generic.TypeArgumentList.Arguments[0].ToString(),
        };

        return string.Equals(arg, messageName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Records one audit entry when the active sync build carries an audit sink.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The source record identifier.</param>
    /// <param name="absoluteTargetPath">The absolute generated file path.</param>
    /// <param name="status">The audit status string.</param>
    /// <param name="absoluteSuppressorPath">The optional absolute path of the suppressing hand-written file.</param>
    /// <param name="trigger">The optional suppression trigger identifier.</param>
    /// <param name="reason">The optional human-readable reason.</param>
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
        if (SyncPlan.CurrentOptions.AuditSink is null)
        {
            return;
        }

        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            kind,
            module,
            recordId,
            Path.GetRelativePath(model.Config.Root, absoluteTargetPath).Replace('\\', '/'),
            status,
            absoluteSuppressorPath is null
                ? null
                : Path.GetRelativePath(model.Config.Root, absoluteSuppressorPath).Replace('\\', '/'),
            trigger,
            reason));
    }

    /// <summary>Adds the Kernel namespace of every Kernel-hosted typed identifier named by one C# type text, stripping a trailing nullable marker from each simple type name before resolving it.</summary>
    /// <param name="model">The built project model holding the Kernel sources.</param>
    /// <param name="usings">The collected using namespaces to extend.</param>
    /// <param name="typeText">The C# type text whose simple type tokens are resolved.</param>
    private static void AddKernelTypeUsings(ProjectModel model, SortedSet<string> usings, string typeText)
    {
        foreach (var token in typeText.Split(['<', '>', '[', ']', ' ', '.', '?', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            var baseType = StripNullable(token);

            if (baseType.Length == 0 || !baseType.EndsWith("Id", StringComparison.Ordinal))
            {
                continue;
            }

            if (PlatformTypeLocator.ResolveKernelTypeNamespace(model, baseType) is { Length: > 0 } kernelNamespace)
            {
                usings.Add(kernelNamespace);
            }
        }
    }

    /// <summary>Adds standard framework and collection usings required by a target C# type, plus the inputs namespace when any nested or row DTO type of the type text lives there.</summary>
    /// <param name="usings">The using directive set to populate.</param>
    /// <param name="typeText">The resolved C# type string.</param>
    /// <param name="inputsNamespace">The module's inputs/contracts namespace.</param>
    private static void AddTypeUsings(SortedSet<string> usings, string typeText, string inputsNamespace)
    {
        if (HoldsType(typeText, "Guid")
            || HoldsType(typeText, "DateOnly")
            || HoldsType(typeText, "DateTimeOffset")
            || HoldsType(typeText, "TimeSpan"))
        {
            usings.Add("System");
        }

        if (typeText.Contains("IReadOnlyList<", StringComparison.Ordinal))
        {
            usings.Add("System.Collections.Generic");
        }

        foreach (var token in typeText.Split(['<', '>', '[', ']', ' ', '.', '?', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!IsBuiltInOrFrameworkType(token))
            {
                usings.Add(inputsNamespace);
                break;
            }
        }
    }

    /// <summary>Whether a simple C# type name is a primitive or <c>System</c> type that does not live in <c>Inputs</c>.</summary>
    /// <param name="simpleType">The non-nullable C# type name.</param>
    /// <returns>True when the type is built-in or an <c>Id</c>/<c>Money</c>/<c>IReadOnlyList</c>; otherwise false.</returns>
    private static bool IsBuiltInOrFrameworkType(string simpleType) =>
        simpleType is "string" or "int" or "long" or "decimal" or "bool" or "double" or "float"
            or "byte" or "sbyte" or "short" or "ushort" or "uint" or "ulong" or "char" or "object"
            or "Guid" or "DateOnly" or "DateTimeOffset" or "TimeSpan" or "DateTime" or "Money"
            or "IReadOnlyList" or "IEnumerable" or "List" or "IReadOnlyCollection"
            || simpleType.EndsWith("Id", StringComparison.Ordinal);

    /// <summary>Whether a rendered C# type contains the given simple identifier.</summary>
    /// <param name="typeText">The full C# type expression.</param>
    /// <param name="simpleName">The simple identifier to search for.</param>
    /// <returns>True when <paramref name="simpleName"/> appears as a token in <paramref name="typeText"/>; otherwise false.</returns>
    private static bool HoldsType(string typeText, string simpleName)
    {
        foreach (var part in typeText.Split(['<', '>', '[', ']', ' ', '.', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == simpleName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Strips a trailing nullable annotation from a C# type string.</summary>
    /// <param name="typeName">The C# type string.</param>
    /// <returns>The type string without any trailing <c>?</c>.</returns>
    private static string StripNullable(string typeName) =>
        typeName.EndsWith('?') ? typeName[..^1] : typeName;

    /// <summary>Whether a C# type string carries a trailing nullable annotation.</summary>
    /// <param name="typeName">The C# type string.</param>
    /// <returns>True when <paramref name="typeName"/> ends with <c>?</c>; otherwise false.</returns>
    private static bool IsNullableSource(string typeName) =>
        typeName.EndsWith('?');

    /// <summary>The simple name of a possibly qualified C# type string.</summary>
    /// <param name="typeName">The C# type string, possibly qualified and nullable.</param>
    /// <returns>The last dotted segment without a trailing nullable marker.</returns>
    private static string SimpleTypeName(string typeName)
    {
        var stripped = StripNullable(typeName);
        var lastDot = stripped.LastIndexOf('.');
        return lastDot >= 0 ? stripped[(lastDot + 1)..] : stripped;
    }

    /// <summary>The plural aggregate folder segment of a use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The PascalCase plural aggregate folder segment, or null.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>Human-readable lowercase label for a field name.</summary>
    /// <param name="name">The input field name.</param>
    /// <returns>The lowercase space-separated label.</returns>
    private static string LabelOf(string name) => Naming.Kebab(name).Replace('-', ' ');

    /// <summary>The required-field failure message for one human-readable field label, opening with the article the label sound needs.</summary>
    /// <param name="label">The lowercase space-separated field label.</param>
    /// <returns>The failure message with the agreed indefinite article.</returns>
    private static string RequiredMessageOf(string label)
    {
        var article = SyncNaming.IndefiniteArticle(label);
        return $"{char.ToUpperInvariant(article[0])}{article[1..]} {SyncNaming.EscapeLiteral(label)} is required.";
    }

    /// <summary>The row part name of a list field, matching <see cref="UseCaseMessagesRenderer"/>.</summary>
    /// <param name="fieldName">The list field name.</param>
    /// <returns>The row record name suffix.</returns>
    private static string RowNameOf(string fieldName) =>
        SyncNaming.AppendSuffixOnce(ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(fieldName)), "Row");

    /// <summary>Reads an optional string property or returns null.</summary>
    /// <param name="node">The JSON element to inspect.</param>
    /// <param name="name">The property name to read.</param>
    /// <returns>The string value if present, or null.</returns>
    private static string? TextOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Appends a blank separator line between top-level checks when body lines already exist.</summary>
    /// <param name="lines">The body lines list.</param>
    private static void AppendLineGap(List<string> lines)
    {
        if (lines.Count > 0)
        {
            lines.Add("");
        }
    }

    /// <summary>Per-parser local variable and static field naming state.</summary>
    private sealed class EmitState
    {
        /// <summary>Allocated local variable names in <c>ParseAsync</c>.</summary>
        private readonly HashSet<string> _locals = new(StringComparer.Ordinal)
        {
            "message", "cancellationToken", "failures", "parsed",
        };

        /// <summary>Allocated private static field names on the parser class.</summary>
        private readonly HashSet<string> _statics = new(StringComparer.Ordinal);

        /// <summary>Returns a unique camelCase local variable name within <c>ParseAsync</c>.</summary>
        /// <param name="hint">The preferred local identifier hint.</param>
        /// <returns>A valid unique local variable name.</returns>
        public string NextLocal(string hint)
        {
            var camel = SyncNaming.Camel(SyncNaming.Kebab(hint));

            if (camel.Length == 0 || char.IsDigit(camel[0]))
            {
                camel = "v" + camel;
            }

            if (camel is "default" or "object" or "string" or "event" or "params" or "in" or "out" or "ref")
            {
                camel += "Value";
            }

            return SyncNaming.UniqueName(camel, _locals);
        }

        /// <summary>Returns a unique PascalCase static field name within the parser class.</summary>
        /// <param name="hint">The preferred static field name hint.</param>
        /// <returns>A unique static field name.</returns>
        public string NextStatic(string hint) => SyncNaming.UniqueName(hint, _statics);
    }
}

/// <summary>The inbound message parsers part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated message parser and parsed payload files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectParsers(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ParsersRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
