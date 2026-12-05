using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Tests.Model;

namespace LiteSpec.Cli.Tests.Scaffold;

/// <summary>Proves <c>litespec scaffold</c> writes one process orchestrator driving the record steps.</summary>
public sealed class ScaffoldProcessTests
{
    /// <summary>Scaffold writes the account process orchestrator with one saga step per record step.</summary>
    [Fact]
    public void ScaffoldWritesOrchestratorFromTheRecord()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        WriteProcess(temp.Path, "loan-follow-up", LoanFollowUp);

        var result = Run("process/lending.loan-follow-up", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var relative = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "LoanFollowUp", "LoanFollowUpProcessOrchestrator.cs");
        var file = Path.Combine(temp.Path, relative);
        Assert.True(File.Exists(file), $"scaffolded file {file}");

        var orchestrator = File.ReadAllText(file);
        Assert.Contains("/// <implements>process/lending.loan-follow-up</implements>", orchestrator);
        Assert.Contains("internal sealed class LoanFollowUpProcessOrchestrator : ISagaOrchestrator<LoanFollowUpProcessState, LoanLoanBorrowedDomainEvent>", orchestrator);
        Assert.Contains("public string SagaDefinitionId => \"process/lending.loan-follow-up\";", orchestrator);
        Assert.DoesNotContain("internal sealed record State(", orchestrator);

        var stateFile = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "LoanFollowUp", "LoanFollowUpProcessState.cs");
        Assert.True(File.Exists(stateFile), $"scaffolded file {stateFile}");

        var state = File.ReadAllText(stateFile);
        Assert.Contains("/// <implements>process/lending.loan-follow-up</implements>", state);
        Assert.Contains("internal sealed record LoanFollowUpProcessState(", state);
        Assert.Contains("using Library.Lending.Contracts.Holds.PlaceHold;", orchestrator);
        Assert.Contains("using Library.Lending.Contracts.Loans.ExtendLoan;", orchestrator);
        Assert.Contains("CopyId CopyId,", state);
        Assert.Contains("LoanId LoanId,", state);
        Assert.Contains("int Days);", state);
        Assert.Contains("public LoanFollowUpProcessState CreateInitialState(LoanLoanBorrowedDomainEvent trigger) => new(trigger.CopyId, trigger.LoanId, default);", orchestrator);
        Assert.Contains("public string CorrelationKey(LoanLoanBorrowedDomainEvent trigger) => $\"{trigger.LoanId}\";", orchestrator);
        Assert.Contains("\"place-hold\",", orchestrator);
        Assert.Contains("await commands.SendAsync(new PlaceHoldCommand(state.CopyId, default), cancellationToken);", orchestrator);
        Assert.Contains("\"extend-loan\",", orchestrator);
        Assert.Contains("await commands.SendAsync(new ExtendLoanCommand(state.LoanId, state.Days), cancellationToken);", orchestrator);
        Assert.Contains("[\"place-hold\"]", orchestrator);
        Assert.Contains("public async Task CompleteAsync(LoanFollowUpProcessState state, ICommandMediator commands, CancellationToken cancellationToken)", orchestrator);
        Assert.Equal(2, Count(orchestrator, "new SagaStep<LoanFollowUpProcessState>("));
        Assert.Contains("2 files written, 0 files skipped.", result.Stdout);
    }

    /// <summary>A second run skips the orchestrator and leaves its file alone.</summary>
    [Fact]
    public void ScaffoldSecondRunSkipsTheOrchestrator()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        WriteProcess(temp.Path, "loan-follow-up", LoanFollowUp);
        Assert.Equal(0, Run("process/lending.loan-follow-up", "--root", temp.Path).Status);

        var relative = Path.Combine("apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "LoanFollowUp", "LoanFollowUpProcessOrchestrator.cs");
        File.AppendAllText(Path.Combine(temp.Path, relative), "//reader note\n");

        var result = Run("process/lending.loan-follow-up", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Skipped (exists)", result.Stdout);
        Assert.Contains("0 files written, 2 files skipped.", result.Stdout);
        Assert.Contains("//reader note", File.ReadAllText(Path.Combine(temp.Path, relative)));
    }

    /// <summary>--diff prints the orchestrator it would create and writes nothing.</summary>
    [Fact]
    public void ScaffoldDiffPrintsTheOrchestratorWithoutWriting()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        WriteProcess(temp.Path, "loan-follow-up", LoanFollowUp);

        var result = Run("process/lending.loan-follow-up", "--root", temp.Path, "--diff");

        Assert.Equal(0, result.Status);
        Assert.Contains("LoanFollowUpProcessOrchestrator.cs", result.Stdout);
        Assert.Contains("LoanFollowUpProcessState.cs", result.Stdout);
        Assert.Contains("ISagaOrchestrator<LoanFollowUpProcessState, LoanLoanBorrowedDomainEvent>", result.Stdout);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "LoanFollowUp", "LoanFollowUpProcessOrchestrator.cs")), "no file written");
    }

    /// <summary>A process with one step and no waiting key renders one saga step with no waits.</summary>
    [Fact]
    public void ScaffoldSingleStepProcessRendersNoWaits()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        WriteProcess(temp.Path, "loan-extension", LoanExtension);

        var result = Run("process/lending.loan-extension", "--root", temp.Path, "--diff");

        Assert.Equal(0, result.Status);
        Assert.Equal(1, Count(result.Stdout, "new SagaStep<LoanExtensionProcessState>("));
        Assert.Contains("[]", result.Stdout);
        Assert.DoesNotContain("[\"", result.Stdout);
    }

    /// <summary>A step running a query is no orchestrator step, so the run stops with the reason.</summary>
    [Fact]
    public void ScaffoldStepRunningAQueryReportsAnError()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        WriteProcess(temp.Path, "loan-listing", LoanListing);

        var result = Run("process/lending.loan-listing", "--root", temp.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("not a command", result.Stderr);
    }

    /// <summary>An unknown process id and bad options are usage errors.</summary>
    [Fact]
    public void ScaffoldProcessHelpAndUsageErrors()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(0, ScaffoldCommand.Run(output, error, ["--help"]));
        Assert.Contains("process/<module>.<name>", output.ToString());

        using var temp = ModelFixture.Prepare("small");
        var unknown = Run("process/lending.no-such-process", "--root", temp.Path);
        Assert.Equal(1, unknown.Status);
        Assert.Contains("not found", unknown.Stderr);

        Assert.Equal(2, Run("process/lending.loan-follow-up", "--root", temp.Path, "--bogus").Status);
    }

    /// <summary>A module event trigger derives the module event type with its Contracts home.</summary>
    [Fact]
    public void ScaffoldModuleEventTriggerDerivesTheModuleEventType()
    {
        using var temp = ModelFixture.Prepare("small");
        RemoveStaleScaffoldOutputs(temp.Path);
        WriteModuleEvent(temp.Path);
        WriteProcess(temp.Path, "hold-follow-up", HoldFollowUp);

        var result = Run("process/lending.hold-follow-up", "--root", temp.Path, "--diff");

        Assert.Equal(0, result.Status);
        Assert.Contains("using Library.Lending.Contracts.Holds.OnHoldNotified;", result.Stdout);
        Assert.Contains("ISagaOrchestrator<HoldFollowUpProcessState, HoldHoldNotifiedModuleEvent>", result.Stdout);
        Assert.Contains("public string CorrelationKey(HoldHoldNotifiedModuleEvent trigger) => $\"{trigger.HoldId}\";", result.Stdout);
        Assert.Contains("internal sealed record HoldFollowUpProcessState(", result.Stdout);
        Assert.Contains("CopyId CopyId);", result.Stdout);
        Assert.Contains("new(trigger.CopyId)", result.Stdout);
        Assert.Contains("await commands.SendAsync(new PlaceHoldCommand(state.CopyId, default), cancellationToken);", result.Stdout);
    }

    /// <summary>Removes the pre-scaffold consumer code the fixture ships, so each case scaffolds into a clean tree.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void RemoveStaleScaffoldOutputs(string root)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application");

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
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

    /// <summary>Writes one module event record the hold process is triggered by.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteModuleEvent(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "module-events", "hold-notified");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "hold-notified.yaml"), HoldNotified);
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

    /// <summary>Counts the lines holding the text.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The value to count.</param>
    /// <returns>How many lines hold the value.</returns>
    static int Count(string text, string value) =>
        text.Split('\n').Count(line => line.Contains(value, StringComparison.Ordinal));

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

    const string LoanExtension = """
        type: process
        id: process/lending.loan-extension
        title: Loan Extension
        summary: When a loan is borrowed, the process extends the loan.
        triggeredBy: domain-event/loan.loan-borrowed
        correlationKey: loanId
        participants:
        - module/lending
        steps:
        - id: extend-loan
          runs: use-case/lending.extend-loan
        completesWith:
          runs: use-case/lending.extend-loan
        serves:
        - goal/lending.quicker-loans
        scenarios:
        - id: scenario/loan-extension.borrowing-extends-the-loan
          title: Borrowing Extends the Loan
          given: A loan was borrowed.
          when: The process runs its step.
          then: The loan is extended.
          outcome: completed
        """;

    const string LoanListing = """
        type: process
        id: process/lending.loan-listing
        title: Loan Listing
        summary: When a loan is borrowed, the process lists the loans.
        triggeredBy: domain-event/loan.loan-borrowed
        correlationKey: loanId
        participants:
        - module/lending
        steps:
        - id: list-loans
          runs: use-case/lending.list-loans
        completesWith:
          runs: use-case/lending.extend-loan
        serves:
        - goal/lending.quicker-loans
        scenarios:
        - id: scenario/loan-listing.borrowing-lists-the-loans
          title: Borrowing Lists the Loans
          given: A loan was borrowed.
          when: The process runs its step.
          then: The loans are listed.
          outcome: completed
        """;

    const string HoldNotified = """
        type: module-event
        id: module-event/lending.hold-notified
        title: Hold Notified
        translates: domain-event/hold.hold-placed
        fields:
        - holdId
        - copyId
        compatibility: The selection keeps the hold and copy identifiers.
        """;

    const string HoldFollowUp = """
        type: process
        id: process/lending.hold-follow-up
        title: Hold Follow-Up
        summary: When a hold is notified, the process places the hold on the copy.
        triggeredBy: module-event/lending.hold-notified
        correlationKey: holdId
        participants:
        - module/lending
        steps:
        - id: place-hold
          runs: use-case/lending.place-hold
        completesWith:
          runs: use-case/lending.place-hold
        serves:
        - goal/lending.quicker-loans
        scenarios:
        - id: scenario/hold-follow-up.notifying-runs-the-process
          title: Notifying Runs the Process
          given: A hold was notified.
          when: The process runs its step.
          then: The hold is placed.
          outcome: completed
        """;
}
