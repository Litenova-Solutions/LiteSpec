using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves a send of another module's public query or command answers to a declared queries or runs edge, a declared edge is sent, and the unified async graph holds no loop without a stated bound, no unreachable or duplicate process step, no unscoped process correlation, no incomplete dead letter, no unconsumed received event, and no contract event drift or undeclared personal field.</summary>
public sealed class EffectEdgeCheckTests
{
    /// <summary>Handler Querying A Declared Public Query Passes.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void HandlerQueryingADeclaredPublicQueryPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "RecordRepaymentCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/reporting.record-repayment", Path.Combine(temp.Path, "record.yaml"), """{"kind": "command", "effects": [{"queries": "use-case/spending.read-expense", "timing": "inline"}]}"""),
            TestModel.Record("use-case", "use-case/spending.read-expense", Path.Combine(temp.Path, "read.yaml"), """{"kind": "query", "via": ["module/reporting"]}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/reporting.record-repayment", "reporting", "record-repayment", "RecordRepayment", "command", file,
            Dispatches: [new CodeDispatch("queries", "ReadExpenseQuery", "", file, 13)]));

        Assert.DoesNotContain("effect-undeclared", TestModel.Codes(model));
        Assert.DoesNotContain("effect-unimplemented", TestModel.Codes(model));
    }

    /// <summary>Handler Querying Without A Declared Edge Reports.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void HandlerQueryingWithoutADeclaredEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "RecordRepaymentCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/reporting.record-repayment", Path.Combine(temp.Path, "record.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/spending.read-expense", Path.Combine(temp.Path, "read.yaml"), """{"kind": "query", "via": ["module/reporting"]}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/reporting.record-repayment", "reporting", "record-repayment", "RecordRepayment", "command", file,
            Dispatches: [new CodeDispatch("queries", "ReadExpenseQuery", "", file, 13)]));

        Assert.Contains("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>Declared Queries Edge No Code Sends Reports.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void DeclaredQueriesEdgeNoCodeSendsReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "RecordRepaymentCommandHandler.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/reporting.record-repayment", Path.Combine(temp.Path, "record.yaml"), """{"kind": "command", "effects": [{"queries": "use-case/spending.read-expense", "timing": "inline"}]}"""),
            TestModel.Record("use-case", "use-case/spending.read-expense", Path.Combine(temp.Path, "read.yaml"), """{"kind": "query", "via": ["module/reporting"]}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/reporting.record-repayment", "reporting", "record-repayment", "RecordRepayment", "command", file));

        Assert.Contains("effect-unimplemented", TestModel.Codes(model));
    }

    /// <summary>Reaction Running A Declared Public Command Passes.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void ReactionRunningADeclaredPublicCommandPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "ReimburseOnPayoutReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"), """{"kind": "command", "via": ["module/reporting"]}"""),
            TestModel.Record("reaction", "reaction/reporting.reimburse-on-payout", Path.Combine(temp.Path, "reimburse.yaml"), """{"triggeredBy": ["domain-event/payout.payout-confirmed"], "effects": [{"runs": "use-case/spending.reimburse-expense"}]}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "ReimburseOnPayoutReaction", file, 3, null, "reaction/reporting.reimburse-on-payout",
            Dispatches: [new CodeDispatch("runs", "ReimburseExpenseCommand", "", file, 9)]));

        Assert.DoesNotContain("effect-undeclared", TestModel.Codes(model));
        Assert.DoesNotContain("effect-unimplemented", TestModel.Codes(model));
    }

    /// <summary>Reaction Running Without A Declared Edge Reports.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void ReactionRunningWithoutADeclaredEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "ReimburseOnPayoutReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"), """{"kind": "command", "via": ["module/reporting"]}"""),
            TestModel.Record("reaction", "reaction/reporting.reimburse-on-payout", Path.Combine(temp.Path, "reimburse.yaml"), """{"triggeredBy": ["domain-event/payout.payout-confirmed"], "effects": [{"sends": "notification/reporting.payout-done"}]}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "ReimburseOnPayoutReaction", file, 3, null, "reaction/reporting.reimburse-on-payout",
            Dispatches: [new CodeDispatch("runs", "ReimburseExpenseCommand", "", file, 9)]));

        Assert.Contains("effect-undeclared", TestModel.Codes(model));
    }

    /// <summary>Declared Runs Edge No Code Sends Reports.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void DeclaredRunsEdgeNoCodeSendsReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "ReimburseOnPayoutReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"), """{"kind": "command", "via": ["module/reporting"]}"""),
            TestModel.Record("reaction", "reaction/reporting.reimburse-on-payout", Path.Combine(temp.Path, "reimburse.yaml"), """{"triggeredBy": ["domain-event/payout.payout-confirmed"], "effects": [{"runs": "use-case/spending.reimburse-expense"}]}"""));
        model.Code.Reactions.Add(new CodeReaction(
            "ReimburseOnPayoutReaction", file, 3, null, "reaction/reporting.reimburse-on-payout"));

        Assert.Contains("effect-unimplemented", TestModel.Codes(model));
    }

    /// <summary>An effect loop closed through a queries edge reports effect-loop-invalid, because the unified graph carries every effect verb.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughQueriesEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "effects": [{"queries": "use-case/lending.read-loan", "timing": "inline"}]}"""),
            TestModel.Record("use-case", "use-case/lending.read-loan", Path.Combine(temp.Path, "read.yaml"), """{"kind": "query", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop closed through an onRefusal edge reports effect-loop-invalid, because the unified graph carries the refusal run.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughOnRefusalEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("use-case", "use-case/lending.record-return-refused", Path.Combine(temp.Path, "refused.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("use-case", "use-case/lending.log-return", Path.Combine(temp.Path, "log.yaml"), """{"kind": "command"}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "effects": [{"runs": "use-case/lending.log-return", "onRefusal": "use-case/lending.record-return-refused", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop through a process step reports effect-loop-invalid, because the unified graph carries process steps.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughProcessStepReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.start-loan", Path.Combine(temp.Path, "start.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-started"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-started", Path.Combine(temp.Path, "started.yaml"), """{"meaning": "A loan started.", "fields": []}"""),
            TestModel.Record("process", "process/lending.loan-process", Path.Combine(temp.Path, "process.yaml"), """{"triggeredBy": "domain-event/loan.loan-started", "participants": ["module/lending"], "steps": [{"id": "start", "runs": "use-case/lending.start-loan"}], "completesWith": {"runs": "use-case/lending.start-loan"}}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop through the completion run reports effect-loop-invalid, because the unified graph carries completesWith.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughCompletesWithReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.start-loan", Path.Combine(temp.Path, "start.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-started"]}"""),
            TestModel.Record("use-case", "use-case/lending.log-start", Path.Combine(temp.Path, "log.yaml"), """{"kind": "command"}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-started", Path.Combine(temp.Path, "started.yaml"), """{"meaning": "A loan started.", "fields": []}"""),
            TestModel.Record("process", "process/lending.loan-process", Path.Combine(temp.Path, "process.yaml"), """{"triggeredBy": "domain-event/loan.loan-started", "participants": ["module/lending"], "steps": [{"id": "log", "runs": "use-case/lending.log-start"}], "completesWith": {"runs": "use-case/lending.start-loan"}}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>A loop whose reaction skips by a trigger event field reports no effect-loop-invalid, because the field states the bound.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopBoundByTriggerFieldPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": [{"name": "returnCount", "type": "integer"}]}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "skippedWhen": "when returnCount is at the limit", "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.DoesNotContain("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>A loop whose reaction skip condition names no trigger event field reports effect-loop-invalid, because prose alone is no bound.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopWithProseSkipConditionReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": [{"name": "returnCount", "type": "integer"}]}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "skippedWhen": "when the copy is already back", "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>A loop whose reaction states a maximum attempt count reports no effect-loop-invalid, because the count states the bound.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopBoundByMaxAttemptsPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}], "onFailure": {"mode": "retry", "retry": {"maxAttempts": 3, "initialDelay": "PT1M", "maxDelay": "PT1H", "backoff": "exponential"}, "ifExhausted": "dead-letter", "deadLetter": {"after": "PT24H", "action": "Page the lending operator."}, "surfacesIn": "entry-point/lending.failures"}}"""));

        Assert.DoesNotContain("effect-loop-invalid", TestModel.Codes(model));
        Assert.DoesNotContain("dead-letter-incomplete", TestModel.Codes(model));
    }

    /// <summary>Two process steps with one key report process-step-duplicate.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void DuplicateProcessStepIdReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.charge-card", Path.Combine(temp.Path, "charge.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending"], "steps": [{"id": "commit", "runs": "use-case/lending.reserve-copy"}, {"id": "commit", "runs": "use-case/lending.charge-card"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.Contains("process-step-duplicate", TestModel.Codes(model));
    }

    /// <summary>Process steps waiting on each other apart from the first steps report process-step-unreachable, because no path leads from a first step to the completion.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void UnreachableProcessStepsReport()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.charge-card", Path.Combine(temp.Path, "charge.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.send-notice", Path.Combine(temp.Path, "notice.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}, {"id": "charge", "runs": "use-case/lending.charge-card", "after": ["reserve"]}, {"id": "side-a", "runs": "use-case/lending.send-notice", "after": ["side-b"]}, {"id": "side-b", "runs": "use-case/lending.send-notice", "after": ["side-a"]}], "completesWith": {"runs": "use-case/lending.charge-card"}}"""));

        Assert.Contains("process-step-unreachable", TestModel.Codes(model));
    }

    /// <summary>Linear process steps report no process-step-unreachable.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void LinearProcessStepsPassReachability()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.charge-card", Path.Combine(temp.Path, "charge.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}, {"id": "charge", "runs": "use-case/lending.charge-card", "after": ["reserve"]}], "completesWith": {"runs": "use-case/lending.charge-card"}}"""));

        Assert.DoesNotContain("process-step-unreachable", TestModel.Codes(model));
    }

    /// <summary>A correlation key naming no trigger event field reports process-correlation-unscoped.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void CorrelationKeyNamingNoTriggerFieldReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-started", Path.Combine(temp.Path, "started.yaml"), """{"meaning": "A loan started.", "fields": [{"name": "loanId", "type": "text"}]}"""),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"triggeredBy": "domain-event/loan.loan-started", "correlationKey": "borrowerId", "participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.Contains("process-correlation-unscoped", TestModel.Codes(model));
    }

    /// <summary>A process spanning modules with no tenant in its correlation key reports process-correlation-unscoped.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void CrossModuleCorrelationWithoutTenantReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-started", Path.Combine(temp.Path, "started.yaml"), """{"meaning": "A loan started.", "fields": [{"name": "loanId", "type": "text"}]}"""),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/closure.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"triggeredBy": "domain-event/loan.loan-started", "correlationKey": "loanId", "participants": ["module/lending", "module/reporting"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.Contains("process-correlation-unscoped", TestModel.Codes(model));
    }

    /// <summary>A process whose step command requires its own tenant with no tenant in its correlation key reports process-correlation-unscoped.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void TenantCommandCorrelationWithoutTenantReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-started", Path.Combine(temp.Path, "started.yaml"), """{"meaning": "A loan started.", "fields": [{"name": "loanId", "type": "text"}]}"""),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command", "access": {"grant": "permission/lending.reserve-copy", "tenant": "own"}}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"triggeredBy": "domain-event/loan.loan-started", "correlationKey": "loanId", "participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.Contains("process-correlation-unscoped", TestModel.Codes(model));
    }

    /// <summary>A cross-module process whose correlation key names a trigger field and includes the tenant reports no process-correlation-unscoped.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void ScopedCorrelationPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-started", Path.Combine(temp.Path, "started.yaml"), """{"meaning": "A loan started.", "fields": [{"name": "loanId", "type": "text"}]}"""),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command", "access": {"grant": "permission/lending.reserve-copy", "tenant": "own"}}"""),
            TestModel.Record("process", "process/closure.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"triggeredBy": "domain-event/loan.loan-started", "correlationKey": "loanId", "correlationIncludesTenant": true, "participants": ["module/lending", "module/reporting"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.DoesNotContain("process-correlation-unscoped", TestModel.Codes(model));
    }

    /// <summary>A retry failure handling with no dead letter reports dead-letter-incomplete.</summary>
    /// <proves>litespec/core/automation#keep-failure-handling-on-the-reaction-or-job</proves>
    [Fact]
    public void RetryWithoutDeadLetterReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-due", Path.Combine(temp.Path, "due.yaml"), """{"meaning": "A loan is due.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.remind-on-loan-due", Path.Combine(temp.Path, "remind.yaml"), """{"triggeredBy": ["domain-event/loan.loan-due"], "effects": [{"sends": "notification/lending.due-notice", "timing": "async"}], "onFailure": {"mode": "retry", "retry": {"maxAttempts": 3, "initialDelay": "PT1M", "maxDelay": "PT1H", "backoff": "exponential"}, "ifExhausted": "dead-letter"}}"""));

        Assert.Contains("dead-letter-incomplete", TestModel.Codes(model));
    }

    /// <summary>A retry failure handling with a dead letter but no surface or runbook reports dead-letter-incomplete.</summary>
    /// <proves>litespec/core/automation#keep-failure-handling-on-the-reaction-or-job</proves>
    [Fact]
    public void RetryWithDeadLetterButNoSurfaceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-due", Path.Combine(temp.Path, "due.yaml"), """{"meaning": "A loan is due.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.remind-on-loan-due", Path.Combine(temp.Path, "remind.yaml"), """{"triggeredBy": ["domain-event/loan.loan-due"], "effects": [{"sends": "notification/lending.due-notice", "timing": "async"}], "onFailure": {"mode": "retry", "retry": {"maxAttempts": 3, "initialDelay": "PT1M", "maxDelay": "PT1H", "backoff": "exponential"}, "ifExhausted": "dead-letter", "deadLetter": {"after": "PT24H", "action": "Page the lending operator."}}}"""));

        Assert.Contains("dead-letter-incomplete", TestModel.Codes(model));
    }

    /// <summary>A retry failure handling with a dead letter and a runbook reports no dead-letter-incomplete.</summary>
    /// <proves>litespec/core/automation#keep-failure-handling-on-the-reaction-or-job</proves>
    [Fact]
    public void RetryWithDeadLetterAndRunbookPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-due", Path.Combine(temp.Path, "due.yaml"), """{"meaning": "A loan is due.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.remind-on-loan-due", Path.Combine(temp.Path, "remind.yaml"), """{"triggeredBy": ["domain-event/loan.loan-due"], "effects": [{"sends": "notification/lending.due-notice", "timing": "async"}], "onFailure": {"mode": "retry", "retry": {"maxAttempts": 3, "initialDelay": "PT1M", "maxDelay": "PT1H", "backoff": "exponential"}, "ifExhausted": "dead-letter", "deadLetter": {"after": "PT24H", "action": "Page the lending operator."}, "runbook": "runbook/lending.dead-letter-recovery"}}"""));

        Assert.DoesNotContain("dead-letter-incomplete", TestModel.Codes(model));
    }

    /// <summary>A received integration event no reaction, process or read model consumes reports integration-event-unused.</summary>
    /// <proves>litespec/core/automation#trigger-every-reaction-from-its-declared-events</proves>
    [Fact]
    public void ReceivedEventWithoutConsumerReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("integration-event", "integration-event/payment-settled", Path.Combine(temp.Path, "settled.yaml"), """{"direction": "receive", "eventType": "payment.settled", "source": "payment-gateway", "subject": "settlements", "via": "external-system/payment-gateway", "correlation": "settlementId", "fields": [{"name": "settlementId", "meaning": "The settlement.", "classification": "internal", "type": "text"}], "compatibility": "Additive changes only."}"""));

        Assert.Contains("integration-event-unused", TestModel.Codes(model));
    }

    /// <summary>A received integration event a reaction triggers on reports no integration-event-unused.</summary>
    /// <proves>litespec/core/automation#trigger-every-reaction-from-its-declared-events</proves>
    [Fact]
    public void ReceivedEventWithReactionConsumerPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("integration-event", "integration-event/payment-settled", Path.Combine(temp.Path, "settled.yaml"), """{"direction": "receive", "eventType": "payment.settled", "source": "payment-gateway", "subject": "settlements", "via": "external-system/payment-gateway", "correlation": "settlementId", "fields": [{"name": "settlementId", "meaning": "The settlement.", "classification": "internal", "type": "text"}], "compatibility": "Additive changes only."}"""),
            TestModel.Record("use-case", "use-case/lending.record-settlement", Path.Combine(temp.Path, "record.yaml"), """{"kind": "command"}"""),
            TestModel.Record("reaction", "reaction/lending.record-settlement-on-payment-settled", Path.Combine(temp.Path, "record-settlement.yaml"), """{"triggeredBy": ["integration-event/payment-settled"], "effects": [{"runs": "use-case/lending.record-settlement", "timing": "async"}]}"""));

        Assert.DoesNotContain("integration-event-unused", TestModel.Codes(model));
    }

    /// <summary>An integration event field typed unlike its translated domain event field reports contract-event-type-drift.</summary>
    /// <proves>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</proves>
    [Fact]
    public void ContractFieldTypeDriftReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-charged", Path.Combine(temp.Path, "charged.yaml"), """{"meaning": "A loan was charged.", "fields": [{"name": "amount", "type": "money"}]}"""),
            TestModel.Record("integration-event", "integration-event/loan-charged", Path.Combine(temp.Path, "loan-charged.yaml"), """{"direction": "send", "eventType": "loan.charged", "source": "library", "subject": "loans", "via": "external-system/mail-relay", "translates": "domain-event/loan.loan-charged", "fields": [{"name": "amount", "meaning": "The charge.", "classification": "internal", "type": "text"}], "compatibility": "Additive changes only."}"""));

        Assert.Contains("contract-event-type-drift", TestModel.Codes(model));
    }

    /// <summary>An integration event field identifying another record than its translated domain event field reports contract-event-type-drift.</summary>
    /// <proves>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</proves>
    [Fact]
    public void ContractFieldIdentifiesDriftReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-charged", Path.Combine(temp.Path, "charged.yaml"), """{"meaning": "A loan was charged.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}]}"""),
            TestModel.Record("integration-event", "integration-event/loan-charged", Path.Combine(temp.Path, "loan-charged.yaml"), """{"direction": "send", "eventType": "loan.charged", "source": "library", "subject": "loans", "via": "external-system/mail-relay", "translates": "domain-event/loan.loan-charged", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "internal", "type": "id", "identifies": "aggregate/lending.copy"}], "compatibility": "Additive changes only."}"""));

        Assert.Contains("contract-event-type-drift", TestModel.Codes(model));
    }

    /// <summary>An outbound personal field its external system declares in no processes entry reports integration-event-pii-undeclared.</summary>
    /// <proves>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</proves>
    [Fact]
    public void OutboundPersonalFieldWithoutDeclarationReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("external-system", "external-system/mail-relay", Path.Combine(temp.Path, "mail.yaml"), """{"summary": "The mail relay."}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-charged", Path.Combine(temp.Path, "charged.yaml"), """{"meaning": "A loan was charged.", "fields": [{"name": "borrowerEmail", "type": "text"}]}"""),
            TestModel.Record("integration-event", "integration-event/loan-charged", Path.Combine(temp.Path, "loan-charged.yaml"), """{"direction": "send", "eventType": "loan.charged", "source": "library", "subject": "loans", "via": "external-system/mail-relay", "translates": "domain-event/loan.loan-charged", "fields": [{"name": "borrowerEmail", "meaning": "The borrower mail address.", "classification": "personal", "type": "text"}], "compatibility": "Additive changes only."}"""));

        Assert.Contains("integration-event-pii-undeclared", TestModel.Codes(model));
    }

    /// <summary>An outbound personal field whose data class the external system declares in processes reports no integration-event-pii-undeclared.</summary>
    /// <proves>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</proves>
    [Fact]
    public void OutboundPersonalFieldDeclaredPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/lending.borrower", Path.Combine(temp.Path, "borrower.yaml"), """{"dataClasses": [{"name": "BorrowerContact", "classification": "personal", "fields": ["borrowerEmail"]}]}"""),
            TestModel.Record("external-system", "external-system/mail-relay", Path.Combine(temp.Path, "mail.yaml"), """{"summary": "The mail relay.", "processes": [{"aggregate": "aggregate/lending.borrower", "dataClass": "BorrowerContact"}]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-charged", Path.Combine(temp.Path, "charged.yaml"), """{"meaning": "A loan was charged.", "fields": [{"name": "borrowerEmail", "type": "text"}]}"""),
            TestModel.Record("integration-event", "integration-event/loan-charged", Path.Combine(temp.Path, "loan-charged.yaml"), """{"direction": "send", "eventType": "loan.charged", "source": "library", "subject": "loans", "via": "external-system/mail-relay", "translates": "domain-event/loan.loan-charged", "fields": [{"name": "borrowerEmail", "meaning": "The borrower mail address.", "classification": "personal", "type": "text"}], "compatibility": "Additive changes only."}"""));

        Assert.DoesNotContain("integration-event-pii-undeclared", TestModel.Codes(model));
    }

    /// <summary>Reaction Calling The Delivering Port Takes Its Sends Edge.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void ReactionCallingTheDeliveringPortTakesItsSendsEdge()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "SendDueReminderReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("notification", "notification/lending.loan-due", Path.Combine(temp.Path, "loan-due.yaml"), """{"via": "external-system/mail-relay"}"""),
            TestModel.Record("reaction", "reaction/lending.send-due-reminder", Path.Combine(temp.Path, "send-due-reminder.yaml"), """{"triggeredBy": ["domain-event/loan.loan-due"], "effects": [{"sends": "notification/lending.loan-due"}]}"""));
        var port = Path.Combine(temp.Path, "IMailRelay.cs");
        File.WriteAllText(port, "namespace Library.Lending.Ports.MailRelay;\n\npublic interface IMailRelay\n{\n}\n");
        model.Code.Elements.Add(Port("IMailRelay", port, "external-system/mail-relay"));
        model.Code.Reactions.Add(new CodeReaction(
            "SendDueReminderReaction", file, 3, null, "reaction/lending.send-due-reminder",
            Dispatches: [new CodeDispatch("calls", "SendAsync", "IMailRelay", file, 9)]));

        Assert.DoesNotContain("effect-undeclared", TestModel.Codes(model));
        Assert.DoesNotContain("effect-unimplemented", TestModel.Codes(model));
    }

    /// <summary>Reaction Calling Another Port Leaves Its Sends Edge Untaken.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void ReactionCallingAnotherPortLeavesItsSendsEdgeUntaken()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "SendDueReminderReaction.cs");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("notification", "notification/lending.loan-due", Path.Combine(temp.Path, "loan-due.yaml"), """{"via": "external-system/mail-relay"}"""),
            TestModel.Record("reaction", "reaction/lending.send-due-reminder", Path.Combine(temp.Path, "send-due-reminder.yaml"), """{"triggeredBy": ["domain-event/loan.loan-due"], "effects": [{"sends": "notification/lending.loan-due"}]}"""));
        var port = Path.Combine(temp.Path, "IEventBus.cs");
        File.WriteAllText(port, "namespace Library.Lending.Ports.EventBus;\n\npublic interface IEventBus\n{\n}\n");
        model.Code.Elements.Add(Port("IEventBus", port, "external-system/event-bus"));
        model.Code.Reactions.Add(new CodeReaction(
            "SendDueReminderReaction", file, 3, null, "reaction/lending.send-due-reminder",
            Dispatches: [new CodeDispatch("calls", "PublishAsync", "IEventBus", file, 9)]));

        Assert.Contains("effect-undeclared", TestModel.Codes(model));
        Assert.Contains("effect-unimplemented", TestModel.Codes(model));
    }

    /// <summary>Handler Calling A Declared Port Operation Takes Its Calls Edge.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void HandlerCallingADeclaredPortOperationTakesItsCallsEdge()
    {
        using var temp = WriteCallsConsumer();
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.Contains(model.Records, record => record.Id == "use-case/books.post-entry");
        var handler = Assert.Single(model.Code.Handlers, found => found.UseCaseId == "use-case/books.post-entry");
        var dispatch = Assert.Single(handler.Dispatches!);

        Assert.Equal("calls", dispatch.Verb);
        Assert.Equal("ReadReferenceRateAsync", dispatch.Target);
        Assert.Equal("IExchangeRateSource", dispatch.Detail);

        var codes = Checker.Check(model).Findings.Select(finding => finding.Code).ToList();

        Assert.DoesNotContain("effect-unimplemented", codes);
        Assert.DoesNotContain("effect-undeclared", codes);
    }

    /// <summary>An effect loop closing through a translation edge reports effect-loop-invalid, because a raised domain event reaches the module event that translates it and on to the reaction answering that module event.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughTranslationEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("module-event", "module-event/lending.loan-returned", Path.Combine(temp.Path, "returned.yaml"), """{"translates": "domain-event/loan.loan-returned", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["module-event/lending.loan-returned"], "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop closing through a read-model source edge reports effect-loop-invalid, because the domain event reaches the read model copying it and on through its module event to the reaction.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughReadModelSourceEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("read-model", "read-model/lending.loan-returned-view", Path.Combine(temp.Path, "view.yaml"), """{"fields": [{"from": "domain-event/loan.loan-returned"}]}"""),
            TestModel.Record("module-event", "module-event/lending.loan-returned-view", Path.Combine(temp.Path, "view-event.yaml"), """{"translates": "read-model/lending.loan-returned-view", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["module-event/lending.loan-returned-view"], "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop through a job effect with no bound reports effect-loop-invalid, because the unified graph carries job effects.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughJobEffectReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "effects": [{"runs": "job/lending.return-again", "timing": "async"}]}"""),
            TestModel.Record("job", "job/lending.return-again", Path.Combine(temp.Path, "job.yaml"), """{"effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop through a job effect whose retry states a maximum attempt count reports no effect-loop-invalid, because the retry count is the stated bound.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughJobEffectWithRetryBoundPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "effects": [{"runs": "job/lending.return-again", "timing": "async"}]}"""),
            TestModel.Record("job", "job/lending.return-again", Path.Combine(temp.Path, "job.yaml"), """{"effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}], "onFailure": {"mode": "retry", "retry": {"maxAttempts": 3, "initialDelay": "PT1M", "maxDelay": "PT1H", "backoff": "exponential"}, "ifExhausted": "dead-letter", "deadLetter": {"after": "PT24H", "action": "Page the lending operator."}, "surfacesIn": "entry-point/lending.failures"}}"""));

        Assert.DoesNotContain("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop closing through a sends edge reports effect-loop-invalid, because the unified graph carries sends into the event a reaction answers.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughSendsEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "effects": [{"sends": "integration-event/loan-returned", "timing": "async"}]}"""),
            TestModel.Record("integration-event", "integration-event/loan-returned", Path.Combine(temp.Path, "returned.yaml"), """{"direction": "send", "eventType": "loan.returned", "source": "library", "subject": "loans", "via": "external-system/mail-relay", "fields": [], "compatibility": "Additive changes only."}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["integration-event/loan-returned"], "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop closing through a calls edge reports effect-loop-invalid, because the unified graph carries calls to the use case raising the answered event.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopThroughCallsEdgeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "effects": [{"calls": "use-case/lending.log-return", "timing": "inline"}]}"""),
            TestModel.Record("use-case", "use-case/lending.log-return", Path.Combine(temp.Path, "log.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>A module event field typed unlike its translated domain event field reports contract-event-type-drift.</summary>
    /// <proves>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</proves>
    [Fact]
    public void ModuleEventFieldTypeDriftReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-charged", Path.Combine(temp.Path, "charged.yaml"), """{"meaning": "A loan was charged.", "fields": [{"name": "amount", "type": "money"}]}"""),
            TestModel.Record("module-event", "module-event/lending.loan-charged", Path.Combine(temp.Path, "loan-charged.yaml"), """{"translates": "domain-event/loan.loan-charged", "fields": [{"name": "amount", "type": "text"}]}"""));

        Assert.Contains("contract-event-type-drift", TestModel.Codes(model));
    }

    /// <summary>An outbound sensitive field its external system declares in no processes entry reports integration-event-pii-undeclared.</summary>
    /// <proves>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</proves>
    [Fact]
    public void OutboundSensitiveFieldWithoutDeclarationReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("external-system", "external-system/mail-relay", Path.Combine(temp.Path, "mail.yaml"), """{"summary": "The mail relay."}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-charged", Path.Combine(temp.Path, "charged.yaml"), """{"meaning": "A loan was charged.", "fields": [{"name": "borrowerHealthNote", "type": "text"}]}"""),
            TestModel.Record("integration-event", "integration-event/loan-charged", Path.Combine(temp.Path, "loan-charged.yaml"), """{"direction": "send", "eventType": "loan.charged", "source": "library", "subject": "loans", "via": "external-system/mail-relay", "translates": "domain-event/loan.loan-charged", "fields": [{"name": "borrowerHealthNote", "meaning": "The borrower health note.", "classification": "sensitive", "type": "text"}], "compatibility": "Additive changes only."}"""));

        Assert.Contains("integration-event-pii-undeclared", TestModel.Codes(model));
    }

    /// <summary>An outbound sensitive field whose data class another declared data class of the same aggregate does not cover reports integration-event-pii-undeclared, because processes declaring a different data class declares nothing for this field.</summary>
    /// <proves>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</proves>
    [Fact]
    public void OutboundSensitiveFieldInUndeclaredDataClassReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/lending.borrower", Path.Combine(temp.Path, "borrower.yaml"), """{"dataClasses": [{"name": "BorrowerContact", "classification": "personal", "fields": ["borrowerEmail"]}, {"name": "BorrowerIdentity", "classification": "sensitive", "fields": ["borrowerNumber"]}]}"""),
            TestModel.Record("external-system", "external-system/mail-relay", Path.Combine(temp.Path, "mail.yaml"), """{"summary": "The mail relay.", "processes": [{"aggregate": "aggregate/lending.borrower", "dataClass": "BorrowerContact"}]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-charged", Path.Combine(temp.Path, "charged.yaml"), """{"meaning": "A loan was charged.", "fields": [{"name": "borrowerNumber", "type": "text"}]}"""),
            TestModel.Record("integration-event", "integration-event/loan-charged", Path.Combine(temp.Path, "loan-charged.yaml"), """{"direction": "send", "eventType": "loan.charged", "source": "library", "subject": "loans", "via": "external-system/mail-relay", "translates": "domain-event/loan.loan-charged", "fields": [{"name": "borrowerNumber", "meaning": "The borrower number.", "classification": "sensitive", "type": "text"}], "compatibility": "Additive changes only."}"""));

        Assert.Contains("integration-event-pii-undeclared", TestModel.Codes(model));
    }

    /// <summary>A received integration event a process triggers on reports no integration-event-unused.</summary>
    /// <proves>litespec/core/automation#trigger-every-reaction-from-its-declared-events</proves>
    [Fact]
    public void ReceivedEventWithProcessConsumerPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("integration-event", "integration-event/payment-settled", Path.Combine(temp.Path, "settled.yaml"), """{"direction": "receive", "eventType": "payment.settled", "source": "payment-gateway", "subject": "settlements", "via": "external-system/payment-gateway", "correlation": "settlementId", "fields": [{"name": "settlementId", "meaning": "The settlement.", "classification": "internal", "type": "text"}], "compatibility": "Additive changes only."}"""),
            TestModel.Record("use-case", "use-case/lending.record-settlement", Path.Combine(temp.Path, "record.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.settlement", Path.Combine(temp.Path, "settlement.yaml"), """{"triggeredBy": "integration-event/payment-settled", "participants": ["module/lending"], "steps": [{"id": "record", "runs": "use-case/lending.record-settlement"}], "completesWith": {"runs": "use-case/lending.record-settlement"}}"""));

        Assert.DoesNotContain("integration-event-unused", TestModel.Codes(model));
    }

    /// <summary>A received integration event a read model copies a field from reports no integration-event-unused.</summary>
    /// <proves>litespec/core/automation#trigger-every-reaction-from-its-declared-events</proves>
    [Fact]
    public void ReceivedEventWithReadModelConsumerPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("integration-event", "integration-event/payment-settled", Path.Combine(temp.Path, "settled.yaml"), """{"direction": "receive", "eventType": "payment.settled", "source": "payment-gateway", "subject": "settlements", "via": "external-system/payment-gateway", "correlation": "settlementId", "fields": [{"name": "settlementId", "meaning": "The settlement.", "classification": "internal", "type": "text"}], "compatibility": "Additive changes only."}"""),
            TestModel.Record("read-model", "read-model/lending.settlement-view", Path.Combine(temp.Path, "view.yaml"), """{"fields": [{"from": "integration-event/payment-settled"}]}"""));

        Assert.DoesNotContain("integration-event-unused", TestModel.Codes(model));
    }

    /// <summary>A cross-module process with no trigger event and no tenant in its correlation key reports process-correlation-unscoped, because the tenant rule holds whether or not a trigger resolves.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void CrossModuleCorrelationWithoutTriggerReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/closure.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending", "module/reporting"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.Contains("process-correlation-unscoped", TestModel.Codes(model));
    }

    /// <summary>A single-module process whose completion command requires its own tenant while no step command does reports no process-correlation-unscoped, because only step commands decide the tenant rule.</summary>
    /// <proves>litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant</proves>
    [Fact]
    public void CompletionTenantCommandAlonePassesCorrelation()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-started", Path.Combine(temp.Path, "started.yaml"), """{"meaning": "A loan started.", "fields": [{"name": "loanId", "type": "text"}]}"""),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.close-loan", Path.Combine(temp.Path, "close.yaml"), """{"kind": "command", "access": {"grant": "permission/lending.close-copy", "tenant": "own"}}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"triggeredBy": "domain-event/loan.loan-started", "correlationKey": "loanId", "participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy"}], "completesWith": {"runs": "use-case/lending.close-loan"}}"""));

        Assert.DoesNotContain("process-correlation-unscoped", TestModel.Codes(model));
    }

    /// <summary>A retry dead letter stating after with no action reports dead-letter-incomplete, because a dead letter states both.</summary>
    /// <proves>litespec/core/automation#keep-failure-handling-on-the-reaction-or-job</proves>
    [Fact]
    public void RetryWithDeadLetterMissingActionReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("domain-event", "domain-event/loan.loan-due", Path.Combine(temp.Path, "due.yaml"), """{"meaning": "A loan is due.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.remind-on-loan-due", Path.Combine(temp.Path, "remind.yaml"), """{"triggeredBy": ["domain-event/loan.loan-due"], "effects": [{"sends": "notification/lending.due-notice", "timing": "async"}], "onFailure": {"mode": "retry", "retry": {"maxAttempts": 3, "initialDelay": "PT1M", "maxDelay": "PT1H", "backoff": "exponential"}, "ifExhausted": "dead-letter", "deadLetter": {"after": "PT24H"}, "surfacesIn": "entry-point/lending.failures"}}"""));

        Assert.Contains("dead-letter-incomplete", TestModel.Codes(model));
    }

    /// <summary>An effect loop whose reaction states only a top-level maxHops reports effect-loop-invalid, because no schema field states that bound.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopWithTopLevelMaxHopsReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "maxHops": 3, "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>An effect loop whose reaction states only a top-level maxAttempts reports effect-loop-invalid, because the bound stands in onFailure retry, not at the top level.</summary>
    /// <proves>litespec/core/principles#end-every-effect-cycle-in-a-domain-event</proves>
    [Fact]
    public void EffectLoopWithTopLevelMaxAttemptsReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.return-copy", Path.Combine(temp.Path, "return.yaml"), """{"kind": "command", "raises": ["domain-event/loan.loan-returned"]}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was returned.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.return-again-on-loan-returned", Path.Combine(temp.Path, "again.yaml"), """{"triggeredBy": ["domain-event/loan.loan-returned"], "maxAttempts": 3, "effects": [{"runs": "use-case/lending.return-copy", "timing": "async"}]}"""));

        Assert.Contains("effect-loop-invalid", TestModel.Codes(model));
    }

    /// <summary>Writes a consumer where a handler holds a marked port in a field and calls its operation for a declared calls edge.</summary>
    /// <returns>The temporary folder holding the consumer.</returns>
    static TempFolder WriteCallsConsumer()
    {
        var temp = TestCli.Temp("checks");

        try
        {
            WriteFile(temp.Path, ".litespec/project.yaml", """
                {
                  "project": {
                    "name": "Effect Fixture"
                  },
                  "size": "small",
                  "shape": "server",
                  "stacks": [
                    "dotnet"
                  ],
                  "layers": {"intent": "litespec", "behavior": "litespec", "implementation": "litespec", "proof": "litespec"},
                  "reviewedLiteSpecVersion": "7.0.0",
                  "owners": [
                    "books-team"
                  ],
                  "paths": {
                    "docs": ".litespec",
                    "behaviorDocs": ".litespec/behavior",
                    "glossary": ".litespec/glossary.yaml",
                    "testRoots": [
                      "apps/api/tests"
                    ],
                    "frontends": []
                  },
                  "stackConfig": {
                    "dotnet": {
                      "modules": "apps/api/src/Modules/*",
                      "kernel": "apps/api/src/Library.Kernel",
                      "platform": "apps/api/src/Library.Platform"
                    }
                  }
                }
                """);
            WriteFile(temp.Path, ".litespec/glossary.yaml", """
                schemaVersion: 2
                terms: []
                mannered: []
                """);
            TestRecords.Write(temp.Path, ".litespec/behavior/modules/books/aggregates/entries/use-cases/post-entry/post-entry.yaml", """
                {
                  "type": "use-case",
                  "id": "use-case/books.post-entry",
                  "title": "Post entry",
                  "kind": "command",
                  "access": {"grant": "permission/post-entry", "tenant": "own"},
                  "steps": [{"statement": "The bookkeeper posts the entry in the day's currency."}],
                  "effects": [{"calls": "external-system/exchange-rate-source#read-reference-rate", "timing": "after-commit"}]
                }
                """);
            TestRecords.Explain(temp.Path, ".litespec/behavior/modules/books/aggregates/entries/use-cases/post-entry/post-entry.md", """
                # Post entry

                The bookkeeper posts the entry.
                """);
            TestRecords.Write(temp.Path, ".litespec/behavior/modules/books/external-systems/exchange-rate-source/exchange-rate-source.yaml", """
                {
                  "type": "external-system",
                  "id": "external-system/exchange-rate-source",
                  "title": "Exchange rate source",
                  "summary": "The reference rates the books convert foreign entries with.",
                  "vendor": "RatesFeed",
                  "represents": "actor/rates-feed"
                }
                """);
            TestRecords.Explain(temp.Path, ".litespec/behavior/modules/books/external-systems/exchange-rate-source/exchange-rate-source.md", """
                # Exchange rate source

                The reference rates the books convert with.
                """);
            WriteFile(temp.Path, "apps/api/src/Modules/Library.Books/Ports/ExchangeRateSource/IExchangeRateSource.cs", """
                namespace Library.Books.Ports.ExchangeRateSource;

                /// <implements>external-system/exchange-rate-source</implements>
                public interface IExchangeRateSource
                {
                    Task<decimal> ReadReferenceRateAsync(string currency, CancellationToken cancellationToken);
                }
                """);
            WriteFile(temp.Path, "apps/api/src/Modules/Library.Books/Application/Entries/PostEntry/PostEntryCommandHandler.cs", """
                namespace Library.Books.Application.Entries.PostEntry;

                /// <implements>use-case/books.post-entry</implements>
                public sealed class PostEntryCommandHandler(
                    IEntryRepository entries,
                    IExchangeRateSource exchangeRates) : ICommandHandler<PostEntryCommand>
                {
                    private readonly IExchangeRateSource _exchangeRates = exchangeRates;

                    public async Task HandleAsync(PostEntryCommand command, CancellationToken cancellationToken)
                    {
                        var rate = await _exchangeRates.ReadReferenceRateAsync(command.Currency, cancellationToken);
                    }
                }
                """);
            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }

    /// <summary>DispatchReader recognizes commands created via ForSystem and Create tuple deconstructions and dispatch wrappers.</summary>
    /// <param name="body">The handler method body under test.</param>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Theory]
    [InlineData("var (command, settings) = PostEntryCommand.ForSystem(tenantId, key);\nawait _commandMediator.SendAsync(command, settings, cancellationToken);")]
    [InlineData("var (command, settings) = PostEntryCommandDispatch.ForSystem(tenantId, key);\nawait _commandMediator.SendAsync(command, settings, cancellationToken);")]
    [InlineData("(var command, var settings) = PostEntryCommandDispatch.Create(tenantId, key);\nawait _commandMediator.SendAsync(command, settings, cancellationToken);")]
    [InlineData("var dispatch = PostEntryCommandDispatch.ForSystem(tenantId, key);\nawait _commandMediator.SendAsync(dispatch.Command, dispatch.Settings, cancellationToken);")]
    public void DispatchReaderRecognizesForSystemAndCreateCommandTuples(string body)
    {
        var source = $$"""
            namespace Library.Books.Application.Reactions.OnEntryApproved;

            /// <implements>reaction/books.post-on-approved</implements>
            internal sealed class PostOnApprovedHandler(ICommandMediator commandMediator)
            {
                private readonly ICommandMediator _commandMediator = commandMediator;

                public async Task HandleAsync(Guid tenantId, string key, CancellationToken cancellationToken)
                {
                    {{body}}
                }
            }
            """;

        var tree = CSharpSyntaxTree.ParseText(source, path: "PostOnApprovedHandler.cs", cancellationToken: TestContext.Current.CancellationToken);
        var declaration = tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<ClassDeclarationSyntax>().Single();
        var dispatches = DispatchReader.DispatchesOf(
            declaration,
            tree,
            "PostOnApprovedHandler.cs",
            new Dictionary<string, List<CalledMethod>>(StringComparer.Ordinal),
            new QualifiedKinds(new Dictionary<string, List<DeclaredType>>(StringComparer.Ordinal)));

        var dispatch = Assert.Single(dispatches);
        Assert.Equal("runs", dispatch.Verb);
        Assert.Equal("PostEntryCommand", dispatch.Target);
    }

    static void WriteFile(string root, string relative, string text)
    {
        var destination = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.WriteAllText(destination, text);
    }

    /// <summary>One port interface carrying one implements mark for its external system.</summary>
    /// <param name="class">The interface name carrying the mark.</param>
    /// <param name="file">The file the interface sits in.</param>
    /// <param name="recordId">The external-system id the mark names.</param>
    /// <returns>The marked port element.</returns>
    static MarkedElement Port(string @class, string file, string recordId) =>
        new(CodeKind.Port, @class, null, file, 3, [new CodeMark(recordId, MarkStyle.Xml, MarkVerb.Implements, file, 1)], InTests: false);
}
