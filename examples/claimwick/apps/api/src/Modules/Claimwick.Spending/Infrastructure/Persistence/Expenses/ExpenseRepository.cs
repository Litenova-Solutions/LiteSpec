using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Expenses;
using Claimwick.Spending.Domain.Expenses.Exceptions;
using Marten;

namespace Claimwick.Spending.Infrastructure.Persistence.Expenses;

/// <summary>Loads and stages expenses through the scoped document session.</summary>
/// <implements>aggregate/spending.expense</implements>
internal sealed class ExpenseRepository : IExpenseRepository
{
    private readonly IDocumentSession _session;

    public ExpenseRepository(IDocumentSession session)
    {
        _session = session;
    }

    public async Task<Expense> GetByIdAsync(ExpenseId id, CancellationToken cancellationToken)
    {
        var expense = await _session.LoadAsync<Expense>(id, cancellationToken);
        return expense ?? throw new ExpenseNotFoundDomainException(id);
    }

    public void Store(Expense expense)
    {
        _session.Store(expense);
    }

    public void Remove(Expense expense)
    {
        _session.Delete(expense);
    }
}
