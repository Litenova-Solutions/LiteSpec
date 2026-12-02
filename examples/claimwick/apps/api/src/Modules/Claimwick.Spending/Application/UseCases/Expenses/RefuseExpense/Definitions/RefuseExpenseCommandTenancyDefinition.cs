using LiteBus.Messaging.Abstractions.Tenancy;

namespace Claimwick.Spending.Application.UseCases.Expenses.RefuseExpense.Definitions;

/// <summary>Declares the refuse-expense command single-tenant.</summary>
internal sealed class RefuseExpenseCommandTenancyDefinition : ITenancyDefinition<RefuseExpenseCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
