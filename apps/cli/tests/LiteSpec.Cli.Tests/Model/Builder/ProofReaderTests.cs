using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Builder;

/// <summary>
///     Proves the proof shapes a shared harness writes confirm their claim: a probe table, a step that requests
///     a route itself, a then step that asserts inside its class, a use case observed after it runs in a given
///     step, and a use case a reaction sets off from its producer's raised domain event.
/// </summary>
public sealed class ProofReaderTests
{
    const string Extend = "scenario/extend-loan.extending-an-active-loan-succeeds";
    const string Return = "scenario/return-copy.returning-a-borrowed-copy-succeeds";
    const string Refusal = "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses";

    /// <summary>A probe step whose argument keys a route of the use case's endpoint confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void ProbeStepConfirmsTheUseCaseWhoseRouteItsArgumentKeys()
    {
        Assert.True(Confirmed(Extend, ProbeScenarios("loan extension"), ("Probe/ProbeSteps.cs", ProbeSteps)));
    }

    /// <summary>A probe step whose argument keys no route in the table confirms nothing.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void ProbeStepWithAnUnknownKeyDoesNotConfirm()
    {
        Assert.False(Confirmed(Extend, ProbeScenarios("loan renewal"), ("Probe/ProbeSteps.cs", ProbeSteps)));
    }

    /// <summary>A when step fetched inline through Steps&lt;T&gt;() runs on the type argument's steps class.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineStepsCallReachesItsTypeArgument()
    {
        Assert.True(Confirmed(Return, InlineScenarios("ReturnCopySteps")));
    }

    /// <summary>An inline steps call of another use case's class confirms nothing.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineStepsCallOfAnotherClassDoesNotConfirm()
    {
        Assert.False(Confirmed(Return, InlineScenarios("ListLoansSteps")));
    }

    /// <summary>LightBDD delegate steps declared on the test class partial confirm through the step they call.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void LightBddDelegateStepsOnTheTestClassConfirm()
    {
        Assert.True(Confirmed(Return, LightBddScenarios, ("Harness/HarnessScenarios.Steps.cs", LightBddSteps("ReturnCopyAsync"))));
    }

    /// <summary>LightBDD delegate steps driving another use case confirm nothing for the claimed one.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void LightBddDelegateStepsDrivingAnotherUseCaseDoNotConfirm()
    {
        Assert.False(Confirmed(Return, LightBddScenarios, ("Harness/HarnessScenarios.Steps.cs", LightBddSteps("BorrowCopyAsync"))));
    }

    /// <summary>A step that requests the use case's endpoint route itself confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void StepRequestingTheEndpointRouteConfirms()
    {
        Assert.True(Confirmed(Return, DeskScenarios, ("Desk/DeskSteps.cs", DeskSteps("return"))));
    }

    /// <summary>A step that requests another endpoint's route confirms nothing.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void StepRequestingAnotherRouteDoesNotConfirm()
    {
        Assert.False(Confirmed(Return, DeskScenarios, ("Desk/DeskSteps.cs", DeskSteps("archive"))));
    }

    /// <summary>A then step that asserts the refusal's mapped status inside its class confirms the refusal.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void ThenStepAssertingTheMappedStatusInsideItsClassConfirms()
    {
        Assert.True(Confirmed(Refusal, RefusedScenarios, ("Answers/AnswerSteps.cs", AnswerSteps("Conflict"))));
    }

    /// <summary>A then step that asserts another status inside its class does not confirm the refusal.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void ThenStepAssertingAnotherStatusDoesNotConfirm()
    {
        Assert.False(Confirmed(Refusal, RefusedScenarios, ("Answers/AnswerSteps.cs", AnswerSteps("Forbidden"))));
    }

    /// <summary>A use case run in a given step and observed by a later when and then step confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void UseCaseObservedAfterAGivenStepConfirms()
    {
        Assert.True(Confirmed(Extend, ObservedScenarios("new ExtendLoanSteps().ExtendTheLoan(\"loan-1\")")));
    }

    /// <summary>A given step of another use case observed later confirms nothing for the claimed one.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void AnotherUseCaseInTheGivenStepDoesNotConfirm()
    {
        Assert.False(Confirmed(Extend, ObservedScenarios("new RegisterCopySteps().RegisterACopy(\"copy-1\")")));
    }

    /// <summary>A when step driving the producer confirms when a reaction runs the claimed use case from the producer's raised domain event.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void ReactionRunningTheUseCaseFromTheProducersDomainEventConfirms()
    {
        Assert.True(Confirmed(Extend, ProducerScenarios, effects: true));
    }

    /// <summary>A when step driving a use case that declares no edge to the claimed one confirms nothing.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void ProducerWithoutAnEdgeDoesNotConfirm()
    {
        Assert.False(Confirmed(Extend, ProducerScenarios, effects: false));
    }

    /// <summary>A calculation test whose MemberData property returns the synced examples through their alias confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void MemberDataPropertyReturningSyncedExamplesThroughAliasConfirms()
    {
        Assert.True(ConfirmedScenario(Extend, ExamplesScenarioJson("result/extend-loan.extended", true),
            "apps/api/tests/Library.Lending.Domain.Tests/Loans/ExtendLoanCalculationTests.cs", SyncedPropertyFile));
    }

    /// <summary>A calculation test whose MemberData method returns the synced examples by their full name confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void MemberDataMethodReturningSyncedExamplesConfirms()
    {
        Assert.True(ConfirmedScenario(Extend, ExamplesScenarioJson("result/extend-loan.extended", true),
            "apps/api/tests/Library.Lending.Domain.Tests/Loans/ExtendLoanCalculationTests.cs", SyncedMethodFile));
    }

    /// <summary>A calculation test whose MemberData property holds hard-coded rows confirms nothing.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void MemberDataPropertyWithHardCodedRowsDoesNotConfirm()
    {
        Assert.False(ConfirmedScenario(Extend, ExamplesScenarioJson("result/extend-loan.extended", true),
            "apps/api/tests/Library.Lending.Domain.Tests/Loans/ExtendLoanCalculationTests.cs", HardCodedPropertyFile));
    }

    /// <summary>A transitions test whose MemberData property returns the synced transitions through their alias confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void MemberDataPropertyReturningSyncedTransitionsThroughAliasConfirms()
    {
        Assert.True(ConfirmedScenario(Return, ScenarioJson(Return, "Returning a borrowed copy succeeds", "result/return-copy.returned"),
            "apps/api/tests/Library.Lending.Domain.Tests/Loans/LoanTransitionsTests.cs", SyncedTransitionsFile));
    }

    /// <summary>An inline scenario whose when step dispatches the claimed command confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineScenarioDispatchingTheClaimedCommandConfirms()
    {
        Assert.True(ConfirmedScenario(Extend, ScenarioJson(Extend, "Extending an active loan succeeds", "result/extend-loan.extended"),
            "apps/api/tests/Library.Acceptance.Tests/Harness/InlineScenarios.cs", InlineDispatchFile("ExtendLoanCommand")));
    }

    /// <summary>An inline scenario whose when step dispatches another command confirms nothing.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineScenarioDispatchingAnotherCommandDoesNotConfirm()
    {
        Assert.False(ConfirmedScenario(Extend, ScenarioJson(Extend, "Extending an active loan succeeds", "result/extend-loan.extended"),
            "apps/api/tests/Library.Acceptance.Tests/Harness/InlineScenarios.cs", InlineDispatchFile("RegisterCopyCommand")));
    }

    /// <summary>An inline scenario whose when step requests the claimed endpoint route confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineScenarioRequestingTheClaimedRouteConfirms()
    {
        Assert.True(ConfirmedScenario(Extend, ScenarioJson(Extend, "Extending an active loan succeeds", "result/extend-loan.extended"),
            "apps/api/tests/Library.Acceptance.Tests/Harness/InlineScenarios.cs", InlineRouteFile));
    }

    /// <summary>A passed probe outcome in the full verify report proves its probe scenario.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void FullReportProbeOutcomeProvesItsScenario()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/extend-loan-proof-scenario.yaml", ProbeScenarioJson);
        Write(temp.Path, ".litespec/verify/full-report.json", FullReportJson);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""");

        using var document = Build(temp.Path);
        var proved = false;

        foreach (var link in document.RootElement.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == Extend)
            {
                Assert.True(link.GetProperty("confirmed").GetBoolean());
                Assert.True(link.GetProperty("passing").GetBoolean());
                proved = true;
            }
        }

        Assert.True(proved);
    }

    /// <summary>A passed probe outcome in the verify report proves its probe scenario.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void ReportProbeOutcomeProvesItsScenario()
    {
        var link = ProbeOutcomeLink(".litespec/verify/report.json", ReportPassedJson);

        Assert.True(link.Exists);
        Assert.True(link.Confirmed);
        Assert.True(link.Passing);
    }

    /// <summary>A failed probe outcome in the verify report does not pass its probe scenario.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void FailedReportProbeOutcomeDoesNotPassItsScenario()
    {
        var link = ProbeOutcomeLink(".litespec/verify/report.json", ReportFailedJson);

        Assert.True(link.Exists);
        Assert.False(link.Passing);
    }

    /// <summary>A failed probe outcome in the full verify report does not pass its probe scenario.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void FailedFullReportProbeOutcomeDoesNotPassItsScenario()
    {
        var link = ProbeOutcomeLink(".litespec/verify/full-report.json", FullReportFailedJson);

        Assert.True(link.Exists);
        Assert.False(link.Passing);
    }

    /// <summary>An unreachable probe outcome proves nothing: no link claims the scenario.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void UnreachableReportProbeOutcomeProvesNothing()
    {
        var link = ProbeOutcomeLink(".litespec/verify/report.json", ReportUnreachableJson);

        Assert.False(link.Exists);
    }

    /// <summary>A calculation test whose MemberData property returns the synced examples through a block-namespace alias confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void MemberDataPropertyReturningSyncedExamplesThroughBlockNamespaceAliasConfirms()
    {
        Assert.True(ConfirmedScenario(Extend, ExamplesScenarioJson("result/extend-loan.extended", true),
            "apps/api/tests/Library.Lending.Domain.Tests/Loans/ExtendLoanCalculationTests.cs", BlockNamespaceAliasFile));
    }

    /// <summary>A calculation test whose MemberData property returns the synced examples through a file-scoped namespace alias confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void MemberDataPropertyReturningSyncedExamplesThroughFileNamespaceAliasConfirms()
    {
        Assert.True(ConfirmedScenario(Extend, ExamplesScenarioJson("result/extend-loan.extended", true),
            "apps/api/tests/Library.Lending.Domain.Tests/Loans/ExtendLoanCalculationTests.cs", FileNamespaceAliasFile));
    }

    /// <summary>An inline scenario whose when step dispatches through a mediator field confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineScenarioDispatchingThroughMediatorFieldConfirms()
    {
        Assert.True(Confirmed(Extend, TypedFieldScenarios("ExtendLoanCommand")));
    }

    /// <summary>An inline given step dispatching through a mediator field, observed by a later when and then step, confirms.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineGivenDispatchObservedLaterConfirms()
    {
        Assert.True(Confirmed(Extend, TypedFieldObservedScenarios));
    }

    /// <summary>An inline when step dispatching the producer through a mediator field confirms when a reaction runs the claimed use case.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void InlineProducerDispatchThroughMediatorFieldTriggersReactionConfirms()
    {
        Assert.True(Confirmed(Extend, TypedFieldProducerScenarios, effects: true));
    }

    /// <summary>A backend proves mark carrying a proof plane fills the plane of its proves link; a bare mark fills none.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact]
    public void BackendProvesMarkPlaneIsFilledOnTheLink()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/proof-scenario.yaml", ScenarioJson(Extend, "Extending an active loan succeeds", "result/extend-loan.extended"));
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Harness/InlineScenarios.cs", InlinePlaneFile);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""");

        using var document = Build(temp.Path);

        Assert.Equal("http", PlaneOf(document.RootElement, Extend));

        using var bare = ModelFixture.Prepare("small");
        TestRecords.Write(bare.Path, ".litespec/behavior/modules/lending/aggregates/loans/proof-scenario.yaml", ScenarioJson(Extend, "Extending an active loan succeeds", "result/extend-loan.extended"));
        Write(bare.Path, "apps/api/tests/Library.Acceptance.Tests/Harness/InlineScenarios.cs", InlineDispatchFile("ExtendLoanCommand"));
        WriteRefusals(bare.Path, """{"lending.copy-not-available": 409}""");

        using var bareDocument = Build(bare.Path);

        Assert.Null(PlaneOf(bareDocument.RootElement, Extend));
    }

    static (bool Exists, bool Confirmed, bool? Passing) ProbeOutcomeLink(string relative, string report)
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/extend-loan-proof-scenario.yaml", ProbeScenarioJson);
        Write(temp.Path, relative, report);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""");

        using var document = Build(temp.Path);

        foreach (var link in document.RootElement.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == Extend)
            {
                var passing = link.GetProperty("passing");
                var value = passing.ValueKind == JsonValueKind.True ? true
                    : passing.ValueKind == JsonValueKind.False ? false
                    : (bool?)null;

                return (true, link.GetProperty("confirmed").GetBoolean(), value);
            }
        }

        return (false, false, null);
    }

    static string? PlaneOf(JsonElement root, string claim)
    {
        foreach (var link in root.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == claim)
            {
                return link.TryGetProperty("plane", out var plane) ? plane.GetString() : null;
            }
        }

        throw new InvalidOperationException($"No proves link claims '{claim}'.");
    }

    static bool ConfirmedScenario(string claim, string scenarioJson, string file, string text)
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/proof-scenario.yaml", scenarioJson);
        Write(temp.Path, file, text);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""");

        using var document = Build(temp.Path);

        foreach (var link in document.RootElement.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == claim)
            {
                return link.GetProperty("confirmed").GetBoolean();
            }
        }

        throw new InvalidOperationException($"No proves link claims '{claim}'.");
    }

    static bool Confirmed(string claim, string scenarios, (string Path, string Text)? steps = null, bool effects = false)
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/extend-loan-proof-scenario.yaml", ScenarioJson(Extend, "Extending an active loan succeeds", "result/extend-loan.extended"));
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/return-copy-proof-scenario.yaml", ScenarioJson(Return, "Returning a borrowed copy succeeds", "result/return-copy.returned"));
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/borrow-copy-refusal-scenario.yaml", ScenarioJson(Refusal, "Borrowing an unavailable copy refuses", "result/borrow-copy.copy-unavailable"));
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Harness/HarnessScenarios.cs", scenarios);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""");

        if (steps is { } file)
        {
            Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/" + file.Path, file.Text);
        }

        if (effects)
        {
            TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/reactions/extend-loan-on-loan-borrowed.yaml", ReactionJson);
        }

        using var document = Build(temp.Path);

        foreach (var link in document.RootElement.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == claim)
            {
                return link.GetProperty("confirmed").GetBoolean();
            }
        }

        throw new InvalidOperationException($"No proves link claims '{claim}'.");
    }

    static JsonDocument Build(string root)
    {
        var config = ConsumerConfig.Load(root);
        var model = ModelBuilder.Build(config);

        return JsonDocument.Parse(model.ToJson());
    }

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    static void WriteRefusals(string root, string statuses)
    {
        var path = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(path)!.AsObject();
        project["refusals"] = JsonNode.Parse($$"""
            {
              "forbidden": "authorization.forbidden",
              "invalidInput": "request.validation-failed",
              "statuses": {{statuses}}
            }
            """);

        File.WriteAllText(path, project.ToJsonString());
    }

    static string ProbeScenarios(string key) => $$"""
        namespace Library.Acceptance.Tests.Harness;

        public sealed class HarnessScenarios
        {
            /// <proves>{{Extend}}</proves>
            public Task Extending_an_active_loan_succeeds() => Runner.RunScenarioAsync(
                given => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                when => new ProbeSteps().the_reader_asks_for_a_RECORD("{{key}}"),
                then => new LoanSteps().TheLoanIsDueLater());
        }
        """;

    const string ProbeSteps = """
        namespace Library.Acceptance.Tests.Probe;

        public sealed class ProbeSteps
        {
            private static readonly Dictionary<string, Request> Requests = new(StringComparer.Ordinal)
            {
                ["loan extension"] = new Request("POST", "/api/lending/loans/{}/extend"),
            };

            public Task the_reader_asks_for_a_RECORD(string record) => Send(Requests[record]);

            private Task Send(Request request) => Task.CompletedTask;
        }
        """;

    static string InlineScenarios(string steps) => $$"""
        namespace Library.Acceptance.Tests.Harness;

        public sealed class HarnessScenarios
        {
            /// <proves>scenario/return-copy.returning-a-borrowed-copy-succeeds</proves>
            public Task Returning_a_borrowed_copy_succeeds() => Runner.RunScenarioAsync(
                given => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                when => Steps<{{steps}}>().ReturnTheCopy("loan-1"),
                then => new LoanSteps().TheLoanIsClosed());
        }
        """;

    const string LightBddScenarios = """
        namespace Library.Acceptance.Tests.Harness;

        public partial class HarnessScenarios
        {
            /// <proves>scenario/return-copy.returning-a-borrowed-copy-succeeds</proves>
            public Task Returning_a_borrowed_copy_succeeds() => Runner.RunScenarioAsync(
                _ => Given_the_copy_is_borrowed(),
                _ => When_the_reader_returns_the_copy(),
                _ => Then_the_copy_is_available());
        }
        """;

    static string LightBddSteps(string operation) => $$"""
        namespace Library.Acceptance.Tests.Harness;

        public partial class HarnessScenarios
        {
            private Task Given_the_copy_is_borrowed() => Task.CompletedTask;

            private Task When_the_reader_returns_the_copy() => api.{{operation}}("loan-1");

            private Task Then_the_copy_is_available() => Task.CompletedTask;
        }
        """;

    const string DeskScenarios = """
        namespace Library.Acceptance.Tests.Harness;

        public sealed class HarnessScenarios
        {
            /// <proves>scenario/return-copy.returning-a-borrowed-copy-succeeds</proves>
            public Task Returning_a_borrowed_copy_succeeds() => Runner.RunScenarioAsync(
                given => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                when => new DeskSteps().the_desk_hands_the_copy_back("loan-1"),
                then => new LoanSteps().TheLoanIsClosed());
        }
        """;

    static string DeskSteps(string verb) => $$"""
        namespace Library.Acceptance.Tests.Desk;

        public sealed class DeskSteps
        {
            public Task the_desk_hands_the_copy_back(string loanId) => Post($"/api/lending/loans/{loanId}/{{verb}}");

            private Task Post(string route) => Task.CompletedTask;
        }
        """;

    const string RefusedScenarios = """
        namespace Library.Acceptance.Tests.Harness;

        public sealed class HarnessScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            public Task Borrowing_an_unavailable_copy_refuses() => Runner.RunScenarioAsync(
                given => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-2", "copy-1"),
                then => new AnswerSteps().the_copy_is_refused());
        }
        """;

    static string AnswerSteps(string status) => $$"""
        namespace Library.Acceptance.Tests.Answers;

        public sealed class AnswerSteps
        {
            public HttpStatusCode Status { get; set; }

            public void the_copy_is_refused() => Assert.Equal(HttpStatusCode.{{status}}, Status);
        }
        """;

    static string ObservedScenarios(string given) => $$"""
        namespace Library.Acceptance.Tests.Harness;

        public sealed class HarnessScenarios
        {
            /// <proves>{{Extend}}</proves>
            public Task Extending_an_active_loan_succeeds() => Runner.RunScenarioAsync(
                given => {{given}},
                when => new ListLoansSteps().ListTheLoans("reader-1"),
                then => new ListLoansSteps().TheLoanIsDueLater());
        }
        """;

    const string ProducerScenarios = """
        namespace Library.Acceptance.Tests.Harness;

        public sealed class HarnessScenarios
        {
            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            public Task Extending_an_active_loan_succeeds() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new LoanSteps().TheLoanIsDueLater());
        }
        """;

    static string ExamplesScenarioJson(string result, bool examples)
    {
        var rows = examples ? """[{"days": 3, "expected": "later"}]""" : "[]";

        return $$"""
        {
          "type": "scenario",
          "id": "{{Extend}}",
          "title": "Extending an active loan succeeds",
          "given": "The library holds the copy.",
          "when": "The reader acts on it.",
          "result": "{{result}}",
          "then": "The library answers.",
          "examples": {{rows}}
        }
        """;
    }

    const string SyncedPropertyFile = """
        using Cex = Library.Lending.Tests.Generated.LendingCalculationExamples;

        namespace Library.Lending.Domain.Tests;

        public sealed class ExtendLoanCalculationTests
        {
            public static TheoryData<int, string> Examples => Cex.Cases;

            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Theory]
            [MemberData(nameof(Examples))]
            public void Extending_with_examples(int days, string expected)
            {
                Assert.Equal(expected, Loan.ExtendPreview(days));
            }
        }
        """;

    const string SyncedMethodFile = """
        namespace Library.Lending.Domain.Tests;

        public sealed class ExtendLoanCalculationTests
        {
            public static TheoryData<int, string> Examples() => LendingCalculationExamples.Cases;

            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Theory]
            [MemberData(nameof(Examples))]
            public void Extending_with_examples(int days, string expected)
            {
                Assert.Equal(expected, Loan.ExtendPreview(days));
            }
        }
        """;

    const string HardCodedPropertyFile = """
        namespace Library.Lending.Domain.Tests;

        public sealed class ExtendLoanCalculationTests
        {
            public static TheoryData<int, string> Examples => new() { { 3, "later" } };

            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Theory]
            [MemberData(nameof(Examples))]
            public void Extending_with_examples(int days, string expected)
            {
                Assert.Equal(expected, Loan.ExtendPreview(days));
            }
        }
        """;

    const string SyncedTransitionsFile = """
        using Atx = Library.Lending.Tests.Generated.LendingAggregateTransitions;

        namespace Library.Lending.Domain.Tests;

        public sealed class LoanTransitionsTests
        {
            public static TheoryData<string, string> Examples => Atx.ReturnCases;

            /// <proves>scenario/return-copy.returning-a-borrowed-copy-succeeds</proves>
            [Theory]
            [MemberData(nameof(Examples))]
            public void Returning_with_transitions(string from, string to)
            {
                var loan = new Loan();
                Assert.Equal(to, loan.StateCode(from));
            }
        }
        """;

    static string InlineDispatchFile(string command) => $$"""
        namespace Library.Acceptance.Tests.Harness;

        public sealed class InlineScenarios
        {
            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Fact]
            public Task Extending_an_active_loan_succeeds() => Scenario.RunAsync(async s =>
            {
                await s.Given(async () => await mediator.SendAsync(new RegisterCopyCommand { CopyId = "copy-1" }));
                await s.When(async () => await mediator.SendAsync(new {{command}} { LoanId = "loan-1" }));
                await s.Then(() => Assert.Equal("Active", loan.State));
            });
        }
        """;

    const string InlineRouteFile = """
        namespace Library.Acceptance.Tests.Harness;

        public sealed class InlineScenarios
        {
            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Fact]
            public Task Extending_an_active_loan_succeeds() => Scenario.RunAsync(async s =>
            {
                await s.Given(async () => await mediator.SendAsync(new RegisterCopyCommand { CopyId = "copy-1" }));
                await s.When(async () => await client.PostAsync("/api/lending/loans/loan-1/extend", content));
                await s.Then(() => Assert.Equal("Active", loan.State));
            });
        }
        """;

    const string ProbeScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/extend-loan.extending-an-active-loan-succeeds",
          "title": "Extending an active loan succeeds",
          "given": "The library holds the copy.",
          "when": "The reader acts on it.",
          "result": "result/extend-loan.extended",
          "then": "The library answers.",
          "probe": {
            "request": { "method": "POST", "path": "/api/lending/loans/{loanId}/extend" },
            "expect": { "status": 200 }
          }
        }
        """;

    const string FullReportJson = """
        {
          "status": "pass",
          "stages": [
            { "name": "scenario-probes", "status": "pass", "durationMs": 12, "blockingCount": 0, "detail": "All probes passed." }
          ],
          "probes": [
            { "scenario": "scenario/extend-loan.extending-an-active-loan-succeeds", "result": "passed" }
          ]
        }
        """;

    const string ReportPassedJson = """
        {
          "baseUrl": "http://localhost:5000",
          "date": "2026-01-01",
          "probes": [
            { "scenario": "scenario/extend-loan.extending-an-active-loan-succeeds", "result": "passed" }
          ],
          "findings": []
        }
        """;

    const string ReportFailedJson = """
        {
          "baseUrl": "http://localhost:5000",
          "date": "2026-01-01",
          "probes": [
            { "scenario": "scenario/extend-loan.extending-an-active-loan-succeeds", "result": "failed" }
          ],
          "findings": [
            { "code": "probe-failed", "message": "Probe failed.", "path": ".litespec/behavior/modules/lending/aggregates/loans/extend-loan-proof-scenario.yaml", "line": 1, "subject": "scenario/extend-loan.extending-an-active-loan-succeeds" }
          ]
        }
        """;

    const string ReportUnreachableJson = """
        {
          "baseUrl": "http://localhost:5000",
          "date": "2026-01-01",
          "probes": [
            { "scenario": "scenario/extend-loan.extending-an-active-loan-succeeds", "result": "unreachable" }
          ],
          "findings": [
            { "code": "probe-unreachable", "message": "Host unreachable.", "path": ".litespec/behavior/modules/lending/aggregates/loans/extend-loan-proof-scenario.yaml", "line": 1, "subject": "scenario/extend-loan.extending-an-active-loan-succeeds" }
          ]
        }
        """;

    const string FullReportFailedJson = """
        {
          "status": "fail",
          "stages": [
            { "name": "scenario-probes", "status": "fail", "durationMs": 12, "blockingCount": 1, "detail": "1 probe failed." }
          ],
          "probes": [
            { "scenario": "scenario/extend-loan.extending-an-active-loan-succeeds", "result": "failed" }
          ]
        }
        """;

    const string BlockNamespaceAliasFile = """
        namespace Library.Lending.Domain.Tests
        {
            using Cex = Library.Lending.Tests.Generated.LendingCalculationExamples;

            public sealed class ExtendLoanCalculationTests
            {
                public static TheoryData<int, string> Examples => Cex.Cases;

                /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
                [Theory]
                [MemberData(nameof(Examples))]
                public void Extending_with_examples(int days, string expected)
                {
                    Assert.Equal(expected, Loan.ExtendPreview(days));
                }
            }
        }
        """;

    const string FileNamespaceAliasFile = """
        namespace Library.Lending.Domain.Tests;

        using Cex = Library.Lending.Tests.Generated.LendingCalculationExamples;

        public sealed class ExtendLoanCalculationTests
        {
            public static TheoryData<int, string> Examples => Cex.Cases;

            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Theory]
            [MemberData(nameof(Examples))]
            public void Extending_with_examples(int days, string expected)
            {
                Assert.Equal(expected, Loan.ExtendPreview(days));
            }
        }
        """;

    static string TypedFieldScenarios(string command) => $$"""
        namespace Library.Acceptance.Tests.Harness;

        public sealed class TypedFieldScenarios
        {
            private readonly IMediator mediator = null!;

            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Fact]
            public Task Extending_an_active_loan_succeeds() => Runner.RunScenarioAsync(
                given => mediator.SendAsync(new RegisterCopyCommand { CopyId = "copy-1" }),
                when => mediator.SendAsync(new {{command}} { LoanId = "loan-1" }),
                then => Assert.Equal("Active", loan.State));
        }
        """;

    const string TypedFieldObservedScenarios = """
        namespace Library.Acceptance.Tests.Harness;

        public sealed class TypedFieldObservedScenarios
        {
            private readonly IMediator mediator = null!;

            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Fact]
            public Task Extending_an_active_loan_succeeds() => Runner.RunScenarioAsync(
                given => mediator.SendAsync(new ExtendLoanCommand { LoanId = "loan-1" }),
                when => new ListLoansSteps().ListTheLoans("reader-1"),
                then => new ListLoansSteps().TheLoanIsDueLater());
        }
        """;

    const string TypedFieldProducerScenarios = """
        namespace Library.Acceptance.Tests.Harness;

        public sealed class TypedFieldProducerScenarios
        {
            private readonly IMediator mediator = null!;

            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds</proves>
            [Fact]
            public Task Extending_an_active_loan_succeeds() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => mediator.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" }),
                then => new LoanSteps().TheLoanIsDueLater());
        }
        """;

    const string InlinePlaneFile = """
        namespace Library.Acceptance.Tests.Harness;

        public sealed class InlineScenarios
        {
            /// <proves>scenario/extend-loan.extending-an-active-loan-succeeds#http</proves>
            [Fact]
            public Task Extending_an_active_loan_succeeds() => Scenario.RunAsync(async s =>
            {
                await s.Given(async () => await mediator.SendAsync(new RegisterCopyCommand { CopyId = "copy-1" }));
                await s.When(async () => await mediator.SendAsync(new ExtendLoanCommand { LoanId = "loan-1" }));
                await s.Then(() => Assert.Equal("Active", loan.State));
            });
        }
        """;

    static string ScenarioJson(string id, string title, string result) => $$"""
        {
          "type": "scenario",
          "id": "{{id}}",
          "title": "{{title}}",
          "given": "The library holds the copy.",
          "when": "The reader acts on it.",
          "result": "{{result}}",
          "then": "The library answers."
        }
        """;

    const string ReactionJson = """
        {
          "type": "reaction",
          "id": "reaction/lending.extend-loan-on-loan-borrowed",
          "title": "Extend loan on loan borrowed",
          "triggeredBy": [
            "domain-event/loan.loan-borrowed"
          ],
          "effects": [
            {
              "runs": "use-case/lending.extend-loan",
              "timing": "async"
            }
          ],
          "fulfills": [
            "requirement/borrowing.loan-period-days"
          ]
        }
        """;
}
