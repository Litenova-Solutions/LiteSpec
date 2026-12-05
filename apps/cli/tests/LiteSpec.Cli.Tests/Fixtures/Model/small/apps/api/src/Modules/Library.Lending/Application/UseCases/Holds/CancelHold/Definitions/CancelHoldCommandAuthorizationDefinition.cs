namespace Library.Lending.Application.UseCases.Holds.CancelHold.Definitions;

internal sealed class CancelHoldCommandAuthorizationDefinition : IAuthorizationDefinition<CancelHoldCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("place-hold"));
}
