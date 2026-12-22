namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;

public sealed record BorrowCopyCommand(Guid CopyId, Guid ReaderId);

public sealed record BorrowCopyCommandResult(Guid LoanId);
