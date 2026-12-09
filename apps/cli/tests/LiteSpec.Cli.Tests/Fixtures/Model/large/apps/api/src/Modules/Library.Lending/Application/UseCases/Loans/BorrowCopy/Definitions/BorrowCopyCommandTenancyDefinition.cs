namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;

internal sealed class BorrowCopyCommandTenancyDefinition : ITenancyDefinition<BorrowCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
