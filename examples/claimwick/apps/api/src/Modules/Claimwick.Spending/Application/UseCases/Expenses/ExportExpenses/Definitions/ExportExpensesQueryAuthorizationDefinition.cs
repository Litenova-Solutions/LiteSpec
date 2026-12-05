using Claimwick.Platform.Access;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Definitions;

/// <summary>Authorizes the export-expenses query from its declared permission.</summary>
internal sealed class ExportExpensesQueryAuthorizationDefinition : IAuthorizationDefinition<ExportExpensesQuery>
{
    public static Permission Policy { get; } = new(SpendingPermissions.ExportExpenses);

    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(Policy.Id);
}
