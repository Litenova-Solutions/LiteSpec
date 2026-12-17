using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Contracts closed set for use cases and facts: each public use case folder keeps its messages in Inputs and Outputs, each Events folder keeps its flat event files, no assembly attribute hides in a Contracts file, and no Contracts file sits at the project root.</summary>
public sealed class ContractLayerFolderCheckTests
{
    /// <summary>A public use case folder with its message in Inputs, its result in Outputs, and an Events folder with its flat event, reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void PublicUseCaseAndEventsFoldersWithPartsReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var useCase = ContractsFolder(temp.Path, "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        File.WriteAllText(Path.Combine(useCase, "Inputs", "SubmitExpenseCommand.cs"), "namespace Library.Spending.Contracts.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(useCase, "Outputs", "SubmitExpenseCommandResult.cs"), "namespace Library.Spending.Contracts.Expenses.SubmitExpense.Outputs;\n\npublic sealed record SubmitExpenseCommandResult(Guid ExpenseId);\n");
        var events = ContractsFolder(temp.Path, "Expenses", "Events");
        Directory.CreateDirectory(events);
        File.WriteAllText(Path.Combine(events, "ExpenseSubmittedModuleEvent.cs"), "namespace Library.Spending.Contracts.Expenses.Events;\n\npublic sealed record ExpenseSubmittedModuleEvent(Guid ExpenseId);\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A stray file beside the flat event files reports the Events home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void FlatPayloadBesideFactEventReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var events = ContractsFolder(temp.Path, "Expenses", "Events");
        Directory.CreateDirectory(events);
        File.WriteAllText(Path.Combine(events, "ExpenseSubmittedModuleEvent.cs"), "namespace Library.Spending.Contracts.Expenses.Events;\n\npublic sealed record ExpenseSubmittedModuleEvent(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(events, "SubmittedLine.cs"), "namespace Library.Spending.Contracts.Expenses.Events;\n\npublic sealed record SubmittedLine(string Description);\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in 'Expenses/Events/'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("'<Root><Fact>ModuleEvent.cs'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A legacy On fact folder reports the Events home that replaces it.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void LegacyOnFactFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var onFact = ContractsFolder(temp.Path, "Expenses", "OnExpenseSubmitted");
        Directory.CreateDirectory(onFact);
        File.WriteAllText(Path.Combine(onFact, "ExpenseSubmittedModuleEvent.cs"), "namespace Library.Spending.Contracts.Expenses.OnExpenseSubmitted;\n\npublic sealed record ExpenseSubmittedModuleEvent(Guid ExpenseId);\n");

        var finding = Assert.Single(Run(model), found => found.Message.Contains("retired 'On<Event>/'", StringComparison.Ordinal));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sit in 'Expenses/Events/'", finding.Message, StringComparison.Ordinal);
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
        Directory.CreateDirectory(Path.Combine(useCase, "Inputs"));
        Directory.CreateDirectory(Path.Combine(useCase, "Outputs"));
        File.WriteAllText(Path.Combine(useCase, "Inputs", "SubmitExpenseCommand.cs"), "using System.Runtime.CompilerServices;\n\n[assembly: InternalsVisibleTo(\"Library.Spending\")]\n\nnamespace Library.Spending.Contracts.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");
        File.WriteAllText(Path.Combine(useCase, "Outputs", "SubmitExpenseCommandResult.cs"), "namespace Library.Spending.Contracts.Expenses.SubmitExpense.Outputs;\n\npublic sealed record SubmitExpenseCommandResult(Guid ExpenseId);\n");
        var events = ContractsFolder(temp.Path, "Expenses", "Events");
        Directory.CreateDirectory(events);
        File.WriteAllText(Path.Combine(events, "ExpenseSubmittedModuleEvent.cs"), "namespace Library.Spending.Contracts.Expenses.Events;\n\npublic sealed record ExpenseSubmittedModuleEvent(Guid ExpenseId);\n");

        var finding = Assert.Single(Run(model), found => found.Message.Contains("carries an assembly attribute", StringComparison.Ordinal));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Null(finding.Subject);
    }

    /// <summary>A separate .Contracts project holding a declared read-model DTO and reader interface reports no placement drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void SeparateContractsProjectReadModelAndReaderInterfacePass()
    {
        using var temp = TestCli.Temp("placement");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": [\"apps/api/src/Modules/Library.Spending\", \"apps/api/src/Modules/Library.Spending.Contracts\"], \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", temp.Path));
        model.Records.Add(Rec("read-model", "read-model/spending.reimbursed-expense", "spending", "read-models/reimbursed-expense", """{"summary": "Reimbursed expenses."}""", temp.Path));

        var readModelDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Spending.Contracts", "ReimbursedExpenses");
        Directory.CreateDirectory(readModelDir);
        File.WriteAllText(
            Path.Combine(readModelDir, "ReimbursedExpense.generated.cs"),
            "namespace Library.Spending.Contracts.ReimbursedExpenses;\n\ninternal sealed partial record ReimbursedExpense(Guid ExpenseId);\n");
        File.WriteAllText(
            Path.Combine(readModelDir, "IReimbursedExpenseReader.generated.cs"),
            "namespace Library.Spending.Contracts.ReimbursedExpenses;\n\ninternal interface IReimbursedExpenseReader { }\n");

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
