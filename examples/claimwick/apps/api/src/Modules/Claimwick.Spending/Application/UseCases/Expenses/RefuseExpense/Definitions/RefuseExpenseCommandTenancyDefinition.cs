using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Definitions;

/// <summary>Declares the refuse-expense command single-tenant.</summary>
internal sealed class RefuseExpenseCommandTenancyDefinition : ITenancyDefinition<RefuseExpenseCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
