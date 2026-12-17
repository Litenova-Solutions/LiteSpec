using Library.Lending.Domain.Loans.Events;

namespace Library.Lending.Application.Reactions.OnLoanBorrowed;

/// <implements>reaction/lending.send-due-notice-on-loan-borrowed</implements>
public sealed class SendDueNoticeOnLoanBorrowedEventHandler(IMailMessenger messenger)
    : IEventHandler<LoanBorrowedEvent>
{
    public async Task Handle(LoanBorrowedEvent domainEvent)
    {
        await messenger.SendAsync("loan-due-reader", domainEvent.LoanId);
    }
}
