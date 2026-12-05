using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Behavior;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves that hosted MCP entry points authenticate with tokens and protected resource metadata, and that only writing MCP tools declare confirmation.</summary>
/// <follows>litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth</follows>
/// <follows>litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes</follows>
public sealed class McpHostingCheckTests
{
    /// <summary>Hosted Streamable HTTP With Token And Protected Resource Metadata Passes.</summary>
    /// <proves>litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth</proves>
    [Fact]
    public void HostedStreamableHttpWithTokenAndProtectedResourceMetadataPasses()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            HostedEntryPoint(temp.Path, """["token"]""", """{"serverName": "Library MCP", "transport": "streamable-http", "protectedResourceMetadata": "/.well-known/oauth-protected-resource", "tools": ["use-case/library.list-books"]}"""));

        Assert.Empty(RunChecks(model));
    }

    /// <summary>Hosted Streamable HTTP With Session Cookie Reports Both Authentication Faults.</summary>
    /// <proves>litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth</proves>
    [Fact]
    public void HostedStreamableHttpWithSessionCookieReportsBothAuthenticationFaults()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            HostedEntryPoint(temp.Path, """["session"]""", """{"serverName": "Library MCP", "transport": "streamable-http", "tools": ["use-case/library.list-books"]}"""));

        var findings = RunChecks(model);

        Assert.Contains(findings, found => found.Code == "record-invalid" && found.Message.Contains("session authentication", StringComparison.Ordinal));
        Assert.Contains(findings, found => found.Code == "record-invalid" && found.Message.Contains("protected resource metadata", StringComparison.Ordinal));
    }

    /// <summary>Local Stdio Without Protected Resource Metadata Passes.</summary>
    /// <proves>litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth</proves>
    [Fact]
    public void LocalStdioWithoutProtectedResourceMetadataPasses()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            HostedEntryPoint(temp.Path, """["token"]""", """{"serverName": "Library MCP", "transport": "stdio", "tools": ["use-case/library.list-books"]}"""));

        Assert.Empty(RunChecks(model));
    }

    /// <summary>Session Authentication With Token Consent Passes.</summary>
    /// <proves>litespec/ext/ai-mcp#authenticate-hosted-mcp-with-scoped-oauth</proves>
    [Fact]
    public void SessionAuthenticationWithTokenConsentPasses()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            HostedEntryPoint(temp.Path, """["session", "token"]""", """{"serverName": "Library MCP", "transport": "streamable-http", "protectedResourceMetadata": "/.well-known/oauth-protected-resource", "tools": ["use-case/library.list-books"]}"""));

        Assert.Empty(RunChecks(model));
    }

    /// <summary>Writing Tool With Client Prompt Passes.</summary>
    /// <proves>litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes</proves>
    [Fact]
    public void WritingToolWithClientPromptPasses()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            McpUseCase(temp.Path, "use-case/library.reserve-book", """{"tool": "library.reserve-book", "readOnly": false, "contentTrust": "untrusted", "confirmation": "client-prompt"}"""));

        Assert.Empty(RunChecks(model));
    }

    /// <summary>Command Without Read Only With Product Review Passes.</summary>
    /// <proves>litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes</proves>
    [Fact]
    public void CommandWithoutReadOnlyWithProductReviewPasses()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            McpUseCase(temp.Path, "use-case/library.reserve-book", """{"tool": "library.reserve-book", "contentTrust": "trusted", "confirmation": "product-review"}"""));

        Assert.Empty(RunChecks(model));
    }

    /// <summary>Read Only Tool With Confirmation Reports.</summary>
    /// <proves>litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes</proves>
    [Fact]
    public void ReadOnlyToolWithConfirmationReports()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            McpUseCase(temp.Path, "use-case/library.list-books", """{"tool": "library.list-books", "readOnly": true, "confirmation": "client-prompt"}"""));

        var finding = Assert.Single(RunChecks(model), found => found.Code == "record-invalid" && found.Message.Contains("MCP tool", StringComparison.Ordinal));
        Assert.Equal("use-case/library.list-books", finding.Subject);
    }

    /// <summary>Read Only Tool Without Confirmation Passes.</summary>
    /// <proves>litespec/ext/ai-mcp#mark-untrusted-content-and-bound-mcp-writes</proves>
    [Fact]
    public void ReadOnlyToolWithoutConfirmationPasses()
    {
        using var temp = TestCli.Temp("checks");
        SelectAiMcp(temp.Path);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            McpUseCase(temp.Path, "use-case/library.list-books", """{"tool": "library.list-books", "readOnly": true}"""));

        Assert.Empty(RunChecks(model));
    }

    /// <summary>An MCP entry point record with the given authentication and MCP fields.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="authentication">The authentication array as JSON text.</param>
    /// <param name="mcp">The MCP block as JSON text.</param>
    /// <returns>The entry point record the reader yields.</returns>
    static LiteSpec.Cli.Model.Records.Record HostedEntryPoint(string root, string authentication, string mcp) =>
        TestModel.Record(
            "entry-point",
            "entry-point/library-mcp",
            Path.Combine(root, "mcp.yaml"),
            """{"kind": "mcp", "audience": ["actor/reader"], "authentication": """ + authentication + """, "mcp": """ + mcp + "}");

    /// <summary>A use case record with the given id and MCP tool fields.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="id">The record id.</param>
    /// <param name="mcp">The MCP block as JSON text.</param>
    /// <returns>The use case record the reader yields.</returns>
    static LiteSpec.Cli.Model.Records.Record McpUseCase(string root, string id, string mcp) =>
        TestModel.Record(
            "use-case",
            id,
            Path.Combine(root, "use-case.yaml"),
            """{"kind": "command", "audit": {"level": "none"}, "mcp": """ + mcp + "}");

    /// <summary>Runs only the extension field checks against the model.</summary>
    /// <param name="model">The model to check.</param>
    /// <returns>The findings the check raises.</returns>
    static List<Finding> RunChecks(ProjectModel model)
    {
        var findings = new List<Finding>();
        ExtensionFieldChecks.Run(model, findings);
        return findings;
    }

    /// <summary>Selects the MCP extension in the consumer declaration the config reads.</summary>
    /// <param name="root">The consumer root folder.</param>
    static void SelectAiMcp(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "selectedExtensions:\n  - id: ai-mcp\n    criterion: The product needs the ai-mcp extension.\n");
    }
}
