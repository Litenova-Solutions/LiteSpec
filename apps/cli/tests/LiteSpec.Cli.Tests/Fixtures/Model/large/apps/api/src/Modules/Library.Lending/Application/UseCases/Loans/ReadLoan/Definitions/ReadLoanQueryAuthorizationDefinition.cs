namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Definitions;

internal sealed class ReadLoanQueryAuthorizationDefinition : IAuthorizationDefinition<ReadLoanQuery>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("read-loans"));
}
