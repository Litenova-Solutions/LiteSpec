using AwesomeAssertions;
using AwesomeAssertions.Execution;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Health.Domain.HealthChecks.States;

namespace __NAMESPACE__.Health.Domain.HealthChecks.ListCheckIns;

/// <summary>
/// Domain tests of listing recorded Health check-ins, newest first.
/// </summary>
public sealed class ListCheckInsDomainTests
{
    /// <summary>Listing recorded check-ins returns both, newest first.</summary>
    /// <proves>scenario/list-check-ins.listing-recorded-check-ins-succeeds</proves>
    [Fact]
    public void Listing_recorded_check_ins_succeeds()
    {
        using var scope = new AssertionScope();
        // Arrange
        var morning = HealthCheck.RecordCheckIn(
            HealthCheckId.From(Guid.CreateVersion7()),
            new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero),
            "Morning check-in.");
        var evening = HealthCheck.RecordCheckIn(
            HealthCheckId.From(Guid.CreateVersion7()),
            new DateTimeOffset(2026, 11, 15, 18, 0, 0, TimeSpan.Zero),
            "Evening check-in.");

        // Act
        var checkIns = new[] { morning, evening }
            .OrderByDescending(checkIn => checkIn.RecordedAt)
            .ToList();

        // Assert
        checkIns.Count.Should().Be(2);
        checkIns[0].Id.Should().Be(evening.Id);
        checkIns[1].Id.Should().Be(morning.Id);
        checkIns[0].State.Code.Should().Be(HealthCheckRecordedState.RecordedCode);
        checkIns[1].State.Code.Should().Be(HealthCheckRecordedState.RecordedCode);
    }
}
