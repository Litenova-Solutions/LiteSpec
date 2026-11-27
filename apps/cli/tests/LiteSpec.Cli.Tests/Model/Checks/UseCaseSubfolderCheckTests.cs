using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the use case subfolders: optional Models and Definitions folders in Application use case folders, an optional Models folder in Contracts, WebApi and Mcp use case folders, files only inside them, and namespaces ending in Models and Definitions.</summary>
public sealed class UseCaseSubfolderCheckTests
{
    /// <summary>An Application use case folder with Models and Definitions reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ApplicationUseCaseFolderWithModelsAndDefinitionsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "Loans", "BorrowCopy");
        WriteFile(Path.Combine(useCase, "BorrowCopyCommand.cs"), "namespace Library.Lending.Application.Loans.BorrowCopy;\n\npublic sealed record BorrowCopyCommand(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Models", "BorrowCopyLine.cs"), "namespace Library.Lending.Application.Loans.BorrowCopy.Models;\n\npublic sealed record BorrowCopyLine(Guid CopyId);\n");
        WriteFile(Path.Combine(useCase, "Definitions", "BorrowCopyCommandAuthorizationDefinition.cs"), "namespace Library.Lending.Application.Loans.BorrowCopy.Definitions;\n\npublic sealed class BorrowCopyCommandAuthorizationDefinition\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>An Application use case folder with an unknown subfolder reports that only Models and Definitions are allowed.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ApplicationUseCaseFolderWithUnknownSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "Loans", "BorrowCopy");
        Directory.CreateDirectory(Path.Combine(useCase, "Widgets"));

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'Models/' and 'Definitions/'", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>A nested folder under an Application Models subfolder reports that it holds files only.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ApplicationModelsSubfolderWithNestedFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "Loans", "BorrowCopy");
        Directory.CreateDirectory(Path.Combine(useCase, "Models", "Nested"));

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds files only", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>A Contracts use case folder with Models reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void ContractsUseCaseFolderWithModelsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Contracts", "Loans", "ReadLoan");
        WriteFile(Path.Combine(useCase, "ReadLoanQuery.cs"), "namespace Library.Lending.Contracts.Loans.ReadLoan;\n\npublic sealed record ReadLoanQuery(Guid LoanId);\n");
        WriteFile(Path.Combine(useCase, "Models", "ReadLoanItem.cs"), "namespace Library.Lending.Contracts.Loans.ReadLoan.Models;\n\npublic sealed record ReadLoanItem(Guid CopyId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A Contracts use case folder with an unknown subfolder reports that only Models is allowed.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void ContractsUseCaseFolderWithUnknownSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Contracts", "Loans", "ReadLoan");
        WriteFile(Path.Combine(useCase, "ReadLoanQuery.cs"), "namespace Library.Lending.Contracts.Loans.ReadLoan;\n\npublic sealed record ReadLoanQuery(Guid LoanId);\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Widgets"));

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'Models/'", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>A WebApi use case folder with Models reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-models-folders</proves>
    [Fact]
    public void WebApiUseCaseFolderWithModelsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "WebApi", "Loans", "ReadLoan");
        WriteFile(Path.Combine(useCase, "ReadLoanEndpoint.cs"), "namespace Library.Lending.WebApi.Loans.ReadLoan;\n\npublic sealed class ReadLoanEndpoint\n{\n}\n");
        WriteFile(Path.Combine(useCase, "Models", "ReadLoanModel.cs"), "namespace Library.Lending.WebApi.Loans.ReadLoan.Models;\n\npublic sealed record ReadLoanModel(Guid LoanId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A WebApi use case folder with an unknown subfolder reports that only Models is allowed.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-models-folders</proves>
    [Fact]
    public void WebApiUseCaseFolderWithUnknownSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "WebApi", "Loans", "ReadLoan");
        WriteFile(Path.Combine(useCase, "ReadLoanEndpoint.cs"), "namespace Library.Lending.WebApi.Loans.ReadLoan;\n\npublic sealed class ReadLoanEndpoint\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Widgets"));

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'Models/'", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>An Mcp use case folder with Models reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-beside-webapi</proves>
    [Fact]
    public void McpUseCaseFolderWithModelsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Mcp", "Loans", "BorrowCopy");
        WriteFile(Path.Combine(useCase, "BorrowCopyTool.cs"), "namespace Library.Lending.Mcp.Loans.BorrowCopy;\n\npublic sealed class BorrowCopyTool\n{\n}\n");
        WriteFile(Path.Combine(useCase, "Models", "BorrowCopyCriteria.cs"), "namespace Library.Lending.Mcp.Loans.BorrowCopy.Models;\n\npublic sealed record BorrowCopyCriteria(Guid CopyId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>An Mcp use case folder with an unknown subfolder reports that only Models is allowed.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-beside-webapi</proves>
    [Fact]
    public void McpUseCaseFolderWithUnknownSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Mcp", "Loans", "BorrowCopy");
        WriteFile(Path.Combine(useCase, "BorrowCopyTool.cs"), "namespace Library.Lending.Mcp.Loans.BorrowCopy;\n\npublic sealed class BorrowCopyTool\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Widgets"));

        var finding = Assert.Single(Run(model), found => found.Code == "code-placement-drift");
        Assert.Contains("which holds only 'Models/'", finding.Message);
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

    /// <summary>A use case folder with twenty files and no grouping folder reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void UseCaseFolderWithTwentyFilesAndNoGroupingReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "Loans", "BorrowCopy");

        for (var index = 1; index <= 20; index++)
        {
            WriteFile(Path.Combine(useCase, $"BorrowCopyPart{index:00}.cs"), "namespace Library.Lending.Application.Loans.BorrowCopy;\n\npublic sealed record BorrowCopyPart(Guid CopyId);\n");
        }

        Assert.Empty(Run(model));
    }

    /// <summary>A use case folder with twenty one files and no grouping folder reports ungrouped.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void UseCaseFolderWithTwentyOneFilesAndNoGroupingReportsUngrouped()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "Loans", "BorrowCopy");

        for (var index = 1; index <= 21; index++)
        {
            WriteFile(Path.Combine(useCase, $"BorrowCopyPart{index:00}.cs"), "namespace Library.Lending.Application.Loans.BorrowCopy;\n\npublic sealed record BorrowCopyPart(Guid CopyId);\n");
        }

        var finding = Assert.Single(Run(model), found => found.Code == "folder-ungrouped");
        Assert.Contains("holds 21 files", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>A use case folder with twenty one files and a Models grouping folder reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void UseCaseFolderWithTwentyOneFilesAndModelsGroupingReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = FolderModel(temp.Path);
        var useCase = ModuleDir(temp.Path, "Application", "Loans", "BorrowCopy");

        for (var index = 1; index <= 21; index++)
        {
            WriteFile(Path.Combine(useCase, $"BorrowCopyPart{index:00}.cs"), "namespace Library.Lending.Application.Loans.BorrowCopy;\n\npublic sealed record BorrowCopyPart(Guid CopyId);\n");
        }

        WriteFile(Path.Combine(useCase, "Models", "BorrowCopyLine.cs"), "namespace Library.Lending.Application.Loans.BorrowCopy.Models;\n\npublic sealed record BorrowCopyLine(Guid CopyId);\n");

        Assert.Empty(Run(model));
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
