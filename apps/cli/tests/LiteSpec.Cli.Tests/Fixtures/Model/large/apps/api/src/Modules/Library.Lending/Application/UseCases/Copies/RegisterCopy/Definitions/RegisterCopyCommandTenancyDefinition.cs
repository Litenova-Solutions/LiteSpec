namespace Library.Lending.Application.UseCases.Copies.RegisterCopy.Definitions;

internal sealed class RegisterCopyCommandTenancyDefinition : ITenancyDefinition<RegisterCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
