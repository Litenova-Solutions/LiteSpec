namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;

public sealed record BorrowCopyCommand(Guid CopyId, Guid ReaderId);
