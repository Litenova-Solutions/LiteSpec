using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Definitions;

/// <summary>Declares the list-expenses query single-tenant.</summary>
internal sealed class ListExpensesQueryTenancyDefinition : ITenancyDefinition<ListExpensesQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
