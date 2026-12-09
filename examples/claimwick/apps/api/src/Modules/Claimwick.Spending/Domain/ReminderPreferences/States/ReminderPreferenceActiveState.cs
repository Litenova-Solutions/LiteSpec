using Claimwick.Spending.Domain.ReminderPreferences.Values;

namespace Claimwick.Spending.Domain.ReminderPreferences.States;

/// <summary>The preference applies: the manager skips approval reminders.</summary>
internal sealed record ReminderPreferenceActiveState(ReminderPreferenceId ManagerId, string? Reason, DateTimeOffset UpdatedAt) : ReminderPreferenceState;
