using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Definitions;

/// <summary>Declares the approve-expense command single-tenant.</summary>
internal sealed class ApproveExpenseCommandTenancyDefinition : ITenancyDefinition<ApproveExpenseCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
