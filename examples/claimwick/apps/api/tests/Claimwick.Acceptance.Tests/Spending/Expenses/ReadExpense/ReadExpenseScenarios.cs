namespace Claimwick.Acceptance.Tests.Spending.Expenses.ReadExpense;

public sealed class ReadExpenseScenarios
{
    /// <proves>scenario/read-expense.reading-a-reimbursed-expense-succeeds</proves>
    [Fact]
    public Task Reading_a_reimbursed_expense_succeedsAsync() => Runner.RunScenarioAsync(
        given => new ReadExpenseSteps().ReimburseASubmittedExpenseAsync(),
        when => new ReadExpenseSteps().ReadAnExpenseAsync("expense-1"),
        then => new ReadExpenseSteps().TheExpenseIsReadAsReimbursedAsync());

    /// <proves>scenario/read-expense.reading-an-unknown-expense-finds-nothing</proves>
    [Fact]
    public Task Reading_an_unknown_expense_finds_nothingAsync() => Runner.RunScenarioAsync(
        given => Task.CompletedTask,
        when => new ReadExpenseSteps().ReadAnExpenseAsync("expense-unknown"),
        then => new ReadExpenseSteps().NoExpenseIsFoundAsync());
}
