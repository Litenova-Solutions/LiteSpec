namespace Library.Lending.Application.UseCases.Loans.ReturnCopy.Definitions;

/// <implements>use-case/lending.return-copy#authorization</implements>
internal sealed class ReturnCopyCommandAuthorizationDefinition : IAuthorizationDefinition<ReturnCopyCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("borrow-copy"));
}
