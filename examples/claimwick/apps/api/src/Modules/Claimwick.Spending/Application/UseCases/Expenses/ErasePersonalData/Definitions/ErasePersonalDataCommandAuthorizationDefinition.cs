using Claimwick.Platform.Access;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Definitions;

/// <summary>Authorizes the erase-personal-data command from its declared permission.</summary>
internal sealed class ErasePersonalDataCommandAuthorizationDefinition : IAuthorizationDefinition<ErasePersonalDataCommand>
{
    public static Permission Policy { get; } = new(SpendingPermissions.RemovePersonalData);

    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(Policy.Id);
}
