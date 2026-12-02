using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Contracts closed set for use cases and facts: each public use case folder keeps its messages with Inputs and Outputs, each On fact folder keeps its event with Models, no assembly attribute hides in a Contracts file, and no Contracts file sits at the project root.</summary>
public sealed class ContractLayerFolderCheckTests
{
    /// <summary>A public use case folder with its message, result, inputs and outputs, and an On fact folder with its event and models, reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void PublicUseCaseAndOnFactFoldersWithPartsReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ContractsFolder(temp.Path, "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommand.cs"), "namespace Library.Spending.Contracts.Expenses.SubmitExpense;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandResult.cs"), "namespace Library.Spending.Contracts.Expenses.SubmitExpense;\n\npublic sealed record SubmitExpenseCommandResult(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        var onFact = ContractsFolder(temp.Path, "Expenses", "OnExpenseSubmitted");
        Directory.CreateDirectory(onFact);
        File.WriteAllText(Path.Combine(onFact, "ExpenseSubmittedModuleEvent.cs"), "namespace Library.Spending.Contracts.Expenses.OnExpenseSubmitted;\n\npublic sealed record ExpenseSubmittedModuleEvent(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(onFact, "Models"));

        Assert.Empty(Run(model));
    }

    /// <summary>A flat payload beside the fact event reports the Models home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void FlatPayloadBesideFactEventReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var onFact = ContractsFolder(temp.Path, "Expenses", "OnExpenseSubmitted");
        Directory.CreateDirectory(onFact);
        File.WriteAllText(Path.Combine(onFact, "ExpenseSubmittedModuleEvent.cs"), "namespace Library.Spending.Contracts.Expenses.OnExpenseSubmitted;\n\npublic sealed record ExpenseSubmittedModuleEvent(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(onFact, "Models"));
        File.WriteAllText(Path.Combine(onFact, "SubmittedLine.cs"), "namespace Library.Spending.Contracts.Expenses.OnExpenseSubmitted;\n\npublic sealed record SubmittedLine(string Description);\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("holds a flat payload beside the fact event; it belongs in 'Expenses/OnExpenseSubmitted/Models/'.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An assembly attribute smuggled in a Contracts message file reports the project file it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void AssemblyAttributeInContractsMessageReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ContractsFolder(temp.Path, "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommand.cs"), "using System.Runtime.CompilerServices;\n\n[assembly: InternalsVisibleTo(\"Library.Spending\")]\n\nnamespace Library.Spending.Contracts.Expenses.SubmitExpense;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        var onFact = ContractsFolder(temp.Path, "Expenses", "OnExpenseSubmitted");
        Directory.CreateDirectory(onFact);
        File.WriteAllText(Path.Combine(onFact, "ExpenseSubmittedModuleEvent.cs"), "namespace Library.Spending.Contracts.Expenses.OnExpenseSubmitted;\n\npublic sealed record ExpenseSubmittedModuleEvent(Guid ExpenseId);\n");
        Directory.CreateDirectory(Path.Combine(onFact, "Models"));

        var finding = Assert.Single(Run(model), found => found.Message.Contains("carries an assembly attribute", StringComparison.Ordinal));
        Assert.Equal("code-placement-drift", finding.Code);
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

    /// <summary>A model with the modules root and the declared spending module, expense aggregate, public submit expense command and submitted fact.</summary>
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
        model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", """{"kind": "command", "via": ["module/finance"]}""", root));
        model.Records.Add(Rec("domain-event", "domain-event/expense.submitted", "spending", "aggregates/expenses", """{}""", root));
        model.Records.Add(Rec("module-event", "module-event/spending.expense-submitted", "spending", "aggregates/expenses/module-events/expense-submitted", """{"translates": "domain-event/expense.submitted"}""", root));

        return model;
    }

    /// <summary>One folder under the spending module Contracts folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the Contracts folder.</param>
    /// <returns>The full path to the folder.</returns>
    static string ContractsFolder(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules", "Spending", "Contracts" };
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
