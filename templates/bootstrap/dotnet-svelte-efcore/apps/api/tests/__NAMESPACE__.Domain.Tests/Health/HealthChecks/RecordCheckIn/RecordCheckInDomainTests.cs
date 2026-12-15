using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Events;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Health.Domain.HealthChecks.States;

namespace __NAMESPACE__.Domain.Tests.Health.HealthChecks.RecordCheckIn;

/// <summary>
/// Domain tests of recording a Health check-in through the aggregate act.
/// </summary>
public sealed class RecordCheckInDomainTests
{
    /// <summary>Recording a check-in stores it in the recorded state and raises the recorded event.</summary>
    /// <proves>scenario/record-check-in.recording-a-check-in-succeeds</proves>
    [Fact]
    public void Recording_a_check_in_succeeds()
    {
        // Arrange
        var id = HealthCheckId.From(Guid.CreateVersion7());
        var recordedAt = new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero);

        // Act
        var checkIn = HealthCheck.Record(id, recordedAt, "Morning check-in.");

        // Assert
        Assert.Equal(id, checkIn.Id);
        Assert.Equal(recordedAt, checkIn.RecordedAt);
        Assert.Equal("Morning check-in.", checkIn.Note);
        Assert.Equal(HealthCheckRecordedState.RecordedCode, checkIn.State.Code);
        var domainEvent = Assert.Single(checkIn.StagedDomainEvents);
        Assert.IsType<HealthCheckCheckInRecordedDomainEvent>(domainEvent);
    }
}
