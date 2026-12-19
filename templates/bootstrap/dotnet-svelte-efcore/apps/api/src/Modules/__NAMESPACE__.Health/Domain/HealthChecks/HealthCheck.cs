using __NAMESPACE__.Health.Domain.HealthChecks.Events;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Health.Domain.HealthChecks.States;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Health.Domain.HealthChecks;

/// <summary>
/// Hand-written behavior of the check-in aggregate: the record act body the
/// generated part declares.
/// </summary>
internal partial class HealthCheck
{
    /// <summary>Records the check-in: turns away an unset moment, moves the check-in to the recorded state, and raises the recorded event.</summary>
    /// <param name="id">The check-in identifier.</param>
    /// <param name="recordedAt">The moment the check-in was recorded.</param>
    /// <param name="note">The note recorded with the check-in, if any.</param>
    /// <param name="amount">The optional amount the check-in carries, if any.</param>
    partial void RecordBody(HealthCheckId id, DateTimeOffset recordedAt, string? note, Money? amount)
    {
        if (recordedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(recordedAt), "The recorded moment is unset.");
        }

        State = new HealthCheckRecordedState();
        RaiseDomainEvent(new HealthCheckCheckInRecordedDomainEvent(id, recordedAt));
    }
}
