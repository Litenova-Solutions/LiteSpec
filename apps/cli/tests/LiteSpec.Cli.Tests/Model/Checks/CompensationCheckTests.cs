using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the compensation checks against hand-built models: a compensating reaction names a command it does not run, answers an event the undone step does not raise, a committed inline or after-commit effect states its compensation, and each process step states the command that compensates it.</summary>
public sealed class CompensationCheckTests
{
    /// <summary>The finding codes the compensation checks report.</summary>
    static readonly string[] CompensationCodes = ["compensation-target-invalid", "compensation-trigger-invalid"];

    /// <summary>A compensating reaction naming a command it does not run, answering the later failure, reports no compensation finding.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void CompensatingReactionWithACommandTargetAndAFailureTriggerPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command", "raises": ["domain-event/reservation.reserved"]}"""),
            TestModel.Record("use-case", "use-case/lending.record-charge-failure", Path.Combine(temp.Path, "failure.yaml"), """{"kind": "command", "raises": ["domain-event/charge.charge-failed"]}"""),
            TestModel.Record("use-case", "use-case/lending.release-copy", Path.Combine(temp.Path, "release.yaml"), """{"kind": "command"}"""),
            TestModel.Record("domain-event", "domain-event/reservation.reserved", Path.Combine(temp.Path, "reserved.yaml"), """{"meaning": "A copy was reserved.", "fields": []}"""),
            TestModel.Record("domain-event", "domain-event/charge.charge-failed", Path.Combine(temp.Path, "failed.yaml"), """{"meaning": "The charge failed.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.release-copy-on-charge-failed", Path.Combine(temp.Path, "compensate.yaml"), """{"triggeredBy": ["domain-event/charge.charge-failed"], "effects": [{"runs": "use-case/lending.release-copy", "timing": "async"}], "compensates": "use-case/lending.reserve-copy"}"""));

        Assert.DoesNotContain(TestModel.Codes(model), code => CompensationCodes.Contains(code, StringComparer.Ordinal));
    }

    /// <summary>A reaction without compensates reports no compensation finding.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void ReactionWithoutCompensatesPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.notify-overdue", Path.Combine(temp.Path, "notify.yaml"), """{"kind": "command"}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-borrowed", Path.Combine(temp.Path, "loan.yaml"), """{"meaning": "A copy was lent.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.remind-overdue-on-loan-due", Path.Combine(temp.Path, "remind.yaml"), """{"triggeredBy": ["domain-event/loan.loan-borrowed"], "effects": [{"runs": "use-case/lending.notify-overdue", "timing": "async"}]}"""));

        Assert.DoesNotContain(TestModel.Codes(model), code => CompensationCodes.Contains(code, StringComparer.Ordinal));
    }

    /// <summary>Compensates naming a query reports compensation-target-invalid, because only a command commits a step.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void CompensatesNamingAQueryReportsTargetInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.list-copies", Path.Combine(temp.Path, "list.yaml"), """{"kind": "query"}"""),
            TestModel.Record("use-case", "use-case/lending.release-copy", Path.Combine(temp.Path, "release.yaml"), """{"kind": "command"}"""),
            TestModel.Record("domain-event", "domain-event/charge.charge-failed", Path.Combine(temp.Path, "failed.yaml"), """{"meaning": "The charge failed.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.release-copy-on-charge-failed", Path.Combine(temp.Path, "compensate.yaml"), """{"triggeredBy": ["domain-event/charge.charge-failed"], "effects": [{"runs": "use-case/lending.release-copy", "timing": "async"}], "compensates": "use-case/lending.list-copies"}"""));

        Assert.Contains("compensation-target-invalid", TestModel.Codes(model));
    }

    /// <summary>Compensates naming the use case the reaction runs reports compensation-target-invalid, because the reaction would redo the step instead of undoing it.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void CompensatesNamingTheRunUseCaseReportsTargetInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command", "raises": ["domain-event/reservation.reserved"]}"""),
            TestModel.Record("domain-event", "domain-event/charge.charge-failed", Path.Combine(temp.Path, "failed.yaml"), """{"meaning": "The charge failed.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.reserve-copy-on-charge-failed", Path.Combine(temp.Path, "compensate.yaml"), """{"triggeredBy": ["domain-event/charge.charge-failed"], "effects": [{"runs": "use-case/lending.reserve-copy", "timing": "async"}], "compensates": "use-case/lending.reserve-copy"}"""));

        Assert.Contains("compensation-target-invalid", TestModel.Codes(model));
    }

    /// <summary>A compensating reaction answering an event the compensated use case raises reports compensation-trigger-invalid.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void TriggerRaisedByTheCompensatedUseCaseReportsTriggerInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command", "raises": ["domain-event/reservation.reserved"]}"""),
            TestModel.Record("use-case", "use-case/lending.release-copy", Path.Combine(temp.Path, "release.yaml"), """{"kind": "command"}"""),
            TestModel.Record("domain-event", "domain-event/reservation.reserved", Path.Combine(temp.Path, "reserved.yaml"), """{"meaning": "A copy was reserved.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.release-copy-on-reserved", Path.Combine(temp.Path, "compensate.yaml"), """{"triggeredBy": ["domain-event/reservation.reserved"], "effects": [{"runs": "use-case/lending.release-copy", "timing": "async"}], "compensates": "use-case/lending.reserve-copy"}"""));

        Assert.Contains("compensation-trigger-invalid", TestModel.Codes(model));
    }

    /// <summary>Compensates naming no written record reports reference-unknown through the citation checks.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void CompensatesNamingAnUnknownUseCaseReportsReferenceUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.release-copy", Path.Combine(temp.Path, "release.yaml"), """{"kind": "command"}"""),
            TestModel.Record("domain-event", "domain-event/charge.charge-failed", Path.Combine(temp.Path, "failed.yaml"), """{"meaning": "The charge failed.", "fields": []}"""),
            TestModel.Record("reaction", "reaction/lending.release-copy-on-charge-failed", Path.Combine(temp.Path, "compensate.yaml"), """{"triggeredBy": ["domain-event/charge.charge-failed"], "effects": [{"runs": "use-case/lending.release-copy", "timing": "async"}], "compensates": "use-case/lending.no-such-step"}"""));

        Assert.Contains("reference-unknown", TestModel.Codes(model));
    }

    /// <summary>An after-commit send with no compensation reports compensation-missing, because the send commits outside the transaction that could undo it.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void AfterCommitSendWithoutCompensationReportsCompensationMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.send-due-notice", Path.Combine(temp.Path, "send.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.due-notice", "timing": "after-commit"}]}"""),
            TestModel.Record("notification", "notification/lending.due-notice", Path.Combine(temp.Path, "notice.yaml"), """{"via": "external-system/mail-relay"}"""));

        Assert.Contains("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>An inline call with a stated compensation reports no compensation-missing.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void InlineCallWithCompensationPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.charge-fee", Path.Combine(temp.Path, "charge.yaml"), """{"kind": "command", "effects": [{"calls": "external-system/payment-gateway#charge", "timing": "inline", "compensation": "Refund the charge through the gateway."}]}"""));

        Assert.DoesNotContain("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>An async send with no compensation reports no compensation-missing, because an async effect commits in its own work either way.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void AsyncSendWithoutCompensationPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.send-due-notice", Path.Combine(temp.Path, "send.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.due-notice", "timing": "async"}]}"""),
            TestModel.Record("notification", "notification/lending.due-notice", Path.Combine(temp.Path, "notice.yaml"), """{"via": "external-system/mail-relay"}"""));

        Assert.DoesNotContain("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>A process step with no compensatedBy reports compensation-missing, because a failed later step cannot undo it.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void ProcessStepWithoutCompensatedByReportsCompensationMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.release-copy", Path.Combine(temp.Path, "release.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.charge-card", Path.Combine(temp.Path, "charge.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.refund-card", Path.Combine(temp.Path, "refund.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy", "compensatedBy": "use-case/lending.release-copy"}, {"id": "charge", "runs": "use-case/lending.charge-card", "after": ["reserve"]}], "completesWith": {"runs": "use-case/lending.refund-card"}}"""));

        Assert.Contains("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>Process steps that each state a compensating command report no compensation-missing.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void ProcessStepsWithCompensatedByPass()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.release-copy", Path.Combine(temp.Path, "release.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.charge-card", Path.Combine(temp.Path, "charge.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.refund-card", Path.Combine(temp.Path, "refund.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy", "compensatedBy": "use-case/lending.release-copy"}, {"id": "charge", "runs": "use-case/lending.charge-card", "after": ["reserve"], "compensatedBy": "use-case/lending.refund-card"}], "completesWith": {"runs": "use-case/lending.charge-card"}}"""));

        Assert.DoesNotContain("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>A process step compensated by its own run command reports compensation-missing, because compensation undoes the step in reverse order with another command.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void ProcessStepCompensatedByItselfReportsCompensationMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy", "compensatedBy": "use-case/lending.reserve-copy"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.Contains("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>A tenant-erasure process step with no compensatedBy reports no compensation-missing, because erasure undoes for good and states none.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void TenantErasureProcessStepWithoutCompensatedByPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.erase-borrower", Path.Combine(temp.Path, "erase.yaml"), """{"kind": "command"}"""),
            TestModel.Record("process", "process/lending.borrower-departure", Path.Combine(temp.Path, "departure.yaml"), """{"erases": "tenant", "participants": ["module/lending"], "steps": [{"id": "erase", "runs": "use-case/lending.erase-borrower"}], "completesWith": {"runs": "use-case/lending.erase-borrower"}}"""));

        Assert.DoesNotContain("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>An after-commit call with no compensation reports compensation-missing, because the call commits outside the transaction that could undo it.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void AfterCommitCallWithoutCompensationReportsCompensationMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.charge-fee", Path.Combine(temp.Path, "charge.yaml"), """{"kind": "command", "effects": [{"calls": "external-system/payment-gateway#charge", "timing": "after-commit"}]}"""));

        Assert.Contains("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>An inline send with no compensation reports compensation-missing, because the send leaves inside the commit that could undo it.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void InlineSendWithoutCompensationReportsCompensationMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.send-due-notice", Path.Combine(temp.Path, "send.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.due-notice", "timing": "inline"}]}"""),
            TestModel.Record("notification", "notification/lending.due-notice", Path.Combine(temp.Path, "notice.yaml"), """{"via": "external-system/mail-relay"}"""));

        Assert.Contains("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>A query use case with inline and after-commit effects reports no compensation-missing, because a query commits nothing.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void QueryInlineAndAfterCommitEffectsPass()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.read-loan-status", Path.Combine(temp.Path, "read.yaml"), """{"kind": "query", "effects": [{"sends": "notification/lending.due-notice", "timing": "inline"}, {"calls": "external-system/payment-gateway#charge", "timing": "after-commit"}]}"""),
            TestModel.Record("notification", "notification/lending.due-notice", Path.Combine(temp.Path, "notice.yaml"), """{"via": "external-system/mail-relay"}"""));

        Assert.DoesNotContain("compensation-missing", TestModel.Codes(model));
    }

    /// <summary>A process step compensated by a query reports compensation-missing, because compensation runs a command use case.</summary>
    /// <proves>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</proves>
    [Fact]
    public void ProcessStepCompensatedByAQueryReportsCompensationMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.reserve-copy", Path.Combine(temp.Path, "reserve.yaml"), """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.read-loan", Path.Combine(temp.Path, "read.yaml"), """{"kind": "query"}"""),
            TestModel.Record("process", "process/lending.checkout", Path.Combine(temp.Path, "checkout.yaml"), """{"participants": ["module/lending"], "steps": [{"id": "reserve", "runs": "use-case/lending.reserve-copy", "compensatedBy": "use-case/lending.read-loan"}], "completesWith": {"runs": "use-case/lending.reserve-copy"}}"""));

        Assert.Contains("compensation-missing", TestModel.Codes(model));
    }
}
