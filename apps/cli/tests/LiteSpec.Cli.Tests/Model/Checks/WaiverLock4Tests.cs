using System.Globalization;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Governance;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>
///     Proves the Lock 4 waiver hardening: the lasting ban and the banned-family gap caps read
///     the one rule in Suppression, every waiver states its kind and a gap waiver its created
///     date, a shipped hooks folder in a git repository reports hooks-not-activated until
///     core.hooksPath names it, and a baseline never holds a lasting-banned finding.
/// </summary>
public sealed class WaiverLock4Tests
{
    /// <summary>The date a stated number of days from today, in year-month-day form.</summary>
    /// <param name="days">The days from today.</param>
    /// <returns>The date in year-month-day form.</returns>
    static string DayText(int days) =>
        DateTime.UtcNow.Date.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A waiver record of the id with the JSON fields, at the temp root file for its name.</summary>
    /// <param name="temp">The temporary project root.</param>
    /// <param name="id">The waiver identifier.</param>
    /// <param name="json">The waiver fields as a JSON object.</param>
    /// <returns>The waiver record.</returns>
    static LiteSpec.Cli.Model.Records.Record Waiver(string temp, string id, string json) =>
        TestModel.Record("waiver", id, Path.Combine(temp, id.Split('/')[1] + ".yaml"), json);

    /// <summary>A lasting waiver naming a sync-suppressed code, a family the shared ban list names, reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void LastingWaiverOnSyncSuppressedReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/sync-waiver", "{\"kind\": \"lasting\", \"waives\": [\"sync-suppressed\"], \"appliesTo\": [\"use-case/health.list-check-ins\"], \"reason\": \"Suppression stays.\", \"consequences\": \"The suppressed output stays manual.\"}"));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");

        Assert.Contains("sync-suppressed", finding.Message, StringComparison.Ordinal);
        Assert.Contains("lasting", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A lasting waiver naming a code in the unimplemented family reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void LastingWaiverOnUnimplementedFamilyReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/unimplemented-waiver", "{\"kind\": \"lasting\", \"waives\": [\"use-case-unimplemented\"], \"appliesTo\": [\"use-case/health.list-check-ins\"], \"reason\": \"No handler yet.\", \"consequences\": \"The use case stays unimplemented.\"}"));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");

        Assert.Contains("use-case-unimplemented", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A gap waiver on a banned family naming six combined targets reports waiver-invalid against the five-target maximum.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void BannedGapWithSixTargetsReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/sync-waiver", "{\"kind\": \"gap\", \"created\": \"" + DayText(0) + "\", \"expiresOn\": \"" + DayText(14) + "\", \"waives\": [\"sync-suppressed\"], \"appliesTo\": [\"use-case/health.list-check-ins\", \"use-case/health.read-check-in\", \"use-case/health.record-check-in\", \"use-case/health.other\"], \"paths\": [\"src/A.cs\", \"src/B.cs\"], \"reason\": \"Suppression stays briefly.\", \"closedBy\": [\"waiver/sync-waiver\"], \"exitWhen\": \"The suppression closes.\"}"));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");

        Assert.Contains("6 targets", finding.Message, StringComparison.Ordinal);
        Assert.Contains("5-target maximum", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A gap waiver on a banned family expiring fifteen days after its created date reports waiver-invalid against the fourteen-day maximum.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void BannedGapExpiringAfterFourteenDaysReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/sync-waiver", "{\"kind\": \"gap\", \"created\": \"" + DayText(0) + "\", \"expiresOn\": \"" + DayText(15) + "\", \"waives\": [\"sync-suppressed\"], \"appliesTo\": [\"use-case/health.list-check-ins\"], \"reason\": \"Suppression stays briefly.\", \"closedBy\": [\"waiver/sync-waiver\"], \"exitWhen\": \"The suppression closes.\"}"));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");

        Assert.Contains("14-day maximum", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A gap waiver on a banned family inside five targets and fourteen days reports no waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void BannedGapWithinCapsReportsNoInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/sync-waiver", "{\"kind\": \"gap\", \"created\": \"" + DayText(0) + "\", \"expiresOn\": \"" + DayText(14) + "\", \"waives\": [\"sync-suppressed\"], \"appliesTo\": [\"use-case/health.list-check-ins\", \"use-case/health.read-check-in\"], \"paths\": [\"src/A.cs\"], \"reason\": \"Suppression stays briefly.\", \"closedBy\": [\"waiver/sync-waiver\"], \"exitWhen\": \"The suppression closes.\"}"));

        Assert.DoesNotContain(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");
    }

    /// <summary>A gap waiver stating no created date reports record-invalid.</summary>
    /// <proves>litespec/core/waivers#state-the-kind-of-every-waiver</proves>
    [Fact]
    public void GapWaiverWithoutCreatedReportsRecordInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/mark-waiver", "{\"kind\": \"gap\", \"expiresOn\": \"" + DayText(14) + "\", \"waives\": [\"mark-missing\"], \"appliesTo\": [\"use-case/health.list-check-ins\"], \"reason\": \"The mark is missing briefly.\", \"closedBy\": [\"waiver/mark-waiver\"], \"exitWhen\": \"The mark lands.\"}"));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-invalid" && found.Subject == "waiver/mark-waiver");

        Assert.Contains("has no created", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A waiver stating no kind reports record-invalid naming the missing kind.</summary>
    /// <proves>litespec/core/waivers#state-the-kind-of-every-waiver</proves>
    [Fact]
    public void WaiverWithoutKindReportsRecordInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/mark-waiver", "{\"waives\": [\"mark-missing\"], \"appliesTo\": [\"use-case/health.list-check-ins\"], \"reason\": \"The mark is missing.\"}"));

        var finding = Assert.Single(
            Checker.Check(model).Findings,
            found => found.Code == "record-invalid" && found.Subject == "waiver/mark-waiver" && found.Message.Contains("has no kind", StringComparison.Ordinal));

        Assert.Equal("Record 'waiver/mark-waiver' has no kind.", finding.Message);
    }

    /// <summary>A waiver stating a created date that is no ISO date reports record-invalid.</summary>
    /// <proves>litespec/core/waivers#state-the-kind-of-every-waiver</proves>
    [Fact]
    public void WaiverWithNonIsoCreatedReportsRecordInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Waiver(temp.Path, "waiver/mark-waiver", "{\"kind\": \"gap\", \"created\": \"28/10/2026\", \"expiresOn\": \"" + DayText(14) + "\", \"waives\": [\"mark-missing\"], \"appliesTo\": [\"use-case/health.list-check-ins\"], \"reason\": \"The mark is missing briefly.\", \"closedBy\": [\"waiver/mark-waiver\"], \"exitWhen\": \"The mark lands.\"}"));

        var finding = Assert.Single(
            Checker.Check(model).Findings,
            found => found.Code == "record-invalid" && found.Subject == "waiver/mark-waiver" && found.Message.Contains("states created '28/10/2026', which is not an ISO date", StringComparison.Ordinal));

        Assert.Contains("created", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A shipped hooks folder in a git repository whose configuration sets no hooksPath reports hooks-not-activated.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void HooksFolderWithoutHooksPathReportsNotActivated()
    {
        using var temp = TestCli.Temp("checks");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".githooks"));
        var gitDir = Path.Combine(temp.Path, ".git");
        Directory.CreateDirectory(gitDir);
        File.WriteAllText(Path.Combine(gitDir, "config"), "[core]\n\trepositoryformatversion = 0\n");

        var finding = Assert.Single(GitHooksChecks.Run(TestModel.Model(TestModel.Config(temp.Path))));

        Assert.Equal("hooks-not-activated", finding.Code);
        Assert.Contains("git config core.hooksPath .githooks", finding.Message, StringComparison.Ordinal);
        Assert.Contains("dotnet litespec sync", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A shipped hooks folder whose repository configuration sets core.hooksPath to it reports nothing, with a trailing slash or not.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void HooksFolderWithHooksPathReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".githooks"));
        var gitDir = Path.Combine(temp.Path, ".git");
        Directory.CreateDirectory(gitDir);
        File.WriteAllText(Path.Combine(gitDir, "config"), "[core]\n\thooksPath = .githooks/\n");

        Assert.Empty(GitHooksChecks.Run(TestModel.Model(TestModel.Config(temp.Path))));
    }

    /// <summary>A hooks folder outside a git repository, and a git repository with no hooks folder, each report nothing.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void HooksChecksReportNothingOutsideTheirShape()
    {
        using var temp = TestCli.Temp("checks");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".githooks"));

        Assert.Empty(GitHooksChecks.Run(TestModel.Model(TestModel.Config(temp.Path))));

        using var other = TestCli.Temp("checks");
        var gitDir = Path.Combine(other.Path, ".git");
        Directory.CreateDirectory(gitDir);
        File.WriteAllText(Path.Combine(gitDir, "config"), "[core]\n");

        Assert.Empty(GitHooksChecks.Run(TestModel.Model(TestModel.Config(other.Path))));
    }

    /// <summary>Baseline waivers hold as gap waivers created today and expiring fourteen days after today.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void BaselineWaiverDatesRunFourteenDaysFromToday()
    {
        var dates = ModelCommand.BaselineWaiverDates(new DateOnly(2026, 10, 28));

        Assert.Equal("gap", ModelCommand.BaselineWaiverKind);
        Assert.Equal("2026-10-28", dates.Created);
        Assert.Equal("2026-11-11", dates.ExpiresOn);
    }

    /// <summary>Filtering a baseline takes every lasting-banned finding key out and keeps the rest, reporting how many were excluded.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void BaselineFilterExcludesLastingBannedFindings()
    {
        HashSet<(string Code, string Subject, string Message, string Path, int Line)> keys =
        [
            ("sync-suppressed", "", "Suppressed.", "src/A.cs", 1),
            ("use-case-unimplemented", "use-case/health.list-check-ins", "No handler.", "src/B.cs", 2),
            ("mark-missing", "", "No mark.", "src/C.cs", 3),
        ];

        var (kept, excluded) = ModelCommand.ExcludeLastingBannedBaselineKeys(keys);

        Assert.Equal(2, excluded);
        var only = Assert.Single(kept);
        Assert.Equal("mark-missing", only.Code);
    }
}
