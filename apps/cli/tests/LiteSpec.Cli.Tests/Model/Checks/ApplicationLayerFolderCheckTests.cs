using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Application root closed set: only UseCases, Reactions, Jobs, Processes, Notifications, Settings, Startup, Telemetry, Security and Refusals sit directly under Application, and no aggregate or file sits beside them.</summary>
public sealed class ApplicationLayerFolderCheckTests
{
    /// <summary>The fixed Application homes with an empty use case, reaction and job each report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void FixedApplicationHomesWithDeclaredHomesReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: true);
        var application = ModuleFolder(temp.Path, "Spending", "Application");
        var useCase = Path.Combine(application, "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n}\n");
        var inputs = Path.Combine(useCase, "Inputs");
        Directory.CreateDirectory(inputs);
        File.WriteAllText(Path.Combine(inputs, "SubmitExpenseCommand.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommand(Guid ExpenseId);\n");
        var outputs = Path.Combine(useCase, "Outputs");
        Directory.CreateDirectory(outputs);
        File.WriteAllText(Path.Combine(outputs, "SubmitExpenseCommandResult.cs"), "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;\n\npublic sealed record SubmitExpenseCommandResult(Guid ExpenseId);\n");
        var reactions = Path.Combine(application, "Reactions", "OnExpenseSubmitted");
        Directory.CreateDirectory(reactions);
        File.WriteAllText(Path.Combine(reactions, "SendReceiptOnExpenseSubmittedEventHandler.cs"), "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\npublic sealed class SendReceiptOnExpenseSubmittedEventHandler\n{\n}\n");
        var jobs = Path.Combine(application, "Jobs", "CloseExpensePeriod");
        Directory.CreateDirectory(jobs);
        File.WriteAllText(Path.Combine(jobs, "CloseExpensePeriodJob.cs"), "namespace Library.Spending.Application.Jobs.CloseExpensePeriod;\n\npublic sealed class CloseExpensePeriodJob\n{\n}\n");
        File.WriteAllText(Path.Combine(jobs, "CloseExpensePeriodSchedule.cs"), "namespace Library.Spending.Application.Jobs.CloseExpensePeriod;\n\npublic sealed class CloseExpensePeriodSchedule\n{\n}\n");
        var settings = Path.Combine(application, "Settings");
        Directory.CreateDirectory(settings);
        File.WriteAllText(Path.Combine(settings, "SpendingOptions.cs"), "namespace Library.Spending.Application.Settings;\n\npublic sealed class SpendingOptions\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(application, "Startup"));
        Directory.CreateDirectory(Path.Combine(application, "Telemetry"));
        File.WriteAllText(Path.Combine(application, "Telemetry", "SpendingTelemetryWiring.generated.cs"), "namespace Library.Spending.Application.Telemetry;\n\npublic static class SpendingTelemetryWiring\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(application, "Security"));
        File.WriteAllText(Path.Combine(application, "Security", "SpendingPermissions.generated.cs"), "namespace Library.Spending.Application.Security;\n\npublic static class SpendingPermissions\n{\n}\n");
        Directory.CreateDirectory(Path.Combine(application, "Refusals"));
        File.WriteAllText(Path.Combine(application, "Refusals", "SpendingRefusalCodes.generated.cs"), "namespace Library.Spending.Application.Refusals;\n\npublic static class SpendingRefusalCodes\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>An aggregate folder directly under Application reports the UseCases home it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void AggregateFolderDirectlyUnderApplicationReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: false);
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Application", "Expenses"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits directly in Application/, which holds only UseCases/, Reactions/, Jobs/, Processes/, Notifications/, Settings/, Startup/, Telemetry/, Security/ and Refusals/;", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A file directly under Application reports the fixed homes even when no folder breaks the set.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void FileDirectlyUnderApplicationReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: false);
        var application = ModuleFolder(temp.Path, "Spending", "Application");
        Directory.CreateDirectory(application);
        File.WriteAllText(Path.Combine(application, "SpendingTotals.cs"), "namespace Library.Spending.Application;\n\npublic sealed class SpendingTotals\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits directly in Application/, which holds only UseCases/, Reactions/, Jobs/, Processes/, Notifications/, Settings/, Startup/, Telemetry/, Security/ and Refusals/.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>An aggregate folder of another module directly under Application reports the foreign aggregate.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ForeignAggregateFolderUnderApplicationReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: false);
        model.Records.Add(Rec("module", "module/library", "library", "", """{"summary": "The library product."}""", temp.Path));
        model.Records.Add(Rec("aggregate", "aggregate/library.book", "library", "aggregates/books", """{"summary": "A library book."}""", temp.Path));
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Application", "Books"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("names the aggregate 'books' of module 'library'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A Processes folder naming the declared process of the module reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes</proves>
    [Fact]
    public void ProcessFolderNamingDeclaredProcessReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: false, withProcess: true);
        var process = ModuleFolder(temp.Path, "Spending", "Application", "Processes", "CloseCompanyData");
        Directory.CreateDirectory(process);
        File.WriteAllText(Path.Combine(process, "CloseCompanyDataProcessOrchestrator.cs"), "namespace Library.Spending.Application.Processes.CloseCompanyData;\n\npublic sealed class CloseCompanyDataProcessOrchestrator\n{\n}\n");
        File.WriteAllText(Path.Combine(process, "CloseCompanyDataProcessState.cs"), "namespace Library.Spending.Application.Processes.CloseCompanyData;\n\npublic sealed class CloseCompanyDataProcessState\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A process file that names no process orchestrator or process state reports the Processes home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes</proves>
    [Fact]
    public void ProcessFileWithoutProcessSuffixReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: false, withProcess: true);
        var process = ModuleFolder(temp.Path, "Spending", "Application", "Processes", "CloseCompanyData");
        Directory.CreateDirectory(process);
        var file = Path.Combine(process, "CloseCompanyDataRunner.cs");
        File.WriteAllText(file, "namespace Library.Spending.Application.Processes.CloseCompanyData;\n\npublic sealed class CloseCompanyDataRunner\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("ProcessOrchestrator.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A reaction handler that names no event handler suffix reports the Reactions home.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void ReactionHandlerWithoutEventHandlerSuffixReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: true);
        var reactions = ModuleFolder(temp.Path, "Spending", "Application", "Reactions", "OnExpenseSubmitted");
        Directory.CreateDirectory(reactions);
        var file = Path.Combine(reactions, "SendReceiptOnExpenseSubmittedHandler.cs");
        File.WriteAllText(file, "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\npublic sealed class SendReceiptOnExpenseSubmittedHandler\n{\n}\n");

        var finding = Assert.Single(Run(model), found => found.Path == file);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("EventHandler.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A Processes folder naming no process the module drives reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes</proves>
    [Fact]
    public void UnknownProcessFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: false, withProcess: true);
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Application", "Processes", "Unknown"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("names no process of module 'Spending'", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A subfolder inside a process folder reports drift, since the process folder holds files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes</proves>
    [Fact]
    public void SubfolderInsideProcessFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path, withTrigger: false, withProcess: true);
        Directory.CreateDirectory(ModuleFolder(temp.Path, "Spending", "Application", "Processes", "CloseCompanyData", "Steps"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("which holds files only", finding.Message, StringComparison.Ordinal);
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

    /// <summary>A model with the single modules project and the declared spending module, expense aggregate and submit expense use case, with a declared reaction and job when asked.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="withTrigger">Whether the model declares the receipt reaction and the close job.</param>
    /// <param name="withProcess">Whether the model declares the close company data process.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root, bool withTrigger, bool withProcess = false)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));
        model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", """{"kind": "command"}""", root));

        if (withTrigger)
        {
            model.Records.Add(Rec("reaction", "reaction/spending.send-receipt", "spending", "", """{"triggeredBy": ["domain-event/expense.expense-submitted"]}""", root));
            model.Records.Add(Rec("job", "job/spending.close-expense-period", "spending", "", """{"cron": "0 0 * * *"}""", root));
        }

        if (withProcess)
        {
            model.Records.Add(Rec("process", "process/spending.close-company-data", "spending", "processes/close-company-data", """{"summary": "Spending erases company data when the company closes its account."}""", root));
        }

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
