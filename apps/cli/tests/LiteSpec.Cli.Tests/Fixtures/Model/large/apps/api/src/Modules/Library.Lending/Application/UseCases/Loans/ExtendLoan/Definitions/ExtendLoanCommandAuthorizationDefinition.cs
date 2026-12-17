namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Definitions;

/// <implements>use-case/lending.extend-loan#authorization</implements>
internal sealed class ExtendLoanCommandAuthorizationDefinition : IAuthorizationDefinition<ExtendLoanCommand>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("borrow-copy"));
}
