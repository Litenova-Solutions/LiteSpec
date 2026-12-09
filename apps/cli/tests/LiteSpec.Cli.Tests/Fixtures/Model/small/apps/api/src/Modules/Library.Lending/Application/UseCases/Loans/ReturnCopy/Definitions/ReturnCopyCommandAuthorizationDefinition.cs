namespace Library.Lending.Application.UseCases.Loans.ReturnCopy.Definitions;

internal sealed class ReturnCopyCommandAuthorizationDefinition : IAuthorizationDefinition<ReturnCopyCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("borrow-copy"));
}
