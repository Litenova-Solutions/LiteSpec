using Claimwick.Spending.Domain.Expenses.Events;
using Claimwick.Spending.Ports.MailRelay;
using LiteBus.Events.Abstractions;

namespace Claimwick.Spending.Application.Reactions.OnExpenseSubmitted;

/// <implements>reaction/spending.send-approver-reminders-on-expense-submitted</implements>
internal sealed class SendApproverRemindersOnExpenseSubmittedEventHandler : IEventHandler<ExpenseSubmittedDomainEvent>
{
    private readonly IMailRelayPort _messenger;

    public SendApproverRemindersOnExpenseSubmittedEventHandler(IMailRelayPort messenger)
    {
        _messenger = messenger;
    }

    public async Task HandleAsync(ExpenseSubmittedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        await _messenger.SendAsync("approval-reminder-manager", domainEvent.ExpenseId.Value, cancellationToken);
    }
}
