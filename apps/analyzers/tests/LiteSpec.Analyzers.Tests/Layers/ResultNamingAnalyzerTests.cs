using LiteSpec.Analyzers.Rules.Layers.Naming;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2042, result names.</summary>
public sealed class ResultNamingAnalyzerTests
{
    /// <summary>LS2042 accepts a command result named after its command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 accepts a command result named after its command")]
    public Task AcceptsACommandResultNamedAfterItsCommand() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Spending;

            public interface ICommand<TResult> { }

            public sealed record ApproveExpenseCommand(int ExpenseId) : ICommand<ApproveExpenseCommandResult>;

            public sealed record ApproveExpenseCommandResult(int ExpenseId);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 accepts a query result named after its query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 accepts a query result named after its query")]
    public Task AcceptsAQueryResultNamedAfterItsQuery() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Loans;

            public interface IQuery<TResult> { }

            public sealed record ListExpensesQuery(int EmployeeId) : IQuery<ListExpensesQueryResult>;

            public sealed record ListExpensesQueryResult(int Count);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 accepts a nullable annotation on a result named after its query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 accepts a nullable annotation on a result named after its query")]
    public Task AcceptsANullableResultNamedAfterItsQuery() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Loans;

            public interface IQuery<TResult> { }

            public sealed record ReadCheckInQuery(int CheckInId) : IQuery<ReadCheckInQueryResult?>;

            public sealed record ReadCheckInQueryResult(int CheckInId);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 reports a command result not named after its command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 reports a command result not named after its command")]
    public Task ReportsACommandResultNotNamedAfterItsCommand() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Spending;

            public interface ICommand<TResult> { }

            public sealed record {|LS2042:SubmitExpenseCommand|}(int ExpenseId) : ICommand<ExpenseReceipt>;

            public sealed record ExpenseReceipt(int ReceiptId);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 reports a query result not named after its query.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 reports a query result not named after its query")]
    public Task ReportsAQueryResultNotNamedAfterItsQuery() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Spending;

            public interface IQuery<TResult> { }

            public sealed record {|LS2042:ReadExpenseQuery|}(int ExpenseId) : IQuery<ReadExpenseResult>;

            public sealed record ReadExpenseResult(int ExpenseId, string State);
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 reports a command result that is a framework type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 reports a command result that is a framework type")]
    public Task ReportsACommandResultThatIsAFrameworkType() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Orders;

            public interface ICommand<TResult> { }

            public sealed record {|LS2042:PlaceOrderCommand|}(int Quantity) : ICommand<int>;
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 ignores a command without a result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 ignores a command without a result")]
    public Task IgnoresACommandWithoutAResult() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Spending;

            public interface ICommand { }

            public interface ICommand<TResult> { }

            public sealed record PingCommand : ICommand;
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 ignores an interface extending a message contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 ignores an interface extending a message contract")]
    public Task IgnoresAnInterfaceExtendingAMessageContract() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Spending;

            public interface ICommand<TResult> { }

            public interface ISubmitExpense : ICommand<int>
            {
            }
            """, path: "Shop.Spending/Application/Source.cs");

    /// <summary>LS2042 ignores a message outside Application and Infrastructure.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind</proves>
    [Fact(DisplayName = "LS2042 ignores a message outside Application and Infrastructure")]
    public Task IgnoresAMessageOutsideItsLayers() =>
        Verify.AnalyzerAsync<ResultNamingAnalyzer>("""
            namespace Shop.Spending;

            public interface ICommand<TResult> { }

            public sealed record SubmitExpenseCommand(int ExpenseId) : ICommand<ExpenseReceipt>;

            public sealed record ExpenseReceipt(int ReceiptId);
            """, path: "Shop.Spending/Domain/Source.cs");
}
