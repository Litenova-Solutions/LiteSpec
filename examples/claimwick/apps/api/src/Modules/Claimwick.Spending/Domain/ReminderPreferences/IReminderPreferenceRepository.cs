using Claimwick.Spending.Domain.ReminderPreferences.Values;

namespace Claimwick.Spending.Domain.ReminderPreferences;

/// <summary>Loads and stages reminder preferences.</summary>
internal interface IReminderPreferenceRepository
{
    /// <summary>Loads one preference by its identity, refusing an unknown one.</summary>
    Task<ReminderPreference> GetByIdAsync(ReminderPreferenceId id, CancellationToken cancellationToken);

    /// <summary>Loads the preference of one manager, when the manager holds one.</summary>
    Task<ReminderPreference?> FindByManagerAsync(ReminderPreferenceId managerId, CancellationToken cancellationToken);

    /// <summary>Stages a new or changed preference for the pipeline's one commit.</summary>
    void Store(ReminderPreference preference);

    /// <summary>Removes the preference of one manager with the personal data it holds.</summary>
    void Remove(ReminderPreference preference);
}
