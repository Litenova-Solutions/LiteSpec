namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;

/// <implements>use-case/lending.borrow-copy#authorization</implements>
internal sealed class BorrowCopyCommandAuthorizationDefinition : IAuthorizationDefinition<BorrowCopyCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("borrow-copy"));
}
