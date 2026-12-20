using __NAMESPACE__.Health.Domain.HealthChecks.Events;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using System;

namespace __NAMESPACE__.Health.Domain.HealthChecks;

/// <summary>
/// Hand-written behavior of the check-in aggregate: the record-check-in body
/// the generated part declares, holding the recorded moment and note and
/// raising the recorded event.
/// </summary>
internal sealed partial class HealthCheck
{
    /// <summary>The moment the check-in was recorded.</summary>
    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>The note recorded with the check-in, if any.</summary>
    public string? Note { get; private set; }

    /// <summary>Records the check-in: turns away an unset moment, holds the moment and note, and raises the recorded event.</summary>
    /// <param name="checkInId">The check-in identifier.</param>
    /// <param name="recordedAt">The moment the check-in was recorded.</param>
    /// <param name="note">The note recorded with the check-in, if any.</param>
    private partial void RecordCheckInBody(HealthCheckId checkInId, DateTimeOffset recordedAt, string? note)
    {
        if (recordedAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(recordedAt), "The recorded moment is unset.");
        }

        RecordedAt = recordedAt;
        Note = note;
        RaiseDomainEvent(new HealthCheckCheckInRecordedDomainEvent(checkInId, recordedAt));
    }
}
