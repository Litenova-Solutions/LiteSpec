using Claimwick.Spending.Domain.ReminderPreferences.Values;
using Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Outputs;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Inputs;

internal sealed record ChangeReminderPreferenceCommand(ReminderPreferenceId ManagerId, Guid ChangerId, bool ChangerIsFinance, bool ReceivesReminders, string? Reason, DateTimeOffset HandledAt) : ICommand<ChangeReminderPreferenceCommandResult>;
