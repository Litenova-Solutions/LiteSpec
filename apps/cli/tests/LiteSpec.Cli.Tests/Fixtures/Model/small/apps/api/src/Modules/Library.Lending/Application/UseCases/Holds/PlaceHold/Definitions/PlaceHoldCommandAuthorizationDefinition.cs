namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Definitions;

internal sealed class PlaceHoldCommandAuthorizationDefinition : IAuthorizationDefinition<PlaceHoldCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("place-hold"));
}
