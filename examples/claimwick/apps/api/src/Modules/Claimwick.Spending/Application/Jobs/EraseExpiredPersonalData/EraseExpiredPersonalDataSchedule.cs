namespace Claimwick.Spending.Application.Jobs.EraseExpiredPersonalData;

/// <summary>The nightly cadence of the erase-expired-personal-data job: once a day in the Amsterdam time zone.</summary>
/// <implements>job/spending.erase-expired-personal-data</implements>
internal sealed record EraseExpiredPersonalDataSchedule(string Every = "P1D", string TimeZone = "Europe/Amsterdam");
