using Claimwick.Spending.Domain.ReminderPreferences.Values;

namespace Claimwick.Spending.Application.UseCases.ReminderPreferences.ChangeReminderPreference.Outputs;

internal sealed record ChangeReminderPreferenceCommandResult(ReminderPreferenceId ManagerId, bool ReceivesReminders);
