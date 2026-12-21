using LiteSpec.Analyzers.Rules.Parity;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Parity;

/// <summary>Tests for LS5018, the synced model bridge parity rule.</summary>
public sealed class SpecParityAnalyzerTests
{
    /// <summary>LS5018 reports a command handler missing its synced use case mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a command handler missing its synced use case mark")]
    public Task ReportsACommandHandlerMissingItsSyncedUseCaseMark() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                internal sealed class {|LS5018:CreateTodoListCommandHandler|} : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")))]);

    /// <summary>LS5018 accepts a command handler carrying its synced use case mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a command handler carrying its synced use case mark")]
    public Task AcceptsACommandHandlerCarryingItsSyncedUseCaseMark() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")))]);

    /// <summary>LS5018 reports a handler mark naming another use case.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler mark naming another use case")]
    public Task ReportsAHandlerMarkNamingAnotherUseCase() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                /// <implements>use-case/shop.other-thing</implements>
                internal sealed class {|LS5018:CreateTodoListCommandHandler|} : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")))]);

    /// <summary>LS5018 reports a query handler missing its synced use case mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a query handler missing its synced use case mark")]
    public Task ReportsAQueryHandlerMissingItsSyncedUseCaseMark() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IQueryHandler<TQuery, TResult> { }

                public sealed record ListLoansQuery(Guid ReaderId);

                public sealed record ListLoansResult(int Count);

                internal sealed class {|LS5018:ListLoansQueryHandler|} : IQueryHandler<ListLoansQuery, ListLoansResult>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.list-loans", "shop", "ListLoansQuery")))]);

    /// <summary>LS5018 stays silent when no model bridge file is supplied.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 stays silent when no model bridge file is supplied")]
    public Task StaysSilentWhenNoModelBridgeFileIsSupplied() =>
        Verify.AnalyzerAsync<SpecParityAnalyzer>("""
            using System;

            namespace Shop.Loans;

            public interface ICommandHandler<TCommand, TResult> { }

            public sealed record CreateTodoListCommand(string Title);

            public sealed record CreateTodoListResult(Guid Id);

            internal sealed class CreateTodoListCommandHandler : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS5018 stays silent in test files even when a model bridge file is supplied.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 stays silent in test files even when a model bridge file is supplied")]
    public Task StaysSilentInTestFilesEvenWhenAModelBridgeFileIsSupplied() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Tests/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                internal sealed class CreateTodoListCommandHandler : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")))]);

    /// <summary>LS5018 accepts a reaction handler subscribed to its synced trigger event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a reaction handler subscribed to its synced trigger event")]
    public Task AcceptsAReactionHandlerSubscribedToItsSyncedTriggerEvent() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class ScheduleReminderEventHandler : IEventHandler<TodoItemAddedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")))]);

    /// <summary>LS5018 reports a reaction handler subscribed to another event type than its synced trigger.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a reaction handler subscribed to another event type than its synced trigger")]
    public Task ReportsAReactionHandlerSubscribedToAnotherEventTypeThanItsSyncedTrigger() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedModuleEvent(Guid TodoItemId);

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<TodoItemAddedModuleEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")))]);

    /// <summary>LS5018 reports a reaction handler missing its synced reaction mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a reaction handler missing its synced reaction mark")]
    public Task ReportsAReactionHandlerMissingItsSyncedReactionMark() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<TodoItemAddedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")))]);

    /// <summary>LS5018 reports a reaction event whose synced visibility disagrees with the reaction entry.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a reaction event whose synced visibility disagrees with the reaction entry")]
    public Task ReportsAReactionEventWhoseSyncedVisibilityDisagreesWithTheReactionEntry() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<TodoItemAddedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "module", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")))]);

    /// <summary>LS5018 reports a handler dispatching a cross-module command its synced use case does not declare.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler dispatching a cross-module command its synced use case does not declare")]
    public Task ReportsAHandlerDispatchingACrossModuleCommandItsSyncedUseCaseDoesNotDeclare() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task SendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public sealed record ScheduleReminderCommand(string TodoId);

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command) =>
                        await mediator.{|LS5018:SendAsync|}(new ScheduleReminderCommand(command.Title));
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")
                + ","
                + UseCase("use-case/reminders.schedule-reminder", "reminders", "ScheduleReminderCommand")))]);

    /// <summary>LS5018 accepts a handler dispatching a declared cross-module command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a handler dispatching a declared cross-module command")]
    public Task AcceptsAHandlerDispatchingADeclaredCrossModuleCommand() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task SendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public sealed record ScheduleReminderCommand(string TodoId);

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command) =>
                        await mediator.SendAsync(new ScheduleReminderCommand(command.Title));
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand", crossModuleDispatchesJson: "[\"ScheduleReminderCommand\"]")
                + ","
                + UseCase("use-case/reminders.schedule-reminder", "reminders", "ScheduleReminderCommand")))]);

    /// <summary>LS5018 accepts a handler dispatching a same-module command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a handler dispatching a same-module command")]
    public Task AcceptsAHandlerDispatchingASameModuleCommand() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task SendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public sealed record SendWelcomeCommand(string Title);

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command) =>
                        await mediator.SendAsync(new SendWelcomeCommand(command.Title));
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")
                + ","
                + UseCase("use-case/shop.send-welcome", "shop", "SendWelcomeCommand")))]);

    /// <summary>LS5018 reports a handler audit reason read from another message property than the declared source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler audit reason read from another message property than the declared source")]
    public Task ReportsAHandlerAuditReasonReadFromAnotherMessagePropertyThanTheDeclaredSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditScope
                {
                    IAuditScope WithReason(string reason);
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        audit.{|LS5018:WithReason|}($"Renewed by {command.OtherName}");
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);

    /// <summary>LS5018 accepts a handler audit reason read from the declared message property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a handler audit reason read from the declared message property")]
    public Task AcceptsAHandlerAuditReasonReadFromTheDeclaredMessageProperty() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditScope
                {
                    IAuditScope WithReason(string reason);
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        audit.WithReason(command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);

    /// <summary>LS5018 accepts a handler audit reason when the bridge declares a runtime source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a handler audit reason when the bridge declares a runtime source")]
    public Task AcceptsAHandlerAuditReasonWhenTheBridgeDeclaresARuntimeSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditScope
                {
                    IAuditScope WithReason(string reason);
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        audit.WithReason($"Renewed by {command.OtherName}");
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"runtime\"")))]);

    /// <summary>LS5018 reports an audit definition reason selector when the bridge declares a runtime source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an audit definition reason selector when the bridge declares a runtime source")]
    public Task ReportsAnAuditDefinitionReasonSelectorWhenTheBridgeDeclaresARuntimeSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .{|LS5018:WithReasonFrom|}<RenewLoanCommand>(static command => command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"runtime\"")))]);

    /// <summary>LS5018 reports an audit definition reason selector reading another property than the declared source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an audit definition reason selector reading another property than the declared source")]
    public Task ReportsAnAuditDefinitionReasonSelectorReadingAnotherPropertyThanTheDeclaredSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .{|LS5018:WithReasonFrom|}<RenewLoanCommand>(static command => command.OtherName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);

    /// <summary>LS5018 accepts an audit definition reason selector reading the declared message property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts an audit definition reason selector reading the declared message property")]
    public Task AcceptsAnAuditDefinitionReasonSelectorReadingTheDeclaredMessageProperty() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .WithReasonFrom<RenewLoanCommand>(static command => command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);

    /// <summary>LS5018 accepts a polymorphic base-interface event handler (such as <c>IEventHandler&lt;IIntegrationEvent&gt;</c>) covering a multi-trigger reaction.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a polymorphic interface event handler covering a multi-trigger reaction")]
    public Task AcceptsPolymorphicInterfaceEventHandler() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Platform/Application/Source.cs", """
                namespace Shop.Platform;

                public interface IIntegrationEvent { }

                public interface IEventHandler<TEvent> { }

                /// <implements>reaction/operations.publish-record</implements>
                internal sealed class PublishToTransportOnIntegrationEventHandler : IEventHandler<IIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/operations.publish-record", "event/tasks.todo-item-added", "integration")))]);

    /// <summary>LS5018 accepts a reaction handler subscribed to a later trigger event of its synced multi-trigger reaction.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a reaction handler subscribed to a later trigger event of its synced multi-trigger reaction")]
    public Task AcceptsAReactionHandlerSubscribedToALaterTriggerEventOfItsSyncedMultiTriggerReaction() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                public sealed record TodoItemCompletedIntegrationEvent(Guid TodoItemId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class ScheduleReminderEventHandler : IEventHandler<TodoItemCompletedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent")
                    + ","
                    + Event("event/tasks.todo-item-completed", "integration", "TodoItemCompletedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")
                    + ","
                    + Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-completed", "integration")))]);
    /// <summary>LS5018 reports a multi-trigger reaction handler subscribed to an event that is none of its trigger events.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a multi-trigger reaction handler subscribed to an event that is none of its trigger events")]
    public Task ReportsAMultiTriggerReactionHandlerSubscribedToAnEventThatIsNoneOfItsTriggerEvents() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                public sealed record TodoItemCompletedIntegrationEvent(Guid TodoItemId);

                public sealed record TodoListAddedIntegrationEvent(Guid TodoListId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<TodoListAddedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent")
                    + ","
                    + Event("event/tasks.todo-item-completed", "integration", "TodoItemCompletedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")
                    + ","
                    + Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-completed", "integration")))]);
    /// <summary>LS5018 reports a reaction handler missing marks for two synced reactions on the same event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a reaction handler missing marks for two synced reactions on the same event")]
    public Task ReportsAReactionHandlerMissingMarksForTwoSyncedReactionsOnTheSameEvent() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<TodoItemAddedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")
                    + ","
                    + Reaction("reaction/reminders.send-email", "event/tasks.todo-item-added", "integration")))]);
    /// <summary>LS5018 reports a marked reaction whose trigger event is missing from the synced events.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a marked reaction whose trigger event is missing from the synced events")]
    public Task ReportsAMarkedReactionWhoseTriggerEventIsMissingFromTheSyncedEvents() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<TodoItemAddedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.missing-event", "integration")))]);
    /// <summary>LS5018 reports a reaction handler with no valid mark whose event matches no synced trigger event type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a reaction handler with no valid mark whose event matches no synced trigger event type")]
    public Task ReportsAReactionHandlerWithNoValidMarkWhoseEventMatchesNoSyncedTriggerEventType() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedModuleEvent(Guid TodoItemId);

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<TodoItemAddedModuleEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "integration", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "integration")))]);
    /// <summary>LS5018 reports a domain event reaction handler missing its synced reaction mark.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a domain event reaction handler missing its synced reaction mark")]
    public Task ReportsADomainEventReactionHandlerMissingItsSyncedReactionMark() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IDomainEventReaction<TEvent> { }

                public sealed record TodoItemAddedDomainEvent(Guid TodoItemId);

                internal sealed class {|LS5018:ScheduleReminderDomainEventReaction|} : IDomainEventReaction<TodoItemAddedDomainEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("event/tasks.todo-item-added", "domain", "TodoItemAddedDomainEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "event/tasks.todo-item-added", "domain")))]);
    /// <summary>LS5018 reports a cross-module dispatch made by a helper type called from a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a cross-module dispatch made by a helper type called from a handler")]
    public Task ReportsACrossModuleDispatchMadeByAHelperTypeCalledFromAHandler() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task SendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public sealed record ScheduleReminderCommand(string TodoId);

                internal sealed class ReminderDispatcher(ICommandMediator mediator)
                {
                    public async Task DispatchAsync(string title) =>
                        await mediator.{|LS5018:SendAsync|}(new ScheduleReminderCommand(title));
                }

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command) =>
                        await new ReminderDispatcher(mediator).DispatchAsync(command.Title);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")
                + ","
                + UseCase("use-case/reminders.schedule-reminder", "reminders", "ScheduleReminderCommand")))]);
    /// <summary>LS5018 reports a handler dispatching a command with no entry in the synced use cases.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler dispatching a command with no entry in the synced use cases")]
    public Task ReportsAHandlerDispatchingACommandWithNoEntryInTheSyncedUseCases() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task SendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public sealed record UnknownCommand(string Title);

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command) =>
                        await mediator.{|LS5018:SendAsync|}(new UnknownCommand(command.Title));
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")))]);
    /// <summary>LS5018 reports a handler dispatching a cross-module command carried with a base static type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler dispatching a cross-module command carried with a base static type")]
    public Task ReportsAHandlerDispatchingACrossModuleCommandCarriedWithABaseStaticType() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task SendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public abstract record TodoCommand(string Title);

                public sealed record ScheduleReminderCommand(string TodoId) : TodoCommand(TodoId);

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command)
                    {
                        TodoCommand message = new ScheduleReminderCommand(command.Title);
                        await mediator.{|LS5018:SendAsync|}(message);
                    }
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")
                + ","
                + UseCase("use-case/reminders.schedule-reminder", "reminders", "ScheduleReminderCommand")))]);
    /// <summary>LS5018 reports a handler dispatching a cross-module command through TrySendAsync.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler dispatching a cross-module command through TrySendAsync")]
    public Task ReportsAHandlerDispatchingACrossModuleCommandThroughTrySendAsync() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task<bool> TrySendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public sealed record ScheduleReminderCommand(string TodoId);

                /// <implements>use-case/shop.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command) =>
                        await mediator.{|LS5018:TrySendAsync|}(new ScheduleReminderCommand(command.Title));
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")
                + ","
                + UseCase("use-case/reminders.schedule-reminder", "reminders", "ScheduleReminderCommand")))]);
    /// <summary>LS5018 reports a query handler dispatching a cross-module query through QueryAsync.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a query handler dispatching a cross-module query through QueryAsync")]
    public Task ReportsAQueryHandlerDispatchingACrossModuleQueryThroughQueryAsync() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface IQueryHandler<TQuery, TResult> { }

                public interface IQueryMediator
                {
                    Task<TResult> QueryAsync<TQuery, TResult>(TQuery query);
                }

                public sealed record ListLoansQuery(Guid ReaderId);

                public sealed record ListLoansResult(int Count);

                public sealed record ScheduleReminderQuery(string TodoId);

                public sealed record ScheduleReminderResult(int Count);

                /// <implements>use-case/shop.list-loans</implements>
                internal sealed class ListLoansQueryHandler(IQueryMediator mediator) : IQueryHandler<ListLoansQuery, ListLoansResult>
                {
                    public async Task<ScheduleReminderResult> HandleAsync(ListLoansQuery query) =>
                        await mediator.{|LS5018:QueryAsync|}<ScheduleReminderQuery, ScheduleReminderResult>(new ScheduleReminderQuery(query.ReaderId.ToString()));
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.list-loans", "shop", "ListLoansQuery")
                + ","
                + UseCase("use-case/reminders.schedule-reminder", "reminders", "ScheduleReminderQuery")))]);
    /// <summary>LS5018 accepts an audit definition selector reading a typed identifier Value member of the declared property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts an audit definition selector reading a typed identifier Value member of the declared property")]
    public Task AcceptsAnAuditDefinitionSelectorReadingATypedIdentifierValueMemberOfTheDeclaredProperty() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record LoanId(Guid Value);

                public sealed record RenewLoanCommand(LoanId LoanId);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .WithReasonFrom<RenewLoanCommand>(static command => command.LoanId.Value.ToString());
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.LoanId\"")))]);
    /// <summary>LS5018 accepts a handler audit reason read through a local assigned from the declared message property.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a handler audit reason read through a local assigned from the declared message property")]
    public Task AcceptsAHandlerAuditReasonReadThroughALocalAssignedFromTheDeclaredMessageProperty() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditScope
                {
                    IAuditScope WithReason(string reason);
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit)
                    {
                        var reason = command.ReaderName;
                        audit.WithReason(reason);
                    }
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);
    /// <summary>LS5018 accepts a handler audit reason passed to a static extension-form WithReason call.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a handler audit reason passed to a static extension-form WithReason call")]
    public Task AcceptsAHandlerAuditReasonPassedToAStaticExtensionFormWithReasonCall() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditScope { }

                public static class AuditScopeExtensions
                {
                    public static IAuditScope WithReason(this IAuditScope scope, string reason) => scope;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        AuditScopeExtensions.WithReason(audit, command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);
    /// <summary>LS5018 reports a handler audit reason read from another property in a static extension-form WithReason call.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler audit reason read from another property in a static extension-form WithReason call")]
    public Task ReportsAHandlerAuditReasonReadFromAnotherPropertyInAStaticExtensionFormWithReasonCall() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditScope { }

                public static class AuditScopeExtensions
                {
                    public static IAuditScope WithReason(this IAuditScope scope, string reason) => scope;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        AuditScopeExtensions.{|LS5018:WithReason|}(audit, command.OtherName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);
    /// <summary>LS5018 reports an audit definition result selector reading another property than the declared source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an audit definition result selector reading another property than the declared source")]
    public Task ReportsAnAuditDefinitionResultSelectorReadingAnotherPropertyThanTheDeclaredSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFromResult<TMessage, TResult>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .{|LS5018:WithReasonFromResult|}<RenewLoanCommand, RenewLoanResult>(static command => command.OtherName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message.ReaderName\"")))]);
    /// <summary>LS5018 reports a handler audit reason when the bridge declares a malformed audit reason source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a handler audit reason when the bridge declares a malformed audit reason source")]
    public Task ReportsAHandlerAuditReasonWhenTheBridgeDeclaresAMalformedAuditReasonSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditScope
                {
                    IAuditScope WithReason(string reason);
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                    public void Handle(RenewLoanCommand command, IAuditScope audit) =>
                        audit.{|LS5018:WithReason|}(command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"message\"")))]);
    /// <summary>LS5018 reports an audit definition when the bridge declares a malformed audit reason source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an audit definition when the bridge declares a malformed audit reason source")]
    public Task ReportsAnAuditDefinitionWhenTheBridgeDeclaresAMalformedAuditReasonSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }

                internal sealed class {|LS5018:RenewLoanCommandAuditDefinition|} : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .WithReasonFrom<RenewLoanCommand>(static command => command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"declared-source\"")))]);
    /// <summary>LS5018 reports an audit definition in a separate file when the bridge declares a runtime source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an audit definition in a separate file when the bridge declares a runtime source")]
    public Task ReportsAnAuditDefinitionInASeparateFileWhenTheBridgeDeclaresARuntimeSource() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [
                ("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }
                """),
                ("Shop.Spending/Application/RenewLoanCommandAuditDefinition.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .{|LS5018:WithReasonFrom|}<RenewLoanCommand>(static command => command.ReaderName);
                }
                """)
            ],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"runtime\"")))]);
    /// <summary>LS5018 stays silent for an audit definition in a generated file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 stays silent for an audit definition in a generated file")]
    public Task StaysSilentForAnAuditDefinitionInAGeneratedFile() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [
                ("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                public sealed record RenewLoanResult(Guid Id);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler : ICommandHandler<RenewLoanCommand, RenewLoanResult>
                {
                }
                """),
                ("Shop.Spending/Application/RenewLoanCommandAuditDefinition.generated.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .WithReasonFrom<RenewLoanCommand>(static command => command.ReaderName);
                }
                """)
            ],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"runtime\"")))]);
    /// <summary>LS5018 reports an audit definition when no handler type for its message is in the compilation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an audit definition when no handler type for its message is in the compilation")]
    public Task ReportsAnAuditDefinitionWhenNoHandlerTypeForItsMessageIsInTheCompilation() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .{|LS5018:WithReasonFrom|}<RenewLoanCommand>(static command => command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"runtime\"")))]);
    /// <summary>LS5018 reports an audit definition when its handler is identified only by suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an audit definition when its handler is identified only by suffix")]
    public Task ReportsAnAuditDefinitionWhenItsHandlerIsIdentifiedOnlyBySuffix() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IAuditDefinition<TMessage>
                {
                    AuditDeclaration Audit { get; }
                }

                public sealed class AuditDeclaration
                {
                    public static AuditDeclaration Audited(string id, string category, string targetKind) => new();

                    public AuditDeclaration WithReasonFrom<TMessage>(Func<TMessage, string> selector) => this;
                }

                public sealed record RenewLoanCommand(Guid LoanId, string ReaderName, string OtherName);

                /// <implements>use-case/shop.renew-loan</implements>
                internal sealed class RenewLoanCommandHandler
                {
                }

                internal sealed class RenewLoanCommandAuditDefinition : IAuditDefinition<RenewLoanCommand>
                {
                    public AuditDeclaration Audit => AuditDeclaration.Audited("use-case/shop.renew-loan", "loan-renewal", "loan")
                        .{|LS5018:WithReasonFrom|}<RenewLoanCommand>(static command => command.ReaderName);
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.renew-loan", "shop", "RenewLoanCommand", "\"runtime\"")))]);
    /// <summary>LS5018 accepts a reaction handler subscribed to the integration event translating its domain trigger.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a reaction handler subscribed to the integration event translating its domain trigger")]
    public Task AcceptsAReactionHandlerSubscribedToTheTranslatedIntegrationEventOfItsDomainTrigger() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedIntegrationEvent(Guid TodoItemId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class ScheduleReminderEventHandler : IEventHandler<TodoItemAddedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("domain-event/tasks.todo-item-added", "domain", "TasksTodoItemAddedDomainEvent")
                    + ","
                    + Event("integration-event/reminders.todo-item-added", "integration", "TodoItemAddedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "domain-event/tasks.todo-item-added", "domain")))]);

    /// <summary>LS5018 accepts a reaction handler subscribed to the module event translating its domain trigger.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a reaction handler subscribed to the module event translating its domain trigger")]
    public Task AcceptsAReactionHandlerSubscribedToTheTranslatedModuleEventOfItsDomainTrigger() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record TodoItemAddedModuleEvent(Guid TodoItemId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class ScheduleReminderEventHandler : IEventHandler<TodoItemAddedModuleEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("domain-event/tasks.todo-item-added", "domain", "TasksTodoItemAddedDomainEvent")
                    + ","
                    + Event("module-event/reminders.todo-item-added", "module", "TodoItemAddedModuleEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "domain-event/tasks.todo-item-added", "domain")))]);

    /// <summary>LS5018 reports a reaction handler subscribed to an unrelated contract event of its domain trigger.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a reaction handler subscribed to an unrelated contract event of its domain trigger")]
    public Task ReportsAReactionHandlerSubscribedToAnUnrelatedContractEventOfItsDomainTrigger() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEventHandler<TEvent> { }

                public sealed record LoanReturnedIntegrationEvent(Guid LoanId);

                /// <implements>reaction/reminders.schedule-reminder</implements>
                internal sealed class {|LS5018:ScheduleReminderEventHandler|} : IEventHandler<LoanReturnedIntegrationEvent>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                eventsJson: Event("domain-event/tasks.todo-item-added", "domain", "TasksTodoItemAddedDomainEvent")
                    + ","
                    + Event("integration-event/reminders.loan-returned", "integration", "LoanReturnedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.schedule-reminder", "domain-event/tasks.todo-item-added", "domain")))]);

    /// <summary>LS5018 accepts a handler carrying a valid mark for another use case sharing its message type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a handler carrying a valid mark for another use case sharing its message type")]
    public Task AcceptsAHandlerCarryingAValidMarkForAnotherUseCaseSharingItsMessageType() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                /// <implements>use-case/reminders.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")
                + ","
                + UseCase("use-case/reminders.create-todo-list", "reminders", "CreateTodoListCommand")))]);

    /// <summary>LS5018 attributes a dispatch to the marked use case when two use cases share a message type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 attributes a dispatch to the marked use case when two use cases share a message type")]
    public Task AttributesADispatchToTheMarkedUseCaseWhenTwoUseCasesShareAMessageType() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;
                using System.Threading.Tasks;

                namespace Shop.Loans;

                public interface ICommandHandler<TCommand, TResult> { }

                public interface ICommandMediator
                {
                    Task SendAsync<TMessage>(TMessage message);
                }

                public sealed record CreateTodoListCommand(string Title);

                public sealed record CreateTodoListResult(Guid Id);

                public sealed record ScheduleReminderCommand(string TodoId);

                /// <implements>use-case/reminders.create-todo-list</implements>
                internal sealed class CreateTodoListCommandHandler(ICommandMediator mediator) : ICommandHandler<CreateTodoListCommand, CreateTodoListResult>
                {
                    public async Task HandleAsync(CreateTodoListCommand command) =>
                        await mediator.SendAsync(new ScheduleReminderCommand(command.Title));
                }
                """)],
            [(".litespec/generated/litespec-model.json", Model(
                UseCase("use-case/shop.create-todo-list", "shop", "CreateTodoListCommand")
                + ","
                + UseCase("use-case/reminders.create-todo-list", "reminders", "CreateTodoListCommand", crossModuleDispatchesJson: "[\"ScheduleReminderCommand\"]")
                + ","
                + UseCase("use-case/tasks.schedule-reminder", "tasks", "ScheduleReminderCommand")))]);

    /// <summary>Builds one use-case entry of a litespec-model.json payload.</summary>
    /// <param name="id">The canonical use-case identifier.</param>
    /// <param name="module">The owning module slug.</param>
    /// <param name="messageType">The simple CLR message type name.</param>
    /// <param name="auditReasonSourceJson">The JSON token for the audit reason source, such as a quoted string or null.</param>
    /// <param name="crossModuleDispatchesJson">The JSON array token of declared cross-module dispatch message types.</param>
    /// <returns>The use-case entry JSON object text.</returns>
    private static string UseCase(
        string id, string module, string messageType,
        string auditReasonSourceJson = "null", string crossModuleDispatchesJson = "[]") =>
        $$"""
        {
          "id": "{{id}}",
          "module": "{{module}}",
          "messageType": "{{messageType}}",
          "auditReasonSource": {{auditReasonSourceJson}},
          "crossModuleDispatches": {{crossModuleDispatchesJson}}
        }
        """;

    /// <summary>Builds one event entry of a litespec-model.json payload.</summary>
    /// <param name="id">The canonical event identifier.</param>
    /// <param name="visibility">The declared event visibility.</param>
    /// <param name="clrType">The simple CLR event type name.</param>
    /// <returns>The event entry JSON object text.</returns>
    private static string Event(string id, string visibility, string clrType) =>
        $$"""
        {
          "id": "{{id}}",
          "visibility": "{{visibility}}",
          "clrType": "{{clrType}}"
        }
        """;

    /// <summary>Builds one reaction entry of a litespec-model.json payload.</summary>
    /// <param name="id">The canonical reaction identifier.</param>
    /// <param name="triggerEventId">The event identifier that triggers the reaction.</param>
    /// <param name="expectedVisibility">The expected visibility of the trigger event.</param>
    /// <returns>The reaction entry JSON object text.</returns>
    private static string Reaction(string id, string triggerEventId, string expectedVisibility) =>
        $$"""
        {
          "id": "{{id}}",
          "triggerEventId": "{{triggerEventId}}",
          "expectedVisibility": "{{expectedVisibility}}"
        }
        """;

    /// <summary>LS5018 skips host composition-root bridge handlers and development seeders under Hosting/Composition.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 skips host composition-root bridge handlers and development seeders")]
    public Task SkipsHostCompositionRootBridgeHandlersAndDevelopmentSeeders() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [
                ("Hosts/Shop.WebApi/Hosting/Composition/BridgeOrderConfirmedHandler.cs", """
                    using System;

                    namespace Shop.WebApi.Hosting.Composition;

                    public interface IEventHandler<TEvent> { }

                    public sealed record OrderConfirmedIntegrationEvent(Guid OrderId);

                    internal sealed class BridgeOrderConfirmedHandler : IEventHandler<OrderConfirmedIntegrationEvent>
                    {
                    }
                    """),
                ("Hosts/Shop.WebApi/Hosting/Composition/Seeding/SeedWorkbench.cs", """
                    using System.Threading.Tasks;

                    namespace Shop.WebApi.Hosting.Composition.Seeding;

                    public interface ICommandMediator
                    {
                        Task SendAsync<TMessage>(TMessage message);
                    }

                    public sealed record ScheduleReminderCommand(string TodoId);

                    /// <implements>use-case/shop.run-seed-packs</implements>
                    internal sealed class SeedWorkbench(ICommandMediator mediator)
                    {
                        public async Task RunAsync() =>
                            await mediator.SendAsync(new ScheduleReminderCommand("todo-1"));
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Model(
                useCasesJson: UseCase("use-case/shop.run-seed-packs", "shop", "RunSeedPacksCommand")
                    + ","
                    + UseCase("use-case/reminders.schedule-reminder", "reminders", "ScheduleReminderCommand"),
                eventsJson: Event("event/shop.order-confirmed", "integration", "OrderConfirmedIntegrationEvent"),
                reactionsJson: Reaction("reaction/reminders.notify-order", "event/shop.order-confirmed", "integration")))]);

    /// <summary>Builds a complete litespec-model.json payload from entry JSON fragments.</summary>
    /// <param name="useCasesJson">The comma-separated use-case entry objects, or empty for none.</param>
    /// <param name="eventsJson">The comma-separated event entry objects, or empty for none.</param>
    /// <param name="reactionsJson">The comma-separated reaction entry objects, or empty for none.</param>
    /// <returns>The complete model bridge JSON document text.</returns>
    private static string Model(string useCasesJson = "", string eventsJson = "", string reactionsJson = "") =>
        $$"""
        {
          "schemaVersion": 1,
          "modules": ["shop", "reminders", "tasks"],
          "useCases": [{{useCasesJson}}],
          "events": [{{eventsJson}}],
          "reactions": [{{reactionsJson}}]
        }
        """;
}
