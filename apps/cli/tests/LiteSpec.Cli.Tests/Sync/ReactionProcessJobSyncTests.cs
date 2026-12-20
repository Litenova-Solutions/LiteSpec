using System.Reflection;
using System.Runtime.Loader;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves <c>reaction-dispatch</c> sync generates compilable, executable sealed reaction handlers,
///     process orchestrators/state, and recurring job schedules/dispatchers, fails loudly on unmatched
///     required inputs, and pairs cleanly with <c>litespec scaffold</c>.
/// </summary>
public sealed class ReactionProcessJobSyncTests
{
    /// <summary>
    ///     Multi-trigger and multi-effect reactions emit one sealed handler per trigger with every
    ///     declared <c>runs</c>/<c>onRefusal</c> effect, <c>from</c> mappings, tenant identity, and
    ///     idempotency key forwarding, and compile and execute cleanly.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task MultiTriggerAndMultiEffectReactionGeneratesCompiledAndExecutableHandlers()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var loanTransferredEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-transferred",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-transferred", "loan-transferred.yaml"),
            """
            {
              "title": "Loan Transferred",
              "summary": "Raised when a loan transfers to another reader.",
              "fields": [
                {"name": "fromLoanId", "type": "id", "identifies": "aggregate/lending.loan", "meaning": "The source loan.", "required": true},
                {"name": "borrowedCopyId", "type": "id", "identifies": "aggregate/lending.copy", "meaning": "The copy.", "required": true},
                {"name": "termDays", "type": "integer", "meaning": "Extension term in days.", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "meaning": "The owning tenant.", "required": true}
              ]
            }
            """);

        var loanBorrowedWithTerm = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "summary": "Raised when a copy is borrowed.",
              "fields": [
                {"name": "fromLoanId", "type": "id", "identifies": "aggregate/lending.loan", "meaning": "The loan.", "required": true},
                {"name": "borrowedCopyId", "type": "id", "identifies": "aggregate/lending.copy", "meaning": "The copy.", "required": true},
                {"name": "termDays", "type": "integer", "meaning": "Term days.", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "meaning": "The owning tenant.", "required": true}
              ]
            }
            """);

        var placeHoldCmd = TestModel.Record(
            "use-case",
            "use-case/lending.place-hold",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "use-cases", "place-hold", "place-hold.yaml"),
            """
            {
              "title": "Place Hold",
              "kind": "command",
              "access": {"grant": "permission/place-hold", "tenant": "own"},
              "inputs": [
                {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "meaning": "Copy."},
                {"name": "note", "type": "text", "required": false, "origin": "caller", "meaning": "Note."}
              ],
              "idempotency": {"mode": "none", "reason": "Follow-up holds are scoped by reaction key."}
            }
            """);

        var extendLoanCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "access": {"grant": "permission/borrow-copy", "tenant": "own"},
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Days."}
              ],
              "idempotency": {"mode": "key", "key": "extend:{loanId}"}
            }
            """);

        var refusalCmd = TestModel.Record(
            "use-case",
            "use-case/lending.record-extension-refusal",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "record-extension-refusal", "record-extension-refusal.yaml"),
            """
            {
              "title": "Record Extension Refusal",
              "kind": "command",
              "access": {"grant": "permission/borrow-copy", "tenant": "own"},
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "refusalCode", "type": "text", "required": true, "origin": "caller", "meaning": "Code."},
                {"name": "reason", "type": "text", "required": true, "origin": "caller", "meaning": "Reason."}
              ]
            }
            """);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.follow-up-circulation",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "follow-up-circulation", "follow-up-circulation.yaml"),
            """
            {
              "title": "Follow Up Circulation",
              "triggeredBy": [
                "domain-event/loan.loan-borrowed",
                "domain-event/loan.loan-transferred"
              ],
              "effects": [
                {
                  "runs": "use-case/lending.place-hold",
                  "from": {
                    "copyId": "borrowedCopyId"
                  }
                },
                {
                  "runs": "use-case/lending.extend-loan",
                  "onRefusal": "use-case/lending.record-extension-refusal",
                  "from": {
                    "loanId": "fromLoanId",
                    "days": "termDays"
                  }
                }
              ],
              "idempotency": {
                "mode": "key",
                "key": "circulation:{borrowedCopyId}:{fromLoanId}"
              }
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            HoldAggregateRecord(temp.Path),
            CopyAggregateRecord(temp.Path),
            loanBorrowedWithTerm,
            loanTransferredEvent,
            placeHoldCmd,
            extendLoanCmd,
            refusalCmd,
            reaction);

        var plan = BuildPlan(model);
        var repeat = BuildPlan(model);

        Assert.Empty(plan.Errors);
        Assert.Equal(plan.Files, repeat.Files);
        Assert.Equal(2, plan.Files.Count);

        var borrowedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("FollowUpCirculationOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
        var transferredFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("FollowUpCirculationOnLoanTransferredEventHandler.generated.cs", StringComparison.Ordinal));

        Assert.Contains("internal sealed class FollowUpCirculationOnLoanBorrowedEventHandler : IEventHandler<LoanLoanBorrowedDomainEvent>", borrowedFile.Content);
        Assert.Contains("internal sealed class FollowUpCirculationOnLoanTransferredEventHandler : IEventHandler<LoanLoanTransferredDomainEvent>", transferredFile.Content);
        Assert.DoesNotContain("partial class", borrowedFile.Content);
        Assert.DoesNotContain("partial class", transferredFile.Content);
        Assert.Contains("new PlaceHoldCommand(@event.BorrowedCopyId, default)", borrowedFile.Content);
        Assert.Contains("new ExtendLoanCommand(@event.FromLoanId, @event.TermDays)", borrowedFile.Content);
        Assert.Contains("new RecordExtensionRefusalCommand(@event.FromLoanId, refusal.Code, refusal.Message)", borrowedFile.Content);
        Assert.Contains("Identity = ExecutionIdentity.System with { TenantId = $\"{@event.TenantId}\" }", borrowedFile.Content);
        Assert.Contains("[nameof(SuppliedIdempotencyKey)] = new SuppliedIdempotencyKey($\"circulation:{@event.BorrowedCopyId}:{@event.FromLoanId}\")", borrowedFile.Content);
        Assert.DoesNotContain("partial void", borrowedFile.Content);
        Assert.DoesNotContain("ShouldSkip", borrowedFile.Content);
        Assert.DoesNotContain("HandleCustomEffects", borrowedFile.Content);

        var supportCode = RuntimeContractsStub("""
            namespace Library.Lending.Domain.Loans.Identifiers { public readonly record struct LoanId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Copies.Identifiers { public readonly record struct CopyId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Tenancy.Domain.Tenants.Identifiers { public readonly record struct TenantId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Loans.Events
            {
                using Library.Lending.Domain.Copies.Identifiers;
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Tenancy.Domain.Tenants.Identifiers;
                public sealed record LoanLoanBorrowedDomainEvent(LoanId FromLoanId, CopyId BorrowedCopyId, int TermDays, TenantId TenantId) : LiteBus.Events.Abstractions.IEvent;
                public sealed record LoanLoanTransferredDomainEvent(LoanId FromLoanId, CopyId BorrowedCopyId, int TermDays, TenantId TenantId) : LiteBus.Events.Abstractions.IEvent;
            }
            namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Inputs
            {
                using Library.Lending.Domain.Copies.Identifiers;
                internal sealed record PlaceHoldCommand(CopyId CopyId, string? Note) : LiteBus.Commands.Abstractions.ICommand;
            }
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                internal sealed record ExtendLoanCommand(LoanId LoanId, int Days) : LiteBus.Commands.Abstractions.ICommand;
            }
            namespace Library.Lending.Application.UseCases.Loans.RecordExtensionRefusal.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                internal sealed record RecordExtensionRefusalCommand(LoanId LoanId, string RefusalCode, string Reason) : LiteBus.Commands.Abstractions.ICommand;
            }
            """);

        var assembly = CompileProbe("ReactionMultiProbe", supportCode, borrowedFile.Content, transferredFile.Content);
        var mediator = CreateMediatorInstance(assembly, out var dispatched);
        var loanId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var loanIdVal = CreateTypedId(assembly, "Library.Lending.Domain.Loans.Identifiers.LoanId", loanId);
        var copyIdVal = CreateTypedId(assembly, "Library.Lending.Domain.Copies.Identifiers.CopyId", copyId);
        var tenantIdVal = CreateTypedId(assembly, "Library.Tenancy.Domain.Tenants.Identifiers.TenantId", tenantId);

        var borrowedEvtType = assembly.GetType("Library.Lending.Domain.Loans.Events.LoanLoanBorrowedDomainEvent")!;
        var borrowedEvt = Activator.CreateInstance(borrowedEvtType, loanIdVal, copyIdVal, 14, tenantIdVal)!;

        var handlerType = assembly.GetType("Library.Lending.Application.Reactions.OnLoanBorrowed.FollowUpCirculationOnLoanBorrowedEventHandler")!;
        var handler = Activator.CreateInstance(handlerType, mediator)!;
        await InvokeTask(handlerType.GetMethod("HandleAsync")!, handler, borrowedEvt, CancellationToken.None);

        Assert.Equal(2, dispatched.Count);
        Assert.Equal("PlaceHoldCommand", dispatched[0].CommandType.Name);
        Assert.Equal(tenantId.ToString(), dispatched[0].TenantId);
        Assert.Equal($"circulation:{copyIdVal}:{loanIdVal}", dispatched[0].IdempotencyKey);
        Assert.Equal("ExtendLoanCommand", dispatched[1].CommandType.Name);
        Assert.Equal(14, dispatched[1].Command.GetType().GetProperty("Days")!.GetValue(dispatched[1].Command));

        // Now configure mediator to refuse ExtendLoanCommand and verify onRefusal dispatch.
        dispatched.Clear();
        SetRefusalCommandName(mediator, "ExtendLoanCommand", "lending.past-due", "Cannot extend overdue loan.");
        await InvokeTask(handlerType.GetMethod("HandleAsync")!, handler, borrowedEvt, CancellationToken.None);

        Assert.Equal(3, dispatched.Count);
        Assert.Equal("PlaceHoldCommand", dispatched[0].CommandType.Name);
        Assert.Equal("ExtendLoanCommand", dispatched[1].CommandType.Name);
        Assert.Equal("RecordExtensionRefusalCommand", dispatched[2].CommandType.Name);
        Assert.Equal("lending.past-due", dispatched[2].Command.GetType().GetProperty("RefusalCode")!.GetValue(dispatched[2].Command));
        Assert.Equal("Cannot extend overdue loan.", dispatched[2].Command.GetType().GetProperty("Reason")!.GetValue(dispatched[2].Command));
    }

    /// <summary>
    ///     Reactions with unmatched required inputs, invalid <c>from</c> paths, or uncarried
    ///     idempotency key placeholders fail sync via <c>plan.Errors</c> without emitting throw stubs.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionWithUnmatchedRequiredInputOrBadMappingFailsSyncWithoutThrowStubs()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Required days."}
              ]
            }
            """);

        // Case 1: missing required 'days' input
        var missingInputReaction = TestModel.Record(
            "reaction",
            "reaction/lending.auto-extend",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "auto-extend", "auto-extend.yaml"),
            """
            {
              "title": "Auto Extend",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"runs": "use-case/lending.extend-loan"}]
            }
            """);

        var planMissing = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            borrowedEvent,
            extendCmd,
            missingInputReaction));

        Assert.NotEmpty(planMissing.Errors);
        Assert.Contains(planMissing.Errors, error => error.Contains("days", StringComparison.Ordinal) && error.Contains("auto-extend", StringComparison.Ordinal));
        Assert.DoesNotContain(planMissing.Files, file => file.Content.Contains("throw new", StringComparison.Ordinal));

        // Case 2: invalid 'from' mapping
        var badFromReaction = TestModel.Record(
            "reaction",
            "reaction/lending.bad-from",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "bad-from", "bad-from.yaml"),
            """
            {
              "title": "Bad From",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [
                {
                  "runs": "use-case/lending.extend-loan",
                  "from": {"days": "missingField"}
                }
              ]
            }
            """);

        var planBadFrom = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            borrowedEvent,
            extendCmd,
            badFromReaction));

        Assert.NotEmpty(planBadFrom.Errors);
        Assert.Contains(planBadFrom.Errors, error => error.Contains("missingField", StringComparison.Ordinal));

        // Case 3: uncarried idempotency placeholder
        var placeHoldEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            borrowedEvent.File,
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "days", "type": "integer", "required": true}
              ]
            }
            """);

        var badKeyReaction = TestModel.Record(
            "reaction",
            "reaction/lending.bad-key",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "bad-key", "bad-key.yaml"),
            """
            {
              "title": "Bad Key",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"runs": "use-case/lending.extend-loan"}],
              "idempotency": {"mode": "key", "key": "k:{notOnEvent}"}
            }
            """);

        var planBadKey = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            placeHoldEvent,
            extendCmd,
            badKeyReaction));

        Assert.NotEmpty(planBadKey.Errors);
        Assert.Contains(planBadKey.Errors, error => error.Contains("notOnEvent", StringComparison.Ordinal));

        // Case 4: CLI sync fails with exit code 1 when writing missing input to disk
        File.WriteAllText(
            borrowedEvent.File,
            """
            type: domain-event
            id: domain-event/loan.loan-borrowed
            title: Loan Borrowed
            summary: Borrowed.
            fields:
            - name: loanId
              type: id
              identifies: aggregate/lending.loan
              meaning: The loan.
              required: true
            """);
        Directory.CreateDirectory(Path.GetDirectoryName(missingInputReaction.File)!);
        File.WriteAllText(
            missingInputReaction.File,
            """
            type: reaction
            id: reaction/lending.auto-extend
            title: Auto Extend
            summary: Extends loan.
            triggeredBy:
            - domain-event/loan.loan-borrowed
            effects:
            - runs: use-case/lending.extend-loan
            """);
        Directory.CreateDirectory(Path.GetDirectoryName(extendCmd.File)!);
        File.WriteAllText(
            extendCmd.File,
            """
            type: use-case
            id: use-case/lending.extend-loan
            title: Extend loan
            kind: command
            access:
              grant: permission/borrow-copy
              tenant: own
            fulfills:
            - requirement/borrowing.loan-period-days
            via:
            - entry-point/library-app
            raises:
            - domain-event/loan.loan-extended
            inputs:
            - name: loanId
              meaning: The loan.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            - name: days
              meaning: Days.
              type: integer
              required: true
              origin: caller
              classification: internal
            idempotency:
              mode: none
              reason: Refuses duplicate extensions.
            audit:
              exemptBecause: Covered by lifecycle.
            steps:
            - statement: Extends loan.
            results:
            - id: result/extend-loan.extended
              title: Extended
              outcome: success
              meaning: Extended.
            """);

        var cli = TestCli.Run("sync", "--root", temp.Path);
        Assert.Equal(1, cli.Status);
        Assert.Contains("days", cli.Stderr, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Any hand-written reaction handler type, partial or not, suppresses its
    ///     <c>.generated.cs</c> output because the generated handler is sealed.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenCompanionsSuppressSealedGeneration()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.note-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "note-borrow", "note-borrow.yaml"),
            """
            {
              "title": "Note Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"sends": "notification/lending.notice"}]
            }
            """);

        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        var handPath = Path.Combine(handlerDir, "NoteBorrowOnLoanBorrowedEventHandler.cs");

        File.WriteAllText(handPath, "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed class NoteBorrowOnLoanBorrowedEventHandler { }\n");
        var suppressed = BuildPlan(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), borrowedEvent, reaction));
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));

        File.WriteAllText(handPath, "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed partial class NoteBorrowOnLoanBorrowedEventHandler { }\n");
        var synced = BuildPlan(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), borrowedEvent, reaction));
        Assert.DoesNotContain(synced.Files, file => file.AbsolutePath.EndsWith("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Process orchestrators emit sealed state and orchestrator classes carrying <c>Steps</c>,
    ///     <c>after</c> waits, <c>onHeld.retryAfter</c>, tenant-bearing <c>CorrelationKey</c>,
    ///     and <c>completesWith</c>, and execute cleanly for completed, held, and faulted outcomes.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ProcessOrchestratorGeneratesCompiledAndExecutableSagaWithWaitsRetryAndTenantCorrelation()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true},
                {"name": "days", "type": "integer", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

        var placeHoldCmd = TestModel.Record(
            "use-case",
            "use-case/lending.place-hold",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "use-cases", "place-hold", "place-hold.yaml"),
            """
            {
              "title": "Place Hold",
              "kind": "command",
              "inputs": [
                {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "meaning": "Copy."}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Extension days."}
              ],
              "idempotency": {"mode": "key", "key": "saga-ext:{loanId}"}
            }
            """);

        var heldProcess = TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "correlationIncludesTenant": true,
              "onHeld": {"retryAfter": "PT5M"},
              "participants": ["module/lending"],
              "steps": [
                {"id": "place-hold", "runs": "use-case/lending.place-hold"},
                {"id": "extend-loan", "runs": "use-case/lending.extend-loan", "after": ["place-hold"]}
              ],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        var noHoldProcess = TestModel.Record(
            "process",
            "process/lending.fast-follow-up",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "fast-follow-up", "fast-follow-up.yaml"),
            """
            {
              "title": "Fast Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "correlationIncludesTenant": false,
              "participants": ["module/lending"],
              "steps": [
                {"id": "place-hold", "runs": "use-case/lending.place-hold"}
              ],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            HoldAggregateRecord(temp.Path),
            CopyAggregateRecord(temp.Path),
            borrowedEvent,
            placeHoldCmd,
            extendCmd,
            heldProcess,
            noHoldProcess);

        var plan = BuildPlan(model);
        Assert.Empty(plan.Errors);
        Assert.Equal(4, plan.Files.Count);

        var heldState = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanFollowUpProcessState.generated.cs", StringComparison.Ordinal));
        var heldOrch = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanFollowUpProcessOrchestrator.generated.cs", StringComparison.Ordinal));
        var fastState = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("FastFollowUpProcessState.generated.cs", StringComparison.Ordinal));
        var fastOrch = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("FastFollowUpProcessOrchestrator.generated.cs", StringComparison.Ordinal));

        Assert.Contains("internal sealed record LoanFollowUpProcessState(", heldState.Content);
        Assert.Contains("internal sealed class LoanFollowUpProcessOrchestrator", heldOrch.Content);
        Assert.Contains("internal sealed class FastFollowUpProcessOrchestrator", fastOrch.Content);
        Assert.DoesNotContain("partial class", heldOrch.Content);
        Assert.DoesNotContain("partial class", fastOrch.Content);
        Assert.Contains("public TimeSpan RetryAfter => TimeSpan.FromTicks(3000000000L);", heldOrch.Content);
        Assert.Contains("return new StepOutcome.Held(refusal.Code, RetryAfter);", heldOrch.Content);
        Assert.Contains("/// <implements>process/lending.loan-follow-up#step-place-hold</implements>", heldOrch.Content);
        Assert.Contains("/// <implements>process/lending.loan-follow-up#step-extend-loan</implements>", heldOrch.Content);
        Assert.Contains("return new StepOutcome.Faulted(refusal, refusal.Code);", fastOrch.Content);

        var supportCode = RuntimeContractsStub("""
            namespace Library.Lending.Domain.Loans.Identifiers { public readonly record struct LoanId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Copies.Identifiers { public readonly record struct CopyId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Tenancy.Domain.Tenants.Identifiers { public readonly record struct TenantId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Loans.Events
            {
                using Library.Lending.Domain.Copies.Identifiers;
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Tenancy.Domain.Tenants.Identifiers;
                public sealed record LoanLoanBorrowedDomainEvent(LoanId LoanId, CopyId CopyId, int Days, TenantId TenantId) : LiteBus.Events.Abstractions.IEvent;
            }
            namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Inputs
            {
                using Library.Lending.Domain.Copies.Identifiers;
                internal sealed record PlaceHoldCommand(CopyId CopyId) : LiteBus.Commands.Abstractions.ICommand;
            }
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                internal sealed record ExtendLoanCommand(LoanId LoanId, int Days) : LiteBus.Commands.Abstractions.ICommand;
            }
            """);

        var assembly = CompileProbe("ProcessSyncProbe", supportCode, heldState.Content, heldOrch.Content, fastState.Content, fastOrch.Content);
        var mediator = CreateMediatorInstance(assembly, out var dispatched);

        var loanId = Guid.NewGuid();
        var copyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var evtType = assembly.GetType("Library.Lending.Domain.Loans.Events.LoanLoanBorrowedDomainEvent")!;
        var evt = Activator.CreateInstance(
            evtType,
            CreateTypedId(assembly, "Library.Lending.Domain.Loans.Identifiers.LoanId", loanId),
            CreateTypedId(assembly, "Library.Lending.Domain.Copies.Identifiers.CopyId", copyId),
            21,
            CreateTypedId(assembly, "Library.Tenancy.Domain.Tenants.Identifiers.TenantId", tenantId))!;

        var heldOrchType = assembly.GetType("Library.Lending.Application.Processes.LoanFollowUp.LoanFollowUpProcessOrchestrator")!;
        var heldOrchObj = Activator.CreateInstance(heldOrchType)!;

        Assert.Equal($"{tenantId}:{loanId}", (string)heldOrchType.GetMethod("CorrelationKey")!.Invoke(heldOrchObj, [evt])!);
        var initialState = heldOrchType.GetMethod("CreateInitialState")!.Invoke(heldOrchObj, [evt])!;
        var steps = (System.Collections.IList)heldOrchType.GetProperty("Steps")!.GetValue(heldOrchObj)!;
        Assert.Equal(2, steps.Count);

        var step2 = steps[1]!;
        var afterList = (IReadOnlyList<string>)step2.GetType().GetProperty("After")!.GetValue(step2)!;
        Assert.Equal(["place-hold"], afterList);

        // Execute step 1 -> Completed
        var step1 = steps[0]!;
        var step1Del = (Delegate)step1.GetType().GetProperty("Execute")!.GetValue(step1)!;
        var completedOutcome = await InvokeStepDelegate(step1Del, initialState, mediator, CancellationToken.None);
        Assert.Equal("Completed", completedOutcome.GetType().Name);

        // Refusal on held process -> Held with 5-minute RetryAfter
        SetRefusalCommandName(mediator, "PlaceHoldCommand", "lending.copy-held", "Copy already held.", asDomainException: true);
        var heldOutcome = await InvokeStepDelegate(step1Del, initialState, mediator, CancellationToken.None);
        Assert.Equal("Held", heldOutcome.GetType().Name);
        Assert.Equal("lending.copy-held", (string)heldOutcome.GetType().GetProperty("Reason")!.GetValue(heldOutcome)!);
        Assert.Equal(TimeSpan.FromMinutes(5), (TimeSpan)heldOutcome.GetType().GetProperty("RetryAfter")!.GetValue(heldOutcome)!);

        // Refusal on no-hold process -> Faulted
        var fastOrchType = assembly.GetType("Library.Lending.Application.Processes.FastFollowUp.FastFollowUpProcessOrchestrator")!;
        var fastOrchObj = Activator.CreateInstance(fastOrchType)!;
        Assert.Equal($"{loanId}", (string)fastOrchType.GetMethod("CorrelationKey")!.Invoke(fastOrchObj, [evt])!);
        var fastSteps = (System.Collections.IList)fastOrchType.GetProperty("Steps")!.GetValue(fastOrchObj)!;
        var fastStep1Del = (Delegate)fastSteps[0]!.GetType().GetProperty("Execute")!.GetValue(fastSteps[0])!;
        var faultedOutcome = await InvokeStepDelegate(fastStep1Del, fastOrchType.GetMethod("CreateInitialState")!.Invoke(fastOrchObj, [evt])!, mediator, CancellationToken.None);
        Assert.Equal("Faulted", faultedOutcome.GetType().Name);

        // CompleteAsync forwards tenant identity and command idempotency key
        dispatched.Clear();
        await InvokeTask(heldOrchType.GetMethod("CompleteAsync")!, heldOrchObj, initialState, mediator, CancellationToken.None);
        var completedDispatch = Assert.Single(dispatched);
        Assert.Equal("ExtendLoanCommand", completedDispatch.CommandType.Name);
        Assert.Equal(tenantId.ToString(), completedDispatch.TenantId);
        Assert.Equal($"saga-ext:{loanId}", completedDispatch.IdempotencyKey);

        // Negative: process requiring a state input missing from trigger fails sync
        var extraCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extra-step",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "use-cases", "extra-step", "extra-step.yaml"),
            """
            {
              "title": "Extra Step",
              "kind": "command",
              "inputs": [
                {"name": "uncarriedCode", "type": "text", "required": true, "origin": "caller", "meaning": "Code."}
              ]
            }
            """);
        var brokenProcess = TestModel.Record(
            "process",
            "process/lending.broken-follow-up",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "broken-follow-up", "broken-follow-up.yaml"),
            """
            {
              "title": "Broken",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending"],
              "steps": [{"id": "s1", "runs": "use-case/lending.extra-step"}],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        var brokenPlan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            borrowedEvent,
            extendCmd,
            extraCmd,
            brokenProcess));
        Assert.NotEmpty(brokenPlan.Errors);
        Assert.Contains(brokenPlan.Errors, error => error.Contains("uncarriedCode", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Recurring and one-off jobs emit sealed schedule and batch dispatcher classes supporting <c>every</c>
    ///     durations/settings, <c>cron</c>, <c>at: startup</c>, <c>timeZone</c>, <c>batchSize</c>, and
    ///     <c>lease</c>, and fail sync on invalid declarations.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task RecurringJobGeneratesScheduleAndDispatchWithEverySettingCronStartupTimezoneBatchSizeAndLease()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var scanIntervalSetting = TestModel.Record(
            "setting",
            "setting/lending.scan-interval",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "settings", "scan-interval", "scan-interval.yaml"),
            """{"title": "Scan Interval", "value": {"type": "duration", "default": "PT15M"}}""");

        var tzSetting = TestModel.Record(
            "setting",
            "setting/lending.job-tz",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "settings", "job-tz", "job-tz.yaml"),
            """{"title": "Job Time Zone", "value": {"type": "text", "default": "Europe/London"}}""");

        var expireCmd = TestModel.Record(
            "use-case",
            "use-case/lending.expire-loans",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "expire-loans", "expire-loans.yaml"),
            """
            {
              "title": "Expire Loans",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}
              ]
            }
            """);

        var expiryRefusalCmd = TestModel.Record(
            "use-case",
            "use-case/lending.record-expiry-refusal",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "record-expiry-refusal", "record-expiry-refusal.yaml"),
            """
            {
              "title": "Record Expiry Refusal",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "refusalCode", "type": "text", "required": true, "origin": "caller", "meaning": "Code."}
              ]
            }
            """);

        var settingJob = TestModel.Record(
            "job",
            "job/lending.expire-loans",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "expire-loans", "expire-loans.yaml"),
            """
            {
              "title": "Expire Loans",
              "kind": "scheduled",
              "schedule": {"every": "setting/lending.scan-interval", "timeZone": "America/New_York"},
              "batchSize": 50,
              "lease": {"name": "expire-loans-lock", "duration": "PT10M"},
              "effects": [{"runs": "use-case/lending.expire-loans", "onRefusal": "use-case/lending.record-expiry-refusal"}],
              "idempotency": {"mode": "key", "key": "nightly-scan"}
            }
            """);

        var cronJob = TestModel.Record(
            "job",
            "job/lending.nightly-reminders",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "nightly-reminders", "nightly-reminders.yaml"),
            """
            {
              "title": "Nightly Reminders",
              "kind": "scheduled",
              "schedule": {"cron": "0 2 * * *", "timeZone": {"setting": "setting/lending.job-tz"}},
              "effects": [{"sends": "notification/lending.due-reminder"}]
            }
            """);

        var startupJob = TestModel.Record(
            "job",
            "job/lending.warm-up-cache",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "warm-up-cache", "warm-up-cache.yaml"),
            """
            {
              "title": "Warm Up Cache",
              "kind": "one-off",
              "schedule": {"at": "startup", "timeZone": {"field": "workspace.timeZone"}},
              "effects": [{"sends": "notification/lending.cache-ready"}]
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            scanIntervalSetting,
            tzSetting,
            expireCmd,
            expiryRefusalCmd,
            settingJob,
            cronJob,
            startupJob);

        var plan = BuildPlan(model);
        Assert.Empty(plan.Errors);
        Assert.Equal(6, plan.Files.Count);

        var expireSched = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireLoansSchedule.generated.cs", StringComparison.Ordinal));
        var expireJobFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireLoansJob.generated.cs", StringComparison.Ordinal));
        var cronSched = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("NightlyRemindersSchedule.generated.cs", StringComparison.Ordinal));
        var cronJobFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("NightlyRemindersJob.generated.cs", StringComparison.Ordinal));
        var startupSched = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("WarmUpCacheSchedule.generated.cs", StringComparison.Ordinal));
        var startupJobFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("WarmUpCacheJob.generated.cs", StringComparison.Ordinal));

        Assert.Contains("public string? EverySettingId => \"setting/lending.scan-interval\";", expireSched.Content);
        Assert.Contains("public string? TimeZoneSettingId => \"setting/lending.job-tz\";", cronSched.Content);
        Assert.Contains("public bool RunAtStartup => true;", startupSched.Content);
        Assert.Contains("public string? TimeZoneField => \"workspace.timeZone\";", startupSched.Content);
        Assert.Contains("public int? BatchSize => 50;", expireSched.Content);
        Assert.Contains("public bool RequiresLease => true;", expireSched.Content);
        Assert.Contains("public string? LeaseName => \"expire-loans-lock\";", expireSched.Content);
        Assert.Contains("internal sealed class ExpireLoansJob", expireJobFile.Content);
        Assert.Contains("internal sealed class ExpireLoansSchedule", expireSched.Content);
        Assert.Contains("internal sealed class NightlyRemindersSchedule", cronSched.Content);
        Assert.Contains("internal sealed class NightlyRemindersJob", cronJobFile.Content);
        Assert.Contains("internal sealed class WarmUpCacheSchedule", startupSched.Content);
        Assert.Contains("internal sealed class WarmUpCacheJob", startupJobFile.Content);
        Assert.DoesNotContain("partial class", expireJobFile.Content);
        Assert.DoesNotContain("partial class", expireSched.Content);
        Assert.DoesNotContain("partial class", cronSched.Content);
        Assert.DoesNotContain("partial class", cronJobFile.Content);
        Assert.DoesNotContain("partial class", startupSched.Content);
        Assert.DoesNotContain("partial class", startupJobFile.Content);
        Assert.DoesNotContain("partial void", expireJobFile.Content);
        Assert.DoesNotContain("partial void", expireSched.Content);

        var supportCode = RuntimeContractsStub("""
            namespace Library.Lending.Domain.Loans.Identifiers { public readonly record struct LoanId(Guid Value); }
            namespace Library.Lending.Application.UseCases.Loans.ExpireLoans.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                internal sealed record ExpireLoansCommand(LoanId LoanId) : LiteBus.Commands.Abstractions.ICommand;
            }
            namespace Library.Lending.Application.UseCases.Loans.RecordExpiryRefusal.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                internal sealed record RecordExpiryRefusalCommand(LoanId LoanId, string RefusalCode) : LiteBus.Commands.Abstractions.ICommand;
            }
            """);

        var assembly = CompileProbe(
            "JobSyncProbe",
            supportCode,
            expireSched.Content,
            expireJobFile.Content,
            cronSched.Content,
            cronJobFile.Content,
            startupSched.Content,
            startupJobFile.Content);

        var expireSchedObj = Activator.CreateInstance(assembly.GetType("Library.Lending.Application.Jobs.ExpireLoans.ExpireLoansSchedule")!)!;
        Assert.Equal(TimeSpan.FromMinutes(15), (TimeSpan?)expireSchedObj.GetType().GetProperty("Interval")!.GetValue(expireSchedObj));
        Assert.Equal("America/New_York", (string?)expireSchedObj.GetType().GetProperty("TimeZone")!.GetValue(expireSchedObj));
        Assert.Equal(50, (int?)expireSchedObj.GetType().GetProperty("BatchSize")!.GetValue(expireSchedObj));
        Assert.Equal("expire-loans-lock", (string?)expireSchedObj.GetType().GetProperty("LeaseName")!.GetValue(expireSchedObj));
        Assert.Equal(TimeSpan.FromMinutes(10), (TimeSpan?)expireSchedObj.GetType().GetProperty("LeaseDuration")!.GetValue(expireSchedObj));

        var cronSchedObj = Activator.CreateInstance(assembly.GetType("Library.Lending.Application.Jobs.NightlyReminders.NightlyRemindersSchedule")!)!;
        Assert.True((bool)cronSchedObj.GetType().GetProperty("HasCron")!.GetValue(cronSchedObj)!);
        Assert.Equal("0 2 * * *", (string?)cronSchedObj.GetType().GetProperty("Cron")!.GetValue(cronSchedObj));
        Assert.Equal("Europe/London", (string?)cronSchedObj.GetType().GetProperty("TimeZone")!.GetValue(cronSchedObj));

        var startupSchedObj = Activator.CreateInstance(assembly.GetType("Library.Lending.Application.Jobs.WarmUpCache.WarmUpCacheSchedule")!)!;
        Assert.True((bool)startupSchedObj.GetType().GetProperty("RunAtStartup")!.GetValue(startupSchedObj)!);
        Assert.Equal("workspace.timeZone", (string?)startupSchedObj.GetType().GetProperty("TimeZoneField")!.GetValue(startupSchedObj));

        var mediator = CreateMediatorInstance(assembly, out var dispatched);
        SetRefusalCommandName(mediator, "ExpireLoansCommand", "lending.already-returned", "Already returned.");
        var expireJobType = assembly.GetType("Library.Lending.Application.Jobs.ExpireLoans.ExpireLoansJob")!;
        var expireJobObj = Activator.CreateInstance(expireJobType, mediator)!;
        await InvokeTask(expireJobType.GetMethod("RunBatchAsync")!, expireJobObj, CancellationToken.None);

        // The sealed job selects no items declaratively, so a batch dispatches nothing.
        Assert.Empty(dispatched);

        // Negative job validation errors
        var invalidJob = TestModel.Record(
            "job",
            "job/lending.bad-job",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "bad-job", "bad-job.yaml"),
            """
            {
              "title": "Bad Job",
              "kind": "scheduled",
              "schedule": {"every": "not-a-duration"},
              "batchSize": 0,
              "effects": [{"sends": "notification/lending.due-reminder"}]
            }
            """);

        var invalidPlan = BuildPlan(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), invalidJob));
        Assert.NotEmpty(invalidPlan.Errors);
    }

    /// <summary>
    ///     Freshly scaffolded reaction, process, and job files never duplicate generated dispatch
    ///     logic or throw stubs, and whatever sync emits beside them compiles cleanly.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScaffoldAndSyncOutputsCompileTogetherWithoutDuplicates()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "send-borrow-notice"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "send-borrow-notice", "send-borrow-notice.yaml"),
            """
            type: reaction
            id: reaction/lending.send-borrow-notice
            title: Send Borrow Notice
            summary: Extends or logs when a loan is borrowed.
            triggeredBy:
            - domain-event/loan.loan-borrowed
            effects:
            - runs: use-case/lending.extend-loan
            """);

        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            type: process
            id: process/lending.loan-follow-up
            title: Loan Follow Up
            summary: Follows up on borrowed loans.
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
            - id: scenario/loan-follow-up.borrowing-runs
              title: Borrowing Runs
              given: A loan was borrowed.
              when: The process runs.
              then: The loan is extended.
              outcome: completed
            """);

        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "expire-loans"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "expire-loans", "expire-loans.yaml"),
            """
            type: job
            id: job/lending.expire-loans
            title: Expire Loans
            summary: Expires overdue loans.
            kind: scheduled
            schedule:
              every: PT1H
            selection: Overdue active loans.
            effects:
            - sends: notification/lending.due-reminder
            fulfills:
            - requirement/borrowing.loan-period-days
            onFailure: retry
            scenarios:
            - id: scenario/expire-loans.loans-expired
              title: Loans Expired
              given: Overdue loans exist.
              when: The job runs.
              then: Loans expire.
              outcome: completed
            """);

        // Ensure loan-borrowed and extend-loan carry matching fields on disk for clean sync.
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            type: domain-event
            id: domain-event/loan.loan-borrowed
            title: Loan Borrowed
            summary: Raised when a loan is borrowed.
            fields:
            - name: loanId
              type: id
              identifies: aggregate/lending.loan
              meaning: The loan.
              required: true
            - name: copyId
              type: id
              identifies: aggregate/lending.copy
              meaning: The copy.
              required: true
            - name: days
              type: integer
              meaning: Extension days.
              required: true
            - name: tenantId
              type: id
              identifies: aggregate/tenancy.tenant
              meaning: Owning tenant.
              required: true
            """);

        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "reaction/lending.send-borrow-notice", "--root", temp.Path).Status);
        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "process/lending.loan-follow-up", "--root", temp.Path).Status);
        Assert.Equal(0, TestCli.Run("sync", "--scaffold", "job/lending.expire-loans", "--root", temp.Path).Status);

        var reactionPath = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed", "SendBorrowNoticeOnLoanBorrowedEventHandler.cs");
        var orchestratorPath = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "LoanFollowUp", "LoanFollowUpProcessOrchestrator.cs");
        var statePath = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "LoanFollowUp", "LoanFollowUpProcessState.cs");
        var jobPath = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Jobs", "ExpireLoans", "ExpireLoansJob.cs");
        var schedulePath = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Jobs", "ExpireLoans", "ExpireLoansSchedule.cs");

        var reactionText = File.ReadAllText(reactionPath);
        var orchestratorText = File.ReadAllText(orchestratorPath);
        var stateText = File.ReadAllText(statePath);
        var jobText = File.ReadAllText(jobPath);
        var scheduleText = File.ReadAllText(schedulePath);

        Assert.DoesNotContain("throw new", reactionText);
        Assert.DoesNotContain("throw new", orchestratorText);
        Assert.DoesNotContain("throw new", jobText);

        // Run CLI sync and prove synced .generated.cs files are emitted alongside scaffolded partials and compile cleanly.
        var syncCli = TestCli.Run("sync", "--root", temp.Path);
        Assert.Equal(0, syncCli.Status);

        var reactionGen = Path.Combine(Path.GetDirectoryName(reactionPath)!, "SendBorrowNoticeOnLoanBorrowedEventHandler.generated.cs");
        var orchestratorGen = Path.Combine(Path.GetDirectoryName(orchestratorPath)!, "LoanFollowUpProcessOrchestrator.generated.cs");
        var stateGen = Path.Combine(Path.GetDirectoryName(statePath)!, "LoanFollowUpProcessState.generated.cs");
        var jobGen = Path.Combine(Path.GetDirectoryName(jobPath)!, "ExpireLoansJob.generated.cs");
        var scheduleGen = Path.Combine(Path.GetDirectoryName(schedulePath)!, "ExpireLoansSchedule.generated.cs");

        // Sealed sync suppresses generation beside a scaffold file that already declares the
        // type, so each generated file may be absent; the compile probe below proves the
        // combined scaffold-plus-sync sources declare every type exactly once as a valid
        // partial composition or a single sealed declaration.
        string ReadIfExists(string path) => File.Exists(path) ? File.ReadAllText(path) : string.Empty;

        var supportCode = RuntimeContractsStub("""
            namespace Library.Lending.Domain.Loans.Identifiers { public readonly record struct LoanId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Copies.Identifiers { public readonly record struct CopyId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Tenancy.Domain.Tenants.Identifiers { public readonly record struct TenantId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Loans.Events
            {
                using Library.Lending.Domain.Copies.Identifiers;
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Tenancy.Domain.Tenants.Identifiers;
                public sealed record LoanLoanBorrowedDomainEvent(LoanId LoanId, CopyId CopyId, int Days, TenantId TenantId) : LiteBus.Events.Abstractions.IEvent;
            }
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                internal sealed record ExtendLoanCommand(LoanId LoanId, int Days) : LiteBus.Commands.Abstractions.ICommand;
            }
            """);

        CompileProbe(
            "ScaffoldAndSyncCoexistenceProbe",
            supportCode,
            reactionText,
            ReadIfExists(reactionGen),
            orchestratorText,
            ReadIfExists(orchestratorGen),
            stateText,
            ReadIfExists(stateGen),
            jobText,
            ReadIfExists(jobGen),
            scheduleText,
            ReadIfExists(scheduleGen));
    }

    /// <summary>
    ///     A <c>module-event</c> mixing string field references and typed field objects resolves
    ///     both kinds of fields cleanly when generating reaction handlers.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEventWithMixedStringAndObjectFieldsTriggersReactionCleanly()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "required": true}
              ]
            }
            """);

        var moduleEvent = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed Module Event",
              "translates": "domain-event/loan.loan-borrowed",
              "fields": [
                "loanId",
                "tenantId",
                {"name": "extensionDays", "type": "integer", "required": true}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "access": {"grant": "permission/borrow-copy", "tenant": "own"},
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Days."}
              ]
            }
            """);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.extend-on-module-event",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "extend-on-module-event", "extend-on-module-event.yaml"),
            """
            {
              "title": "Extend On Module Event",
              "triggeredBy": ["module-event/lending.loan-borrowed"],
              "effects": [
                {
                  "runs": "use-case/lending.extend-loan",
                  "from": {"days": "extensionDays"}
                }
              ]
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            domainEvent,
            moduleEvent,
            extendCmd,
            reaction));

        Assert.Empty(plan.Errors);
        var generated = Assert.Single(plan.Files);
        Assert.Contains("new ExtendLoanCommand(@event.LoanId, @event.ExtensionDays)", generated.Content);
        Assert.Contains("Identity = ExecutionIdentity.System with { TenantId = $\"{@event.TenantId}\" }", generated.Content);

        var supportCode = RuntimeContractsStub("""
            namespace Library.Lending.Domain.Loans.Identifiers { public readonly record struct LoanId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Tenancy.Domain.Tenants.Identifiers { public readonly record struct TenantId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Contracts.Loans.Events
            {
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Tenancy.Domain.Tenants.Identifiers;
                public sealed record LoanLoanBorrowedModuleEvent(LoanId LoanId, TenantId TenantId, int ExtensionDays) : LiteBus.Events.Abstractions.IEvent;
            }
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans.Identifiers;
                internal sealed record ExtendLoanCommand(LoanId LoanId, int Days) : LiteBus.Commands.Abstractions.ICommand;
            }
            """);

        CompileProbe("MixedModuleEventProbe", supportCode, generated.Content);
    }

    /// <summary>
    ///     A process whose keyed step or completion command names an idempotency key placeholder
    ///     missing from process state fails sync loudly via <c>plan.Errors</c>.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProcessWithUncarriedKeyedCommandIdempotencyPlaceholderFailsSync()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);

        var keyedCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}
              ],
              "idempotency": {"mode": "key", "key": "extend:{missingSequence}"}
            }
            """);

        var process = TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending"],
              "steps": [{"id": "extend-loan", "runs": "use-case/lending.extend-loan"}],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            borrowedEvent,
            keyedCmd,
            process));

        Assert.NotEmpty(plan.Errors);
        Assert.Contains(plan.Errors, error => error.Contains("missingSequence", StringComparison.Ordinal) && error.Contains("process state", StringComparison.Ordinal));
    }

    /// <summary>
    ///     A reaction or process dispatching a tenant-scoped command (<c>access.tenant: own</c>) without
    ///     any tenant field on its trigger event or process state fails sync via <c>plan.Errors</c>.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TenantScopedCommandWithoutTenantFieldFailsReactionAndProcessSync()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var tenantlessEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);

        var tenantCommand = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "access": {"grant": "permission/borrow-copy", "tenant": "own"},
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}
              ]
            }
            """);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.auto-extend",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "auto-extend", "auto-extend.yaml"),
            """
            {
              "title": "Auto Extend",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"runs": "use-case/lending.extend-loan"}]
            }
            """);

        var process = TestModel.Record(
            "process",
            "process/lending.loan-follow-up",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "loan-follow-up", "loan-follow-up.yaml"),
            """
            {
              "title": "Loan Follow Up",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending"],
              "steps": [{"id": "extend-loan", "runs": "use-case/lending.extend-loan"}],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            tenantlessEvent,
            tenantCommand,
            reaction,
            process));

        Assert.Contains(plan.Errors, error => error.Contains("reaction/lending.auto-extend", StringComparison.Ordinal) && error.Contains("tenant", StringComparison.Ordinal));
        Assert.Contains(plan.Errors, error => error.Contains("process/lending.loan-follow-up", StringComparison.Ordinal) && error.Contains("tenant", StringComparison.Ordinal));
    }


    /// <summary>
    ///     Reaction handlers carry no subscriber name attribute and dispatch as
    ///     <c>ExecutionIdentity.System</c>, verified by compiling and executing the handler.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ReactionHandlerDispatchesAsSystemWithoutSubscriberName()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            HoldAggregateRecord(temp.Path),
            CopyAggregateRecord(temp.Path),
            BorrowedEventRecord(temp.Path),
            PlaceHoldCommandRecord(temp.Path),
            FollowUpReactionRecord(temp.Path));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("FollowUpCirculationOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));

        Assert.DoesNotContain("[SubscriberName(\"", handler.Content);
        Assert.Contains("Identity = ExecutionIdentity.System with { TenantId = $\"{@event.TenantId}\" }", handler.Content);

        var supportCode = RuntimeContractsStub("""
            namespace Library.Lending.Domain.Loans.Identifiers { public readonly record struct LoanId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Copies.Identifiers { public readonly record struct CopyId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Tenancy.Domain.Tenants.Identifiers { public readonly record struct TenantId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Loans.Events
            {
                using Library.Lending.Domain.Copies.Identifiers;
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Tenancy.Domain.Tenants.Identifiers;
                public sealed record LoanLoanBorrowedDomainEvent(LoanId FromLoanId, CopyId BorrowedCopyId, int TermDays, TenantId TenantId) : LiteBus.Events.Abstractions.IEvent;
            }
            namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Inputs
            {
                using Library.Lending.Domain.Copies.Identifiers;
                internal sealed record PlaceHoldCommand(CopyId CopyId, string? Note) : LiteBus.Commands.Abstractions.ICommand;
            }
            """);

        var assembly = CompileProbe("ReactionSubscriberProbe", supportCode, handler.Content);
        var mediator = CreateMediatorInstance(assembly, out var dispatched);
        var eventType = assembly.GetType("Library.Lending.Domain.Loans.Events.LoanLoanBorrowedDomainEvent")!;
        var tenantGuid = Guid.NewGuid();
        var @event = Activator.CreateInstance(
            eventType,
            CreateTypedId(assembly, "Library.Lending.Domain.Loans.Identifiers.LoanId", Guid.NewGuid()),
            CreateTypedId(assembly, "Library.Lending.Domain.Copies.Identifiers.CopyId", Guid.NewGuid()),
            14,
            CreateTypedId(assembly, "Library.Tenancy.Domain.Tenants.Identifiers.TenantId", tenantGuid))!;
        var handlerType = assembly.GetType("Library.Lending.Application.Reactions.OnLoanBorrowed.FollowUpCirculationOnLoanBorrowedEventHandler")!;
        var handlerInstance = Activator.CreateInstance(handlerType, mediator)!;

        await InvokeTask(handlerType.GetMethod("HandleAsync")!, handlerInstance, @event, CancellationToken.None);

        var dispatch = Assert.Single(dispatched);
        Assert.Equal("PlaceHoldCommand", dispatch.CommandType.Name);
        Assert.Equal("system", dispatch.IdentitySubject);
        Assert.Equal(tenantGuid.ToString(), dispatch.TenantId);
        Assert.DoesNotContain(handlerType.GetCustomAttributesData(), data => data.AttributeType.Name == "SubscriberNameAttribute");
    }

    /// <summary>Without the reaction-dispatch options, handlers carry no subscriber name attribute and dispatch as ExecutionIdentity.System.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DefaultsOmitSubscriberNameAndUseExecutionIdentitySystem()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            HoldAggregateRecord(temp.Path),
            CopyAggregateRecord(temp.Path),
            BorrowedEventRecord(temp.Path),
            PlaceHoldCommandRecord(temp.Path),
            FollowUpReactionRecord(temp.Path));

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("FollowUpCirculationOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));

        Assert.DoesNotContain("[SubscriberName(", handler.Content);
        Assert.DoesNotContain("using Library.Platform;", handler.Content);
        Assert.Contains("Identity = ExecutionIdentity.System with { TenantId = $\"{@event.TenantId}\" }", handler.Content);
    }

    /// <summary>A non-partial hand-written handler suppresses generation and records a suppressed audit entry, while BypassSuppression renders the generated handler beside it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void BypassSuppressionRendersBesideNonPartialHandlerAndAuditRecordsSuppression()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.note-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "note-borrow", "note-borrow.yaml"),
            """
            {
              "title": "Note Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"sends": "notification/lending.notice"}]
            }
            """);

        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        File.WriteAllText(
            Path.Combine(handlerDir, "NoteBorrowOnLoanBorrowedEventHandler.cs"),
            "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed class NoteBorrowOnLoanBorrowedEventHandler { }\n");

        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), borrowedEvent, reaction);
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressed = BuildPlan(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Kind == "reaction-dispatch"
            && entry.RecordId == "reaction/lending.note-borrow"
            && entry.Status == "suppressed"
            && entry.SuppressorPath is not null
            && entry.SuppressorPath.EndsWith("NoteBorrowOnLoanBorrowedEventHandler.cs", StringComparison.Ordinal));

        var bypassed = BuildPlan(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));

        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A reaction handler rendered beside a hand-written suppressor omits a notification dispatcher that notification sync will not generate and compiles cleanly without it, then injects the dispatcher once a hand-written dispatcher declaration exists.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReactionHandlerOmitsMissingNotificationDispatcherAndCompilesCleanly()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.notify-borrow",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "notify-borrow", "notify-borrow.yaml"),
            """
            {
              "title": "Notify Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [
                {
                  "runs": "use-case/lending.place-hold",
                  "from": {"copyId": "borrowedCopyId"}
                },
                {"sends": "notification/lending.due-reminder"}
              ]
            }
            """);

        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        File.WriteAllText(
            Path.Combine(handlerDir, "NotifyBorrowOnLoanBorrowedEventHandler.cs"),
            "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed class NotifyBorrowOnLoanBorrowedEventHandler { }\n");

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            HoldAggregateRecord(temp.Path),
            CopyAggregateRecord(temp.Path),
            BorrowedEventRecord(temp.Path),
            PlaceHoldCommandRecord(temp.Path),
            reaction);

        var plan = BuildPlan(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));

        Assert.Empty(plan.Errors);
        var handler = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("NotifyBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("new PlaceHoldCommand(@event.BorrowedCopyId, default)", handler.Content);
        Assert.DoesNotContain("DueReminderNotificationDispatcher", handler.Content);
        Assert.DoesNotContain("Library.Lending.Application.Notifications.DueReminder", handler.Content);

        var supportCode = RuntimeContractsStub("""
            namespace Library.Lending.Domain.Loans.Identifiers { public readonly record struct LoanId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Copies.Identifiers { public readonly record struct CopyId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Tenancy.Domain.Tenants.Identifiers { public readonly record struct TenantId(Guid Value) { public override string ToString() => Value.ToString(); } }
            namespace Library.Lending.Domain.Loans.Events
            {
                using Library.Lending.Domain.Copies.Identifiers;
                using Library.Lending.Domain.Loans.Identifiers;
                using Library.Tenancy.Domain.Tenants.Identifiers;
                public sealed record LoanLoanBorrowedDomainEvent(LoanId FromLoanId, CopyId BorrowedCopyId, int TermDays, TenantId TenantId) : LiteBus.Events.Abstractions.IEvent;
            }
            namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Inputs
            {
                using Library.Lending.Domain.Copies.Identifiers;
                internal sealed record PlaceHoldCommand(CopyId CopyId, string? Note) : LiteBus.Commands.Abstractions.ICommand;
            }
            """);

        CompileProbe("ReactionMissingNotificationDispatcherProbe", supportCode, handler.Content);

        var notificationFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notifications", "DueReminder");
        Directory.CreateDirectory(notificationFolder);
        File.WriteAllText(
            Path.Combine(notificationFolder, "DueReminderNotificationDispatcher.cs"),
            "namespace Library.Lending.Application.Notifications.DueReminder;\n\ninternal sealed partial class DueReminderNotificationDispatcher\n{\n    internal System.Threading.Tasks.Task SendAsync(DueReminderNotification notification, System.Threading.CancellationToken cancellationToken = default) => System.Threading.Tasks.Task.CompletedTask;\n}\n");

        var withDispatcher = BuildPlan(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));
        var dispatcherHandler = Assert.Single(withDispatcher.Files, file => file.AbsolutePath.EndsWith("NotifyBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Application.Notifications.DueReminder;", dispatcherHandler.Content);
        Assert.Contains("private readonly DueReminderNotificationDispatcher _dueReminderNotificationDispatcher;", dispatcherHandler.Content);
        Assert.Contains("DueReminderNotificationDispatcher dueReminderNotificationDispatcher)", dispatcherHandler.Content);
    }

    /// <summary>Job dispatch and refusal settings dispatch as <c>ExecutionIdentity.System</c>, while the job schedule carries no mediation identity.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void JobDispatchUsesExecutionIdentitySystem()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var expireCmd = TestModel.Record(
            "use-case",
            "use-case/lending.expire-loans",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "expire-loans", "expire-loans.yaml"),
            """
            {
              "title": "Expire Loans",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}
              ]
            }
            """);

        var expiryRefusalCmd = TestModel.Record(
            "use-case",
            "use-case/lending.record-expiry-refusal",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "record-expiry-refusal", "record-expiry-refusal.yaml"),
            """
            {
              "title": "Record Expiry Refusal",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "refusalCode", "type": "text", "required": true, "origin": "caller", "meaning": "Code."}
              ]
            }
            """);

        var job = TestModel.Record(
            "job",
            "job/lending.expire-loans",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "jobs", "expire-loans", "expire-loans.yaml"),
            """
            {
              "title": "Expire Loans",
              "kind": "scheduled",
              "schedule": {"every": "PT15M", "timeZone": "America/New_York"},
              "batchSize": 50,
              "effects": [{"runs": "use-case/lending.expire-loans", "onRefusal": "use-case/lending.record-expiry-refusal"}]
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            expireCmd,
            expiryRefusalCmd,
            job);

        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        var jobFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireLoansJob.generated.cs", StringComparison.Ordinal));
        var scheduleFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExpireLoansSchedule.generated.cs", StringComparison.Ordinal));

        Assert.Contains("Identity = ExecutionIdentity.System", jobFile.Content);
        Assert.Contains("var refusalSettings = new CommandMediationSettings { Identity = ExecutionIdentity.System };", jobFile.Content);
        Assert.DoesNotContain("MediationIdentity", jobFile.Content);
        Assert.DoesNotContain("MediationIdentity", scheduleFile.Content);
    }

    private static LiteSpec.Cli.Model.Records.Record BorrowedEventRecord(string root) =>
        TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "summary": "Raised when a copy is borrowed.",
              "fields": [
                {"name": "fromLoanId", "type": "id", "identifies": "aggregate/lending.loan", "meaning": "The loan.", "required": true},
                {"name": "borrowedCopyId", "type": "id", "identifies": "aggregate/lending.copy", "meaning": "The copy.", "required": true},
                {"name": "termDays", "type": "integer", "meaning": "Term days.", "required": true},
                {"name": "tenantId", "type": "id", "identifies": "aggregate/tenancy.tenant", "meaning": "The owning tenant.", "required": true}
              ]
            }
            """);

    private static LiteSpec.Cli.Model.Records.Record PlaceHoldCommandRecord(string root) =>
        TestModel.Record(
            "use-case",
            "use-case/lending.place-hold",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "use-cases", "place-hold", "place-hold.yaml"),
            """
            {
              "title": "Place Hold",
              "kind": "command",
              "access": {"grant": "permission/place-hold", "tenant": "own"},
              "inputs": [
                {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "meaning": "Copy."},
                {"name": "note", "type": "text", "required": false, "origin": "caller", "meaning": "Note."}
              ],
              "idempotency": {"mode": "none", "reason": "Follow-up holds are scoped by reaction key."}
            }
            """);

    private static LiteSpec.Cli.Model.Records.Record FollowUpReactionRecord(string root) =>
        TestModel.Record(
            "reaction",
            "reaction/lending.follow-up-circulation",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "reactions", "follow-up-circulation", "follow-up-circulation.yaml"),
            """
            {
              "title": "Follow Up Circulation",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [
                {
                  "runs": "use-case/lending.place-hold",
                  "from": {
                    "copyId": "borrowedCopyId"
                  }
                }
              ]
            }
            """);

    /// <summary>Builds the sync plan of one model filtered to reaction-dispatch.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(LiteSpec.Cli.Model.ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch"));

    /// <summary>Builds the sync plan of one model under explicit build options, filtered to reaction-dispatch.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The sync build options.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(LiteSpec.Cli.Model.ProjectModel model, SyncPlan.SyncBuildOptions options) =>
        SyncPlan.Build(model, options with { FilterKind = options.FilterKind ?? "reaction-dispatch" });

    private static void EnableReactionDispatchSync(string root, string? extraTargetLines = null)
    {
        var fixtureEvents = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");

        if (Directory.Exists(fixtureEvents))
        {
            Directory.Delete(fixtureEvents, recursive: true);
        }

        var text =
            "sync:\n"
            + "- kind: reaction-dispatch\n"
            + "  stack: dotnet\n"
            + "  path: apps/api/src/Modules/Library.{Module}\n"
            + "  namespace: Library.{Module}\n";

        if (!string.IsNullOrEmpty(extraTargetLines))
        {
            foreach (var line in extraTargetLines.Split('\n'))
            {
                if (line.Trim().Length > 0)
                {
                    text += "  " + line.Trim() + "\n";
                }
            }
        }

        SyncCommandTests.AppendGenerate(root, text);
    }

    private static LiteSpec.Cli.Model.Records.Record LoanAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loans.yaml"),
            """{"title": "Loans", "states": ["active", "returned"]}""");

    private static LiteSpec.Cli.Model.Records.Record HoldAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.hold",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "holds.yaml"),
            """{"title": "Holds", "states": ["active", "cancelled"]}""");

    private static LiteSpec.Cli.Model.Records.Record CopyAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.copy",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "copies", "copies.yaml"),
            """{"title": "Copies", "states": ["available", "borrowed"]}""");

    private static string RuntimeContractsStub(string domainAndMessageTypes) =>
        $$"""
        #pragma warning disable CS1591
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Library.Kernel.Domain
        {
            public sealed class DomainException : Exception
            {
                public DomainException(string code, string message) : base(message) { Code = code; }
                public string Code { get; }
            }
        }

        namespace LiteBus.Messaging.Abstractions
        {
            public sealed record ExecutionIdentity(string Subject, string? TenantId = null)
            {
                public static ExecutionIdentity System { get; } = new("system");
            }

            public sealed record SuppliedIdempotencyKey(string Value);

            public sealed class LiteBusMessageDeniedException : Exception
            {
                public LiteBusMessageDeniedException(string code, string message) : base(message) { Code = code; }
                public string Code { get; }
            }

            [AttributeUsage(AttributeTargets.Class)]
            public sealed class SubscriberNameAttribute(string name) : Attribute
            {
                public string Name { get; } = name;
            }

            public sealed record CommandMediationSettings
            {
                public ExecutionIdentity? Identity { get; init; }
                public IDictionary<string, object?> Items { get; } = new Dictionary<string, object?>();
            }
        }

        namespace LiteBus.Commands.Abstractions
        {
            using LiteBus.Messaging.Abstractions;
            public interface ICommand { }
            public interface ICommandMediator
            {
                Task SendAsync(ICommand command, CommandMediationSettings settings, CancellationToken cancellationToken = default);
                Task SendAsync(ICommand command, CancellationToken cancellationToken = default);
            }
        }

        namespace LiteBus.Events.Abstractions
        {
            public interface IEvent { }
            public interface IEventHandler<in TEvent> where TEvent : IEvent
            {
                Task HandleAsync(TEvent @event, CancellationToken cancellationToken = default);
            }
        }

        namespace LiteBus.Saga.Abstractions
        {
            using LiteBus.Commands.Abstractions;

            public abstract record StepOutcome
            {
                public sealed record Completed : StepOutcome;
                public sealed record Held(string Reason, TimeSpan RetryAfter) : StepOutcome;
                public sealed record Faulted(Exception Error, string? Reason) : StepOutcome;
            }

            public sealed record SagaStep<TState>(
                string Key,
                Func<TState, ICommandMediator, CancellationToken, Task<StepOutcome>> Execute,
                IReadOnlyList<string> After);

            public interface ISagaOrchestrator<TState, in TTrigger>
            {
                string SagaDefinitionId { get; }
                string CorrelationKey(TTrigger trigger);
                TState CreateInitialState(TTrigger trigger);
                IReadOnlyList<SagaStep<TState>> Steps { get; }
                Task CompleteAsync(TState state, ICommandMediator commands, CancellationToken cancellationToken = default);
            }
        }

        namespace TestRuntime
        {
            using Library.Kernel.Domain;
            using LiteBus.Commands.Abstractions;
            using LiteBus.Messaging.Abstractions;

            public sealed record RecordedDispatch(object Command, string? TenantId, string? IdempotencyKey, string? IdentitySubject)
            {
                public Type CommandType => Command.GetType();
            }

            public sealed class RecordingCommandMediator : ICommandMediator
            {
                public List<RecordedDispatch> Dispatches { get; } = [];
                public string? RefusalCommandName { get; set; }
                public string RefusalCode { get; set; } = "refusal.code";
                public string RefusalMessage { get; set; } = "Refused.";
                public bool RefusalAsDomainException { get; set; }

                public Task SendAsync(ICommand command, CommandMediationSettings settings, CancellationToken cancellationToken = default)
                {
                    string? key = settings.Items.TryGetValue(nameof(SuppliedIdempotencyKey), out var item) && item is SuppliedIdempotencyKey supplied
                        ? supplied.Value
                        : null;
                    Dispatches.Add(new RecordedDispatch(command, settings.Identity?.TenantId, key, settings.Identity?.Subject));

                    if (RefusalCommandName is { Length: > 0 } && command.GetType().Name == RefusalCommandName)
                    {
                        if (RefusalAsDomainException)
                        {
                            throw new DomainException(RefusalCode, RefusalMessage);
                        }

                        throw new LiteBusMessageDeniedException(RefusalCode, RefusalMessage);
                    }

                    return Task.CompletedTask;
                }

                public Task SendAsync(ICommand command, CancellationToken cancellationToken = default) =>
                    SendAsync(command, new CommandMediationSettings { Identity = ExecutionIdentity.System }, cancellationToken);
            }
        }

        {{domainAndMessageTypes}}
        #pragma warning restore CS1591
        """;

    private static object CreateMediatorInstance(Assembly assembly, out DispatchedShadowList liveView)
    {
        var mediatorType = assembly.GetType("TestRuntime.RecordingCommandMediator")!;
        var mediator = Activator.CreateInstance(mediatorType)!;
        var raw = (System.Collections.IList)mediatorType.GetProperty("Dispatches")!.GetValue(mediator)!;
        liveView = new DispatchedShadowList(raw);
        return mediator;
    }

    private static void SetRefusalCommandName(object mediator, string commandName, string code, string message, bool asDomainException = false)
    {
        var type = mediator.GetType();
        type.GetProperty("RefusalCommandName")!.SetValue(mediator, commandName);
        type.GetProperty("RefusalCode")!.SetValue(mediator, code);
        type.GetProperty("RefusalMessage")!.SetValue(mediator, message);
        type.GetProperty("RefusalAsDomainException")!.SetValue(mediator, asDomainException);
    }

    private static object CreateTypedId(Assembly assembly, string typeName, Guid value) =>
        Activator.CreateInstance(assembly.GetType(typeName)!, value)!;

    private static async Task InvokeTask(MethodInfo method, object target, params object?[] args)
    {
        var task = (Task)method.Invoke(target, args)!;
        await task.ConfigureAwait(false);
    }

    private static async Task<object> InvokeStepDelegate(Delegate stepDelegate, object state, object mediator, CancellationToken cancellationToken)
    {
        var task = (Task)stepDelegate.DynamicInvoke(state, mediator, cancellationToken)!;
        await task.ConfigureAwait(false);
        return task.GetType().GetProperty("Result")!.GetValue(task)!;
    }

    private static Assembly CompileProbe(string name, params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            name,
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));

        var context = new ProbeContext();
        return context.LoadFromStream(new MemoryStream(stream.ToArray()));
    }

    private sealed class DispatchedShadowList : IReadOnlyList<(Type CommandType, object Command, string? TenantId, string? IdempotencyKey, string? IdentitySubject)>
    {
        private readonly System.Collections.IList _underlying;

        public DispatchedShadowList(System.Collections.IList underlying) => _underlying = underlying;

        public int Count => Snapshot().Count;

        public (Type CommandType, object Command, string? TenantId, string? IdempotencyKey, string? IdentitySubject) this[int index] => Snapshot()[index];

        public void Clear() => _underlying.Clear();

        public IEnumerator<(Type CommandType, object Command, string? TenantId, string? IdempotencyKey, string? IdentitySubject)> GetEnumerator() =>
            Snapshot().GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        private List<(Type CommandType, object Command, string? TenantId, string? IdempotencyKey, string? IdentitySubject)> Snapshot()
        {
            var snapshot = new List<(Type, object, string?, string?, string?)>(_underlying.Count);

            foreach (var entry in _underlying)
            {
                var entryType = entry.GetType();
                var command = entryType.GetProperty("Command")!.GetValue(entry)!;
                var tenantId = (string?)entryType.GetProperty("TenantId")!.GetValue(entry);
                var key = (string?)entryType.GetProperty("IdempotencyKey")!.GetValue(entry);
                var identitySubject = (string?)entryType.GetProperty("IdentitySubject")!.GetValue(entry);
                snapshot.Add((command.GetType(), command, tenantId, key, identitySubject));
            }

            return snapshot;
        }
    }

    private sealed class ProbeContext : AssemblyLoadContext
    {
        public ProbeContext()
            : base("ReactionProcessJobProbe", isCollectible: false)
        {
        }

        protected override Assembly? Load(AssemblyName assemblyName) => null;
    }

    /// <summary>A reaction declaring only <c>sends</c> notification effects shape-refuses under sealed reaction-dispatch instead of emitting a handler that drops the sends.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Notification-only reactions are shape-refused under sealed dispatch")]
    public void NotificationOnlyReactionsAreShapeRefusedUnderSealedDispatch()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var approvedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan Borrowed", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.notify-borrower",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "notify-borrower", "notify-borrower.yaml"),
            """
            {
              "title": "Notify Borrower",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [
                {"sends": "notification/lending.due-reminder"},
                {"sends": "notification/spending.expense-approved-email"}
              ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), approvedEvent, reaction);
        var plan = BuildPlan(model);

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("NotifyBorrowerOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));

        var report = SyncAudit.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", FilterModule: "lending"));
        Assert.Contains(report.Entries, entry => entry.RecordId == "reaction/lending.notify-borrower" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
    }

    /// <summary>A differently-named EventHandler in the trigger folder suppresses duplicate generation and pairs cleanly in SyncAudit.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Differently-named EventHandler in trigger folder suppresses duplicate generation")]
    public void DifferentlyNamedEventHandlerSuppressesDuplicateAndPairsInAudit()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan Borrowed", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.refresh-circulation",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "refresh-circulation", "refresh-circulation.yaml"),
            """
            {
              "title": "Refresh Circulation",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"sends": "notification/lending.due-reminder"}]
            }
            """);

        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        var handPath = Path.Combine(handlerDir, "CirculationReadModelsOnLoanBorrowedEventHandler.cs");
        File.WriteAllText(
            handPath,
            """
            namespace Library.Lending.Application.Reactions.OnLoanBorrowed;

            /// <implements>reaction/lending.refresh-circulation</implements>
            internal sealed class CirculationReadModelsOnLoanBorrowedEventHandler
            {
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), borrowedEvent, reaction);
        var plan = BuildPlan(model);

        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("RefreshCirculationOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));

        var report = SyncAudit.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", FilterModule: "lending", FilterRecord: "reaction/lending.refresh-circulation"));
        var pair = Assert.Single(report.Suppressed, candidate => candidate.RecordId == "reaction/lending.refresh-circulation");
        Assert.Equal(Path.GetFullPath(handPath), Path.GetFullPath(pair.SuppressorPath));
        Assert.EndsWith("RefreshCirculationOnLoanBorrowedEventHandler.generated.cs", pair.GeneratedPath);
    }

    /// <summary>Reactions without commands or notifications, handlers carrying unrendered attributes, and unmapped command inputs are shape-refused.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Custom projection reactions, DispatchImmediately suppressors, and unmapped commands are shape-refused")]
    public void CustomProjectionDispatchImmediatelyAndUnmappedCommandAreShapeRefused()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan Borrowed", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

        // 1. Reaction with no runs and no sends (custom projection/query effect only)
        var projectionReaction = TestModel.Record(
            "reaction",
            "reaction/lending.project-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "project-loan", "project-loan.yaml"),
            """
            {
              "title": "Project Loan",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"calls": "external-system/ledger"}]
            }
            """);

        // 2. Notification reaction whose hand-written suppressor carries [DispatchImmediately]
        var immediateReaction = TestModel.Record(
            "reaction",
            "reaction/lending.immediate-notice",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "immediate-notice", "immediate-notice.yaml"),
            """
            {
              "title": "Immediate Notice",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"sends": "notification/lending.due-reminder"}]
            }
            """);

        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        var immediateHand = Path.Combine(handlerDir, "ImmediateNoticeOnLoanBorrowedEventHandler.cs");
        File.WriteAllText(
            immediateHand,
            """
            namespace Library.Lending.Application.Reactions.OnLoanBorrowed;

            /// <implements>reaction/lending.immediate-notice</implements>
            [DispatchImmediately]
            internal sealed class ImmediateNoticeOnLoanBorrowedEventHandler
            {
            }
            """);

        // 3. Reaction dispatching a command whose only inputs are origin: derived (would otherwise emit empty new DerivedOnlyCommand())
        var derivedCmd = TestModel.Record(
            "use-case",
            "use-case/lending.record-ledger",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "record-ledger", "record-ledger.yaml"),
            """
            {
              "title": "Record Ledger",
              "kind": "command",
              "inputs": [
                {"name": "entryKey", "meaning": "Derived key.", "type": "text", "required": true, "origin": "derived"}
              ]
            }
            """);

        var derivedCmdReaction = TestModel.Record(
            "reaction",
            "reaction/lending.dispatch-derived",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "dispatch-derived", "dispatch-derived.yaml"),
            """
            {
              "title": "Dispatch Derived",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"runs": "use-case/lending.record-ledger"}]
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            borrowedEvent,
            derivedCmd,
            projectionReaction,
            immediateReaction,
            derivedCmdReaction);

        var report = SyncAudit.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", FilterModule: "lending"));

        Assert.DoesNotContain(report.Plan.Files, file => file.AbsolutePath.Contains("ProjectLoan", StringComparison.Ordinal));
        Assert.DoesNotContain(report.Plan.Files, file => file.AbsolutePath.Contains("ImmediateNotice", StringComparison.Ordinal));
        Assert.DoesNotContain(report.Plan.Files, file => file.AbsolutePath.Contains("DispatchDerived", StringComparison.Ordinal));

        Assert.Contains(report.Entries, entry => entry.RecordId == "reaction/lending.project-loan" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
        Assert.Contains(report.Entries, entry => entry.RecordId == "reaction/lending.immediate-notice" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
        Assert.Contains(report.Entries, entry => entry.RecordId == "reaction/lending.dispatch-derived" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
        Assert.True(File.Exists(immediateHand));
    }

    /// <summary>
    ///     A hand-written non-partial reaction handler turns its reaction's <c>from</c> mapping and
    ///     required-input mapping failures into <c>shape-refused</c> audit entries instead of sync
    ///     errors, while the same failures without a hand-written handler still fail sync.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written reaction handlers shape-refuse mapping failures instead of sync errors")]
    public void HandWrittenReactionHandlersShapeRefuseMappingFailuresInsteadOfSyncErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."},
                {"name": "days", "type": "integer", "required": true, "origin": "caller", "meaning": "Required days."}
              ]
            }
            """);

        var badFromReaction = TestModel.Record(
            "reaction",
            "reaction/lending.bad-from",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "bad-from", "bad-from.yaml"),
            """
            {
              "title": "Bad From",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [
                {
                  "runs": "use-case/lending.extend-loan",
                  "from": {"days": "missingField"}
                }
              ]
            }
            """);

        var missingInputReaction = TestModel.Record(
            "reaction",
            "reaction/lending.auto-extend",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "auto-extend", "auto-extend.yaml"),
            """
            {
              "title": "Auto Extend",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"runs": "use-case/lending.extend-loan"}]
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            borrowedEvent,
            extendCmd,
            badFromReaction,
            missingInputReaction);

        var unsuppressed = BuildPlan(model);
        Assert.NotEmpty(unsuppressed.Errors);
        Assert.Contains(unsuppressed.Errors, error => error.Contains("missingField", StringComparison.Ordinal));
        Assert.Contains(unsuppressed.Errors, error => error.Contains("days", StringComparison.Ordinal) && error.Contains("auto-extend", StringComparison.Ordinal));

        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        File.WriteAllText(
            Path.Combine(handlerDir, "BadFromOnLoanBorrowedEventHandler.cs"),
            "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed class BadFromOnLoanBorrowedEventHandler { }\n");
        File.WriteAllText(
            Path.Combine(handlerDir, "AutoExtendOnLoanBorrowedEventHandler.cs"),
            "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed class AutoExtendOnLoanBorrowedEventHandler { }\n");

        var plan = BuildPlan(model);
        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("BadFromOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("AutoExtendOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));

        var report = SyncAudit.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", FilterModule: "lending"));
        Assert.Contains(report.Entries, entry => entry.RecordId == "reaction/lending.bad-from" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
        Assert.Contains(report.Entries, entry => entry.RecordId == "reaction/lending.auto-extend" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
    }

    /// <summary>
    ///     A hand-written process orchestrator turns the process state mapping failure into a
    ///     <c>shape-refused</c> audit entry instead of a sync error, while the same failure without
    ///     the hand-written file still fails sync.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written process orchestrator shape-refuses state mapping failures instead of sync errors")]
    public void HandWrittenProcessOrchestratorShapeRefusesStateMappingFailureInsteadOfSyncError()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var borrowedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);

        var extraCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extra-step",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "use-cases", "extra-step", "extra-step.yaml"),
            """
            {
              "title": "Extra Step",
              "kind": "command",
              "inputs": [
                {"name": "uncarriedCode", "type": "text", "required": true, "origin": "caller", "meaning": "Code."}
              ]
            }
            """);

        var extendCmd = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """
            {
              "title": "Extend Loan",
              "kind": "command",
              "inputs": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}
              ]
            }
            """);

        var brokenProcess = TestModel.Record(
            "process",
            "process/lending.broken-follow-up",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "processes", "broken-follow-up", "broken-follow-up.yaml"),
            """
            {
              "title": "Broken",
              "triggeredBy": "domain-event/loan.loan-borrowed",
              "correlationKey": "loanId",
              "participants": ["module/lending"],
              "steps": [{"id": "s1", "runs": "use-case/lending.extra-step"}],
              "completesWith": {"runs": "use-case/lending.extend-loan"}
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            borrowedEvent,
            extraCmd,
            extendCmd,
            brokenProcess);

        var unsuppressed = BuildPlan(model);
        Assert.NotEmpty(unsuppressed.Errors);
        Assert.Contains(unsuppressed.Errors, error => error.Contains("uncarriedCode", StringComparison.Ordinal));

        var processDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "BrokenFollowUp");
        Directory.CreateDirectory(processDir);
        File.WriteAllText(
            Path.Combine(processDir, "BrokenFollowUpProcessOrchestrator.cs"),
            "namespace Library.Lending.Application.Processes.BrokenFollowUp;\ninternal sealed class BrokenFollowUpProcessOrchestrator { }\n");

        var plan = BuildPlan(model);
        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("BrokenFollowUp", StringComparison.Ordinal));

        var report = SyncAudit.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", FilterModule: "lending"));
        Assert.Contains(report.Entries, entry => entry.RecordId == "process/lending.broken-follow-up" && entry.Status == "shape-refused" && entry.Trigger == "shape-gate");
    }

    /// <summary>
    ///     A signed-in tenant-scoped grant emits the constant form of <c>AccessPolicies.InTenant</c>
    ///     when the Platform declares it as a constant, wrapped in <c>SystemOr</c> for a system run,
    ///     and the method form when the Platform declares an <c>InTenant</c> method.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Signed-in tenant grant follows the declared AccessPolicies InTenant form")]
    public void SignedInTenantGrantFollowsDeclaredAccessPoliciesInTenantForm()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """

            sync:
            - kind: pipeline-definitions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}

            """);

        var tenantRead = TestModel.Record(
            "use-case",
            "use-case/lending.tenant-read",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "tenant-read", "tenant-read.yaml"),
            """{"title": "Tenant Read", "kind": "query", "access": {"grant": "signed-in", "tenant": "own"}}""");

        var tenantReadSystem = TestModel.Record(
            "use-case",
            "use-case/lending.tenant-read-system",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "tenant-read-system", "tenant-read-system.yaml"),
            """{"title": "Tenant Read System", "kind": "query", "access": {"grant": "signed-in", "tenant": "own", "runsAs": "system"}}""");

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregateRecord(temp.Path),
            tenantRead,
            tenantReadSystem);

        var accessDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Access");
        Directory.CreateDirectory(accessDir);
        var accessPath = Path.Combine(accessDir, "AccessPolicies.cs");
        File.WriteAllText(
            accessPath,
            """
            namespace Library.Platform.Access;

            public static class AccessPolicies
            {
                public const string SignedIn = "SignedIn";
                public const string InTenant = "in-tenant";
            }
            """);

        var constantPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions"));
        Assert.Empty(constantPlan.Errors);
        var constantRead = Assert.Single(constantPlan.Files, file => file.AbsolutePath.EndsWith("TenantReadQueryAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        var constantSystem = Assert.Single(constantPlan.Files, file => file.AbsolutePath.EndsWith("TenantReadSystemQueryAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.InTenant)", constantRead.Content);
        Assert.DoesNotContain("AccessPolicies.InTenant(", constantRead.Content);
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.SystemOr(AccessPolicies.InTenant))", constantSystem.Content);

        File.WriteAllText(
            accessPath,
            """
            namespace Library.Platform.Access;

            public static class AccessPolicies
            {
                public const string SignedIn = "SignedIn";

                public static string InTenant(string innerPolicy) => innerPolicy;
            }
            """);

        var methodPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions"));
        Assert.Empty(methodPlan.Errors);
        var methodRead = Assert.Single(methodPlan.Files, file => file.AbsolutePath.EndsWith("TenantReadQueryAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        var methodSystem = Assert.Single(methodPlan.Files, file => file.AbsolutePath.EndsWith("TenantReadSystemQueryAuthorizationDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.InTenant(AccessPolicies.SignedIn))", methodRead.Content);
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.SystemOr(AccessPolicies.InTenant(AccessPolicies.SignedIn)))", methodSystem.Content);
    }
}
