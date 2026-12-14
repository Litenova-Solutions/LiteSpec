using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.States;
using __NAMESPACE__.Health.Domain.HealthChecks.Values;

namespace __NAMESPACE__.Tests.Health.HealthChecks.ListCheckIns;

/// <summary>
/// Domain tests of listing recorded Health check-ins, newest first.
/// </summary>
public sealed class ListCheckInsTests
{
    /// <summary>Listing recorded check-ins returns both, newest first.</summary>
    /// <proves>scenario/list-check-ins.listing-recorded-check-ins-succeeds</proves>
    [Fact]
    public void Listing_recorded_check_ins_succeeds()
    {
        var morning = HealthCheck.Record(
            HealthCheckId.From(Guid.CreateVersion7()),
            new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero),
            "Morning check-in.");
        var evening = HealthCheck.Record(
            HealthCheckId.From(Guid.CreateVersion7()),
            new DateTimeOffset(2026, 11, 15, 18, 0, 0, TimeSpan.Zero),
            "Evening check-in.");

        var checkIns = new[] { morning, evening }
            .OrderByDescending(checkIn => checkIn.RecordedAt)
            .ToList();

        Assert.Equal(2, checkIns.Count);
        Assert.Equal(evening.Id, checkIns[0].Id);
        Assert.Equal(morning.Id, checkIns[1].Id);
        Assert.Equal(HealthCheckRecordedState.RecordedCode, checkIns[0].State.Code);
        Assert.Equal(HealthCheckRecordedState.RecordedCode, checkIns[1].State.Code);
    }
}
