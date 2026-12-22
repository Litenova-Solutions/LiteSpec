using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the converged use case subfolder closed sets: Inputs, Outputs and Definitions in Application use case folders, Requests and Responses in WebApi use case folders, Inputs and Outputs in Mcp use case folders, and drift for the removed Notifications, ExternalSystems and Models folders and the removed Model file suffix.</summary>
public sealed class UseCaseSubfolderCheckTests
{
    /// <summary>An Application use case folder with Inputs, Outputs and Definitions reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ApplicationUseCaseWithInputsOutputsAndDefinitionsPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "UseCases", "Loans", "BorrowCopy");
        WriteFile(Path.Combine(useCase, "BorrowCopyHandler.cs"), "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;\n\npublic sealed class BorrowCopyHandler\n{\n}\n");
        WriteFile(Path.Combine(useCase, "Inputs", "BorrowCopyCommand.cs"), "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed record BorrowCopyCommand(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Inputs", "BorrowCopyCommandLine.cs"), "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed record BorrowCopyCommandLine(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Outputs", "BorrowCopyCommandResult.cs"), "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Outputs;\n\npublic sealed record BorrowCopyCommandResult(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Outputs", "BorrowCopyCommandResultReceipt.cs"), "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Outputs;\n\npublic sealed record BorrowCopyCommandResultReceipt(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Definitions", "BorrowCopyCommandAuthorizationDefinition.cs"), "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;\n\npublic sealed class BorrowCopyCommandAuthorizationDefinition\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A WebApi use case folder with Requests and Responses reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</proves>
    [Fact]
    public void WebApiUseCaseWithRequestsAndResponsesPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "WebApi", "Loans", "BorrowCopy");
        WriteFile(Path.Combine(useCase, "BorrowCopyEndpoint.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy;\n\npublic sealed class BorrowCopyEndpoint\n{\n}\n");
        WriteFile(Path.Combine(useCase, "Requests", "BorrowCopyRequest.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy.Requests;\n\npublic sealed record BorrowCopyRequest(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Responses", "BorrowCopyResponse.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy.Responses;\n\npublic sealed record BorrowCopyResponse(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Requests", "BorrowCopyRequestLine.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy.Requests;\n\npublic sealed record BorrowCopyRequestLine(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Responses", "BorrowCopyResponseReceipt.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy.Responses;\n\npublic sealed record BorrowCopyResponseReceipt(Guid CopyId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>An Mcp use case folder with Inputs and Outputs reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpUseCaseWithInputsAndOutputsPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Mcp", "Loans", "BorrowCopy");
        WriteFile(Path.Combine(useCase, "BorrowCopyMcpTool.cs"), "namespace Library.Lending.Mcp.Loans.BorrowCopy;\n\npublic sealed class BorrowCopyMcpTool\n{\n}\n");
        WriteFile(Path.Combine(useCase, "Inputs", "BorrowCopyMcpToolInput.cs"), "namespace Library.Lending.Mcp.Loans.BorrowCopy.Inputs;\n\npublic sealed record BorrowCopyMcpToolInput(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Outputs", "BorrowCopyMcpToolOutput.cs"), "namespace Library.Lending.Mcp.Loans.BorrowCopy.Outputs;\n\npublic sealed record BorrowCopyMcpToolOutput(Guid CopyId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>An undeclared folder directly under Application reports the fixed homes it belongs in, while Notifications, Telemetry, Security and Refusals are allowed.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UndeclaredFolderUnderApplicationReportsDriftWhileNotificationsIsAllowed()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        Directory.CreateDirectory(ModuleDir(temp.Path, "Application", "Notifications"));
        Directory.CreateDirectory(ModuleDir(temp.Path, "Application", "Telemetry"));
        Directory.CreateDirectory(ModuleDir(temp.Path, "Application", "Security"));
        Directory.CreateDirectory(ModuleDir(temp.Path, "Application", "Refusals"));
        Assert.Empty(Run(model));

        Directory.CreateDirectory(ModuleDir(temp.Path, "Application", "Helpers"));

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only UseCases/, Reactions/, Jobs/, Processes/, Notifications/, Settings/, Startup/, Telemetry/, Security/ and Refusals/", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An ExternalSystems folder directly under Application reports the fixed homes it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExternalSystemsFolderUnderApplicationReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        Directory.CreateDirectory(ModuleDir(temp.Path, "Application", "ExternalSystems"));

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only UseCases/, Reactions/, Jobs/, Processes/, Notifications/, Settings/, Startup/, Telemetry/, Security/ and Refusals/", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A Models subfolder in an Application use case folder reports that only Inputs, Outputs and Definitions are allowed.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ModelsSubfolderInApplicationUseCaseReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "UseCases", "Loans", "BorrowCopy");
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        WriteFile(Path.Combine(useCase, "Models", "BorrowCopyLine.cs"), "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Models;\n\npublic sealed record BorrowCopyLine(Guid CopyId);\n");

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'Inputs/', 'Outputs/' and 'Definitions/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A Models subfolder in a WebApi use case folder reports that only Requests and Responses are allowed.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</proves>
    [Fact]
    public void ModelsSubfolderInWebApiUseCaseReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "WebApi", "Loans", "BorrowCopy");
        Directory.CreateDirectory(Path.Combine(useCase, "Requests"));
        Directory.CreateDirectory(Path.Combine(useCase, "Responses"));
        WriteFile(Path.Combine(useCase, "Models", "BorrowCopyModel.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy.Models;\n\npublic sealed record BorrowCopyModel(Guid CopyId);\n");

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'Requests/' and 'Responses/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A Models subfolder in an Mcp use case folder reports that only Inputs and Outputs are allowed.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void ModelsSubfolderInMcpUseCaseReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Mcp", "Loans", "BorrowCopy");
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        WriteFile(Path.Combine(useCase, "Models", "BorrowCopyCriteria.cs"), "namespace Library.Lending.Mcp.Loans.BorrowCopy.Models;\n\npublic sealed record BorrowCopyCriteria(Guid CopyId);\n");

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'Inputs/' and 'Outputs/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A RequestModel file in a WebApi use case folder reports that only the endpoint, the request, the response and the part folders are allowed.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</proves>
    [Fact]
    public void RequestModelFileInWebApiUseCaseReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "WebApi", "Loans", "BorrowCopy");
        WriteFile(Path.Combine(useCase, "BorrowCopyEndpoint.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy;\n\npublic sealed class BorrowCopyEndpoint\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Requests"));
        Directory.CreateDirectory(Path.Combine(useCase, "Responses"));
        WriteFile(Path.Combine(useCase, "BorrowCopyRequestModel.cs"), "namespace Library.Lending.WebApi.Loans.BorrowCopy;\n\npublic sealed record BorrowCopyRequestModel(Guid CopyId);\n");

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'BorrowCopyEndpoint.cs', 'BorrowCopyEndpointContract.generated.cs', 'Requests/' and 'Responses/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A use case Models namespace matches its expected segments.</summary>
    /// <proves>litespec/packs/dotnet/architecture#mirror-modules-aggregates-and-use-cases-in-one-namespace-tree</proves>
    [Fact]
    public void ModelsNamespaceMatchesExpectedSegments()
    {
        Assert.True(NamespacePlacement.NamespaceMatches(["Lending", "Application", "Loans", "BorrowCopy", "Models"], ["Lending", "Loans", "BorrowCopy"]));
    }

    /// <summary>A use case Definitions namespace matches its expected segments.</summary>
    /// <proves>litespec/packs/dotnet/architecture#mirror-modules-aggregates-and-use-cases-in-one-namespace-tree</proves>
    [Fact]
    public void DefinitionsNamespaceMatchesExpectedSegments()
    {
        Assert.True(NamespacePlacement.NamespaceMatches(["Lending", "Application", "Loans", "BorrowCopy", "Definitions"], ["Lending", "Loans", "BorrowCopy"]));
    }

    /// <summary>An Mcp namespace matches its expected segments.</summary>
    /// <proves>litespec/packs/dotnet/architecture#mirror-modules-aggregates-and-use-cases-in-one-namespace-tree</proves>
    [Fact]
    public void McpNamespaceMatchesExpectedSegments()
    {
        Assert.True(NamespacePlacement.NamespaceMatches(["Lending", "Mcp", "Loans", "BorrowCopy"], ["Lending", "Loans", "BorrowCopy"]));
    }

    /// <summary>Runs the closed folder check and keeps every finding.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>Every finding the check reports.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings;
    }

    /// <summary>A model with the modules root and the declared lending module, aggregate and use cases.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel FolderModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        AddLendingRecords(model, root);

        return model;
    }

    /// <summary>Adds the lending module, the loan aggregate, a command, and two public queries to the model.</summary>
    /// <param name="model">The project model receiving the records.</param>
    /// <param name="root">The fixture root folder the record files sit under.</param>
    static void AddLendingRecords(ProjectModel model, string root)
    {
        model.Records.Add(Rec("module", "module/lending", "lending", "", """{"summary": "Lending lends copies to readers."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/lending.loan", "lending", "aggregates/loans", """{"summary": "A lent copy."}""", root));
        model.Records.Add(Rec("use-case", "use-case/lending.borrow-copy", "lending", "aggregates/loans/use-cases/borrow-copy", """{"kind": "command"}""", root));
        model.Records.Add(Rec("use-case", "use-case/lending.read-loan", "lending", "aggregates/loans/use-cases/read-loan", """{"kind": "query", "via": ["module/finance"]}""", root));
        model.Records.Add(Rec("use-case", "use-case/lending.read-ledger", "lending", "use-cases/read-ledger", """{"kind": "query", "via": ["module/finance"]}""", root));
    }

    /// <summary>One record with its module and folder.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="module">The module name, or empty outside a module.</param>
    /// <param name="under">The folder segments under the module folder, or empty.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <returns>The record.</returns>
    static LiteSpec.Cli.Model.Records.Record Rec(string type, string id, string module, string under, string json, string root)
    {
        using var document = JsonDocument.Parse(json);
        var folder = module.Length == 0 ? "" : $".litespec/behavior/modules/{module}" + (under.Length == 0 ? "" : "/" + under);

        return new LiteSpec.Cli.Model.Records.Record
        {
            Type = type,
            Id = id,
            Folder = folder,
            Module = module.Length == 0 ? null : module,
            Title = id,
            File = Path.Combine(root, ".litespec", "lending.yaml"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    /// <summary>One folder under the lending module project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the module folder.</param>
    /// <returns>The full path to the folder.</returns>
    static string ModuleDir(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules", "Lending" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>Writes one C# file, creating its folder first.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="text">The file text.</param>
    static void WriteFile(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
