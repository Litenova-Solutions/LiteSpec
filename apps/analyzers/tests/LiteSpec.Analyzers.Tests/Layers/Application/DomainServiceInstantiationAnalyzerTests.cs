using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2048, the domain service instantiation rule.</summary>
public sealed class DomainServiceInstantiationAnalyzerTests
{
    /// <summary>LS2048 reports a command handler constructing a Domain service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2048 reports a command handler constructing a Domain service")]
    public Task ReportsACommandHandlerConstructingADomainService() =>
        Verify.AnalyzerAsync<DomainServiceInstantiationAnalyzer>([
            ("Claimwick.Spending/Domain/Services/ExpenseApprovalService.cs", """
                namespace Claimwick.Spending;

                public sealed class ExpenseApprovalService
                {
                    public bool Approves(int amount) => amount > 0;
                }
                """),
            ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                namespace Claimwick.Spending;

                internal sealed class SubmitExpenseCommandHandler
                {
                    public bool Handle(int amount)
                    {
                        var service = new {|LS2048:ExpenseApprovalService|}();
                        return service.Approves(amount);
                    }
                }
                """),
        ]);

    /// <summary>LS2048 reports a query handler constructing a Domain policy.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2048 reports a query handler constructing a Domain policy")]
    public Task ReportsAQueryHandlerConstructingADomainPolicy() =>
        Verify.AnalyzerAsync<DomainServiceInstantiationAnalyzer>([
            ("Claimwick.Spending/Domain/Expenses/Policies/SpendingLimitPolicy.cs", """
                namespace Claimwick.Spending;

                public sealed class SpendingLimitPolicy
                {
                    public bool Allows(int amount) => amount > 0;
                }
                """),
            ("Claimwick.Spending/Application/ListExpenses/ListExpensesQueryHandler.cs", """
                namespace Claimwick.Spending;

                internal sealed class ListExpensesQueryHandler
                {
                    public bool Handle(int amount)
                    {
                        var policy = new {|LS2048:SpendingLimitPolicy|}();
                        return policy.Allows(amount);
                    }
                }
                """),
        ]);

    /// <summary>LS2048 reports a handler detected through its command handler contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2048 reports a handler detected through its command handler contract")]
    public Task ReportsAHandlerDetectedThroughItsContract() =>
        Verify.AnalyzerAsync<DomainServiceInstantiationAnalyzer>([
            ("Claimwick.Spending/Domain/Expenses/Policies/SpendingLimitPolicy.cs", """
                namespace Claimwick.Spending;

                public sealed class SpendingLimitPolicy
                {
                    public bool Allows(int amount) => amount > 0;
                }
                """),
            ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseUseCase.cs", """
                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>
                {
                }

                public sealed record SubmitExpenseCommand(int ExpenseId);

                internal sealed class SubmitExpenseUseCase : ICommandHandler<SubmitExpenseCommand, int>
                {
                    public int Handle(SubmitExpenseCommand command)
                    {
                        var policy = new {|LS2048:SpendingLimitPolicy|}();
                        return policy.Allows(command.ExpenseId) ? 1 : 0;
                    }
                }
                """),
        ]);

    /// <summary>LS2048 accepts an injected Domain service.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2048 accepts an injected Domain service")]
    public Task AcceptsAnInjectedDomainService() =>
        Verify.AnalyzerAsync<DomainServiceInstantiationAnalyzer>([
            ("Claimwick.Spending/Domain/Services/ExpenseApprovalService.cs", """
                namespace Claimwick.Spending;

                public sealed class ExpenseApprovalService
                {
                    public bool Approves(int amount) => amount > 0;
                }
                """),
            ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                namespace Claimwick.Spending;

                internal sealed class SubmitExpenseCommandHandler
                {
                    private readonly ExpenseApprovalService _approvalService;

                    public SubmitExpenseCommandHandler(ExpenseApprovalService approvalService)
                    {
                        _approvalService = approvalService;
                    }

                    public bool Handle(int amount) => _approvalService.Approves(amount);
                }
                """),
        ]);

    /// <summary>LS2048 accepts a handler constructing a Domain entity outside Services and Policies.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2048 accepts a handler constructing a Domain entity outside Services and Policies")]
    public Task AcceptsAHandlerConstructingADomainEntity() =>
        Verify.AnalyzerAsync<DomainServiceInstantiationAnalyzer>([
            ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                namespace Claimwick.Spending;

                public sealed class Expense
                {
                    public int Amount => 0;
                }
                """),
            ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                namespace Claimwick.Spending;

                internal sealed class SubmitExpenseCommandHandler
                {
                    public int Handle()
                    {
                        var expense = new Expense();
                        return expense.Amount;
                    }
                }
                """),
        ]);

    /// <summary>LS2048 accepts a handler constructing a local helper.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2048 accepts a handler constructing a local helper")]
    public Task AcceptsAHandlerConstructingALocalHelper() =>
        Verify.AnalyzerAsync<DomainServiceInstantiationAnalyzer>([
            ("Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                using System.Collections.Generic;

                namespace Claimwick.Spending;

                internal sealed class SubmitExpenseCommandHandler
                {
                    public int Handle()
                    {
                        var amounts = new List<int> { 1, 2 };
                        return amounts.Count;
                    }
                }
                """),
        ]);

    /// <summary>LS2048 accepts a Domain service constructed outside a handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2048 accepts a Domain service constructed outside a handler")]
    public Task AcceptsADomainServiceConstructedOutsideAHandler() =>
        Verify.AnalyzerAsync<DomainServiceInstantiationAnalyzer>([
            ("Claimwick.Spending/Domain/Services/ExpenseApprovalService.cs", """
                namespace Claimwick.Spending;

                public sealed class ExpenseApprovalService
                {
                    public bool Approves(int amount) => amount > 0;
                }
                """),
            ("Claimwick.Spending/Application/SubmitExpense/ExpenseReportBuilder.cs", """
                namespace Claimwick.Spending;

                internal sealed class ExpenseReportBuilder
                {
                    public bool Handle(int amount)
                    {
                        var service = new ExpenseApprovalService();
                        return service.Approves(amount);
                    }
                }
                """),
        ]);
}
