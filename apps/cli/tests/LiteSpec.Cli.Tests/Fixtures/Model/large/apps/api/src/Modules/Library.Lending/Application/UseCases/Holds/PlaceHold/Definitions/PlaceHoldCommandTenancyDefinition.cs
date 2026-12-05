namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Definitions;

internal sealed class PlaceHoldCommandTenancyDefinition : ITenancyDefinition<PlaceHoldCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
