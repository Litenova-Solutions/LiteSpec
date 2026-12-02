using LiteBus.Messaging.Abstractions.Tenancy;

namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Definitions;

/// <summary>Declares the submit-expense command single-tenant.</summary>
internal sealed class SubmitExpenseCommandTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
