using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the Application Reactions and Jobs closed sets: every reaction handler lives in its On fact folder, and every job keeps its job file with its schedule.</summary>
public sealed class ReactionJobLayerFolderCheckTests
{
    /// <summary>A reaction in its On fact folder and a job with its schedule report nothing.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void ReactionAndJobInTheirHomesReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var reactions = ModuleFolder(temp.Path, "Spending", "Application", "Reactions", "OnExpenseSubmitted");
        Directory.CreateDirectory(reactions);
        File.WriteAllText(Path.Combine(reactions, "SendReceiptOnExpenseSubmittedEventHandler.cs"), "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\npublic sealed class SendReceiptOnExpenseSubmittedEventHandler\n{\n}\n");
        var jobs = ModuleFolder(temp.Path, "Spending", "Application", "Jobs", "CloseExpensePeriod");
        Directory.CreateDirectory(jobs);
        File.WriteAllText(Path.Combine(jobs, "CloseExpensePeriodJob.cs"), "namespace Library.Spending.Application.Jobs.CloseExpensePeriod;\n\npublic sealed class CloseExpensePeriodJob\n{\n}\n");
        File.WriteAllText(Path.Combine(jobs, "CloseExpensePeriodSchedule.cs"), "namespace Library.Spending.Application.Jobs.CloseExpensePeriod;\n\npublic sealed class CloseExpensePeriodSchedule\n{\n}\n");

        Assert.Empty(Run(model));
    }

    /// <summary>A reaction handler filed outside any On fact folder reports the Reactions home.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void ReactionHandlerOutsideOnFactFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var reactions = ModuleFolder(temp.Path, "Spending", "Application", "Reactions");
        Directory.CreateDirectory(reactions);
        File.WriteAllText(Path.Combine(reactions, "SendReceiptOnExpenseSubmittedEventHandler.cs"), "namespace Library.Spending.Application.Reactions;\n\npublic sealed class SendReceiptOnExpenseSubmittedEventHandler\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits directly in Reactions/, which holds only one 'On{Fact}/' folder per fact.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Subject);
    }

    /// <summary>A job folder missing its schedule reports the schedule file it belongs with.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void JobFolderMissingItsScheduleReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var jobs = ModuleFolder(temp.Path, "Spending", "Application", "Jobs", "CloseExpensePeriod");
        Directory.CreateDirectory(jobs);
        File.WriteAllText(Path.Combine(jobs, "CloseExpensePeriodJob.cs"), "namespace Library.Spending.Application.Jobs.CloseExpensePeriod;\n\npublic sealed class CloseExpensePeriodJob\n{\n}\n");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("holds no 'CloseExpensePeriodSchedule.cs' file for its job.", finding.Message, StringComparison.Ordinal);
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

    /// <summary>A model with the single modules project and the declared spending module, expense aggregate, submit expense use case, receipt reaction and close job.</summary>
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
        model.Records.Add(Rec("reaction", "reaction/spending.send-receipt", "spending", "", """{"triggeredBy": ["domain-event/expense.expense-submitted"]}""", root));
        model.Records.Add(Rec("job", "job/spending.close-expense-period", "spending", "", """{"cron": "0 0 * * *"}""", root));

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
