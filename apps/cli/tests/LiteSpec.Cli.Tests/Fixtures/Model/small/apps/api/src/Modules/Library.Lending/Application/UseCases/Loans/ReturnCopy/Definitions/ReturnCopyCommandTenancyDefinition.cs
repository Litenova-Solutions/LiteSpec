namespace Library.Lending.Application.UseCases.Loans.ReturnCopy.Definitions;

/// <implements>use-case/lending.return-copy#tenancy</implements>
internal sealed class ReturnCopyCommandTenancyDefinition : ITenancyDefinition<ReturnCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
