namespace Library.Lending.BorrowCopy;

/// <implements>use-case/lending.borrow-copy#authorization</implements>
internal sealed class BorrowCopyCommandAuthorizationDefinition : IAuthorizationDefinition<BorrowCopyCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("borrow-copy"));
}
