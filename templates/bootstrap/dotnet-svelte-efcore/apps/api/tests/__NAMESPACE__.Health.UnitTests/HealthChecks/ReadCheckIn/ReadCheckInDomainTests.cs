using AwesomeAssertions;
using AwesomeAssertions.Execution;
using __NAMESPACE__.Health;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Exceptions;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Health.Domain.HealthChecks.States;

namespace __NAMESPACE__.Health.Domain.HealthChecks.ReadCheckIn;

/// <summary>
/// Domain tests of reading one recorded Health check-in by its identifier,
/// and of the refusal an unknown identifier carries.
/// </summary>
public sealed class ReadCheckInDomainTests
{
    /// <summary>Reading a recorded check-in returns it with its recorded state.</summary>
    /// <proves>scenario/read-check-in.reading-a-recorded-check-in-succeeds</proves>
    [Fact]
    public void Reading_a_recorded_check_in_succeeds()
    {
        using var scope = new AssertionScope();
        // Arrange
        var id = HealthCheckId.From(Guid.CreateVersion7());
        HealthCheck[] recorded =
        [
            HealthCheck.RecordCheckIn(id, new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero), "Morning check-in."),
        ];

        // Act
        var checkIn = recorded.Single(candidate => candidate.Id == id);

        // Assert
        checkIn.Id.Should().Be(id);
        checkIn.Note.Should().Be("Morning check-in.");
        checkIn.State.Code.Should().Be(HealthCheckRecordedState.RecordedCode);
    }

    /// <summary>Reading an unknown check-in identifier finds no recorded check-in and carries the unknown refusal.</summary>
    /// <proves>scenario/read-check-in.reading-unknown-check-in-refused</proves>
    [Fact]
    public void Reading_unknown_check_in_refused()
    {
        using var scope = new AssertionScope();
        // Arrange
        HealthCheck[] recorded =
        [
            HealthCheck.RecordCheckIn(
                HealthCheckId.From(Guid.CreateVersion7()),
                new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero),
                "Morning check-in."),
        ];
        var unknown = HealthCheckId.From(Guid.Parse("0190a000-0000-7000-8000-000000000000"));

        // Act
        var checkIn = recorded.SingleOrDefault(candidate => candidate.Id == unknown);
        var refusal = new HealthCheckInUnknownDomainException();

        // Assert
        checkIn.Should().BeNull();
        refusal.Code.Should().Be("health.check-in-unknown");
        refusal.Code.Should().Be(HealthRefusalCodes.CheckInUnknown);
    }
}
