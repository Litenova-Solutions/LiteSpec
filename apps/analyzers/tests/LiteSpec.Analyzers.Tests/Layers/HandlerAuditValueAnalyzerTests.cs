using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2013, the handler audit value rule.</summary>
public sealed class HandlerAuditValueAnalyzerTests
{
    /// <summary>LS2013 reports a target read from the message.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 reports a target read from the message")]
    public Task ReportsATargetReadFromTheMessage() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                    audit.{|LS2013:WithTarget|}(command.LoanId);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 reports a reason formatted from the message.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 reports a reason formatted from the message")]
    public Task ReportsAReasonFormattedFromTheMessage() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                    audit.{|LS2013:WithReason|}($"Renewed by {command.ReaderName}");
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a target read from a loaded aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a target read from a loaded aggregate")]
    public Task AcceptsATargetReadFromALoadedAggregate() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed class Loan
            {
                public Guid Id { get; }
            }

            public interface ILoanRepository
            {
                Loan GetById(Guid id);
            }

            public sealed record RenewLoanCommand(Guid LoanId);

            internal sealed class RenewLoanCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit)
                {
                    var loan = loanRepository.GetById(command.LoanId);
                    audit.WithTarget(loan.Id);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a target read from a generated value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a target read from a generated value")]
    public Task AcceptsATargetReadFromAGeneratedValue() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed record RegisterReaderCommand(string Name);

            internal sealed class RegisterReaderCommandHandler
            {
                public void Handle(RegisterReaderCommand command, IAuditScope audit)
                {
                    var newId = Guid.NewGuid();
                    audit.WithTarget(newId);
                }
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a constant audit value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a constant audit value")]
    public Task AcceptsAConstantAuditValue() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed record RenewLoanCommand(Guid LoanId);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                    audit.WithTarget("loans");
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a message value in a query handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a message value in a query handler")]
    public Task AcceptsAMessageValueInAQueryHandler() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed record ListLoansQuery(Guid ReaderId);

            internal sealed class ListLoansQueryHandler
            {
                public void Handle(ListLoansQuery query, IAuditScope audit) =>
                    audit.WithTarget(query.ReaderId);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a target call on another receiver type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a target call on another receiver type")]
    public Task AcceptsATargetCallOnAnotherReceiverType() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface ITraceScope
            {
                ITraceScope WithTarget(object target);
            }

            public sealed record RenewLoanCommand(Guid LoanId);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, ITraceScope trace) =>
                    trace.WithTarget(command.LoanId);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 stays silent outside Application and Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 stays silent outside Application and Infrastructure")]
    public Task StaysSilentOutsideItsLayers() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
                IAuditScope WithReason(string reason);
            }

            public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                    audit.WithTarget(command.LoanId);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS2013 reports a reason the audit definition already sets from the message.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 reports a reason the audit definition already sets from the message")]
    public Task ReportsAReasonTheAuditDefinitionSetsFromTheMessage() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithReason(string reason);
            }

            public interface IAuditDefinition<TMessage>
            {
                AuditDeclaration Audit { get; }
            }

            public sealed class AuditDeclaration
            {
                public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
            }

            public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

            internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
            {
                public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                    .WithReasonFrom<RenewLoanCommand>(static command => command.ReaderName);
            }

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                    audit.{|LS2013:WithReason|}($"Renewed by {command.ReaderName}");
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a reason when the audit definition sets no reason.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a reason when the audit definition sets no reason")]
    public Task AcceptsAReasonWhenTheAuditDefinitionSetsNoReason() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithReason(string reason);
            }

            public interface IAuditDefinition<TMessage>
            {
                AuditDeclaration Audit { get; }
            }

            public sealed class AuditDeclaration
            {
                public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                public AuditDeclaration WithTargetFrom<TMessage>(Func<TMessage, string> selector) => this;
            }

            public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

            internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
            {
                public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                    .WithTargetFrom<RenewLoanCommand>(static command => command.LoanId.ToString());
            }

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                    audit.WithReason($"Renewed by {command.ReaderName}");
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a reason when the audit definition sets it from the result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a reason when the audit definition sets it from the result")]
    public Task AcceptsAReasonWhenTheAuditDefinitionSetsItFromTheResult() =>
        Verify.AnalyzerAsync<HandlerAuditValueAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface IAuditScope
            {
                IAuditScope WithReason(string reason);
            }

            public interface IAuditDefinition<TMessage>
            {
                AuditDeclaration Audit { get; }
            }

            public sealed class AuditDeclaration
            {
                public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                public AuditDeclaration WithReasonFromResult<TMessage, TResult>(Func<TMessage, TResult, string> selector) => this;
            }

            public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

            public sealed record RenewLoanResult(string ReaderName);

            internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
            {
                public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                    .WithReasonFromResult<RenewLoanCommand, RenewLoanResult>((message, result) => result.ReaderName);
            }

            internal sealed class RenewLoanCommandHandler
            {
                public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                    audit.WithReason(command.ReaderName);
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2013 accepts a reason when the model bridge declares a runtime reason.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 accepts a reason when the model bridge declares a runtime reason")]
    public Task AcceptsAReasonWhenTheModelBridgeDeclaresARuntimeReason() =>
        Verify.AnalyzerWithRecordsAsync<HandlerAuditValueAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IAuditScope
                {
                    IAuditScope WithReason(string reason);
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

                internal sealed class RenewLoanCommandHandler
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        audit.WithReason($"Renewed by {command.ReaderName}");
                }
                """)],
            [(".litespec/generated/litespec-model.json", """
                {
                  "schemaVersion": 1,
                  "modules": ["shop"],
                  "useCases": [
                    {
                      "id": "use-case/shop.renew-loan",
                      "module": "shop",
                      "messageType": "RenewLoanCommand",
                      "auditReasonSource": "runtime",
                      "crossModuleDispatches": []
                    }
                  ],
                  "events": [],
                  "reactions": []
                }
                """)]);

    /// <summary>LS2013 reports a reason from the message when the model bridge declares a message reason.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#declare-the-audit-target-and-reason-beside-the-message</proves>
    [Fact(DisplayName = "LS2013 reports a reason from the message when the model bridge declares a message reason")]
    public Task ReportsAReasonFromTheMessageWhenTheModelBridgeDeclaresAMessageReason() =>
        Verify.AnalyzerWithRecordsAsync<HandlerAuditValueAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IAuditScope
                {
                    IAuditScope WithReason(string reason);
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName);

                internal sealed class RenewLoanCommandHandler
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        audit.{|LS2013:WithReason|}($"Renewed by {command.ReaderName}");
                }
                """)],
            [(".litespec/generated/litespec-model.json", """
                {
                  "schemaVersion": 1,
                  "modules": ["shop"],
                  "useCases": [
                    {
                      "id": "use-case/shop.renew-loan",
                      "module": "shop",
                      "messageType": "RenewLoanCommand",
                      "auditReasonSource": "message.ReaderName",
                      "crossModuleDispatches": []
                    }
                  ],
                  "events": [],
                  "reactions": []
                }
                """)]);
}
