using Claimwick.Spending.Contracts.Expenses.ReadExpense.Inputs;
using LiteBus.Messaging.Abstractions.Tenancy;

namespace Claimwick.Spending.Application.UseCases.Expenses.ReadExpense.Definitions;

/// <summary>Declares the read-expense query single-tenant.</summary>
internal sealed class ReadExpenseQueryTenancyDefinition : ITenancyDefinition<ReadExpenseQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
