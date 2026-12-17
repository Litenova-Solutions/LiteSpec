namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Definitions;

/// <implements>use-case/lending.place-hold#authorization</implements>
internal sealed class PlaceHoldCommandAuthorizationDefinition : IAuthorizationDefinition<PlaceHoldCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("place-hold"));
}
