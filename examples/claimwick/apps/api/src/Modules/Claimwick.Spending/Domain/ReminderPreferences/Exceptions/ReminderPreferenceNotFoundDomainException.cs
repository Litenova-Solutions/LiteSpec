using Claimwick.Kernel.Domain;
using Claimwick.Spending.Domain.ReminderPreferences.Values;

namespace Claimwick.Spending.Domain.ReminderPreferences.Exceptions;

/// <summary>One reminder preference lookup found nothing for its identity.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-repository-interfaces-in-domain</follows>
internal sealed class ReminderPreferenceNotFoundDomainException : DomainException
{
    /// <summary>Creates the rejection for one unknown reminder preference identity.</summary>
    public ReminderPreferenceNotFoundDomainException(ReminderPreferenceId id)
        : base($"No reminder preference with id '{id}'.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => "spending.not-found";
}
