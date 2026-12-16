namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Definitions;

/// <implements>use-case/lending.place-hold#idempotency</implements>
internal sealed class PlaceHoldCommandIdempotencyDefinition : IIdempotencyDefinition<PlaceHoldCommand>
{
    public IdempotencyDeclaration Idempotency => new Exempt<IdempotencyDeclaration>("Each call places its own hold, and placing a duplicate hold is refused.");
}
