using Library.Lending.Domain.Loans.Events;

namespace Library.Lending.Application.Reactions.OnLoanBorrowed;

/// <implements>reaction/lending.send-due-notice-on-loan-borrowed</implements>
public sealed class SendDueNoticeOnLoanBorrowedEventHandler(IMailMessenger messenger) : IEventHandler<LoanBorrowedEvent>
{
    public Task HandleAsync(LoanBorrowedEvent fact, CancellationToken cancellationToken)
    {
        return messenger.SendAsync("loan-due-reader", cancellationToken);
    }
}
