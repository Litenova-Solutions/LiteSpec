namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;

/// <implements>use-case/lending.borrow-copy#tenancy</implements>
internal sealed class BorrowCopyCommandTenancyDefinition : ITenancyDefinition<BorrowCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
