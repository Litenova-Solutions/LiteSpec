namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;

/// <implements>use-case/lending.borrow-copy#idempotency</implements>
internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
{
    public IdempotencyDeclaration Idempotency => new Exempt<IdempotencyDeclaration>("Each call lends its own copy, and lending an unavailable copy is refused.");
}
