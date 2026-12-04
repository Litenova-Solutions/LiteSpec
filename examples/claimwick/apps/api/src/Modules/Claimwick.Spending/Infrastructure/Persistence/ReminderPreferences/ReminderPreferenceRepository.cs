using Claimwick.Spending.Domain.ReminderPreferences;
using Claimwick.Spending.Domain.ReminderPreferences.Exceptions;
using Claimwick.Spending.Domain.ReminderPreferences.Values;
using Marten;

namespace Claimwick.Spending.Infrastructure.Persistence.ReminderPreferences;

/// <summary>Loads and stages reminder preferences through the scoped document session.</summary>
/// <implements>aggregate/spending.reminder-preference</implements>
internal sealed class ReminderPreferenceRepository : IReminderPreferenceRepository
{
    private readonly IDocumentSession _session;

    public ReminderPreferenceRepository(IDocumentSession session)
    {
        _session = session;
    }

    public async Task<ReminderPreference> GetByIdAsync(ReminderPreferenceId id, CancellationToken cancellationToken)
    {
        var preference = await _session.LoadAsync<ReminderPreference>(id, cancellationToken);
        return preference ?? throw new ReminderPreferenceNotFoundDomainException(id);
    }

    public async Task<ReminderPreference?> FindByManagerAsync(ReminderPreferenceId managerId, CancellationToken cancellationToken) =>
        await _session.Query<ReminderPreference>()
            .Where(preference => preference.ManagerId.Value == managerId.Value)
            .FirstOrDefaultAsync(cancellationToken);

    public void Store(ReminderPreference preference)
    {
        _session.Store(preference);
    }

    public void Remove(ReminderPreference preference)
    {
        _session.Delete(preference);
    }
}
