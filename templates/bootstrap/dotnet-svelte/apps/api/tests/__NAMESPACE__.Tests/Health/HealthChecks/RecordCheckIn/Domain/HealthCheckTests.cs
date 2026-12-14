using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Events;
using __NAMESPACE__.Health.Domain.HealthChecks.States;
using __NAMESPACE__.Health.Domain.HealthChecks.Values;

namespace __NAMESPACE__.Tests.Health.HealthChecks.RecordCheckIn;

/// <summary>
/// Domain tests of recording a Health check-in through the aggregate act.
/// </summary>
public sealed class HealthCheckTests
{
    /// <summary>Recording a check-in stores it in the recorded state and raises the recorded event.</summary>
    /// <proves>scenario/record-check-in.recording-a-check-in-succeeds</proves>
    [Fact]
    public void Recording_a_check_in_succeeds()
    {
        var id = HealthCheckId.From(Guid.CreateVersion7());
        var recordedAt = new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero);

        var checkIn = HealthCheck.Record(id, recordedAt, "Morning check-in.");

        Assert.Equal(id, checkIn.Id);
        Assert.Equal(recordedAt, checkIn.RecordedAt);
        Assert.Equal("Morning check-in.", checkIn.Note);
        Assert.Equal(HealthCheckRecordedState.RecordedCode, checkIn.State.Code);
        var domainEvent = Assert.Single(checkIn.StagedDomainEvents);
        Assert.IsType<HealthCheckRecordedDomainEvent>(domainEvent);
    }
}
