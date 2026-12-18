using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Application use case folder closed set: only the pure use case files with Inputs, Outputs and Definitions, no invented helper, no flat sub-type and no nested record.</summary>
public sealed class UseCaseLayerFolderCheckTests
{
    /// <summary>A use case folder with its actor, inputs, outputs and definitions reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void UseCaseFolderWithInputsOutputsAndDefinitionsReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n}\n");
        var inputs = Path.Combine(useCase, "Inputs");
        Directory.CreateDirectory(inputs);
        File.WriteAllText(Path.Combine(inputs, "SubmitExpenseCommand.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(inputs, "SubmitExpenseCommandLine.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommandLine(string Description);\n");
        var outputs = Path.Combine(useCase, "Outputs");
        Directory.CreateDirectory(outputs);
        File.WriteAllText(Path.Combine(outputs, "SubmitExpenseCommandResult.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;\n\npublic sealed record SubmitExpenseCommandResult(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Definitions"));

        Assert.Empty(Run(model));
    }

    /// <summary>A message beside the actor reports the Inputs home it belongs in.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void MessageBesideActorReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        var file = Path.Combine(useCase, "SubmitExpenseCommand.cs");
        File.WriteAllText(file, "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");

        var finding = Assert.Single(Run(model), found => found.Path == file);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("belongs in 'Inputs/'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An invented helper beside the handler reports the Inputs or Outputs home it belongs in.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void InventedHelperBesideHandlerReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseEnrichment.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseEnrichment\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is an invented helper; its type moves into 'Inputs/' or 'Outputs/' under its use case name.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A record nested in the use case handler reports the part folder it belongs in.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void NestedRecordInUseCaseMessageReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n    public sealed record NestedLine(string Description);\n}\n");
        var inputs = Path.Combine(useCase, "Inputs");
        Directory.CreateDirectory(inputs);
        File.WriteAllText(Path.Combine(inputs, "SubmitExpenseCommand.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("is nested; its record moves into 'Inputs/' or 'Outputs/' under its use case name.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A concept subfolder while the part holds ten files reports, since grouping opens past ten files.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ConceptSubfolderAtTenFilesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n}\n");
        var inputs = Path.Combine(useCase, "Inputs");
        Directory.CreateDirectory(inputs);

        for (var index = 0; index < 10; index++)
        {
            File.WriteAllText(Path.Combine(inputs, $"SubmitExpenseCommandLine{index}.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommandLine(int Index);\n");
        }

        Directory.CreateDirectory(Path.Combine(inputs, "Lines"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));

        var finding = Assert.Single(Run(model), found => found.Message.Contains("until it groups past 10 files into concept subfolders", StringComparison.Ordinal));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Null(finding.Subject);
    }

    /// <summary>A single use case folder holding its own context and context loader files beside its handler reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void UseCaseFolderWithContextAndContextLoaderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ModuleFolder(temp.Path, "Spending", "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n}\n");
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseContext.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseContext\n{\n}\n");
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseContextLoader.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseContextLoader\n{\n}\n");

        Assert.Empty(Run(model));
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
