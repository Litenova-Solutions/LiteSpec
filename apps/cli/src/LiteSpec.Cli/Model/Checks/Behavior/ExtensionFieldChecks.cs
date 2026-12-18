using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The extension field checks: every use case declares its audit position or exemption, hosted MCP entry points carry token authentication and protected resource metadata, and only writing MCP tools declare confirmation.</summary>
/// <follows>litespec/core/audit#declare-which-commands-are-audited</follows>
/// <follows>litespec/core/backend-persistence#document-write-conflict-behavior</follows>
/// <follows>litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth</follows>
/// <follows>litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes</follows>
internal static class ExtensionFieldChecks
{
    /// <summary>The extension id that brings MCP fields into a project.</summary>
    const string AiMcpExtension = "ai-mcp";

    /// <summary>The entry point kind that presents a shipped MCP server.</summary>
    const string McpKind = "mcp";

    /// <summary>The transport of a hosted MCP server.</summary>
    const string StreamableHttpTransport = "streamable-http";

    /// <summary>The authentication kind of a browser session cookie.</summary>
    const string SessionAuthentication = "session";

    /// <summary>The authentication kind of a Bearer token issued through OAuth.</summary>
    const string TokenAuthentication = "token";

    /// <summary>Reports a use case without an audit declaration and checks the selected extension fields.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.Records.Where(record => record.Type == RecordTypes.UseCase && !record.Derived))
        {
            // Only a command declares an audit position; a read-only query states none.
            if (useCase.Field(RecordFields.Kind) != "command")
            {
                continue;
            }

            if (!HasAudit(useCase))
            {
                findings.Add(new Finding("audit-missing", $"Use case '{useCase.Id}' states no audit position or exemption.", useCase.File, useCase.Line, SubjectOf(useCase)));
            }
        }

        if (!model.Config.Extensions.Contains(AiMcpExtension, StringComparer.Ordinal))
        {
            return;
        }

        foreach (var entryPoint in model.Records.Where(record => record.Type == RecordTypes.EntryPoint && !record.Derived))
        {
            CheckMcpEntryPoint(entryPoint, findings);
        }

        foreach (var useCase in model.Records.Where(record => record.Type == RecordTypes.UseCase && !record.Derived))
        {
            CheckMcpUseCase(useCase, findings);
        }
    }

    /// <summary>Whether the use case states an audit object or an exemption.</summary>
    /// <param name="useCase">The use case record whose audit block is read.</param>
    /// <returns>True when the audit block carries an audit object or exemptBecause; otherwise false.</returns>
    private static bool HasAudit(Record useCase)
    {
        if (!useCase.Has(RecordFields.Audit))
        {
            return false;
        }

        if (useCase.Raw.ValueKind != System.Text.Json.JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Audit, out var audit)
            || audit.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            return false;
        }

        foreach (var property in audit.EnumerateObject())
        {
            if (property.NameEquals(RecordFields.ExemptBecause))
            {
                return true;
            }
        }

        return audit.EnumerateObject().Any();
    }

    /// <summary>Checks an MCP entry point's authentication against its transport.</summary>
    /// <param name="entryPoint">The entry point record whose MCP block is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMcpEntryPoint(Record entryPoint, List<Finding> findings)
    {
        if (entryPoint.Field(RecordFields.Kind) != McpKind)
        {
            return;
        }

        var authentication = entryPoint.Strings(RecordFields.Authentication);
        var hasToken = authentication.Contains(TokenAuthentication, StringComparer.Ordinal);
        var hasSession = authentication.Contains(SessionAuthentication, StringComparer.Ordinal);

        if (hasSession && !hasToken)
        {
            findings.Add(new Finding("record-invalid", $"MCP entry point '{entryPoint.Id}' lists session authentication without an interactive consent screen.", entryPoint.File, entryPoint.Line, SubjectOf(entryPoint)));
        }

        var mcp = ObjectField(entryPoint, RecordFields.Mcp);
        if (TextField(mcp, RecordFields.Transport) != StreamableHttpTransport)
        {
            return;
        }

        if (TextField(mcp, RecordFields.ProtectedResourceMetadata).Length == 0 && !hasToken)
        {
            findings.Add(new Finding("record-invalid", $"MCP entry point '{entryPoint.Id}' uses Streamable HTTP without protected resource metadata or token authentication.", entryPoint.File, entryPoint.Line, SubjectOf(entryPoint)));
        }
    }

    /// <summary>Checks that a read-only MCP tool does not declare confirmation.</summary>
    /// <param name="useCase">The use case record whose MCP block is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMcpUseCase(Record useCase, List<Finding> findings)
    {
        if (!useCase.Has(RecordFields.Mcp))
        {
            return;
        }

        var mcp = ObjectField(useCase, RecordFields.Mcp);
        if (mcp.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            return;
        }

        if (Flag(mcp, RecordFields.ReadOnly) && HasField(mcp, RecordFields.Confirmation))
        {
            findings.Add(new Finding("record-invalid", $"MCP tool '{useCase.Id}' is read-only and declares confirmation.", useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>Reads an object field of a record, or an undefined value when it holds no object.</summary>
    /// <param name="record">The record whose field is read.</param>
    /// <param name="name">The field name to read.</param>
    /// <returns>The object the field holds, or an undefined value.</returns>
    private static System.Text.Json.JsonElement ObjectField(Record record, string name) =>
        record.Raw.ValueKind == System.Text.Json.JsonValueKind.Object
        && record.Raw.TryGetProperty(name, out var value)
        && value.ValueKind == System.Text.Json.JsonValueKind.Object
            ? value
            : default;

    /// <summary>Reads one string member of an object.</summary>
    /// <param name="holder">The object that holds the member.</param>
    /// <param name="name">The member name to read.</param>
    /// <returns>The member string, or an empty string when it is missing or not a string.</returns>
    private static string TextField(System.Text.Json.JsonElement holder, string name) =>
        holder.ValueKind == System.Text.Json.JsonValueKind.Object
        && holder.TryGetProperty(name, out var value)
        && value.ValueKind == System.Text.Json.JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Whether an object holds a member of any value.</summary>
    /// <param name="holder">The object that holds the member.</param>
    /// <param name="name">The member name to test for.</param>
    /// <returns>True when the object holds the member; otherwise false.</returns>
    private static bool HasField(System.Text.Json.JsonElement holder, string name) =>
        holder.ValueKind == System.Text.Json.JsonValueKind.Object && holder.TryGetProperty(name, out _);

    /// <summary>Whether an object holds a boolean true member.</summary>
    /// <param name="holder">The object that holds the member.</param>
    /// <param name="name">The member name to read.</param>
    /// <returns>True when the member is the boolean true; otherwise false.</returns>
    private static bool Flag(System.Text.Json.JsonElement holder, string name) =>
        holder.ValueKind == System.Text.Json.JsonValueKind.Object
        && holder.TryGetProperty(name, out var value)
        && value.ValueKind == System.Text.Json.JsonValueKind.True;
}
