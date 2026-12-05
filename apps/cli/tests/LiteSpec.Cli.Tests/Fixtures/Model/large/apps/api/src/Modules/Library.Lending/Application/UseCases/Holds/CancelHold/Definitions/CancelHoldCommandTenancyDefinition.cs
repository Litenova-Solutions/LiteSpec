namespace Library.Lending.Application.UseCases.Holds.CancelHold.Definitions;

internal sealed class CancelHoldCommandTenancyDefinition : ITenancyDefinition<CancelHoldCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
