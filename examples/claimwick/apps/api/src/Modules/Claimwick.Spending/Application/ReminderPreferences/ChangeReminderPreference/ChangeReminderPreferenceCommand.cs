using Claimwick.Spending.Domain.ReminderPreferences.Values;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.ReminderPreferences.ChangeReminderPreference;

internal sealed record ChangeReminderPreferenceCommand(ReminderPreferenceId ManagerId, Guid ChangerId, bool ChangerIsFinance, bool ReceivesReminders, string? Reason, DateTimeOffset HandledAt) : ICommand<ChangeReminderPreferenceCommandResult>;
