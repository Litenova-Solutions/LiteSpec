using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Mcp use case folder closed set: only the use case tool with its optional inputs and outputs, and no flat sub-model beside the tool.</summary>
public sealed class McpLayerFolderCheckTests
{
    /// <summary>An Mcp use case folder with its tool, inputs and outputs reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpUseCaseFolderWithToolAndPartsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Mcp", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseMcpTool.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseMcpTool\n{\n}\n");
        var inputs = Path.Combine(useCase, "Inputs");
        Directory.CreateDirectory(inputs);
        File.WriteAllText(Path.Combine(inputs, "SubmitExpenseMcpToolInput.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseMcpToolInput(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(inputs, "SubmitExpenseMcpToolInputLine.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseMcpToolInputLine(string Description);\n");
        var outputs = Path.Combine(useCase, "Outputs");
        Directory.CreateDirectory(outputs);
        File.WriteAllText(Path.Combine(outputs, "SubmitExpenseMcpToolOutput.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense.Outputs;\n\npublic sealed record SubmitExpenseMcpToolOutput(Guid ExpenseId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A flat sub-model beside the Mcp tool reports the Inputs or Outputs home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void FlatSubModelBesideMcpToolReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Mcp", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseMcpTool.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseMcpTool\n{\n}\n");
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseMcpToolInputLine.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense;\n\npublic sealed record SubmitExpenseMcpToolInputLine(string Description);\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits flat in use case 'SubmitExpense'; its sub-type moves into 'Inputs/' or 'Outputs/' under its use case name.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A tool input that names no use case tool input reports the Inputs home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void MisnamedFileInMcpInputsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Mcp", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseMcpTool.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseMcpTool\n{\n}\n");
        var inputs = Path.Combine(useCase, "Inputs");
        Directory.CreateDirectory(inputs);
        var file = Path.Combine(inputs, "SubmitExpenseLine.cs");
        File.WriteAllText(file, "namespace Library.Spending.Mcp.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseLine(string Description);\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("holds only 'SubmitExpenseMcpToolInput*.cs'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A record nested in the Mcp tool reports the Inputs or Outputs home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void NestedRecordInMcpToolReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Mcp", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseMcpTool.cs"), "namespace Library.Spending.Mcp.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseMcpTool\n{\n    public sealed record NestedInput(string Description);\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is nested; its record moves into 'Inputs/' or 'Outputs/' under its use case name.", finding.Message, StringComparison.Ordinal);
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
