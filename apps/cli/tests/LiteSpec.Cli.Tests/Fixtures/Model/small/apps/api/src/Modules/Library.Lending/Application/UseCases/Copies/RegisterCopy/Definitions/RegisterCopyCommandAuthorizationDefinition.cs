namespace Library.Lending.Application.UseCases.Copies.RegisterCopy.Definitions;

/// <implements>use-case/lending.register-copy#authorization</implements>
internal sealed class RegisterCopyCommandAuthorizationDefinition : IAuthorizationDefinition<RegisterCopyCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("manage-copies"));
}
