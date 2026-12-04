using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Definitions;

/// <summary>Declares the export-expenses query single-tenant.</summary>
internal sealed class ExportExpensesQueryTenancyDefinition : ITenancyDefinition<ExportExpensesQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
