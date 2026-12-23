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

    /// <summary>LS5018 reports a hand-written type suppressing a Bridge v2 generated slot.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a hand-written type suppressing a Bridge v2 generated slot")]
    public Task ReportsAHandWrittenTypeSuppressingAGeneratedSlot() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Domain/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class {|LS5018:TodoList|}
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                generatedTypesJson: GeneratedType("TodoList", "aggregate", "aggregate/shop.todo-lists", "shop")))]);

    /// <summary>LS5018 stays silent for a type declared only in a generated file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 stays silent for a type declared only in a generated file")]
    public Task StaysSilentForATypeDeclaredOnlyInAGeneratedFile() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Domain/TodoList.generated.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class TodoList
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                generatedTypesJson: GeneratedType("TodoList", "aggregate", "aggregate/shop.todo-lists", "shop")))]);

    /// <summary>LS5018 accepts a sanctioned partial declaration of a generated type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a sanctioned partial declaration of a generated type")]
    public Task AcceptsASanctionedPartialDeclarationOfAGeneratedType() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [
                ("Shop.Spending/Domain/TodoList.generated.cs", """
                    namespace Shop.Loans;

                    public partial class TodoList
                    {
                    }
                    """),
                ("Shop.Spending/Domain/TodoList.cs", """
                    namespace Shop.Loans;

                    public partial class TodoList
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", ModelV2(
                generatedTypesJson: GeneratedType("TodoList", "aggregate", "aggregate/shop.todo-lists", "shop"),
                sanctionedPartialsJson: SanctionedPartial("TodoList", "aggregate", "aggregate/shop.todo-lists")))]);

    /// <summary>LS5018 reports a non-partial hand-written copy of a sanctioned partial type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a non-partial hand-written copy of a sanctioned partial type")]
    public Task ReportsANonPartialHandWrittenCopyOfASanctionedPartialType() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Domain/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class {|LS5018:TodoList|}
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                generatedTypesJson: GeneratedType("TodoList", "aggregate", "aggregate/shop.todo-lists", "shop"),
                sanctionedPartialsJson: SanctionedPartial("TodoList", "aggregate", "aggregate/shop.todo-lists")))]);

    /// <summary>LS5018 reports a custom handler missing its Bridge v2 reason.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a custom handler missing its Bridge v2 reason")]
    public Task ReportsACustomHandlerMissingItsReason() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class {|LS5018:RenewLoanCommandHandler|}
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                generatedTypesJson: GeneratedType("RenewLoanCommandHandler", "handler", "use-case/shop.renew-loan", "shop"),
                customHandlersJson: CustomHandler("use-case/shop.renew-loan", "shop", "RenewLoanCommandHandler")))]);

    /// <summary>LS5018 accepts a custom handler carrying its Bridge v2 reason.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a custom handler carrying its Bridge v2 reason")]
    public Task AcceptsACustomHandlerCarryingItsReason() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class RenewLoanCommandHandler
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                generatedTypesJson: GeneratedType("RenewLoanCommandHandler", "handler", "use-case/shop.renew-loan", "shop"),
                customHandlersJson: CustomHandler("use-case/shop.renew-loan", "shop", "RenewLoanCommandHandler", "\"non-declarative-audit\"")))]);

    /// <summary>LS5018 reports an endpoint mapping whose verb disagrees with its Bridge v2 entry.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports an endpoint mapping whose verb disagrees with its Bridge v2 entry")]
    public Task ReportsAnEndpointMappingWithTheWrongHttpVerb() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/WebApi/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEndpointRouteBuilderStub
                {
                    IEndpointRouteBuilderStub MapGet(string route, Action handler);

                    IEndpointRouteBuilderStub MapPost(string route, Action handler);
                }

                internal sealed class CreateTodoListEndpoint
                {
                    public void Map(IEndpointRouteBuilderStub app) =>
                        app.{|LS5018:MapPost|}("/todo-lists", static () => { });
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                endpointsJson: Endpoint("use-case/shop.create-todo-list", "shop", "GET", "/todo-lists", "CreateTodoListEndpoint")))]);

    /// <summary>LS5018 accepts an endpoint mapping with the declared Bridge v2 verb.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts an endpoint mapping with the declared Bridge v2 verb")]
    public Task AcceptsAnEndpointMappingWithTheDeclaredHttpVerb() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/WebApi/Source.cs", """
                using System;

                namespace Shop.Loans;

                public interface IEndpointRouteBuilderStub
                {
                    IEndpointRouteBuilderStub MapGet(string route, Action handler);

                    IEndpointRouteBuilderStub MapPost(string route, Action handler);
                }

                internal sealed class CreateTodoListEndpoint
                {
                    public void Map(IEndpointRouteBuilderStub app) =>
                        app.MapGet("/todo-lists", static () => { });
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                endpointsJson: Endpoint("use-case/shop.create-todo-list", "shop", "GET", "/todo-lists", "CreateTodoListEndpoint")))]);

    /// <summary>LS5018 reports a module leaving its generated reader unregistered.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 reports a module leaving its generated reader unregistered")]
    public Task ReportsAModuleLeavingItsGeneratedReaderUnregistered() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/ShopModule.cs", """
                    using System;

                    namespace Shop.Loans;

                    internal sealed class {|LS5018:ShopModule|}
                    {
                        public void Register(object services)
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Infrastructure/EfCoreTodoReader.generated.cs", """
                    namespace Shop.Loans;

                    public sealed class EfCoreTodoReader
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", ModelV2(
                readerRegistrationsJson: ReaderRegistration("shop", "ITodoReader", "EfCoreTodoReader")))]);

    /// <summary>LS5018 accepts a module calling generated wiring for its reader.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a module calling generated wiring for its reader")]
    public Task AcceptsAModuleCallingGeneratedWiringForItsReader() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/ShopModule.cs", """
                    using System;

                    namespace Shop.Loans;

                    public static class GeneratedWiring
                    {
                        public static void AddGeneratedReaders(object services)
                        {
                        }
                    }

                    internal sealed class ShopModule
                    {
                        public void Register(object services) => GeneratedWiring.AddGeneratedReaders(services);
                    }
                    """),
                ("Shop.Spending/Infrastructure/EfCoreTodoReader.generated.cs", """
                    namespace Shop.Loans;

                    public sealed class EfCoreTodoReader
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", ModelV2(
                readerRegistrationsJson: ReaderRegistration("shop", "ITodoReader", "EfCoreTodoReader")))]);

    /// <summary>LS5018 stays silent for a module whose generated reader is absent from the compilation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 stays silent for a module whose generated reader is absent from the compilation")]
    public Task StaysSilentForAModuleWhoseGeneratedReaderIsAbsent() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [("Shop.Spending/Infrastructure/ShopModule.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class ShopModule
                {
                    public void Register(object services)
                    {
                    }
                }
                """)],
            [(".litespec/generated/litespec-model.json", ModelV2(
                readerRegistrationsJson: ReaderRegistration("shop", "ITodoReader", "EfCoreTodoReader")))]);

    /// <summary>LS5018 accepts a module whose generated wiring references its reader.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5018 accepts a module whose generated wiring references its reader")]
    public Task AcceptsAModuleWhoseGeneratedWiringReferencesItsReader() =>
        Verify.AnalyzerWithRecordsAsync<SpecParityAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/ShopModule.cs", """
                    namespace Shop.Loans;

                    public partial class ShopModule
                    {
                    }
                    """),
                ("Shop.Spending/Infrastructure/ShopModule.generated.cs", """
                    namespace Shop.Loans;

                    public partial class ShopModule
                    {
                        public static EfCoreTodoReader CreateReader() => new EfCoreTodoReader();
                    }
                    """),
                ("Shop.Spending/Infrastructure/EfCoreTodoReader.generated.cs", """
                    namespace Shop.Loans;

                    public sealed class EfCoreTodoReader
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", ModelV2(
                readerRegistrationsJson: ReaderRegistration("shop", "ITodoReader", "EfCoreTodoReader")))]);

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

    /// <summary>Builds one generated-type entry of a Bridge v2 litespec-model.json payload.</summary>
    /// <param name="typeName">The simple CLR type name generated by sync.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="recordId">The record identifier driving generation.</param>
    /// <param name="module">The owning module slug.</param>
    /// <returns>The generated-type entry JSON object text.</returns>
    private static string GeneratedType(string typeName, string kind, string recordId, string module) =>
        $$"""
        {
          "typeName": "{{typeName}}",
          "kind": "{{kind}}",
          "recordId": "{{recordId}}",
          "module": "{{module}}"
        }
        """;

    /// <summary>Builds one sanctioned-partial entry of a Bridge v2 litespec-model.json payload.</summary>
    /// <param name="typeName">The simple CLR type name of the sanctioned partial.</param>
    /// <param name="kind">The slot kind.</param>
    /// <param name="recordId">The driving record identifier.</param>
    /// <returns>The sanctioned-partial entry JSON object text.</returns>
    private static string SanctionedPartial(string typeName, string kind, string recordId) =>
        $$"""
        {
          "typeName": "{{typeName}}",
          "kind": "{{kind}}",
          "recordId": "{{recordId}}"
        }
        """;

    /// <summary>Builds one custom-handler entry of a Bridge v2 litespec-model.json payload.</summary>
    /// <param name="useCaseId">The use-case record identifier.</param>
    /// <param name="module">The owning module slug.</param>
    /// <param name="handlerType">The simple CLR handler type name.</param>
    /// <param name="customHandlerReasonJson">The JSON token for the closed custom handler reason, such as a quoted string or null.</param>
    /// <returns>The custom-handler entry JSON object text.</returns>
    private static string CustomHandler(
        string useCaseId, string module, string handlerType, string customHandlerReasonJson = "null") =>
        $$"""
        {
          "useCaseId": "{{useCaseId}}",
          "module": "{{module}}",
          "handlerType": "{{handlerType}}",
          "customHandlerReason": {{customHandlerReasonJson}}
        }
        """;

    /// <summary>Builds one endpoint entry of a Bridge v2 litespec-model.json payload.</summary>
    /// <param name="useCaseId">The use-case record identifier.</param>
    /// <param name="module">The owning module slug.</param>
    /// <param name="method">The uppercase HTTP verb.</param>
    /// <param name="route">The declared HTTP route template.</param>
    /// <param name="endpointType">The generated endpoint simple CLR type name.</param>
    /// <returns>The endpoint entry JSON object text.</returns>
    private static string Endpoint(string useCaseId, string module, string method, string route, string endpointType) =>
        $$"""
        {
          "useCaseId": "{{useCaseId}}",
          "module": "{{module}}",
          "method": "{{method}}",
          "route": "{{route}}",
          "endpointType": "{{endpointType}}"
        }
        """;

    /// <summary>Builds one reader-registration entry of a Bridge v2 litespec-model.json payload.</summary>
    /// <param name="module">The owning module slug.</param>
    /// <param name="interfaceType">The public reader interface simple name.</param>
    /// <param name="implementationType">The generated reader implementation simple name.</param>
    /// <returns>The reader-registration entry JSON object text.</returns>
    private static string ReaderRegistration(string module, string interfaceType, string implementationType) =>
        $$"""
        {
          "module": "{{module}}",
          "interfaceType": "{{interfaceType}}",
          "implementationType": "{{implementationType}}"
        }
        """;

    /// <summary>Builds a complete Bridge v2 litespec-model.json payload from entry JSON fragments.</summary>
    /// <param name="useCasesJson">The comma-separated use-case entry objects, or empty for none.</param>
    /// <param name="eventsJson">The comma-separated event entry objects, or empty for none.</param>
    /// <param name="reactionsJson">The comma-separated reaction entry objects, or empty for none.</param>
    /// <param name="generatedTypesJson">The comma-separated generated-type entry objects, or empty for none.</param>
    /// <param name="sanctionedPartialsJson">The comma-separated sanctioned-partial entry objects, or empty for none.</param>
    /// <param name="customHandlersJson">The comma-separated custom-handler entry objects, or empty for none.</param>
    /// <param name="endpointsJson">The comma-separated endpoint entry objects, or empty for none.</param>
    /// <param name="readerRegistrationsJson">The comma-separated reader-registration entry objects, or empty for none.</param>
    /// <returns>The complete Bridge v2 model bridge JSON document text.</returns>
    private static string ModelV2(
        string useCasesJson = "",
        string eventsJson = "",
        string reactionsJson = "",
        string generatedTypesJson = "",
        string sanctionedPartialsJson = "",
        string customHandlersJson = "",
        string endpointsJson = "",
        string readerRegistrationsJson = "") =>
        $$"""
        {
          "schemaVersion": 2,
          "recordsHash": "test-records-hash",
          "modules": ["shop", "reminders", "tasks"],
          "useCases": [{{useCasesJson}}],
          "events": [{{eventsJson}}],
          "reactions": [{{reactionsJson}}],
          "generatedTypes": [{{generatedTypesJson}}],
          "sanctionedPartials": [{{sanctionedPartialsJson}}],
          "customHandlers": [{{customHandlersJson}}],
          "endpoints": [{{endpointsJson}}],
          "readerRegistrations": [{{readerRegistrationsJson}}]
        }
        """;
}
