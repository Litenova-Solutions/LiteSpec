using Claimwick.Platform.Access;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Outputs;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Definitions;

/// <summary>Authorizes the change-receipt-threshold command from its declared permission.</summary>
internal sealed class ChangeReceiptThresholdCommandAuthorizationDefinition : IAuthorizationDefinition<ChangeReceiptThresholdCommand>
{
    public static Permission Policy { get; } = new(SpendingPermissions.ManagePolicy);

    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(Policy.Id);
}
