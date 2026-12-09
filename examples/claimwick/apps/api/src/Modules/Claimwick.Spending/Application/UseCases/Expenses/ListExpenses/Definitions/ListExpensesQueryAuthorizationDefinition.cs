using Claimwick.Platform.Access;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Definitions;

/// <summary>Authorizes the list-expenses query from its declared permission.</summary>
internal sealed class ListExpensesQueryAuthorizationDefinition : IAuthorizationDefinition<ListExpensesQuery>
{
    public static Permission Policy { get; } = new(SpendingPermissions.ListExpenses);

    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(Policy.Id);
}
