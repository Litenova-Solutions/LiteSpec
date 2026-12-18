using System.Buffers;
using System.Text;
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
///     Renders the MCP tool adapter of every use case offered through the <c>ai-mcp</c>
///     extension: one internal sealed partial class implementing <c>IMcpTool</c> under
///     <c>Mcp/{Aggregates}/{Stem}/</c> or <c>Mcp/Module/{Stem}/</c>, carrying its
///     record-derived <c>InputSchemaJson</c>, mediating through <c>ICommandMediator</c> or
///     <c>IQueryMediator</c> with explicit <c>call.Identity</c>, and exposing a
///     <c>partial</c> context-resolution hook for connection-scoped context precedence.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class McpToolsRenderer
{
    /// <summary>The most positional parameters a generated message construction writes before switching to object initializer assignments.</summary>
    private const int MaxPositionalFields = 6;

    /// <summary>The resolved MCP tool specification for one use case record.</summary>
    /// <param name="UseCase">The use case record.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="Stem">The use case stem in PascalCase.</param>
    /// <param name="Kind">The use case kind: command or query.</param>
    /// <param name="Segment">The plural aggregate folder segment, or null for a module-level use case.</param>
    /// <param name="ToolName">The published MCP tool name.</param>
    /// <param name="Description">The MCP tool description presented to clients.</param>
    /// <param name="ReadOnly">Whether the MCP tool performs no state change.</param>
    /// <param name="ContentTrust">The declared content trust level: trusted or untrusted.</param>
    /// <param name="Confirmation">The confirmation mode for state-changing tools, or null.</param>
    public sealed record McpToolSpec(
        Record UseCase,
        string Module,
        string Stem,
        string Kind,
        string? Segment,
        string ToolName,
        string Description,
        bool ReadOnly,
        string ContentTrust,
        string? Confirmation);

    /// <summary>
    ///     Collects one generated MCP tool file per use case exposed through MCP when the
    ///     <c>ai-mcp</c> extension is selected: a use case offered by a declared <c>mcp</c>
    ///     entry point (via <c>via</c> or <c>mcp.tools</c>) or declaring an <c>mcp.tool</c>
    ///     block. A hand-written <c>{Stem}McpTool.cs</c> that implements <c>IMcpTool</c>
    ///     suppresses the generated file; a hand-written partial companion that only
    ///     implements <c>ResolveContext</c> keeps the generated file active.
    /// </summary>
    /// <param name="model">The built project model holding the configuration, entry points, and use case records.</param>
    /// <param name="target">The validated <c>mcp-tools</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        if (!model.Config.Extensions.Contains("ai-mcp", StringComparer.Ordinal))
        {
            return;
        }

        var (mcpEntryPointIds, mcpMountedTargets) = ReadMcpEntryPoints(model);
        var seenToolNames = new Dictionary<string, string>(StringComparer.Ordinal);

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

            var hasMcpObject = TryGetObject(record.Raw, RecordFields.Mcp, out var mcpNode);
            var rawDeclaredTool = hasMcpObject ? TextOf(mcpNode, "tool") : null;
            var declaredTool = string.IsNullOrWhiteSpace(rawDeclaredTool) ? null : rawDeclaredTool.Trim();
            var hasToolName = declaredTool is not null;

            if (hasMcpObject && !hasToolName && mcpNode.TryGetProperty("tool", out _))
            {
                errors.Add($"Use case '{record.Id}' declares an empty 'mcp.tool' name.");
                continue;
            }

            var offeredByEntryPoint = record.Ids(RecordFields.Via).Any(mcpEntryPointIds.Contains)
                || mcpMountedTargets.Contains(record.Id)
                || (hasToolName && mcpMountedTargets.Contains(declaredTool!));

            if (!offeredByEntryPoint && !hasToolName)
            {
                continue;
            }

            var toolName = hasToolName ? declaredTool! : $"{module}.{useCaseName}";

            if (seenToolNames.TryGetValue(toolName, out var existingId))
            {
                errors.Add($"Duplicate MCP tool name '{toolName}' declared by '{existingId}' and '{record.Id}'.");
                continue;
            }

            seenToolNames[toolName] = record.Id;

            var description = (hasMcpObject ? TextOf(mcpNode, "description") : null)
                ?? record.Field(RecordFields.Summary)
                ?? (record.Title.Length > 0 ? record.Title : record.Id);
            var readOnly = hasMcpObject && FlagOf(mcpNode, RecordFields.ReadOnly, out var explicitReadOnly)
                ? explicitReadOnly
                : kind == "query";
            var contentTrust = (hasMcpObject ? TextOf(mcpNode, "contentTrust") : null) ?? "trusted";
            var confirmation = hasMcpObject ? TextOf(mcpNode, "confirmation") : null;

            var stem = Naming.Pascal(useCaseName);
            var segment = AggregateSegmentOf(model, record);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var mcpFolder = segment is null
                ? Path.Combine(moduleFolder, "Mcp", "Module", stem)
                : Path.Combine(moduleFolder, "Mcp", segment, stem);
            var handFile = Path.Combine(mcpFolder, $"{stem}McpTool.cs");
            var (toolSuppressed, suppressionTrigger) = InspectHandWrittenTool(handFile, stem);

            if (toolSuppressed && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                RecordSuppressed(model, target.Kind, module, record.Id, Path.Combine(mcpFolder, $"{stem}McpTool.generated.cs"), handFile, suppressionTrigger ?? "interface-impl");
                continue;
            }

            var spec = new McpToolSpec(
                record,
                module,
                stem,
                kind,
                segment,
                toolName,
                description,
                readOnly,
                contentTrust,
                confirmation);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(mcpFolder, $"{stem}McpTool.generated.cs"),
                RenderDotnet(model, target, spec)));
        }
    }

    /// <summary>
    ///     Renders one MCP tool class as C#: an <c>internal sealed partial class</c>
    ///     implementing <c>IMcpTool</c>, exposing <c>Name</c>, <c>Description</c>,
    ///     <c>ReadOnly</c>, <c>ContentTrust</c>, <c>Confirmation</c>, and
    ///     <c>InputSchemaJson</c>, resolving <c>call.Identity</c> through a
    ///     <c>partial void ResolveContext</c> hook, and dispatching the message with explicit
    ///     mediation settings through <c>ICommandMediator</c> or <c>IQueryMediator</c>.
    /// </summary>
    /// <param name="model">The built project model used to resolve typed identifier placements.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="spec">The resolved MCP tool specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderDotnet(ProjectModel model, SyncTarget target, McpToolSpec spec)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(spec);

        var useCase = spec.UseCase;
        var isCommand = spec.Kind == "command";
        var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, spec.Module);
        var rootNamespace = moduleNamespace.Split('.')[0];
        var layerSegment = spec.Segment ?? "Module";
        var mcpNamespace = $"{moduleNamespace}.Mcp.{layerSegment}.{spec.Stem}";
        var messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet");
        var messageTarget = messagesTarget ?? target;
        var (inputsNamespace, _) = SyncPlan.MessageNamespacesOf(model, target, useCase, spec.Module, spec.Segment, spec.Stem);
        var messageName = spec.Stem + (isCommand ? "Command" : "Query");
        var mediatorInterface = isCommand ? "ICommandMediator" : "IQueryMediator";
        var mediatorField = isCommand ? "_commands" : "_queries";
        var mediatorParam = isCommand ? "commands" : "queries";
        var settingsType = isCommand ? "CommandMediationSettings" : "QueryMediationSettings";
        var sendMethod = isCommand ? "SendAsync" : "QueryAsync";
        var callType = string.IsNullOrWhiteSpace(target.McpCallType) ? "McpToolCall" : target.McpCallType.Trim();
        var jsonError = string.Equals(target.McpResultStyle, "json-error", StringComparison.Ordinal);
        var connectionContextFields = target.ConnectionContextFields;

        var allInputs = useCase.Objects(RecordFields.Inputs)
            .Where(input => SyncPlan.IsTopLevelFieldName(TextOf(input, RecordFields.Name)))
            .ToList();
        var messageInputs = allInputs
            .Where(input => !string.Equals(TextOf(input, RecordFields.Origin), "derived", StringComparison.Ordinal))
            .ToList();
        var inputFields = UseCaseMessagesRenderer.InputFieldsOf(useCase, messageName);
        var inputSchemaJson = BuildInputSchemaJson(allInputs, connectionContextFields);

        var neededHelpers = new HashSet<string>(StringComparer.Ordinal);
        var messageValue = BuildMessageExpression(messageInputs, inputFields, messageName, messageTarget.RecordStyle, neededHelpers, connectionContextFields);

        var usings = CollectUsings(
            model,
            target,
            spec,
            messageInputs,
            moduleNamespace,
            rootNamespace,
            inputsNamespace,
            isCommand,
            neededHelpers);

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {mcpNamespace};");
        lines.Add("");

        var title = useCase.Title.Length > 0 ? useCase.Title : useCase.Id;
        lines.AddRange(SyncNaming.XmlDocLines(title + " MCP tool.", ""));
        lines.Add(SyncNaming.ImplementsLine(useCase.Id));
        lines.Add($"internal sealed partial class {spec.Stem}McpTool : IMcpTool");
        lines.Add("{");
        lines.Add("    /// <summary>The JSON Schema describing the caller arguments accepted by this tool.</summary>");
        lines.Add($"    private const string InputSchema = \"{SyncNaming.EscapeLiteral(inputSchemaJson)}\";");
        lines.Add("");

        if (neededHelpers.Contains(HelperSerializerOptions))
        {
            lines.Add("    /// <summary>The serializer options used to bind structured MCP argument payloads.</summary>");
            lines.Add("    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);");
            lines.Add("");
        }

        lines.Add($"    /// <summary>The mediator used to dispatch the {SyncNaming.EscapeXml(spec.Kind)}.</summary>");
        lines.Add($"    private readonly {mediatorInterface} {mediatorField};");
        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{spec.Stem}McpTool\"/> class.</summary>");
        lines.Add($"    /// <param name=\"{mediatorParam}\">The mediator used to dispatch the {SyncNaming.EscapeXml(spec.Kind)}.</param>");
        lines.Add($"    public {spec.Stem}McpTool({mediatorInterface} {mediatorParam})");
        lines.Add("    {");
        lines.Add($"        {mediatorField} = {mediatorParam} ?? throw new ArgumentNullException(nameof({mediatorParam}));");
        lines.Add("    }");

        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public string Name => \"{SyncNaming.EscapeLiteral(spec.ToolName)}\";");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public string Description => \"{SyncNaming.EscapeLiteral(spec.Description)}\";");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public bool ReadOnly => {(spec.ReadOnly ? "true" : "false")};");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public string ContentTrust => \"{SyncNaming.EscapeLiteral(spec.ContentTrust)}\";");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add(spec.Confirmation is { Length: > 0 } confirmation
            ? $"    public string? Confirmation => \"{SyncNaming.EscapeLiteral(confirmation)}\";"
            : "    public string? Confirmation => null;");
        lines.Add("");
        lines.Add("    /// <inheritdoc />");
        lines.Add("    public string InputSchemaJson => InputSchema;");
        lines.Add("");
        lines.Add("    /// <summary>Executes the MCP tool call by resolving connection context and mediating the use case with the caller identity.</summary>");
        lines.Add("    /// <param name=\"call\">The incoming MCP tool call holding arguments and caller identity.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The tool call result carrying the mediated output and content trust classification.</returns>");
        lines.Add($"    public async Task<McpToolResult> ExecuteAsync({callType} call, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(call);");
        lines.Add("");
        lines.Add("        var identity = call.Identity;");
        lines.Add("        ResolveContext(call, ref identity);");
        lines.Add("");

        if (jsonError)
        {
            lines.Add("        try");
            lines.Add("        {");
            lines.Add($"            var message = {messageValue};");
            lines.Add($"            var settings = new {settingsType} {{ Identity = identity }};");
            lines.Add($"            var result = await {mediatorField}.{sendMethod}(message, settings, cancellationToken).ConfigureAwait(false);");
            lines.Add("            return McpToolResult.Json(result);");
            lines.Add("        }");
            lines.Add("        catch (Exception exception)");
            lines.Add("        {");
            lines.Add("            return McpToolResult.Error(exception.Message);");
            lines.Add("        }");
        }
        else
        {
            lines.Add($"        var message = {messageValue};");
            lines.Add($"        var settings = new {settingsType} {{ Identity = identity }};");
            lines.Add($"        var result = await {mediatorField}.{sendMethod}(message, settings, cancellationToken).ConfigureAwait(false);");
            lines.Add("        return McpToolResult.Ok(result, ContentTrust);");
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Allows a hand-written partial part to override the resolved execution identity for connection-scoped context precedence.</summary>");
        lines.Add("    /// <param name=\"call\">The incoming MCP tool call.</param>");
        lines.Add("    /// <param name=\"identity\">The execution identity passed into mediation.</param>");
        lines.Add($"    partial void ResolveContext({callType} call, ref ExecutionIdentity identity);");

        AppendNeededHelpers(lines, neededHelpers);

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Builds a compact JSON Schema Draft 2020-12 object string from the caller-origin
    ///     entries of <c>inputs[]</c>, keeping <c>verified-claim</c> and <c>derived</c>
    ///     inputs out of the client schema.
    /// </summary>
    /// <param name="inputs">The named input entries of the use case record.</param>
    /// <param name="excludeConnectionContextFields">Whether inputs bound from connection context stay out of the client schema.</param>
    /// <returns>The serialized JSON Schema string.</returns>
    public static string BuildInputSchemaJson(IReadOnlyList<JsonElement> inputs, bool excludeConnectionContextFields = false)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        var callerInputs = inputs
            .Where(input => (TextOf(input, RecordFields.Origin) ?? "caller") == "caller"
                && TextOf(input, RecordFields.Name) is { Length: > 0 } name
                && !(excludeConnectionContextFields && ConnectionContextPropertyOf(name) is not null))
            .ToList();

        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false });
        WriteObjectSchema(writer, callerInputs, defaultRequired: false);
        writer.Flush();

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Helper key indicating <c>SerializerOptions</c> is needed.</summary>
    private const string HelperSerializerOptions = "serializer-options";
    /// <summary>Helper key indicating <c>ReadRequiredString</c> is needed.</summary>
    private const string HelperReadRequiredString = "read-required-string";
    /// <summary>Helper key indicating <c>ReadOptionalString</c> is needed.</summary>
    private const string HelperReadOptionalString = "read-optional-string";
    /// <summary>Helper key indicating <c>ReadRequiredGuid</c> is needed.</summary>
    private const string HelperReadRequiredGuid = "read-required-guid";
    /// <summary>Helper key indicating <c>ReadOptionalGuid</c> is needed.</summary>
    private const string HelperReadOptionalGuid = "read-optional-guid";
    /// <summary>Helper key indicating <c>ReadRequiredInt32</c> is needed.</summary>
    private const string HelperReadRequiredInt32 = "read-required-int32";
    /// <summary>Helper key indicating <c>ReadOptionalInt32</c> is needed.</summary>
    private const string HelperReadOptionalInt32 = "read-optional-int32";
    /// <summary>Helper key indicating <c>ReadRequiredDecimal</c> is needed.</summary>
    private const string HelperReadRequiredDecimal = "read-required-decimal";
    /// <summary>Helper key indicating <c>ReadOptionalDecimal</c> is needed.</summary>
    private const string HelperReadOptionalDecimal = "read-optional-decimal";
    /// <summary>Helper key indicating <c>ReadRequiredBoolean</c> is needed.</summary>
    private const string HelperReadRequiredBoolean = "read-required-boolean";
    /// <summary>Helper key indicating <c>ReadOptionalBoolean</c> is needed.</summary>
    private const string HelperReadOptionalBoolean = "read-optional-boolean";
    /// <summary>Helper key indicating <c>ReadRequiredDateOnly</c> is needed.</summary>
    private const string HelperReadRequiredDateOnly = "read-required-dateonly";
    /// <summary>Helper key indicating <c>ReadOptionalDateOnly</c> is needed.</summary>
    private const string HelperReadOptionalDateOnly = "read-optional-dateonly";
    /// <summary>Helper key indicating <c>ReadRequiredDateTimeOffset</c> is needed.</summary>
    private const string HelperReadRequiredDateTimeOffset = "read-required-datetimeoffset";
    /// <summary>Helper key indicating <c>ReadOptionalDateTimeOffset</c> is needed.</summary>
    private const string HelperReadOptionalDateTimeOffset = "read-optional-datetimeoffset";
    /// <summary>Helper key indicating <c>ReadRequiredTimeSpan</c> is needed.</summary>
    private const string HelperReadRequiredTimeSpan = "read-required-timespan";
    /// <summary>Helper key indicating <c>ReadOptionalTimeSpan</c> is needed.</summary>
    private const string HelperReadOptionalTimeSpan = "read-optional-timespan";
    /// <summary>Helper key indicating <c>ReadRequiredMoney</c> is needed.</summary>
    private const string HelperReadRequiredMoney = "read-required-money";
    /// <summary>Helper key indicating <c>ReadOptionalMoney</c> is needed.</summary>
    private const string HelperReadOptionalMoney = "read-optional-money";
    /// <summary>Helper key indicating <c>ReadRequiredFile</c> is needed.</summary>
    private const string HelperReadRequiredFile = "read-required-file";
    /// <summary>Helper key indicating <c>ReadOptionalFile</c> is needed.</summary>
    private const string HelperReadOptionalFile = "read-optional-file";
    /// <summary>Helper key indicating <c>ReadRequiredJson</c> is needed.</summary>
    private const string HelperReadRequiredJson = "read-required-json";
    /// <summary>Helper key indicating <c>ReadOptionalJson</c> is needed.</summary>
    private const string HelperReadOptionalJson = "read-optional-json";
    /// <summary>Helper key indicating <c>ParseRequiredIdentityGuid</c> is needed.</summary>
    private const string HelperParseRequiredIdentityGuid = "parse-required-identity-guid";
    /// <summary>Helper key indicating <c>ParseOptionalIdentityGuid</c> is needed.</summary>
    private const string HelperParseOptionalIdentityGuid = "parse-optional-identity-guid";

    /// <summary>Writes a JSON Schema object definition for a list of field nodes.</summary>
    /// <param name="writer">The UTF-8 JSON writer.</param>
    /// <param name="fields">The field nodes belonging to the object.</param>
    /// <param name="defaultRequired">Whether omitted <c>required</c> flags default to true.</param>
    private static void WriteObjectSchema(Utf8JsonWriter writer, List<JsonElement> fields, bool defaultRequired)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "object");
        writer.WritePropertyName("properties");
        writer.WriteStartObject();

        var requiredNames = new List<string>();

        foreach (var field in fields)
        {
            if (TextOf(field, RecordFields.Name) is not { Length: > 0 } name)
            {
                continue;
            }

            if (FlagOf(field, RecordFields.Required, out var explicitRequired) ? explicitRequired : defaultRequired)
            {
                requiredNames.Add(name);
            }

            writer.WritePropertyName(name);
            WriteFieldSchema(writer, field);
        }

        writer.WriteEndObject();

        if (requiredNames.Count > 0)
        {
            writer.WritePropertyName("required");
            writer.WriteStartArray();

            foreach (var name in requiredNames)
            {
                writer.WriteStringValue(name);
            }

            writer.WriteEndArray();
        }

        writer.WriteBoolean("additionalProperties", false);
        writer.WriteEndObject();
    }

    /// <summary>Writes the JSON Schema node for one record field.</summary>
    /// <param name="writer">The UTF-8 JSON writer.</param>
    /// <param name="field">The field node.</param>
    private static void WriteFieldSchema(Utf8JsonWriter writer, JsonElement field)
    {
        var type = TextOf(field, RecordFields.Type) ?? "text";
        var description = TextOf(field, RecordFields.Meaning);

        if (type == "object")
        {
            if (RowFieldsOf(field) is { } objectFields)
            {
                WriteNestedObjectSchema(writer, objectFields, description);
                return;
            }

            writer.WriteStartObject();
            writer.WriteString("type", "object");
            WriteDescription(writer, description);
            writer.WriteEndObject();
            return;
        }

        if (type == "list")
        {
            writer.WriteStartObject();
            writer.WriteString("type", "array");
            WriteDescription(writer, description);
            writer.WritePropertyName("items");

            if (ItemNodeOf(field) is { } itemNode)
            {
                if (RowFieldsOf(itemNode) is { } rowFields)
                {
                    WriteObjectSchema(writer, rowFields, defaultRequired: true);
                }
                else
                {
                    WriteFieldSchema(writer, itemNode);
                }
            }
            else
            {
                writer.WriteStartObject();
                writer.WriteString("type", "string");
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            return;
        }

        if (type == "money")
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            WriteDescription(writer, description);
            writer.WritePropertyName("properties");
            writer.WriteStartObject();
            writer.WritePropertyName("amount");
            writer.WriteStartObject();
            writer.WriteString("type", "number");
            writer.WriteEndObject();
            writer.WritePropertyName("currency");
            writer.WriteStartObject();
            writer.WriteString("type", "string");
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WritePropertyName("required");
            writer.WriteStartArray();
            writer.WriteStringValue("amount");
            writer.WriteStringValue("currency");
            writer.WriteEndArray();
            writer.WriteBoolean("additionalProperties", false);
            writer.WriteEndObject();
            return;
        }

        writer.WriteStartObject();

        switch (type)
        {
            case "integer":
                writer.WriteString("type", "integer");
                break;
            case "decimal":
                writer.WriteString("type", "number");
                break;
            case "boolean":
                writer.WriteString("type", "boolean");
                break;
            case "email":
                writer.WriteString("type", "string");
                writer.WriteString("format", "email");
                break;
            case "date":
                writer.WriteString("type", "string");
                writer.WriteString("format", "date");
                break;
            case "date-time":
                writer.WriteString("type", "string");
                writer.WriteString("format", "date-time");
                break;
            case "duration":
                writer.WriteString("type", "string");
                writer.WriteString("format", "duration");
                break;
            case "id":
                writer.WriteString("type", "string");
                writer.WriteString("format", "uuid");
                break;
            case "file":
                writer.WriteString("type", "string");
                writer.WriteString("contentEncoding", "base64");
                break;
            case "choice":
                writer.WriteString("type", "string");
                WriteChoicesEnum(writer, field);
                break;
            default:
                writer.WriteString("type", "string");
                break;
        }

        WriteDescription(writer, description);
        writer.WriteEndObject();
    }

    /// <summary>Writes a nested object schema including an optional description.</summary>
    /// <param name="writer">The UTF-8 JSON writer.</param>
    /// <param name="fields">The nested object fields.</param>
    /// <param name="description">The optional description text.</param>
    private static void WriteNestedObjectSchema(Utf8JsonWriter writer, List<JsonElement> fields, string? description)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "object");
        WriteDescription(writer, description);
        writer.WritePropertyName("properties");
        writer.WriteStartObject();

        var requiredNames = new List<string>();

        foreach (var field in fields)
        {
            if (TextOf(field, RecordFields.Name) is not { Length: > 0 } name)
            {
                continue;
            }

            if (FlagOf(field, RecordFields.Required, out var explicitRequired) ? explicitRequired : true)
            {
                requiredNames.Add(name);
            }

            writer.WritePropertyName(name);
            WriteFieldSchema(writer, field);
        }

        writer.WriteEndObject();

        if (requiredNames.Count > 0)
        {
            writer.WritePropertyName("required");
            writer.WriteStartArray();

            foreach (var name in requiredNames)
            {
                writer.WriteStringValue(name);
            }

            writer.WriteEndArray();
        }

        writer.WriteBoolean("additionalProperties", false);
        writer.WriteEndObject();
    }

    /// <summary>Writes the <c>description</c> property when non-empty.</summary>
    /// <param name="writer">The UTF-8 JSON writer.</param>
    /// <param name="description">The description text.</param>
    private static void WriteDescription(Utf8JsonWriter writer, string? description)
    {
        if (description is { Length: > 0 })
        {
            writer.WriteString("description", description);
        }
    }

    /// <summary>Writes the <c>enum</c> array when a <c>choice</c> field states <c>choices</c>.</summary>
    /// <param name="writer">The UTF-8 JSON writer.</param>
    /// <param name="field">The choice field node.</param>
    private static void WriteChoicesEnum(Utf8JsonWriter writer, JsonElement field)
    {
        if (field.ValueKind != JsonValueKind.Object
            || !field.TryGetProperty(RecordFields.Choices, out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
        {
            return;
        }

        writer.WritePropertyName("enum");
        writer.WriteStartArray();

        foreach (var item in choices.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } text)
            {
                writer.WriteStringValue(text);
            }
            else if (item.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            {
                item.WriteTo(writer);
            }
        }

        writer.WriteEndArray();
    }

    /// <summary>Builds the C# expression constructing the command or query message from <c>call</c> and <c>identity</c>.</summary>
    /// <param name="inputs">The non-derived input nodes in record order.</param>
    /// <param name="inputFields">The typed message fields aligned with the non-derived inputs.</param>
    /// <param name="messageName">The message type name.</param>
    /// <param name="recordStyle">The configured message record style (<c>positional</c>, <c>init-properties</c>, or null).</param>
    /// <param name="neededHelpers">The helper keys required by the emitted expressions.</param>
    /// <param name="connectionContextFields">Whether workspace and business inputs bind from connection context.</param>
    /// <returns>The message construction expression.</returns>
    private static string BuildMessageExpression(
        List<JsonElement> inputs,
        List<UseCaseMessagesRenderer.MessageField> inputFields,
        string messageName,
        string? recordStyle,
        HashSet<string> neededHelpers,
        bool connectionContextFields = false)
    {
        var values = new List<string>(inputs.Count);

        for (var index = 0; index < inputs.Count; index++)
        {
            var input = inputs[index];
            var field = index < inputFields.Count ? inputFields[index] : null;
            values.Add(InputValueExpression(input, field, neededHelpers, connectionContextFields));
        }

        if (values.Count == 0)
        {
            return $"new {messageName}()";
        }

        var useInitProperties = string.Equals(recordStyle, "init-properties", StringComparison.Ordinal)
            || (recordStyle is null && values.Count > MaxPositionalFields);

        if (useInitProperties)
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            var assignments = new List<string>(inputs.Count);

            for (var index = 0; index < inputs.Count; index++)
            {
                var propertyName = SyncNaming.UniqueName(
                    ScaffoldNaming.PropertyName(TextOf(inputs[index], RecordFields.Name) ?? "value"),
                    taken);
                assignments.Add($"{propertyName} = {values[index]}");
            }

            return $"new {messageName} {{ {string.Join(", ", assignments)} }}";
        }

        return $"new {messageName}({string.Join(", ", values)})";
    }

    /// <summary>Builds the C# expression binding a single input from <c>call.Arguments</c>, <c>identity</c>, or derived defaults.</summary>
    /// <param name="input">The input node.</param>
    /// <param name="field">The typed message field corresponding to the input, or null.</param>
    /// <param name="neededHelpers">The helper keys required by the emitted expression.</param>
    /// <param name="connectionContextFields">Whether workspace and business inputs bind from connection context.</param>
    /// <returns>The C# argument expression.</returns>
    private static string InputValueExpression(
        JsonElement input,
        UseCaseMessagesRenderer.MessageField? field,
        HashSet<string> neededHelpers,
        bool connectionContextFields = false)
    {
        var name = TextOf(input, RecordFields.Name) ?? "value";
        var origin = TextOf(input, RecordFields.Origin) ?? "caller";
        var type = TextOf(input, RecordFields.Type) ?? "text";
        var required = FlagOf(input, RecordFields.Required, out var explicitRequired) && explicitRequired;
        var identifies = TextOf(input, RecordFields.Identifies);

        if (connectionContextFields && ConnectionContextPropertyOf(name) is { } contextProperty)
        {
            return ConnectionContextExpression(input, field, name, contextProperty, type, identifies, required, neededHelpers);
        }

        if (origin == "verified-claim")
        {
            return VerifiedClaimExpression(name, type, identifies, required, neededHelpers, FromCodeTypeOf(input, field));
        }

        var escapedName = SyncNaming.EscapeLiteral(name);

        if (type == "id")
        {
            var idType = ScaffoldNaming.IdType(identifies);

            if (idType == "Guid")
            {
                neededHelpers.Add(required ? HelperReadRequiredGuid : HelperReadOptionalGuid);
                return required
                    ? $"ReadRequiredGuid(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalGuid(call.Arguments, \"{escapedName}\")";
            }

            if (required)
            {
                neededHelpers.Add(HelperReadRequiredGuid);
                return $"{idType}.From(ReadRequiredGuid(call.Arguments, \"{escapedName}\"))";
            }

            neededHelpers.Add(HelperReadOptionalGuid);
            return $"ReadOptionalGuid(call.Arguments, \"{escapedName}\") is {{ }} {CamelLocal(name)} ? {idType}.From({CamelLocal(name)}) : null";
        }

        if (type is "object" or "list")
        {
            var targetType = field?.CSharpType ?? "string";
            var nonNullableTarget = targetType.EndsWith('?') ? targetType[..^1] : targetType;
            neededHelpers.Add(HelperSerializerOptions);

            if (required)
            {
                neededHelpers.Add(HelperReadRequiredJson);
                return $"ReadRequiredJson<{nonNullableTarget}>(call.Arguments, \"{escapedName}\")";
            }

            neededHelpers.Add(HelperReadOptionalJson);
            return $"ReadOptionalJson<{nonNullableTarget}>(call.Arguments, \"{escapedName}\")";
        }

        if (type is "text" or "choice" or "email" && FromCodeTypeOf(input, field) is { } closedSetType)
        {
            if (required)
            {
                neededHelpers.Add(HelperReadRequiredString);
                return $"{closedSetType}.FromCode(ReadRequiredString(call.Arguments, \"{escapedName}\"))";
            }

            neededHelpers.Add(HelperReadOptionalString);
            var local = CamelLocal(name) + "Code";
            return $"ReadOptionalString(call.Arguments, \"{escapedName}\") is {{ }} {local} ? {closedSetType}.FromCode({local}) : null";
        }

        switch (type)
        {
            case "integer":
                neededHelpers.Add(required ? HelperReadRequiredInt32 : HelperReadOptionalInt32);
                return required
                    ? $"ReadRequiredInt32(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalInt32(call.Arguments, \"{escapedName}\")";
            case "decimal":
                neededHelpers.Add(required ? HelperReadRequiredDecimal : HelperReadOptionalDecimal);
                return required
                    ? $"ReadRequiredDecimal(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalDecimal(call.Arguments, \"{escapedName}\")";
            case "boolean":
                neededHelpers.Add(required ? HelperReadRequiredBoolean : HelperReadOptionalBoolean);
                return required
                    ? $"ReadRequiredBoolean(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalBoolean(call.Arguments, \"{escapedName}\")";
            case "date":
                neededHelpers.Add(required ? HelperReadRequiredDateOnly : HelperReadOptionalDateOnly);
                return required
                    ? $"ReadRequiredDateOnly(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalDateOnly(call.Arguments, \"{escapedName}\")";
            case "date-time":
                neededHelpers.Add(required ? HelperReadRequiredDateTimeOffset : HelperReadOptionalDateTimeOffset);
                return required
                    ? $"ReadRequiredDateTimeOffset(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalDateTimeOffset(call.Arguments, \"{escapedName}\")";
            case "duration":
                neededHelpers.Add(required ? HelperReadRequiredTimeSpan : HelperReadOptionalTimeSpan);
                return required
                    ? $"ReadRequiredTimeSpan(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalTimeSpan(call.Arguments, \"{escapedName}\")";
            case "money":
                neededHelpers.Add(required ? HelperReadRequiredMoney : HelperReadOptionalMoney);
                return required
                    ? $"ReadRequiredMoney(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalMoney(call.Arguments, \"{escapedName}\")";
            case "file":
                neededHelpers.Add(required ? HelperReadRequiredFile : HelperReadOptionalFile);
                return required
                    ? $"ReadRequiredFile(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalFile(call.Arguments, \"{escapedName}\")";
            default:
                neededHelpers.Add(required ? HelperReadRequiredString : HelperReadOptionalString);
                return required
                    ? $"ReadRequiredString(call.Arguments, \"{escapedName}\")"
                    : $"ReadOptionalString(call.Arguments, \"{escapedName}\")";
        }
    }

    /// <summary>Builds the expression binding a <c>verified-claim</c> input from <c>identity</c>.</summary>
    /// <param name="name">The input name.</param>
    /// <param name="type">The record field type.</param>
    /// <param name="identifies">The optional <c>identifies</c> target.</param>
    /// <param name="required">Whether the input is required.</param>
    /// <param name="neededHelpers">The helper keys required by the emitted expression.</param>
    /// <param name="closedSetType">The closed-set type the claim code converts through <c>FromCode</c>, or null.</param>
    /// <returns>The C# expression.</returns>
    private static string VerifiedClaimExpression(
        string name,
        string type,
        string? identifies,
        bool required,
        HashSet<string> neededHelpers,
        string? closedSetType = null)
    {
        var isTenant = IsTenantField(name);
        var claimSource = isTenant ? "identity.TenantId" : "identity.UserId";
        var claimLabel = isTenant ? "tenant" : "caller";

        if (closedSetType is not null && type is "text" or "choice" or "email")
        {
            if (required)
            {
                return $"{closedSetType}.FromCode({claimSource} ?? string.Empty)";
            }

            var local = CamelLocal(name) + "Code";
            return $"{claimSource} is {{ }} {local} ? {closedSetType}.FromCode({local}) : null";
        }

        if (type == "id")
        {
            var idType = ScaffoldNaming.IdType(identifies);

            if (idType == "Guid")
            {
                if (required)
                {
                    neededHelpers.Add(HelperParseRequiredIdentityGuid);
                    return $"ParseRequiredIdentityGuid({claimSource}, \"{claimLabel}\")";
                }

                neededHelpers.Add(HelperParseOptionalIdentityGuid);
                return $"ParseOptionalIdentityGuid({claimSource})";
            }

            if (required)
            {
                neededHelpers.Add(HelperParseRequiredIdentityGuid);
                return $"{idType}.From(ParseRequiredIdentityGuid({claimSource}, \"{claimLabel}\"))";
            }

            neededHelpers.Add(HelperParseOptionalIdentityGuid);
            return $"ParseOptionalIdentityGuid({claimSource}) is {{ }} {CamelLocal(name)} ? {idType}.From({CamelLocal(name)}) : null";
        }

        return required ? $"{claimSource} ?? string.Empty" : claimSource;
    }

    /// <summary>Whether an input name denotes a tenant or organization context scope.</summary>
    /// <param name="name">The input name.</param>
    /// <returns>True when the input carries tenant/business scope.</returns>
    private static bool IsTenantField(string name) =>
        name is "tenantId" or "businessId" or "workspaceId" or "organizationId";

    /// <summary>Returns a safe camelCase local identifier for pattern-matching expressions.</summary>
    /// <param name="name">The field name.</param>
    /// <returns>The camelCase local name.</returns>
    private static string CamelLocal(string name) =>
        SyncNaming.Camel(SyncNaming.Kebab(name)) + "Guid";

    /// <summary>The connection context property an input name binds from: WorkspaceId or BusinessId.</summary>
    /// <param name="name">The input name.</param>
    /// <returns>The connection context property name, or null when the input binds no connection field.</returns>
    private static string? ConnectionContextPropertyOf(string name) =>
        ScaffoldNaming.PropertyName(name) switch
        {
            "WorkspaceId" => "WorkspaceId",
            "BusinessId" => "BusinessId",
            _ => null,
        };

    /// <summary>Builds the expression binding one input from the call connection context.</summary>
    /// <param name="input">The input node.</param>
    /// <param name="field">The typed message field corresponding to the input, or null.</param>
    /// <param name="name">The input name.</param>
    /// <param name="contextProperty">The connection context property the input binds from.</param>
    /// <param name="type">The record field type.</param>
    /// <param name="identifies">The optional <c>identifies</c> target.</param>
    /// <param name="required">Whether the input is required.</param>
    /// <param name="neededHelpers">The helper keys required by the emitted expression.</param>
    /// <returns>The C# expression.</returns>
    private static string ConnectionContextExpression(
        JsonElement input,
        UseCaseMessagesRenderer.MessageField? field,
        string name,
        string contextProperty,
        string type,
        string? identifies,
        bool required,
        HashSet<string> neededHelpers)
    {
        var source = $"call.ConnectionContext.{contextProperty}";
        var label = contextProperty == "WorkspaceId" ? "workspace" : "business";

        if (type is "text" or "choice" or "email" && FromCodeTypeOf(input, field) is { } closedSetType)
        {
            if (required)
            {
                return $"{closedSetType}.FromCode({source} ?? string.Empty)";
            }

            var local = CamelLocal(name) + "Code";
            return $"{source} is {{ }} {local} ? {closedSetType}.FromCode({local}) : null";
        }

        if (type == "id")
        {
            var idType = ScaffoldNaming.IdType(identifies);

            if (idType == "Guid")
            {
                if (required)
                {
                    neededHelpers.Add(HelperParseRequiredIdentityGuid);
                    return $"ParseRequiredIdentityGuid({source}, \"{label}\")";
                }

                neededHelpers.Add(HelperParseOptionalIdentityGuid);
                return $"ParseOptionalIdentityGuid({source})";
            }

            if (required)
            {
                neededHelpers.Add(HelperParseRequiredIdentityGuid);
                return $"{idType}.From(ParseRequiredIdentityGuid({source}, \"{label}\"))";
            }

            neededHelpers.Add(HelperParseOptionalIdentityGuid);
            return $"ParseOptionalIdentityGuid({source}) is {{ }} {CamelLocal(name)} ? {idType}.From({CamelLocal(name)}) : null";
        }

        return required ? $"{source} ?? string.Empty" : source;
    }

    /// <summary>The closed-set type an input code converts through <c>FromCode</c>: its aggregate state type when it identifies a state, else its message field type when that type is no scalar.</summary>
    /// <param name="input">The input node.</param>
    /// <param name="field">The typed message field corresponding to the input, or null.</param>
    /// <returns>The closed-set type name, or null.</returns>
    private static string? FromCodeTypeOf(JsonElement input, UseCaseMessagesRenderer.MessageField? field)
    {
        if (StateTypeOf(input) is { } state)
        {
            return state.TypeName;
        }

        return ClosedSetFieldTypeOf(field);
    }

    /// <summary>The aggregate state type an input identifies through a state fragment, with its module and aggregate name, or null.</summary>
    /// <param name="input">The input node.</param>
    /// <returns>The state type name, module, and aggregate name, or null.</returns>
    private static (string TypeName, string Module, string Name)? StateTypeOf(JsonElement input)
    {
        var identifies = TextOf(input, RecordFields.Identifies);

        if (identifies is null)
        {
            return null;
        }

        var hash = identifies.IndexOf('#');

        if (hash < 0 || !string.Equals(identifies[(hash + 1)..], "state", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var head = identifies[..hash];
        var slash = head.LastIndexOf('/');
        var tail = slash >= 0 ? head[(slash + 1)..] : head;
        var dot = tail.IndexOf('.');
        var module = dot > 0 ? tail[..dot] : "";
        var name = dot >= 0 ? tail[(dot + 1)..] : tail;

        if (name.Length == 0)
        {
            return null;
        }

        return (Naming.Pascal(name) + "State", module, name);
    }

    /// <summary>The message field type treated as a closed-set hierarchy: any non-scalar type body.</summary>
    /// <param name="field">The typed message field, or null.</param>
    /// <returns>The closed-set type name, or null.</returns>
    private static string? ClosedSetFieldTypeOf(UseCaseMessagesRenderer.MessageField? field)
    {
        var body = field?.CSharpType.TrimEnd('?');

        if (body is null
            || body.StartsWith("IReadOnlyList<", StringComparison.Ordinal)
            || body is "string" or "int" or "decimal" or "bool" or "DateOnly" or "DateTimeOffset" or "TimeSpan" or "Money" or "Guid" or "byte[]")
        {
            return null;
        }

        return body;
    }

    /// <summary>Collects the sorted <c>using</c> directives required by a generated MCP tool file.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="spec">The MCP tool specification.</param>
    /// <param name="inputs">The named input nodes.</param>
    /// <param name="moduleNamespace">The resolved module namespace.</param>
    /// <param name="rootNamespace">The product root namespace.</param>
    /// <param name="inputsNamespace">The Inputs namespace of the use case message.</param>
    /// <param name="isCommand">Whether the use case is a command.</param>
    /// <param name="neededHelpers">The helper keys emitted inside the tool class.</param>
    /// <returns>Sorted unique <c>using</c> namespace names.</returns>
    private static SortedSet<string> CollectUsings(
        ProjectModel model,
        SyncTarget target,
        McpToolSpec spec,
        List<JsonElement> inputs,
        string moduleNamespace,
        string rootNamespace,
        string inputsNamespace,
        bool isCommand,
        HashSet<string> neededHelpers)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            isCommand ? "LiteBus.Commands.Abstractions" : "LiteBus.Queries.Abstractions",
            "LiteBus.Messaging.Abstractions",
            "System",
            "System.Text.Json",
            "System.Threading",
            "System.Threading.Tasks",
            rootNamespace + ".Platform.Mcp",
            inputsNamespace,
        };

        if (neededHelpers.Contains(HelperReadRequiredDateOnly)
            || neededHelpers.Contains(HelperReadOptionalDateOnly)
            || neededHelpers.Contains(HelperReadRequiredDateTimeOffset)
            || neededHelpers.Contains(HelperReadOptionalDateTimeOffset)
            || neededHelpers.Contains(HelperReadRequiredTimeSpan)
            || neededHelpers.Contains(HelperReadOptionalTimeSpan))
        {
            usings.Add("System.Globalization");
        }

        foreach (var input in inputs)
        {
            var type = TextOf(input, RecordFields.Type) ?? "text";

            if (type == "list")
            {
                usings.Add("System.Collections.Generic");
            }

            if (type == "money"
                || neededHelpers.Contains(HelperReadRequiredMoney)
                || neededHelpers.Contains(HelperReadOptionalMoney))
            {
                usings.Add(rootNamespace + ".Kernel.Values");
            }

            if (TextOf(input, RecordFields.Identifies) is { Length: > 0 } identifies)
            {
                AddIdentifiesUsing(model, target, spec.Module, moduleNamespace, identifies, usings);
            }

            if (StateTypeOf(input) is { } stateInput)
            {
                var stateModuleNamespace = stateInput.Module.Length > 0
                    ? SyncNaming.ResolveModule(target.Namespace, stateInput.Module)
                    : moduleNamespace;
                usings.Add(stateModuleNamespace + ".Domain." + Naming.PluralPascal(stateInput.Name) + ".States");
            }

            if (type == "list" && ItemNodeOf(input) is { } item)
            {
                var itemType = TextOf(item, RecordFields.Type);

                if (itemType == "money")
                {
                    usings.Add(rootNamespace + ".Kernel.Values");
                }

                if (TextOf(item, RecordFields.Identifies) is { Length: > 0 } itemIdentifies)
                {
                    AddIdentifiesUsing(model, target, spec.Module, moduleNamespace, itemIdentifies, usings);
                }
            }
        }

        return usings;
    }

    /// <summary>Adds the identifier namespace for an <c>aggregate/</c> or <c>actor/</c> reference.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="fallbackModule">The current use case module name.</param>
    /// <param name="fallbackModuleNamespace">The current module namespace.</param>
    /// <param name="identifies">The <c>identifies</c> value.</param>
    /// <param name="usings">The <c>using</c> set to populate.</param>
    private static void AddIdentifiesUsing(
        ProjectModel model,
        SyncTarget target,
        string fallbackModule,
        string fallbackModuleNamespace,
        string identifies,
        SortedSet<string> usings)
    {
        if (ScaffoldNaming.IdType(identifies) == "Guid")
        {
            return;
        }

        if (SyncNaming.TrySplitAggregateIdentifies(identifies, out var aggModule, out var aggName))
        {
            var resolvedModule = aggModule ?? model.Records
                .FirstOrDefault(candidate => candidate.Type == RecordTypes.Aggregate
                    && string.Equals(candidate.Id, SyncNaming.StripFragment(identifies), StringComparison.Ordinal))
                ?.Module
                ?? fallbackModule;

            usings.Add(SyncPlan.TypedIdNamespaceOf(model, target, resolvedModule, aggName));
            return;
        }

        var clean = SyncNaming.StripFragment(identifies);

        if (clean.StartsWith("actor/", StringComparison.Ordinal)
            && Identifiers.TrySplit(clean, out _, out var actorModule, out var actorName)
            && actorName.Length > 0)
        {
            var resolvedActorModule = actorModule is { Length: > 0 } ? actorModule : fallbackModule;
            usings.Add(SyncPlan.TypedIdNamespaceOf(model, target, resolvedActorModule, actorName));
        }
    }

    /// <summary>Appends only the private helper methods actually referenced by the generated tool.</summary>
    /// <param name="lines">The output lines list.</param>
    /// <param name="needed">The set of helper keys referenced.</param>
    private static void AppendNeededHelpers(List<string> lines, HashSet<string> needed)
    {
        if (needed.Contains(HelperReadRequiredString))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required non-empty string argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The non-empty string value.</returns>");
            lines.Add("    private static string ReadRequiredString(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.String");
            lines.Add("            || value.GetString() is not { Length: > 0 } text)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a non-empty string.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return text;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalString))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional string argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The string value when present; otherwise null.</returns>");
            lines.Add("    private static string? ReadOptionalString(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind == JsonValueKind.String");
            lines.Add("            ? value.GetString()");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredGuid))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required non-empty GUID argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed non-empty GUID.</returns>");
            lines.Add("    private static Guid ReadRequiredGuid(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.String");
            lines.Add("            || !Guid.TryParse(value.GetString(), out var parsed)");
            lines.Add("            || parsed == Guid.Empty)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a non-empty UUID.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return parsed;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalGuid))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional non-empty GUID argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed non-empty GUID when present; otherwise null.</returns>");
            lines.Add("    private static Guid? ReadOptionalGuid(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind == JsonValueKind.String");
            lines.Add("        && Guid.TryParse(value.GetString(), out var parsed)");
            lines.Add("        && parsed != Guid.Empty");
            lines.Add("            ? parsed");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredInt32))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required 32-bit integer argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The integer value.</returns>");
            lines.Add("    private static int ReadRequiredInt32(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.Number");
            lines.Add("            || !value.TryGetInt32(out var number))");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be an integer.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return number;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalInt32))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional 32-bit integer argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The integer value when present; otherwise null.</returns>");
            lines.Add("    private static int? ReadOptionalInt32(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind == JsonValueKind.Number");
            lines.Add("        && value.TryGetInt32(out var number)");
            lines.Add("            ? number");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredDecimal))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required decimal argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The decimal value.</returns>");
            lines.Add("    private static decimal ReadRequiredDecimal(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.Number");
            lines.Add("            || !value.TryGetDecimal(out var number))");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a number.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return number;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalDecimal))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional decimal argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The decimal value when present; otherwise null.</returns>");
            lines.Add("    private static decimal? ReadOptionalDecimal(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind == JsonValueKind.Number");
            lines.Add("        && value.TryGetDecimal(out var number)");
            lines.Add("            ? number");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredBoolean))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required boolean argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The boolean value.</returns>");
            lines.Add("    private static bool ReadRequiredBoolean(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a boolean.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return value.GetBoolean();");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalBoolean))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional boolean argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The boolean value when present; otherwise null.</returns>");
            lines.Add("    private static bool? ReadOptionalBoolean(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind is JsonValueKind.True or JsonValueKind.False");
            lines.Add("            ? value.GetBoolean()");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredDateOnly))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required ISO-8601 date argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed date.</returns>");
            lines.Add("    private static DateOnly ReadRequiredDateOnly(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.String");
            lines.Add("            || !DateOnly.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be an ISO-8601 date.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return parsed;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalDateOnly))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional ISO-8601 date argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed date when present; otherwise null.</returns>");
            lines.Add("    private static DateOnly? ReadOptionalDateOnly(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind == JsonValueKind.String");
            lines.Add("        && DateOnly.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)");
            lines.Add("            ? parsed");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredDateTimeOffset))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required ISO-8601 timestamp argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed timestamp.</returns>");
            lines.Add("    private static DateTimeOffset ReadRequiredDateTimeOffset(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.String");
            lines.Add("            || !DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed))");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be an ISO-8601 timestamp.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return parsed;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalDateTimeOffset))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional ISO-8601 timestamp argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed timestamp when present; otherwise null.</returns>");
            lines.Add("    private static DateTimeOffset? ReadOptionalDateTimeOffset(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind == JsonValueKind.String");
            lines.Add("        && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)");
            lines.Add("            ? parsed");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredTimeSpan))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required duration argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed duration.</returns>");
            lines.Add("    private static TimeSpan ReadRequiredTimeSpan(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.String");
            lines.Add("            || !TimeSpan.TryParse(value.GetString(), CultureInfo.InvariantCulture, out var parsed))");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a duration.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return parsed;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalTimeSpan))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional duration argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed duration when present; otherwise null.</returns>");
            lines.Add("    private static TimeSpan? ReadOptionalTimeSpan(JsonElement arguments, string name) =>");
            lines.Add("        arguments.ValueKind == JsonValueKind.Object");
            lines.Add("        && arguments.TryGetProperty(name, out var value)");
            lines.Add("        && value.ValueKind == JsonValueKind.String");
            lines.Add("        && TimeSpan.TryParse(value.GetString(), CultureInfo.InvariantCulture, out var parsed)");
            lines.Add("            ? parsed");
            lines.Add("            : null;");
        }

        if (needed.Contains(HelperReadRequiredMoney))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required money object argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed money value.</returns>");
            lines.Add("    private static Money ReadRequiredMoney(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.Object");
            lines.Add("            || !value.TryGetProperty(\"amount\", out var amountNode)");
            lines.Add("            || amountNode.ValueKind != JsonValueKind.Number");
            lines.Add("            || !amountNode.TryGetDecimal(out var amount)");
            lines.Add("            || !value.TryGetProperty(\"currency\", out var currencyNode)");
            lines.Add("            || currencyNode.ValueKind != JsonValueKind.String");
            lines.Add("            || currencyNode.GetString() is not { Length: > 0 } currency)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must carry numeric 'amount' and 'currency'.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return new Money(amount, currency);");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalMoney))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional money object argument from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The parsed money value when present; otherwise null.</returns>");
            lines.Add("    private static Money? ReadOptionalMoney(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.Object");
            lines.Add("            || !value.TryGetProperty(\"amount\", out var amountNode)");
            lines.Add("            || amountNode.ValueKind != JsonValueKind.Number");
            lines.Add("            || !amountNode.TryGetDecimal(out var amount)");
            lines.Add("            || !value.TryGetProperty(\"currency\", out var currencyNode)");
            lines.Add("            || currencyNode.ValueKind != JsonValueKind.String");
            lines.Add("            || currencyNode.GetString() is not { Length: > 0 } currency)");
            lines.Add("        {");
            lines.Add("            return null;");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return new Money(amount, currency);");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadRequiredFile))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required base64-encoded file payload from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The decoded file bytes.</returns>");
            lines.Add("    private static byte[] ReadRequiredFile(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind != JsonValueKind.String");
            lines.Add("            || value.GetString() is not { } encoded)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a base64 string.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        try");
            lines.Add("        {");
            lines.Add("            return Convert.FromBase64String(encoded);");
            lines.Add("        }");
            lines.Add("        catch (FormatException exception)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a valid base64 string.\", name, exception);");
            lines.Add("        }");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalFile))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional base64-encoded file payload from the MCP payload.</summary>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The decoded file bytes when present; otherwise null.</returns>");
            lines.Add("    private static byte[]? ReadOptionalFile(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind == JsonValueKind.Null)");
            lines.Add("        {");
            lines.Add("            return null;");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } encoded)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a base64 string.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        try");
            lines.Add("        {");
            lines.Add("            return Convert.FromBase64String(encoded);");
            lines.Add("        }");
            lines.Add("        catch (FormatException exception)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' must be a valid base64 string.\", name, exception);");
            lines.Add("        }");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadRequiredJson))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads a required structured argument from the MCP payload.</summary>");
            lines.Add("    /// <typeparam name=\"TValue\">The target message part or collection type.</typeparam>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The deserialized structured argument.</returns>");
            lines.Add("    private static TValue ReadRequiredJson<TValue>(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' is required.\", name);");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        try");
            lines.Add("        {");
            lines.Add("            return JsonSerializer.Deserialize<TValue>(value.GetRawText(), SerializerOptions)");
            lines.Add("                ?? throw new ArgumentException($\"Needs: '{name}' could not be parsed.\", name);");
            lines.Add("        }");
            lines.Add("        catch (JsonException exception)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' could not be parsed as JSON.\", name, exception);");
            lines.Add("        }");
            lines.Add("    }");
        }

        if (needed.Contains(HelperReadOptionalJson))
        {
            lines.Add("");
            lines.Add("    /// <summary>Reads an optional structured argument from the MCP payload.</summary>");
            lines.Add("    /// <typeparam name=\"TValue\">The target message part or collection type.</typeparam>");
            lines.Add("    /// <param name=\"arguments\">The JSON arguments object.</param>");
            lines.Add("    /// <param name=\"name\">The argument property name.</param>");
            lines.Add("    /// <returns>The deserialized structured argument when present; otherwise default.</returns>");
            lines.Add("    private static TValue? ReadOptionalJson<TValue>(JsonElement arguments, string name)");
            lines.Add("    {");
            lines.Add("        if (arguments.ValueKind != JsonValueKind.Object");
            lines.Add("            || !arguments.TryGetProperty(name, out var value)");
            lines.Add("            || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)");
            lines.Add("        {");
            lines.Add("            return default;");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        try");
            lines.Add("        {");
            lines.Add("            return JsonSerializer.Deserialize<TValue>(value.GetRawText(), SerializerOptions);");
            lines.Add("        }");
            lines.Add("        catch (JsonException exception)");
            lines.Add("        {");
            lines.Add("            throw new ArgumentException($\"Needs: '{name}' could not be parsed as JSON.\", name, exception);");
            lines.Add("        }");
            lines.Add("    }");
        }

        if (needed.Contains(HelperParseRequiredIdentityGuid))
        {
            lines.Add("");
            lines.Add("    /// <summary>Parses a required GUID claim from the resolved execution identity.</summary>");
            lines.Add("    /// <param name=\"raw\">The raw identity claim text.</param>");
            lines.Add("    /// <param name=\"claimName\">The claim role label for diagnostics.</param>");
            lines.Add("    /// <returns>The parsed non-empty GUID.</returns>");
            lines.Add("    private static Guid ParseRequiredIdentityGuid(string? raw, string claimName)");
            lines.Add("    {");
            lines.Add("        if (!Guid.TryParse(raw, out var parsed) || parsed == Guid.Empty)");
            lines.Add("        {");
            lines.Add("            throw new InvalidOperationException($\"Refused: verified {claimName} identity is missing.\");");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        return parsed;");
            lines.Add("    }");
        }

        if (needed.Contains(HelperParseOptionalIdentityGuid))
        {
            lines.Add("");
            lines.Add("    /// <summary>Parses an optional GUID claim from the resolved execution identity.</summary>");
            lines.Add("    /// <param name=\"raw\">The raw identity claim text.</param>");
            lines.Add("    /// <returns>The parsed non-empty GUID when present; otherwise null.</returns>");
            lines.Add("    private static Guid? ParseOptionalIdentityGuid(string? raw) =>");
            lines.Add("        Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty ? parsed : null;");
        }
    }

    /// <summary>Reads all MCP entry point IDs and mounted tool targets from the project model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The MCP entry point IDs and mounted target strings.</returns>
    private static (HashSet<string> EntryPointIds, HashSet<string> MountedTargets) ReadMcpEntryPoints(ProjectModel model)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var mounted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entryPoint in model.RecordsOfType(RecordTypes.EntryPoint))
        {
            if (entryPoint.Field(RecordFields.Kind) != "mcp")
            {
                continue;
            }

            ids.Add(entryPoint.Id);

            if (TryGetObject(entryPoint.Raw, RecordFields.Mcp, out var mcpNode)
                && mcpNode.TryGetProperty("tools", out var toolsNode)
                && toolsNode.ValueKind == JsonValueKind.Array)
            {
                foreach (var tool in toolsNode.EnumerateArray())
                {
                    if (tool.ValueKind == JsonValueKind.String && tool.GetString() is { Length: > 0 } target)
                    {
                        mounted.Add(target);
                    }
                }
            }
        }

        return (ids, mounted);
    }

    /// <summary>
    ///     Inspects a hand-written <c>{Stem}McpTool.cs</c> with Roslyn: a tool type that
    ///     implements <c>IMcpTool</c> in its base list, or that is not partial, suppresses
    ///     the generated file; a partial companion that only carries hooks does not.
    ///     Text that merely mentions the interface in a comment or a string never suppresses.
    /// </summary>
    /// <param name="handFile">The path to the hand-written tool file.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <returns>Whether generation is suppressed and the trigger that decided it.</returns>
    private static (bool Suppress, string? Trigger) InspectHandWrittenTool(string handFile, string stem)
    {
        if (!File.Exists(handFile))
        {
            return (false, null);
        }

        SyntaxNode root;

        try
        {
            root = CSharpSyntaxTree.ParseText(File.ReadAllText(handFile)).GetRoot();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (false, null);
        }

        var typeName = stem + "McpTool";
        var suppress = false;
        string? trigger = null;

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (!string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
            {
                suppress = true;
                trigger = "non-partial-type";
            }

            if (declaration.BaseList is not null
                && declaration.BaseList.Types.Any(baseType => string.Equals(SimpleNameOf(baseType.Type), "IMcpTool", StringComparison.Ordinal)))
            {
                suppress = true;
                trigger = "interface-impl";
            }
        }

        return (suppress, trigger);
    }

    /// <summary>The simple type name of one base-list type syntax.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The simple name text.</returns>
    private static string SimpleNameOf(TypeSyntax type) => type switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => type.ToString(),
    };

    /// <summary>Records one suppressed MCP tool file in the active sync audit sink.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The record identifier the file implements.</param>
    /// <param name="targetPath">The generated file path the hand-written file suppresses.</param>
    /// <param name="suppressorPath">The hand-written suppressor file path.</param>
    /// <param name="trigger">The suppression trigger.</param>
    private static void RecordSuppressed(ProjectModel model, string kind, string module, string recordId, string targetPath, string suppressorPath, string trigger)
    {
        var targetRelative = Path.GetRelativePath(model.Config.Root, targetPath).Replace('\\', '/');
        var suppressorRelative = Path.GetRelativePath(model.Config.Root, suppressorPath).Replace('\\', '/');
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(kind, module, recordId, targetRelative, "suppressed", suppressorRelative, trigger));
    }

    /// <summary>The plural aggregate folder segment of a use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The PascalCase plural aggregate segment, or null.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>Reads the <c>items</c> object of a list field, or null when absent.</summary>
    /// <param name="node">The field node.</param>
    /// <returns>The item node, or null.</returns>
    private static JsonElement? ItemNodeOf(JsonElement node) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(RecordFields.Items, out var items)
        && items.ValueKind == JsonValueKind.Object
            ? items
            : null;

    /// <summary>Reads the <c>fields</c> object array of an object or list item node, or null when absent.</summary>
    /// <param name="node">The field node.</param>
    /// <returns>The field nodes in record order, or null.</returns>
    private static List<JsonElement>? RowFieldsOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return fields.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>Reads a child object property when present and of object kind.</summary>
    /// <param name="node">The parent JSON element.</param>
    /// <param name="property">The child property name.</param>
    /// <param name="value">The extracted object element.</param>
    /// <returns>True when the child exists and is an object.</returns>
    private static bool TryGetObject(JsonElement node, string property, out JsonElement value)
    {
        if (node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty(property, out value)
            && value.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Reads a string property value when present and non-empty, else null.</summary>
    /// <param name="node">The parent JSON element.</param>
    /// <param name="property">The property name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement node, string property) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    /// <summary>Reads an explicit boolean property value.</summary>
    /// <param name="node">The parent JSON element.</param>
    /// <param name="property">The property name.</param>
    /// <param name="flag">The boolean value when present.</param>
    /// <returns>True when the property exists and is a boolean.</returns>
    private static bool FlagOf(JsonElement node, string property, out bool flag)
    {
        if (node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty(property, out var value)
            && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            flag = value.GetBoolean();
            return true;
        }

        flag = false;
        return false;
    }
}

/// <summary>The MCP tools part of the sync plan: collects one generated tool adapter per exposed MCP use case.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated MCP tool files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectMcpTools(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        McpToolsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
