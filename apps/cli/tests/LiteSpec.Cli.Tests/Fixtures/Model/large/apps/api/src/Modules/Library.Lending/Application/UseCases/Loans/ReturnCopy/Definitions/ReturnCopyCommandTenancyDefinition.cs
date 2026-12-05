namespace Library.Lending.Application.UseCases.Loans.ReturnCopy.Definitions;

internal sealed class ReturnCopyCommandTenancyDefinition : ITenancyDefinition<ReturnCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
