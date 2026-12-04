using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the process step check: every step waits for steps the process holds in an order with no cycle, and every step and completion runs a command of a participant module that names the process module in via, at tier G.</summary>
public sealed class ProcessStepCheckTests
{
    /// <summary>A step after naming a missing step reports.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void StepAfterMissingStepReports()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending", "module/reporting"],
             "serves": ["goal/closure.company-erased"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
               {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["no-such-step"]}],
             "completesWith": {"runs": "use-case/reporting.erase-company-report-data"}}
            """);

        var finding = Assert.Single(Findings(model));
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Process 'process/closure.account-closure' runs step 'erase-reporting-data' after 'no-such-step', which is no step of the process.", finding.Message);
        Assert.Equal("process/closure.account-closure", finding.Subject);
    }

    /// <summary>Two steps waiting for each other report one cycle.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void StepCycleReports()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending", "module/reporting"],
             "serves": ["goal/closure.company-erased"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data", "after": ["erase-reporting-data"]},
               {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["erase-spending-data"]}],
             "completesWith": {"runs": "use-case/reporting.erase-company-report-data"}}
            """);

        var finding = Assert.Single(Findings(model));
        Assert.Equal("Process 'process/closure.account-closure' holds a step cycle: erase-reporting-data -> erase-spending-data -> erase-reporting-data.", finding.Message);
    }

    /// <summary>A step waiting for itself reports a cycle of one.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void StepAfterItselfReports()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending"],
             "serves": ["goal/closure.company-erased"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data", "after": ["erase-spending-data"]}],
             "completesWith": {"runs": "use-case/spending.erase-company-data"}}
            """);

        var finding = Assert.Single(Findings(model));
        Assert.Equal("Process 'process/closure.account-closure' holds a step cycle: erase-spending-data -> erase-spending-data.", finding.Message);
    }

    /// <summary>A step running a query reports.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void StepRunningQueryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "reporting", "[]"),
            Module(temp.Path, "closure", """["module/spending", "module/reporting"]""", "process"),
            Command(temp.Path, "spending", "erase-company-data", "command", "module/closure"),
            Command(temp.Path, "reporting", "read-company-rows", "query", null),
            Process(temp.Path,
                """
                {"participants": ["module/spending", "module/reporting"],
                 "serves": ["goal/closure.company-erased"],
                 "steps": [
                   {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
                   {"id": "read-reporting-data", "runs": "use-case/reporting.read-company-rows", "after": ["erase-spending-data"]}],
                 "completesWith": {"runs": "use-case/spending.erase-company-data"}}
                """));

        var finding = Assert.Single(Findings(model));
        Assert.Contains("which is a query", finding.Message, StringComparison.Ordinal);
        Assert.Equal("process/closure.account-closure", finding.Subject);
    }

    /// <summary>A step running a command of a module that is no participant reports.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void StepRunningNonParticipantCommandReports()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending"],
             "serves": ["goal/closure.company-erased"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
               {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["erase-spending-data"]}],
             "completesWith": {"runs": "use-case/spending.erase-company-data"}}
            """);

        var finding = Assert.Single(Findings(model));
        Assert.Contains("of module 'module/reporting', which is no participant of the process", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A run command whose via names no process module reports.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void RunCommandWithoutProcessViaReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "reporting", "[]"),
            Module(temp.Path, "closure", """["module/spending", "module/reporting"]""", "process"),
            Command(temp.Path, "spending", "erase-company-data", "command", null),
            Command(temp.Path, "reporting", "erase-company-report-data", "command", "module/closure"),
            Process(temp.Path,
                """
                {"participants": ["module/spending", "module/reporting"],
                 "serves": ["goal/closure.company-erased"],
                 "steps": [
                   {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
                   {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["erase-spending-data"]}],
                 "completesWith": {"runs": "use-case/reporting.erase-company-report-data"}}
                """));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("Process 'process/closure.account-closure' step 'erase-spending-data' runs 'use-case/spending.erase-company-data', whose 'via' names no 'module/closure'.", finding.Message);
    }

    /// <summary>A completion running a query reports.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void CompletesWithRunningQueryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "closure", """["module/spending"]""", "process"),
            Command(temp.Path, "spending", "erase-company-data", "command", "module/closure"),
            Command(temp.Path, "spending", "read-company-data", "query", null),
            Process(temp.Path,
                """
                {"participants": ["module/spending"],
                 "serves": ["goal/closure.company-erased"],
                 "steps": [
                   {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"}],
                 "completesWith": {"runs": "use-case/spending.read-company-data"}}
                """));

        var finding = Assert.Single(Findings(model));
        Assert.Equal("Process 'process/closure.account-closure' completes with 'use-case/spending.read-company-data', which is a query; a process step runs a command use case of a participant module.", finding.Message);
    }

    /// <summary>A process whose steps and completion run participant commands naming the process module passes.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void ValidProcessPasses()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending", "module/reporting"],
             "serves": ["goal/closure.company-erased"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
               {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["erase-spending-data"]}],
             "completesWith": {"runs": "use-case/reporting.erase-company-report-data"}}
            """);

        Assert.Empty(Findings(model));
    }

    /// <summary>A process naming a constraint in basedOn and no goal passes.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void ProcessWithBasedOnAndNoServesPasses()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending", "module/reporting"],
             "basedOn": ["constraint/tax-receipt-retention"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
               {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["erase-spending-data"]}],
             "completesWith": {"runs": "use-case/reporting.erase-company-report-data"}}
            """);

        Assert.Empty(ReasonFindings(model));
    }

    /// <summary>A process stating neither serves, solves nor basedOn reports.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void ProcessWithNoReasonReports()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending", "module/reporting"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
               {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["erase-spending-data"]}],
             "completesWith": {"runs": "use-case/reporting.erase-company-report-data"}}
            """);

        var finding = Assert.Single(ReasonFindings(model));
        Assert.Equal("record-invalid", finding.Code);
        Assert.Equal("Process 'process/closure.account-closure' states neither serves, solves nor basedOn.", finding.Message);
        Assert.Equal("process/closure.account-closure", finding.Subject);
    }

    /// <summary>A process stating serves and solves together reports.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void ProcessWithServesAndSolvesReports()
    {
        var model = ModelWith(
            """
            {"participants": ["module/spending", "module/reporting"],
             "serves": ["goal/closure.company-erased"],
             "solves": ["problem/closure.legal-duty"],
             "steps": [
               {"id": "erase-spending-data", "runs": "use-case/spending.erase-company-data"},
               {"id": "erase-reporting-data", "runs": "use-case/reporting.erase-company-report-data", "after": ["erase-spending-data"]}],
             "completesWith": {"runs": "use-case/reporting.erase-company-report-data"}}
            """);

        var finding = Assert.Single(ReasonFindings(model));
        Assert.Equal("record-invalid", finding.Code);
        Assert.Equal("Process 'process/closure.account-closure' states more than one of serves, solves and basedOn.", finding.Message);
        Assert.Equal("process/closure.account-closure", finding.Subject);
    }

    /// <summary>A model with the closure process module driving participant commands.</summary>
    /// <param name="process">The process record fields as JSON.</param>
    /// <returns>The hand-built project model.</returns>
    static ProjectModel ModelWith(string process)
    {
        var temp = TestCli.Temp("checks");
        return TestModel.Model(
            TestModel.Config(temp.Path),
            Module(temp.Path, "spending", "[]"),
            Module(temp.Path, "reporting", "[]"),
            Module(temp.Path, "closure", """["module/spending", "module/reporting"]""", "process"),
            Command(temp.Path, "spending", "erase-company-data", "command", "module/closure"),
            Command(temp.Path, "reporting", "erase-company-report-data", "command", "module/closure"),
            Process(temp.Path, process));
    }

    /// <summary>A module record of the name, with the dependencies and kind.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The module name.</param>
    /// <param name="dependsOn">The dependsOn value as JSON.</param>
    /// <param name="kind">The module kind, or null for no kind.</param>
    /// <returns>The module record.</returns>
    static Record Module(string root, string name, string dependsOn, string? kind = null) =>
        TestModel.Record(
            "module",
            $"module/{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", name, "module.yaml"),
            "{\"dependsOn\": " + dependsOn + (kind is null ? "" : ", \"kind\": \"" + kind + "\"") + "}");

    /// <summary>A command use case record in the module, with an optional via edge.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The use-case name.</param>
    /// <param name="kind">The use-case kind.</param>
    /// <param name="via">The via module, or null for none.</param>
    /// <returns>The use-case record.</returns>
    static Record Command(string root, string module, string name, string kind, string? via) =>
        TestModel.Record(
            "use-case",
            $"use-case/{module}.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", module, "use-cases", name, name + ".yaml"),
            "{\"kind\": \"" + kind + "\"" + (via is null ? "" : ", \"via\": [\"" + via + "\"]") + "}");

    /// <summary>The account-closure process record with the fields.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="process">The process record fields as JSON.</param>
    /// <returns>The process record.</returns>
    static Record Process(string root, string process) =>
        TestModel.Record(
            "process",
            "process/closure.account-closure",
            Path.Combine(root, ".litespec", "behavior", "modules", "closure", "processes", "account-closure", "account-closure.yaml"),
            process);

    /// <summary>The process-step findings of a model.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings whose code is process-step-invalid.</returns>
    static List<Finding> Findings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(found => found.Code == "process-step-invalid").ToList();

    /// <summary>The record-invalid findings of the process.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings whose code is record-invalid and whose subject is the process.</returns>
    static List<Finding> ReasonFindings(ProjectModel model) =>
        Checker.Check(model).Findings
            .Where(found => found.Code == "record-invalid" && found.Subject == "process/closure.account-closure")
            .ToList();
}
