namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;

internal sealed class BorrowCopyCommandAuthorizationDefinition : IAuthorizationDefinition<BorrowCopyCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("borrow-copy"));
}
