namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Definitions;

internal sealed class ExtendLoanCommandAuthorizationDefinition : IAuthorizationDefinition<ExtendLoanCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("borrow-copy"));
}
