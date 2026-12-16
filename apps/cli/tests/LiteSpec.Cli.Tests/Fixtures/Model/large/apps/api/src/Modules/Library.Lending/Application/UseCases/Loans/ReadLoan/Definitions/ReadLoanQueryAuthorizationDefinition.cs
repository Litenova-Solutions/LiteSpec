namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Definitions;

/// <implements>use-case/lending.read-loan#authorization</implements>
internal sealed class ReadLoanQueryAuthorizationDefinition : IAuthorizationDefinition<ReadLoanQuery>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("read-loans"));
}
