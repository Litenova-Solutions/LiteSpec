using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Outputs;
using Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Inputs;

namespace Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Definitions;

/// <summary>Declares the list-reimbursed-expenses query single-tenant.</summary>
internal sealed class ListReimbursedExpensesQueryTenancyDefinition : ITenancyDefinition<ListReimbursedExpensesQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
