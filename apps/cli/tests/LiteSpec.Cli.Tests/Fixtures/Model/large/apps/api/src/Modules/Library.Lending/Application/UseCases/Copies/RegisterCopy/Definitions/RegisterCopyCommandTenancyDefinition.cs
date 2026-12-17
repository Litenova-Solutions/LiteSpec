namespace Library.Lending.Application.UseCases.Copies.RegisterCopy.Definitions;

/// <implements>use-case/lending.register-copy#tenancy</implements>
internal sealed class RegisterCopyCommandTenancyDefinition : ITenancyDefinition<RegisterCopyCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
