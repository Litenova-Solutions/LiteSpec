namespace Library.Lending.Application.UseCases.Holds.CancelHold.Definitions;

/// <implements>use-case/lending.cancel-hold#authorization</implements>
internal sealed class CancelHoldCommandAuthorizationDefinition : IAuthorizationDefinition<CancelHoldCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("place-hold"));
}
