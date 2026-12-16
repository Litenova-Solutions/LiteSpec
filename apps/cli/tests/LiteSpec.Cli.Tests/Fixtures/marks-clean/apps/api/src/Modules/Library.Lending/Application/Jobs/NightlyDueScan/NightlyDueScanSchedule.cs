namespace Library.Lending.Application.Jobs.NightlyDueScan;

/// <summary>The nightly cadence of the nightly-due-scan job: once a day in the Amsterdam time zone.</summary>
/// <implements>job/lending.nightly-due-scan#schedule</implements>
internal sealed record NightlyDueScanSchedule(string Every = "P1D", string TimeZone = "Europe/Amsterdam");
