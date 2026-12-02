namespace Library.Lending.Application.UseCases.Copies.RegisterCopy.Definitions;

internal sealed class RegisterCopyCommandAuthorizationDefinition : IAuthorizationDefinition<RegisterCopyCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("manage-copies"));
}
