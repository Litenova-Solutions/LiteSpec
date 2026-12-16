namespace Library.Lending.Application.UseCases.Holds.CancelHold.Definitions;

/// <implements>use-case/lending.cancel-hold#tenancy</implements>
internal sealed class CancelHoldCommandTenancyDefinition : ITenancyDefinition<CancelHoldCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
