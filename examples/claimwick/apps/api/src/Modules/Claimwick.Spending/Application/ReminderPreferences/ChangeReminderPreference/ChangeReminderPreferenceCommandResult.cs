using Claimwick.Spending.Domain.ReminderPreferences.Values;

namespace Claimwick.Spending.Application.ReminderPreferences.ChangeReminderPreference;

internal sealed record ChangeReminderPreferenceCommandResult(ReminderPreferenceId ManagerId, bool ReceivesReminders);
