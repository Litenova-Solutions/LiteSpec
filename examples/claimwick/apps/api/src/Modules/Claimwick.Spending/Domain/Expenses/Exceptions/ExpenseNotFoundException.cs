using Claimwick.Kernel.Domain;
using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Domain.Expenses.Exceptions;

/// <summary>One expense lookup found nothing for its identity.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-repository-interfaces-in-domain</follows>
internal sealed class ExpenseNotFoundException : DomainException
{
    /// <summary>Creates the rejection for one unknown expense identity.</summary>
    public ExpenseNotFoundException(ExpenseId id)
        : base($"No expense with id '{id}'.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => "spending.not-found";
}
