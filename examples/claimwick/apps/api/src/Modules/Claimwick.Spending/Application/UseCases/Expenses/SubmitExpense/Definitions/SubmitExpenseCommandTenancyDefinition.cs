using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Definitions;

/// <summary>Declares the submit-expense command single-tenant.</summary>
internal sealed class SubmitExpenseCommandTenancyDefinition : ITenancyDefinition<SubmitExpenseCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
