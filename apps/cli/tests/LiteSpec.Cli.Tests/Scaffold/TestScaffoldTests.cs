using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Tests.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves <c>litespec scaffold</c> writes the canonical test files of a use case, reaction, job, or process.</summary>
public sealed class TestScaffoldTests
{
    /// <summary>Scaffold writes the use-case scenario and HTTP test files with scenario facts, and a second run skips them.</summary>
    [Fact]
    public void ScaffoldWritesUseCaseScenarioAndHttpTests()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        CreateTestProject(temp.Path, "Library.AcceptanceTests");
        AddBorrowCopyScenarios(temp.Path);

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("12 files written, 0 files skipped.", result.Stdout);

        var scenarioFile = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        var httpFile = Path.Combine(temp.Path, "apps", "api", "tests", "Library.AcceptanceTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyHttpTests.cs");
        Assert.True(File.Exists(scenarioFile), $"scaffolded file {scenarioFile}");
        Assert.True(File.Exists(httpFile), $"scaffolded file {httpFile}");

        var scenario = File.ReadAllText(scenarioFile);
        Assert.Contains("using AwesomeAssertions;", scenario);
        Assert.Contains("using Xunit;", scenario);
        Assert.Contains("namespace Library.IntegrationTests.Lending.Loans.BorrowCopy;", scenario);
        Assert.Contains("public sealed class BorrowCopyScenarioTests", scenario);
        Assert.Contains("/// <summary>Proves <c>scenario/borrow-copy.borrowing-succeeds</c>.</summary>", scenario);
        Assert.Contains("/// <proves>scenario/borrow-copy.borrowing-succeeds</proves>", scenario);
        Assert.Contains("/// <proves>scenario/borrow-copy.missing-copy-refused</proves>", scenario);
        Assert.Contains("public async Task BorrowingSucceeds()", scenario);
        Assert.Contains("public async Task MissingCopyRefused()", scenario);
        Assert.Contains("ScenarioRunner", scenario);
        Assert.Contains("LibraryScenario", scenario);
        Assert.Contains("outcome.Should().NotBeNull();", scenario);
        Assert.DoesNotContain("TODO", scenario);
        Assert.DoesNotContain("NotImplementedException", scenario);
        AssertPhaseOrder(scenario);
        Assert.DoesNotContain('\r', scenario);
        AssertParses(scenarioFile);

        var http = File.ReadAllText(httpFile);
        Assert.Contains("using AwesomeAssertions;", http);
        Assert.Contains("namespace Library.AcceptanceTests.Lending.Loans.BorrowCopy;", http);
        Assert.Contains("public sealed class BorrowCopyHttpTests", http);
        Assert.Contains("/// <proves>scenario/borrow-copy.borrowing-succeeds</proves>", http);
        Assert.Contains("/// <proves>scenario/borrow-copy.missing-copy-refused</proves>", http);
        Assert.Contains("public async Task BorrowingSucceeds()", http);
        Assert.Contains("public async Task MissingCopyRefused()", http);
        Assert.Contains("ScenarioRunner", http);
        Assert.Contains("await ScenarioRunner.RunAsync", http);
        Assert.Contains("LibraryScenario", http);
        Assert.Contains("// Arrange", http);
        Assert.Contains("// Act", http);
        Assert.Contains("// Assert", http);
        Assert.Contains("outcome.Should().NotBeNull();", http);
        Assert.Contains("outcome.StatusCode.Should().Be(HttpStatusCode.OK);", http);
        Assert.DoesNotContain("new HttpClient()", http);
        Assert.DoesNotContain("HttpClient", http);
        AssertPhaseOrder(http);
        AssertParses(httpFile);

        File.AppendAllText(scenarioFile, "//reader note\n");

        var second = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, second.Status);
        Assert.Contains("Skipped (exists)", second.Stdout);
        Assert.Contains("0 files written, 12 files skipped.", second.Stdout);
        Assert.Contains("//reader note", File.ReadAllText(scenarioFile));
    }

    /// <summary>Passing --no-tests writes the production files and no test files.</summary>
    [Fact]
    public void ScaffoldWithNoTestsWritesNoTestFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        CreateTestProject(temp.Path, "Library.AcceptanceTests");
        AddBorrowCopyScenarios(temp.Path);

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path, "--no-tests");

        Assert.Equal(0, result.Status);
        Assert.Contains("10 files written, 0 files skipped.", result.Stdout);
        Assert.False(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs")),
            "no scenario test file");
        Assert.False(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "tests", "Library.AcceptanceTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyHttpTests.cs")),
            "no HTTP test file");
    }

    /// <summary>Without integration and acceptance test projects, scaffold writes the use-case test files under the canonical test project folders.</summary>
    [Fact]
    public void ScaffoldWithoutTestProjectsWritesUseCaseTestsUnderCanonicalTestRoots()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        AddBorrowCopyScenarios(temp.Path);

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("12 files written, 0 files skipped.", result.Stdout);

        var scenarioFile = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        var httpFile = Path.Combine(temp.Path, "apps", "api", "tests", "Library.AcceptanceTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyHttpTests.cs");
        Assert.True(File.Exists(scenarioFile), $"scaffolded file {scenarioFile}");
        Assert.True(File.Exists(httpFile), $"scaffolded file {httpFile}");
        Assert.Contains("namespace Library.IntegrationTests.Lending.Loans.BorrowCopy;", File.ReadAllText(scenarioFile));
        Assert.Contains("namespace Library.AcceptanceTests.Lending.Loans.BorrowCopy;", File.ReadAllText(httpFile));
        Assert.Contains("await ScenarioRunner.RunAsync", File.ReadAllText(httpFile));
        Assert.DoesNotContain("new HttpClient()", File.ReadAllText(httpFile));
        AssertParses(scenarioFile);
        AssertParses(httpFile);
    }

    /// <summary>Passing --no-tests without test projects writes the production files and no test files.</summary>
    [Fact]
    public void ScaffoldWithNoTestsAndNoTestProjectsWritesNoTestFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path, "--no-tests");

        Assert.Equal(0, result.Status);
        Assert.Contains("10 files written, 0 files skipped.", result.Stdout);
        Assert.False(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs")),
            "no scenario test file");
        Assert.False(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "tests", "Library.AcceptanceTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyHttpTests.cs")),
            "no HTTP test file");
    }

    /// <summary>A use case with no declared scenarios gets one starter fact in each test file.</summary>
    [Fact]
    public void ScaffoldWritesStarterFactsWhenNoScenariosDeclared()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        CreateTestProject(temp.Path, "Library.AcceptanceTests");

        var result = Run("use-case/lending.borrow-copy", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var scenarioFile = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        var httpFile = Path.Combine(temp.Path, "apps", "api", "tests", "Library.AcceptanceTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyHttpTests.cs");
        Assert.True(File.Exists(scenarioFile), $"scaffolded file {scenarioFile}");
        Assert.True(File.Exists(httpFile), $"scaffolded file {httpFile}");

        var scenario = File.ReadAllText(scenarioFile);
        Assert.Contains("public async Task SucceedsWithValidInput()", scenario);
        Assert.Contains("outcome.Should().NotBeNull();", scenario);
        Assert.DoesNotContain("<proves>use-case/", scenario);
        Assert.DoesNotContain("TODO", scenario);
        Assert.DoesNotContain("NotImplementedException", scenario);
        AssertPhaseOrder(scenario);
        AssertParses(scenarioFile);

        var http = File.ReadAllText(httpFile);
        Assert.Contains("public async Task SucceedsWithValidInput()", http);
        Assert.Contains("using AwesomeAssertions;", http);
        Assert.Contains("await ScenarioRunner.RunAsync", http);
        Assert.Contains("outcome.Should().NotBeNull();", http);
        Assert.Contains("outcome.StatusCode.Should().Be(HttpStatusCode.OK);", http);
        Assert.DoesNotContain("new HttpClient()", http);
        Assert.DoesNotContain("HttpClient", http);
        Assert.DoesNotContain("<proves>use-case/", http);
        AssertPhaseOrder(http);
        AssertParses(httpFile);
    }

    /// <summary>Scaffold writes the process test file beside the orchestrator files.</summary>
    [Fact]
    public void ScaffoldWritesProcessTests()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        WriteProcess(temp.Path, "loan-follow-up", LoanFollowUp);

        var result = Run("process/lending.loan-follow-up", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("3 files written, 0 files skipped.", result.Stdout);

        var file = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Processes", "LoanFollowUp", "LoanFollowUpProcessTests.cs");
        Assert.True(File.Exists(file), $"scaffolded file {file}");

        var text = File.ReadAllText(file);
        Assert.Contains("using AwesomeAssertions;", text);
        Assert.Contains("namespace Library.IntegrationTests.Lending.Processes.LoanFollowUp;", text);
        Assert.Contains("public sealed class LoanFollowUpProcessTests", text);
        Assert.Contains("/// <proves>scenario/loan-follow-up.borrowing-runs-the-process</proves>", text);
        Assert.Contains("public async Task BorrowingRunsTheProcess()", text);
        Assert.Contains("ScenarioRunner", text);
        AssertPhaseOrder(text);
        AssertParses(file);
    }

    /// <summary>Passing --no-tests with a process writes no process test file.</summary>
    [Fact]
    public void ScaffoldProcessWithNoTestsWritesNoProcessTest()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        WriteProcess(temp.Path, "loan-follow-up", LoanFollowUp);

        var result = Run("process/lending.loan-follow-up", "--root", temp.Path, "--no-tests");

        Assert.Equal(0, result.Status);
        Assert.Contains("2 files written, 0 files skipped.", result.Stdout);
        Assert.False(
            File.Exists(Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Processes", "LoanFollowUp", "LoanFollowUpProcessTests.cs")),
            "no process test file");
    }

    /// <summary>Scaffold writes the reaction production handler beside its test file under the Reactions fact folder.</summary>
    [Fact]
    public void ScaffoldWritesReactionTests()
    {
        using var temp = ModelFixture.Prepare("small");
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        WriteReaction(temp.Path, "schedule-payout", SchedulePayout);

        var result = Run("reaction/lending.schedule-payout", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("2 files written, 0 files skipped.", result.Stdout);

        var production = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed", "SchedulePayoutOnLoanBorrowedEventHandler.cs");
        Assert.True(File.Exists(production), $"scaffolded file {production}");
        Assert.Contains("internal sealed class SchedulePayoutOnLoanBorrowedEventHandler : IEventHandler<LoanLoanBorrowedDomainEvent>", File.ReadAllText(production));
        Assert.Contains("/// <implements>reaction/lending.schedule-payout</implements>", File.ReadAllText(production));

        var file = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Reactions", "OnLoanBorrowed", "SchedulePayoutOnLoanBorrowedReactionTests.cs");
        Assert.True(File.Exists(file), $"scaffolded file {file}");

        var text = File.ReadAllText(file);
        Assert.Contains("using AwesomeAssertions;", text);
        Assert.Contains("namespace Library.IntegrationTests.Lending.Reactions.OnLoanBorrowed;", text);
        Assert.Contains("public sealed class SchedulePayoutOnLoanBorrowedReactionTests", text);
        Assert.Contains("/// <proves>scenario/schedule-payout.payout-scheduled</proves>", text);
        Assert.Contains("public async Task PayoutScheduled()", text);
        Assert.Contains("ScenarioRunner", text);
        AssertPhaseOrder(text);
        AssertParses(file);
    }

    /// <summary>Without an integration test project, scaffold writes the reaction test under the first test root.</summary>
    [Fact]
    public void ScaffoldWritesReactionTestsUnderFirstTestRootWhenProjectMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteReaction(temp.Path, "schedule-payout", SchedulePayout);

        var result = Run("reaction/lending.schedule-payout", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var file = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Reactions", "OnLoanBorrowed", "SchedulePayoutOnLoanBorrowedReactionTests.cs");
        Assert.True(File.Exists(file), $"scaffolded file {file}");
        Assert.Contains("namespace Library.IntegrationTests.Lending.Reactions.OnLoanBorrowed;", File.ReadAllText(file));
        AssertParses(file);
    }

    /// <summary>A reaction name already ending in its fact does not repeat the fact in the class name.</summary>
    [Fact]
    public void ScaffoldReactionNameEndingInFactDoesNotDoubleFact()
    {
        using var temp = ModelFixture.Prepare("small");
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        WriteReaction(temp.Path, "schedule-payout-on-loan-borrowed", SchedulePayoutOnLoanBorrowed);

        var result = Run("reaction/lending.schedule-payout-on-loan-borrowed", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var file = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Reactions", "OnLoanBorrowed", "SchedulePayoutOnLoanBorrowedReactionTests.cs");
        Assert.True(File.Exists(file), $"scaffolded file {file}");
        Assert.DoesNotContain("OnLoanBorrowedOnLoanBorrowed", File.ReadAllText(file));
        AssertParses(file);
    }

    /// <summary>Scaffold writes the job production files beside its test file under the Jobs job folder.</summary>
    [Fact]
    public void ScaffoldWritesJobTests()
    {
        using var temp = ModelFixture.Prepare("small");
        CreateTestProject(temp.Path, "Library.IntegrationTests");
        WriteJob(temp.Path, "expire-loans", ExpireLoans);

        var result = Run("job/lending.expire-loans", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("4 files written, 0 files skipped.", result.Stdout);

        var jobFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Jobs", "ExpireLoans");
        var job = Path.Combine(jobFolder, "ExpireLoansJob.cs");
        var schedule = Path.Combine(jobFolder, "ExpireLoansSchedule.cs");
        var selection = Path.Combine(jobFolder, "ExpireLoansSelection.cs");
        Assert.True(File.Exists(job), $"scaffolded file {job}");
        Assert.True(File.Exists(schedule), $"scaffolded file {schedule}");
        Assert.True(File.Exists(selection), $"scaffolded file {selection}");
        Assert.Contains("internal sealed class ExpireLoansJob", File.ReadAllText(job));
        Assert.Contains("internal sealed class ExpireLoansSchedule", File.ReadAllText(schedule));
        Assert.Contains("internal interface IExpireLoansSelection", File.ReadAllText(selection));
        Assert.Contains("/// <implements>job/lending.expire-loans</implements>", File.ReadAllText(job));
        Assert.Contains("/// <implements>job/lending.expire-loans#schedule</implements>", File.ReadAllText(schedule));
        Assert.Contains("/// <implements>job/lending.expire-loans#selection</implements>", File.ReadAllText(selection));

        var file = Path.Combine(temp.Path, "apps", "api", "tests", "Library.IntegrationTests", "Lending", "Jobs", "ExpireLoans", "ExpireLoansJobTests.cs");
        Assert.True(File.Exists(file), $"scaffolded file {file}");

        var text = File.ReadAllText(file);
        Assert.Contains("using AwesomeAssertions;", text);
        Assert.Contains("namespace Library.IntegrationTests.Lending.Jobs.ExpireLoans;", text);
        Assert.Contains("public sealed class ExpireLoansJobTests", text);
        Assert.Contains("/// <proves>scenario/expire-loans.loans-expired</proves>", text);
        Assert.Contains("public async Task LoansExpired()", text);
        Assert.Contains("ScenarioRunner", text);
        AssertPhaseOrder(text);
        AssertParses(file);
    }

    /// <summary>Unknown reaction and job ids are scaffold errors.</summary>
    [Fact]
    public void ScaffoldUnknownReactionAndJobReportNotFound()
    {
        using var temp = ModelFixture.Prepare("small");

        var reaction = Run("reaction/lending.no-such-reaction", "--root", temp.Path);
        Assert.Equal(1, reaction.Status);
        Assert.Contains("not found", reaction.Stderr);

        var job = Run("job/lending.no-such-job", "--root", temp.Path);
        Assert.Equal(1, job.Status);
        Assert.Contains("not found", job.Stderr);
    }

    /// <summary>Creates one empty test project folder under the fixture test root.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="project">The test project folder name.</param>
    static void CreateTestProject(string root, string project) =>
        Directory.CreateDirectory(Path.Combine(root, "apps", "api", "tests", project));

    /// <summary>Removes the pre-scaffold consumer code the fixture ships, so each case scaffolds into a clean tree.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void RemoveStaleScaffoldOutputs(string root)
    {
        foreach (var relative in new[]
        {
            Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application"),
            Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "WebApi"),
        })
        {
            var folder = Path.Combine(root, relative);

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>Declares two scenarios on the borrow-copy record of the prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void AddBorrowCopyScenarios(string root)
    {
        var record = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var text = File.ReadAllText(record);

        if (!text.EndsWith('\n'))
        {
            text += "\n";
        }

        text += """
            scenarios:
            - id: scenario/borrow-copy.borrowing-succeeds
              title: Borrowing succeeds
              given: A copy is available.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
            - id: scenario/borrow-copy.missing-copy-refused
              title: Missing copy refused
              given: A copy is not available.
              when: The reader borrows the copy.
              then: The borrow is refused.
              result: result/borrow-copy.copy-unavailable
            """;

        File.WriteAllText(record, text);
    }

    /// <summary>Writes one process record into the lending module of the prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The process folder and file name.</param>
    /// <param name="yaml">The record text.</param>
    static void WriteProcess(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".yaml"), yaml);
    }

    /// <summary>Writes one reaction record into the lending module of the prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The reaction folder and file name.</param>
    /// <param name="yaml">The record text.</param>
    static void WriteReaction(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "reactions", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".yaml"), yaml);
    }

    /// <summary>Writes one job record into the lending module of the prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The job folder and file name.</param>
    /// <param name="yaml">The record text.</param>
    static void WriteJob(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "jobs", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".yaml"), yaml);
    }

    /// <summary>Asserts the Arrange, Act, and Assert comments appear in ascending order.</summary>
    /// <param name="text">The generated file text.</param>
    static void AssertPhaseOrder(string text)
    {
        var arrange = text.IndexOf("// Arrange", StringComparison.Ordinal);
        var act = text.IndexOf("// Act", StringComparison.Ordinal);
        var assert = text.IndexOf("// Assert", StringComparison.Ordinal);
        Assert.True(arrange >= 0 && arrange < act && act < assert, "Arrange, Act, and Assert appear in order");
    }

    /// <summary>Asserts the generated file parses with zero Roslyn syntax errors.</summary>
    /// <param name="file">The generated file path.</param>
    static void AssertParses(string file)
    {
        var errors = CSharpSyntaxTree.ParseText(File.ReadAllText(file), cancellationToken: TestContext.Current.CancellationToken)
            .GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0, string.Join("; ", errors.Select(error => error.ToString())));
    }

    /// <summary>Runs the scaffold command in process with captured output.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    private static (int Status, string Stdout, string Stderr) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var status = ScaffoldCommand.Run(output, error, args);

        return (status, output.ToString(), error.ToString());
    }

    const string LoanFollowUp = """
        type: process
        id: process/lending.loan-follow-up
        title: Loan Follow-Up
        summary: When a loan is borrowed, the process places a hold and extends the loan.
        triggeredBy: domain-event/loan.loan-borrowed
        correlationKey: loanId
        participants:
        - module/lending
        steps:
        - id: place-hold
          runs: use-case/lending.place-hold
        - id: extend-loan
          runs: use-case/lending.extend-loan
          after:
          - place-hold
        completesWith:
          runs: use-case/lending.extend-loan
        serves:
        - goal/lending.quicker-loans
        scenarios:
        - id: scenario/loan-follow-up.borrowing-runs-the-process
          title: Borrowing Runs the Process
          given: A loan was borrowed.
          when: The process runs its steps.
          then: The hold is placed and the loan is extended.
          outcome: completed
        """;

    const string SchedulePayout = """
        type: reaction
        id: reaction/lending.schedule-payout
        title: Schedule payout
        summary: When a loan is borrowed, the reaction schedules the payout.
        triggeredBy:
        - domain-event/loan.loan-borrowed
        effects:
        - runs: use-case/lending.extend-loan
          timing: after-commit
        outcomes:
        - name: completed
          meaning: The payout is scheduled.
        fulfills:
        - requirement/borrowing.max-active-loans
        scenarios:
        - id: scenario/schedule-payout.payout-scheduled
          title: Payout scheduled
          given: A loan was borrowed.
          when: The reaction runs.
          then: The payout is scheduled.
          outcome: completed
        """;

    const string SchedulePayoutOnLoanBorrowed = """
        type: reaction
        id: reaction/lending.schedule-payout-on-loan-borrowed
        title: Schedule payout on loan borrowed
        summary: When a loan is borrowed, the reaction schedules the payout.
        triggeredBy:
        - domain-event/loan.loan-borrowed
        effects:
        - runs: use-case/lending.extend-loan
          timing: after-commit
        outcomes:
        - name: completed
          meaning: The payout is scheduled.
        fulfills:
        - requirement/borrowing.max-active-loans
        scenarios:
        - id: scenario/schedule-payout-on-loan-borrowed.payout-scheduled
          title: Payout scheduled
          given: A loan was borrowed.
          when: The reaction runs.
          then: The payout is scheduled.
          outcome: completed
        """;

    const string ExpireLoans = """
        type: job
        id: job/lending.expire-loans
        title: Expire loans
        summary: The job expires loans whose period has ended.
        kind: scheduled
        schedule:
          every: P1D
        effects:
        - runs: use-case/lending.extend-loan
          timing: inline
        outcomes:
        - name: completed
          meaning: The expired loans are handled.
        fulfills:
        - requirement/borrowing.max-active-loans
        scenarios:
        - id: scenario/expire-loans.loans-expired
          title: Loans expired
          given: Loans whose period has ended are selected.
          when: The job runs.
          then: The expired loans are handled.
          outcome: completed
        """;
}
