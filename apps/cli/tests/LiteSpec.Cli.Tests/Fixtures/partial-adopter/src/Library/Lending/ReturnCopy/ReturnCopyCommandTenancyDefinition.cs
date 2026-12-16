namespace Library.Lending.ReturnCopy;

/// <implements>use-case/lending.return-copy#tenancy</implements>
internal sealed class ReturnCopyCommandTenancyDefinition : ITenancyDefinition<ReturnCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
