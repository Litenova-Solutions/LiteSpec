using Claimwick.Platform.Access;
using Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Outputs;
using Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Inputs;
using LiteBus.Messaging.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Definitions;

/// <summary>Authorizes the attach-receipt command from its declared permission.</summary>
internal sealed class AttachReceiptCommandAuthorizationDefinition : IAuthorizationDefinition<AttachReceiptCommand>
{
    public static Permission Policy { get; } = new(SpendingPermissions.RequestExpense);

    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(Policy.Id);
}
