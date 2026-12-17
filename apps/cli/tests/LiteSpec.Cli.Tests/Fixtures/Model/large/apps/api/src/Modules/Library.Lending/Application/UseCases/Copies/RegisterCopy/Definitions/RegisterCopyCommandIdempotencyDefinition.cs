namespace Library.Lending.Application.UseCases.Copies.RegisterCopy.Definitions;

/// <implements>use-case/lending.register-copy#idempotency</implements>
internal sealed class RegisterCopyCommandIdempotencyDefinition : IIdempotencyDefinition<RegisterCopyCommand>
{
    public IdempotencyDeclaration Idempotency => new Exempt<IdempotencyDeclaration>("Each call registers its own copy, and registering the same barcode twice is refused.");
}
