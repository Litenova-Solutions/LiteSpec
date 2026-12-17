namespace Library.Lending.BorrowCopy;

/// <implements>use-case/lending.borrow-copy#tenancy</implements>
internal sealed class BorrowCopyCommandTenancyDefinition : ITenancyDefinition<BorrowCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
