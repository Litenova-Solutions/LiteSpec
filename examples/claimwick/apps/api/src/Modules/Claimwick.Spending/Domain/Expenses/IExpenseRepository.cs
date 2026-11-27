using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>Loads and stages expenses; queries read through the read session instead.</summary>
internal interface IExpenseRepository
{
    /// <summary>Loads one expense by its identity, refusing an unknown one.</summary>
    Task<Expense> GetByIdAsync(ExpenseId id, CancellationToken cancellationToken);

    /// <summary>Stages a new or changed expense for the pipeline's one commit.</summary>
    void Store(Expense expense);

    /// <summary>Removes one expense with the personal data it holds.</summary>
    void Remove(Expense expense);
}
