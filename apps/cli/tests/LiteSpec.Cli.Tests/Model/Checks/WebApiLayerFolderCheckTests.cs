using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the WebApi use case folder closed set: only the endpoint with its request and response, grouped in Requests and Responses, and no Mcp tool inside WebApi.</summary>
public sealed class WebApiLayerFolderCheckTests
{
    /// <summary>A WebApi use case folder with its endpoint and its request and response parts reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</proves>
    [Fact]
    public void WebApiUseCaseFolderWithEndpointAndPartsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "WebApi", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseEndpoint.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseEndpoint\n{\n}\n");
        var requests = Path.Combine(useCase, "Requests");
        Directory.CreateDirectory(requests);
        File.WriteAllText(Path.Combine(requests, "SubmitExpenseRequest.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense.Requests;\n\npublic sealed record SubmitExpenseRequest(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(requests, "SubmitExpenseRequestLine.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense.Requests;\n\npublic sealed record SubmitExpenseRequestLine(string Description);\n");
        var responses = Path.Combine(useCase, "Responses");
        Directory.CreateDirectory(responses);
        File.WriteAllText(Path.Combine(responses, "SubmitExpenseResponse.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense.Responses;\n\npublic sealed record SubmitExpenseResponse(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(responses, "SubmitExpenseResponseReceipt.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense.Responses;\n\npublic sealed record SubmitExpenseResponseReceipt(string ReceiptId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A request beside the endpoint reports the Requests home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</proves>
    [Fact]
    public void RequestBesideEndpointReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "WebApi", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseEndpoint.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseEndpoint\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Requests"));
        Directory.CreateDirectory(Path.Combine(useCase, "Responses"));
        var file = Path.Combine(useCase, "SubmitExpenseRequest.cs");
        File.WriteAllText(file, "namespace Library.Spending.WebApi.Expenses.SubmitExpense;\n\npublic sealed record SubmitExpenseRequest(Guid ExpenseId);\n");

        var finding = Assert.Single(Run(model), found => found.Path == file);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("belongs in 'Requests/' or 'Responses/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An Mcp tool filed in a WebApi use case folder reports the Mcp home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpToolInWebApiUseCaseFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "WebApi", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseEndpoint.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseEndpoint\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Requests"));
        Directory.CreateDirectory(Path.Combine(useCase, "Responses"));
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseMcpTool.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseMcpTool\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("holds an Mcp tool, which sits in Mcp/, not WebApi/.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A record nested in a WebApi endpoint reports the Requests home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders</proves>
    [Fact]
    public void NestedRecordInWebApiRequestReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "WebApi", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseEndpoint.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseEndpoint\n{\n    public sealed record NestedLine(string Description);\n}\n");
        var requests = Path.Combine(useCase, "Requests");
        Directory.CreateDirectory(requests);
        File.WriteAllText(Path.Combine(requests, "SubmitExpenseRequest.cs"), "namespace Library.Spending.WebApi.Expenses.SubmitExpense.Requests;\n\npublic sealed record SubmitExpenseRequest(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Responses"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is nested; its record moves into 'Requests/' or 'Responses/' under its use case name.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>Runs the closed folder check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>A model with the single modules project and the declared spending module, expense aggregate and submit expense use case.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));
        model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", """{"kind": "command"}""", root));

        return model;
    }

    /// <summary>One folder under the spending module of the single modules project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the spending module.</param>
    /// <returns>The full path to the folder.</returns>
    static string ModuleFolder(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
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
            File = Path.Combine(root, ".litespec", "spending.yaml"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}
