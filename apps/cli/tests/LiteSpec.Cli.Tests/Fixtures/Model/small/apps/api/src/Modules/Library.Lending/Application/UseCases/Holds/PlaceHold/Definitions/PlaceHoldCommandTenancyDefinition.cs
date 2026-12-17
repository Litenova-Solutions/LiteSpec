namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Definitions;

/// <implements>use-case/lending.place-hold#tenancy</implements>
internal sealed class PlaceHoldCommandTenancyDefinition : ITenancyDefinition<PlaceHoldCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
