using Claimwick.Platform.Access;
using Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Definitions;

/// <summary>Authorizes the reimburse-expense command from its declared permission, with a sign-in younger than 15 minutes.</summary>
internal sealed class ReimburseExpenseCommandAuthorizationDefinition : IAuthorizationDefinition<ReimburseExpenseCommand>
{
    public static RecentSignIn Policy { get; } = new($"RecentSignIn({SpendingPermissions.PostReimbursement},PT15M)");

    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(Policy.Id);
}
