using System.Globalization;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>
///     Proves <c>litespec check --group-by root-cause</c> collapses repeated findings into ranked
///     root-cause groups, <c>--brief</c> attaches a repair packet to each group or finding,
///     <c>--baseline</c> demotes the findings it names and fails on every other finding, and
///     <c>--tier</c> scopes the run to its cumulative level stages.
/// </summary>
public sealed class CheckOutputFormattingTests
{
    /// <summary>One shown entry with no demotion, as the grouping reads it.</summary>
    /// <param name="finding">The finding to show.</param>
    /// <param name="outcome">The decided outcome of the finding.</param>
    /// <returns>The shown entry the formatter groups.</returns>
    static (Finding Finding, Severity Severity, bool Demoted, bool Baselined) Shown(Finding finding, Outcome outcome) =>
        (finding, new Severity(outcome), false, false);

    /// <summary>
    ///     The tier stages are cumulative: G holds only level G, S holds G and S, and P holds
    ///     every level. With no stage named, the check holds every level except R.
    /// </summary>
    [Fact]
    public void TierStagesAreCumulative()
    {
        Assert.True(CheckOutputFormatter.InTierStage(null, "G"));
        Assert.True(CheckOutputFormatter.InTierStage(null, "S"));
        Assert.False(CheckOutputFormatter.InTierStage(null, "R"));
        Assert.True(CheckOutputFormatter.InTierStage("G", "G"));
        Assert.False(CheckOutputFormatter.InTierStage("G", "S"));
        Assert.False(CheckOutputFormatter.InTierStage("G", "R"));
        Assert.True(CheckOutputFormatter.InTierStage("S", "G"));
        Assert.True(CheckOutputFormatter.InTierStage("S", "S"));
        Assert.False(CheckOutputFormatter.InTierStage("S", "R"));
        Assert.True(CheckOutputFormatter.InTierStage("P", "G"));
        Assert.True(CheckOutputFormatter.InTierStage("P", "S"));
        Assert.True(CheckOutputFormatter.InTierStage("P", "R"));
        Assert.Throws<ArgumentOutOfRangeException>(() => CheckOutputFormatter.InTierStage("X", "G"));
    }

    /// <summary>
    ///     Findings with one code, one subject record and one message collapse into one
    ///     root-cause group, ranked by blocking count, then count, then level. The
    ///     representative is the first member by path and line, and the locations are
    ///     the distinct member locations. One code on one subject record with a second
    ///     message is a second root cause.
    /// </summary>
    [Fact]
    public void RootCauseGroupsCollapseSameSubjectAndRankBlockingFirst()
    {
        var subject = "use-case/lending.borrow-copy";
        var entries = new List<(Finding Finding, Severity Severity, bool Demoted, bool Baselined)>
        {
            Shown(new Finding("record-invalid", "Problem.", "/root/b.yaml", 5, subject), Outcome.Blocking),
            Shown(new Finding("record-invalid", "Problem.", "/root/a.yaml", 9, subject), Outcome.Blocking),
            Shown(new Finding("record-invalid", "Problem.", "/root/a.yaml", 2, subject), Outcome.Blocking),
            Shown(new Finding("record-invalid", "Other problem.", "/root/c.yaml", 1, subject), Outcome.Blocking),
            Shown(new Finding("identifier-duplicate", "Duplicate identifier.", "/root/c.yaml", 1, null), Outcome.Blocking),
            Shown(new Finding("identifier-duplicate", "Duplicate identifier.", "/root/d.yaml", 1, null), Outcome.Blocking),
            Shown(new Finding("use-case-unverified", "Unverified.", "/root/b.yaml", 3, subject), Outcome.Reported),
        };

        var groups = CheckOutputFormatter.GroupByRootCause(entries);

        Assert.Equal(4, groups.Count);
        Assert.Equal("record-invalid", groups[0].Code);
        Assert.Equal("G", groups[0].Level);
        Assert.Equal(subject, groups[0].Subject);
        Assert.Equal(3, groups[0].Count);
        Assert.Equal(3, groups[0].BlockingCount);
        Assert.Equal(0, groups[0].BaselinedCount);
        Assert.Equal("Problem.", groups[0].RepresentativeMessage);
        Assert.Equal(["Problem."], groups[0].Messages);
        Assert.Equal(
            [("/root/a.yaml", 2), ("/root/a.yaml", 9), ("/root/b.yaml", 5)],
            groups[0].Locations);
        Assert.Equal("identifier-duplicate", groups[1].Code);
        Assert.Equal(2, groups[1].Count);
        Assert.Equal("record-invalid", groups[2].Code);
        Assert.Equal("Other problem.", groups[2].RepresentativeMessage);
        Assert.Equal(1, groups[2].Count);
        Assert.Equal("use-case-unverified", groups[3].Code);
        Assert.Equal("S", groups[3].Level);
        Assert.Equal(0, groups[3].BlockingCount);
        Assert.Equal(1, groups[3].ReportedCount);
    }

    /// <summary>
    ///     One code on two subject records is two root causes, and repetitions with no subject
    ///     record split by message, so grouping never merges unrelated findings.
    /// </summary>
    [Fact]
    public void RootCauseKeysKeepDifferentSubjectsAndMessagesApart()
    {
        var first = new Finding("record-invalid", "Problem.", "/root/a.yaml", 1, "use-case/lending.borrow-copy");
        var second = new Finding("record-invalid", "Problem.", "/root/a.yaml", 1, "use-case/lending.return-copy");
        var third = new Finding("record-invalid", "Other problem.", "/root/a.yaml", 1, null);
        var fourth = new Finding("record-invalid", "Another problem.", "/root/a.yaml", 1, null);

        Assert.NotEqual(
            CheckOutputFormatter.RootCauseKey(first),
            CheckOutputFormatter.RootCauseKey(second));
        Assert.NotEqual(
            CheckOutputFormatter.RootCauseKey(third),
            CheckOutputFormatter.RootCauseKey(fourth));
        Assert.NotEqual(
            CheckOutputFormatter.RootCauseKey(first),
            CheckOutputFormatter.RootCauseKey(first with { Path = "/root/z.yaml", Line = 40, Message = "Reworded." }));
        Assert.Equal(
            CheckOutputFormatter.RootCauseKey(first),
            CheckOutputFormatter.RootCauseKey(first with { Path = "/root/z.yaml", Line = 40 }));
    }

    /// <summary>
    ///     A repair packet names the expected shape from the finding code table, the subject
    ///     record and the offending location. A code the table holds no row for carries
    ///     generic repair wording and a meaning that names the code, never null wording.
    /// </summary>
    [Fact]
    public void BriefLineNamesExpectedShapeRecordAndLocation()
    {
        var finding = new Finding("record-invalid", "Problem.", "/root/a.yaml", 7, "use-case/tasks.create-todo-list");
        var (expected, meaning) = CheckOutputFormatter.RepairFor(finding);

        Assert.Equal(FindingCodes.Of("record-invalid").Fix, expected);
        Assert.Equal(FindingCodes.Of("record-invalid").Meaning, meaning);
        Assert.Equal(
            $"repair: {expected} (record: use-case/tasks.create-todo-list) at behavior/tasks.yaml:7",
            CheckOutputFormatter.BriefLine(expected, finding.Subject, "behavior/tasks.yaml", 7));
        Assert.Equal(
            "repair: Remove the cause of the finding at the offending location, then run the check again at x.yaml:1",
            CheckOutputFormatter.BriefLine(null, null, "x.yaml", 1));

        var unknown = new Finding("no-such-code", "Problem.", "/root/a.yaml", 1, null);
        var (unknownExpected, unknownMeaning) = CheckOutputFormatter.RepairFor(unknown);

        Assert.Equal("Remove the cause of the finding at the offending location, then run the check again", unknownExpected);
        Assert.Contains("no-such-code", unknownMeaning, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A baseline reads a check JSON document or a bare findings array, matching on code,
    ///     subject, message, path and line. A string entry, an entry that names no message,
    ///     path or line, and every other ill-shaped text fail with their reason.
    /// </summary>
    [Fact]
    public void ParseBaselineReadsCheckJsonBareArrayAndRejectsIllShapedText()
    {
        var checkJson = """
            {"findings":[{"code":"record-invalid","level":"G","outcome":"blocking","message":"Problem.","path":"a.yaml","line":3,"subject":"use-case/tasks.create-todo-list"}]}
            """;
        var (keys, error) = CheckOutputFormatter.ParseBaseline(checkJson);

        Assert.Null(error);
        Assert.Contains(("record-invalid", "use-case/tasks.create-todo-list", "Problem.", "a.yaml", 3), keys);

        var bare = """[{"code":"identifier-duplicate","subject":null,"message":"Duplicate.","path":"b.yaml","line":2},{"code":"record-invalid","message":"Problem.","path":"a.yaml","line":1}]""";
        var (bareKeys, bareError) = CheckOutputFormatter.ParseBaseline(bare);

        Assert.Null(bareError);
        Assert.Contains(("identifier-duplicate", "", "Duplicate.", "b.yaml", 2), bareKeys);
        Assert.Contains(("record-invalid", "", "Problem.", "a.yaml", 1), bareKeys);

        var rooted = CheckOutputFormatter.ParseBaseline(bare, "/root");
        Assert.Null(rooted.Error);
        Assert.Contains(("identifier-duplicate", "", "Duplicate.", "/root/b.yaml", 2), rooted.Keys);

        Assert.Equal("The baseline is not valid JSON.", CheckOutputFormatter.ParseBaseline("not json").Error);
        Assert.Equal(
            "The baseline must be a check JSON document or a JSON array of findings.",
            CheckOutputFormatter.ParseBaseline("{}").Error);
        Assert.Equal(
            "A baseline entry must be an object.",
            CheckOutputFormatter.ParseBaseline("[42]").Error);
        Assert.Equal(
            "A baseline entry must be an object.",
            CheckOutputFormatter.ParseBaseline("""["record-invalid"]""").Error);
        Assert.Equal(
            "A baseline entry names no code.",
            CheckOutputFormatter.ParseBaseline("""[{"subject":"use-case/tasks.create-todo-list"}]""").Error);
        Assert.Equal(
            "A baseline entry holds a non-string subject or message.",
            CheckOutputFormatter.ParseBaseline("""[{"code":"record-invalid","subject":3}]""").Error);
        Assert.Equal(
            "A baseline entry names no message.",
            CheckOutputFormatter.ParseBaseline("""[{"code":"record-invalid","path":"a.yaml","line":1}]""").Error);
        Assert.Equal(
            "A baseline entry names no path.",
            CheckOutputFormatter.ParseBaseline("""[{"code":"record-invalid","message":"Problem.","line":1}]""").Error);
        Assert.Equal(
            "A baseline entry names no line.",
            CheckOutputFormatter.ParseBaseline("""[{"code":"record-invalid","message":"Problem.","path":"a.yaml"}]""").Error);
        Assert.Equal(
            "A baseline entry holds a non-integer line.",
            CheckOutputFormatter.ParseBaseline("""[{"code":"record-invalid","message":"Problem.","path":"a.yaml","line":"3"}]""").Error);
    }

    /// <summary>A baseline key includes path and line, so the same code, subject and message at a new file or line is a new finding.</summary>
    [Fact]
    public void BaselineKeyIncludesPathAndLine()
    {
        var first = new Finding("record-invalid", "Problem.", "/root/a.yaml", 3, null);
        var moved = new Finding("record-invalid", "Problem.", "/root/a.yaml", 30, null);
        var elsewhere = new Finding("record-invalid", "Problem.", "/root/b.yaml", 3, null);

        Assert.Equal(("record-invalid", "", "Problem.", "/root/a.yaml", 3), CheckOutputFormatter.BaselineKey(first));
        Assert.NotEqual(CheckOutputFormatter.BaselineKey(first), CheckOutputFormatter.BaselineKey(moved));
        Assert.NotEqual(CheckOutputFormatter.BaselineKey(first), CheckOutputFormatter.BaselineKey(elsewhere));
    }

    /// <summary>
    ///     Grouped text prints the ranked root-cause groups instead of every finding line,
    ///     and grouped JSON carries the groups beside the full findings list.
    /// </summary>
    [Fact]
    public void GroupByRootCausePrintsGroupsInTextAndJson()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");

        var text = TestCli.Run("check", "--root", fixture.Path, "--group-by", "root-cause");

        Assert.Equal(1, text.Status);
        Assert.Contains("Findings by root cause:", text.Output, StringComparison.Ordinal);
        Assert.Contains("[paging-undeclared]", text.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Findings by code:", text.Output, StringComparison.Ordinal);

        var json = TestCli.Run("check", "--root", fixture.Path, "--group-by", "root-cause", "--format", "json");

        Assert.Equal(1, json.Status);

        var payload = JsonNode.Parse(json.Stdout)!;
        var findings = payload["findings"]!.AsArray();
        var groups = payload["groups"]!.AsArray();

        Assert.NotEmpty(groups);
        Assert.Equal(findings.Count, groups.Sum(group => group!["count"]!.GetValue<int>()));
        Assert.All(groups, group =>
        {
            Assert.False(string.IsNullOrEmpty(group!["code"]!.GetValue<string>()));
            Assert.NotNull(group["representativeLocations"]!.AsArray());
            Assert.NotNull(group["representativeMessage"]!.GetValue<string>());
        });
        Assert.Contains(groups, group => group!["code"]!.GetValue<string>() == "paging-undeclared");
    }

    /// <summary>Brief output attaches the repair packet of each finding in JSON and each finding line in text.</summary>
    [Fact]
    public void BriefAttachesRepairPacketsInTextAndJson()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");

        var json = TestCli.Run("check", "--root", fixture.Path, "--brief", "--format", "json");

        Assert.Equal(1, json.Status);

        var findings = JsonNode.Parse(json.Stdout)!["findings"]!.AsArray();
        var paging = findings.First(finding => finding!["code"]!.GetValue<string>() == "paging-undeclared");
        var repair = paging!["repair"]!;

        Assert.Equal(FindingCodes.Of("paging-undeclared").Fix, repair["expected"]!.GetValue<string>());
        Assert.Equal(paging["path"]!.GetValue<string>(), repair["path"]!.GetValue<string>());
        Assert.Equal(paging["line"]!.GetValue<int>(), repair["line"]!.GetValue<int>());
        Assert.Equal(paging["subject"]?.GetValue<string>(), repair["subject"]?.GetValue<string>());

        var plain = TestCli.Run("check", "--root", fixture.Path, "--format", "json");

        Assert.Equal(1, plain.Status);
        Assert.All(
            JsonNode.Parse(plain.Stdout)!["findings"]!.AsArray(),
            finding => Assert.Null(finding!["repair"]));

        var text = TestCli.Run("check", "--root", fixture.Path, "--brief");

        Assert.Equal(1, text.Status);
        Assert.Contains("repair: ", text.Output, StringComparison.Ordinal);
        Assert.Contains(FindingCodes.Of("paging-undeclared").Fix, text.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A baseline written from one check JSON run demotes every finding it captured, so
    ///     the next run passes those findings; a finding the baseline lacks still blocks.
    /// </summary>
    [Fact]
    public void BaselineDemotesCapturedFindingsAndFailsOnNewOnes()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");
        var first = TestCli.Run("check", "--root", fixture.Path, "--format", "json");

        Assert.Equal(1, first.Status);

        var baselinePath = Path.Combine(fixture.Path, "baseline.json");
        File.WriteAllText(baselinePath, first.Stdout);

        var baselined = TestCli.Run("check", "--root", fixture.Path, "--baseline", "baseline.json");

        Assert.Equal(0, baselined.Status);
        Assert.Contains("Baseline baseline.json: 0 new findings,", baselined.Output, StringComparison.Ordinal);
        Assert.Contains(" baselined.", baselined.Output, StringComparison.Ordinal);
        Assert.Contains("baselined]", baselined.Output, StringComparison.Ordinal);

        var firstFinding = JsonNode.Parse(first.Stdout)!["findings"]!.AsArray().First(finding => finding!["outcome"]!.GetValue<string>() == "blocking");
        var partialPath = Path.Combine(fixture.Path, "partial-baseline.json");
        File.WriteAllText(
            partialPath,
            new JsonObject { ["findings"] = new JsonArray(firstFinding!.DeepClone()) }.ToJsonString());

        var regressed = TestCli.Run("check", "--root", fixture.Path, "--baseline", "partial-baseline.json");

        Assert.Equal(1, regressed.Status);

        var movedPayload = (JsonObject)JsonNode.Parse(first.Stdout)!;
        var movedEntry = movedPayload["findings"]!.AsArray()
            .Select(finding => (JsonObject)finding!)
            .First(finding => finding["outcome"]!.GetValue<string>() == "blocking");
        movedEntry["line"] = movedEntry["line"]!.GetValue<int>() + 100;
        var movedPath = Path.Combine(fixture.Path, "moved-baseline.json");
        File.WriteAllText(movedPath, movedPayload.ToJsonString());

        var moved = TestCli.Run("check", "--root", fixture.Path, "--baseline", "moved-baseline.json");

        Assert.Equal(1, moved.Status);
        Assert.Contains("Baseline moved-baseline.json: 1 new findings,", moved.Output, StringComparison.Ordinal);
    }

    /// <summary>A missing baseline file and an unknown group-by value are usage errors.</summary>
    [Fact]
    public void MissingBaselineAndUnknownGroupByAreUsageErrors()
    {
        using var fixture = ModelFixture.Prepare("large");

        var missing = TestCli.Run("check", "--root", fixture.Path, "--baseline", "missing-baseline.json");

        Assert.Equal(2, missing.Status);
        Assert.Contains("Option --baseline file 'missing-baseline.json' could not be read.", missing.Output, StringComparison.Ordinal);

        var groupBy = TestCli.Run("check", "--root", fixture.Path, "--group-by", "bogus");

        Assert.Equal(2, groupBy.Status);
        Assert.Contains("Unknown --group-by value 'bogus'. Use root-cause.", groupBy.Output, StringComparison.Ordinal);
    }

    /// <summary>Grouped brief output attaches the repair packet to each group in JSON and text, and carries no repair packet on the grouped findings.</summary>
    [Fact]
    public void GroupByRootCauseWithBriefAttachesGroupRepairPackets()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");

        var json = TestCli.Run("check", "--root", fixture.Path, "--group-by", "root-cause", "--brief", "--format", "json");

        Assert.Equal(1, json.Status);

        var payload = JsonNode.Parse(json.Stdout)!;
        var groups = payload["groups"]!.AsArray();
        var pagingGroup = groups.First(group => group!["code"]!.GetValue<string>() == "paging-undeclared");
        var repair = pagingGroup!["repair"]!;

        Assert.Equal(FindingCodes.Of("paging-undeclared").Fix, repair["expected"]!.GetValue<string>());
        Assert.Equal(FindingCodes.Of("paging-undeclared").Meaning, repair["meaning"]!.GetValue<string>());
        Assert.Equal(pagingGroup["subject"]?.GetValue<string>(), repair["subject"]?.GetValue<string>());
        var location = pagingGroup["representativeLocations"]!.AsArray().First()!;
        Assert.Equal(location["path"]!.GetValue<string>(), repair["path"]!.GetValue<string>());
        Assert.Equal(location["line"]!.GetValue<int>(), repair["line"]!.GetValue<int>());
        Assert.All(payload["findings"]!.AsArray(), finding => Assert.Null(finding!["repair"]));

        var text = TestCli.Run("check", "--root", fixture.Path, "--group-by", "root-cause", "--brief");

        Assert.Equal(1, text.Status);
        Assert.Contains("repair: ", text.Output, StringComparison.Ordinal);
        Assert.Contains(FindingCodes.Of("paging-undeclared").Fix, text.Output, StringComparison.Ordinal);
    }

    /// <summary>Brief output attaches the repair packet to covered findings in JSON and text.</summary>
    [Fact]
    public void BriefAttachesRepairPacketsToCoveredFindings()
    {
        using var fixture = ModelFixture.Prepare("large", "use-case-unimplemented");
        File.Delete(Path.Combine(fixture.Path, "apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "ListLoans", "ListLoansEndpoint.generated.cs"));
        var expiresOn = DateOnly.FromDateTime(DateTime.Today).AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ModelCheckTests.WriteWaiver(
            fixture.Path,
            "waiver/list-loans-unimplemented",
            "List Loans Unimplemented",
            ["use-case-unimplemented"],
            ["use-case/lending.list-loans"],
            expiresOn);

        var json = TestCli.Run("check", "--root", fixture.Path, "--brief", "--format", "json");

        Assert.Equal(1, json.Status);

        var payload = JsonNode.Parse(json.Stdout)!;
        var covered = payload["covered"]!.AsArray();
        var entry = covered.First(finding => finding!["code"]!.GetValue<string>() == "use-case-unimplemented");
        var repair = entry!["repair"]!;

        Assert.Equal(FindingCodes.Of("use-case-unimplemented").Fix, repair["expected"]!.GetValue<string>());
        Assert.Equal(entry["path"]!.GetValue<string>(), repair["path"]!.GetValue<string>());
        Assert.Equal(entry["line"]!.GetValue<int>(), repair["line"]!.GetValue<int>());

        var plain = TestCli.Run("check", "--root", fixture.Path, "--format", "json");

        Assert.Equal(1, plain.Status);
        Assert.All(
            JsonNode.Parse(plain.Stdout)!["covered"]!.AsArray(),
            finding => Assert.Null(finding!["repair"]));

        var text = TestCli.Run("check", "--root", fixture.Path, "--brief");

        Assert.Equal(1, text.Status);
        Assert.Contains("[covered", text.Output, StringComparison.Ordinal);
        Assert.Contains(FindingCodes.Of("use-case-unimplemented").Fix, text.Output, StringComparison.Ordinal);
    }

    /// <summary>A baselined finding that already reports carries the baselined mark in text and JSON and counts as baselined.</summary>
    [Fact]
    public void BaselinedReportedFindingsCarryTheBaselinedMark()
    {
        using var fixture = ModelFixture.Prepare("large");
        var first = TestCli.Run("check", "--root", fixture.Path, "--tier", "P", "--format", "json");

        Assert.Equal(0, first.Status);
        Assert.Contains(
            JsonNode.Parse(first.Stdout)!["findings"]!.AsArray(),
            finding => finding!["level"]!.GetValue<string>() == "R");

        var baselinePath = Path.Combine(fixture.Path, "baseline.json");
        File.WriteAllText(baselinePath, first.Stdout);

        var baselinedJson = TestCli.Run("check", "--root", fixture.Path, "--tier", "P", "--baseline", "baseline.json", "--format", "json");

        Assert.Equal(0, baselinedJson.Status);

        var findings = JsonNode.Parse(baselinedJson.Stdout)!["findings"]!.AsArray();
        Assert.All(
            findings.Where(finding => finding!["level"]!.GetValue<string>() == "R"),
            finding =>
            {
                Assert.Equal("reported", finding!["outcome"]!.GetValue<string>());
                Assert.Equal("baseline", finding["reason"]!.GetValue<string>());
            });

        var baselinedText = TestCli.Run("check", "--root", fixture.Path, "--tier", "P", "--baseline", "baseline.json");

        Assert.Equal(0, baselinedText.Status);
        Assert.Contains("[R baselined]", baselinedText.Output, StringComparison.Ordinal);
        Assert.Contains(" baselined.", baselinedText.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A tier stage scopes the shown and covered findings to its cumulative levels, and
    ///     stage P is named in the JSON payload. An unknown tier value is a usage error.
    /// </summary>
    [Fact]
    public void TierFilterScopesTheCheck()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");

        var general = TestCli.Run("check", "--root", fixture.Path, "--tier", "G");

        Assert.Equal(1, general.Status);
        Assert.Contains("[paging-undeclared]", general.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("(level S)", general.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[covered S]", general.Output, StringComparison.Ordinal);

        var production = TestCli.Run("check", "--root", fixture.Path, "--tier", "P", "--format", "json");

        Assert.Equal(1, production.Status);
        var productionPayload = JsonNode.Parse(production.Stdout)!;
        Assert.Equal("P", productionPayload["tier"]!.GetValue<string>());
        Assert.Contains(
            productionPayload["findings"]!.AsArray(),
            finding => finding!["code"]!.GetValue<string>() == "paging-undeclared");

        var unknown = TestCli.Run("check", "--root", fixture.Path, "--tier", "X");

        Assert.Equal(2, unknown.Status);
        Assert.Contains("Unknown --tier value 'X'. Use G, S, or P.", unknown.Output, StringComparison.Ordinal);
    }

    /// <summary>Stage P reaches level R findings as reported findings, and the default and stage G scopes hold none.</summary>
    [Fact]
    public void TierPReportsLevelRFindings()
    {
        using var fixture = ModelFixture.Prepare("large");
        var rulePath = Path.Combine(
            fixture.Path,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "aggregates",
            "copies",
            "rules",
            "has-one-home-shelf",
            "has-one-home-shelf.yaml");
        File.WriteAllText(
            rulePath,
            File.ReadAllText(rulePath).Replace(
                "statement: A copy has one home shelf.",
                "statement: A copy never lacks a home shelf.",
                StringComparison.Ordinal));

        var production = TestCli.Run("check", "--root", fixture.Path, "--tier", "P", "--format", "json");

        Assert.Equal(0, production.Status);

        var payload = JsonNode.Parse(production.Stdout)!;
        var findings = payload["findings"]!.AsArray();

        Assert.Equal("P", payload["tier"]!.GetValue<string>());
        Assert.Contains(findings, finding => finding!["code"]!.GetValue<string>() == "rule-name-invalid");
        Assert.All(
            findings.Where(finding => finding!["level"]!.GetValue<string>() == "R"),
            finding => Assert.Equal("reported", finding!["outcome"]!.GetValue<string>()));

        var plain = TestCli.Run("check", "--root", fixture.Path, "--format", "json");

        Assert.Equal(0, plain.Status);
        Assert.DoesNotContain(
            JsonNode.Parse(plain.Stdout)!["findings"]!.AsArray(),
            finding => finding!["level"]!.GetValue<string>() == "R");

        var general = TestCli.Run("check", "--root", fixture.Path, "--tier", "G", "--format", "json");

        Assert.Equal(0, general.Status);
        Assert.DoesNotContain(
            JsonNode.Parse(general.Stdout)!["findings"]!.AsArray(),
            finding => finding!["level"]!.GetValue<string>() == "R");
    }
}
