using Claimwick.Platform.Access;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Definitions;

/// <summary>Authorizes the approve-expense command from its declared permission.</summary>
internal sealed class ApproveExpenseCommandAuthorizationDefinition : IAuthorizationDefinition<ApproveExpenseCommand>
{
    public static Permission Policy { get; } = new(SpendingPermissions.ApproveExpense);

    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(Policy.Id);
}
