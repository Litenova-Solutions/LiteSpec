namespace Library.Lending.Application.UseCases.Loans.ReturnCopy.Definitions;

internal sealed class ReturnCopyCommandIdempotencyDefinition : IIdempotencyDefinition<ReturnCopyCommand>
{
    public IdempotencyDeclaration Idempotency => new Exempt<IdempotencyDeclaration>("Each call returns its own copy, and returning an inactive loan is refused.");
}
