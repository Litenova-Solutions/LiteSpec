using System.Globalization;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the waiver checks against hand-built models: coverage by code and path, the refusal of provision, page, multiple-item, glob-path, over-long gap, and lasting banned waivers, the kind shapes, the overlap of two live waivers, the invalid waives items, and expiry.</summary>
public sealed class WaiverCheckTests
{
    /// <summary>The page whose Checked by line names mark-missing.</summary>
    private const string MarkMissingPage = "litespec/core/layers";

    /// <summary>The provision on that page whose Checked by line names mark-missing.</summary>
    private const string MarkMissingProvision = "litespec/core/layers#write-each-layer-from-the-layer-above-it";

    /// <summary>Gets the gap shape every paths waiver in these tests carries: its kind, created date, closing record, exit and expiry.</summary>
    static string GapShape => ", \"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"closedBy\": [\"waiver/ghost-route\"], \"exitWhen\": \"The route is marked.\", \"expiresOn\": \"" + LiveExpiry() + "\"";

    /// <summary>An expiry date a stated number of days from today.</summary>
    /// <param name="days">The days from today.</param>
    /// <returns>The date in year-month-day form.</returns>
    static string ExpiryIn(int days) => DateTime.UtcNow.Date.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>An expiry date fourteen days from today, inside the thirty-day gap span.</summary>
    /// <returns>The live expiry date in year-month-day form.</returns>
    static string LiveExpiry() => ExpiryIn(14);

    /// <summary>The lasting shape: its kind and consequences, with no expiry, exit or closing records.</summary>
    const string LastingShape = ", \"kind\": \"lasting\", \"consequences\": \"The route stays unmarked.\"";

    /// <summary>A model holding one marked code element with no mark, so mark-missing fires on its path, and one waiver naming the waives.</summary>
    /// <param name="temp">The temporary folder the model's files sit in.</param>
    /// <param name="covers">The waives items as a JSON array.</param>
    /// <param name="extraFields">Further JSON members of the waiver, each beginning with a comma.</param>
    /// <returns>The waiver record and the model holding it.</returns>
    private static (LiteSpec.Cli.Model.Records.Record Waiver, ProjectModel Model) ModelWithUnmarkedHandler(string temp, string covers, string extraFields)
    {
        var waiver = TestModel.Record(
            "waiver",
            "waiver/ghost-route",
            Path.Combine(temp, "ghost-route.yaml"),
            "{\"waives\": " + covers + ", \"paths\": [\"src/GhostReaction.cs\"], \"reason\": \"Infrastructure.\"" + extraFields + "}");
        var model = TestModel.Model(TestModel.Config(temp), waiver);
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.EventHandler, "GhostReaction", null,
            Path.Combine(temp, "src", "GhostReaction.cs"), 3, [], InTests: false));

        return (waiver, model);
    }

    /// <summary>One gap waiver with the waives and appliesTo, closed by itself.</summary>
    /// <param name="temp">The temporary folder the model's files sit in.</param>
    /// <param name="id">The waiver record id.</param>
    /// <param name="covers">The waives items as a JSON array.</param>
    /// <param name="subject">The appliesTo items as a JSON array.</param>
    /// <returns>The waiver record.</returns>
    private static LiteSpec.Cli.Model.Records.Record GapWaiver(string temp, string id, string covers, string subject) =>
        TestModel.Record(
            "waiver",
            id,
            Path.Combine(temp, id.Split('/')[1] + ".yaml"),
            "{\"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"waives\": " + covers + ", \"appliesTo\": " + subject + ", \"reason\": \"Infrastructure.\", \"closedBy\": [\"" + id + "\"], \"exitWhen\": \"The gap closes.\", \"expiresOn\": \"" + LiveExpiry() + "\"}");

    /// <summary>A gap waiver holds the finding its path names until its expiry date, and reports no expiry before it.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void GapWaiverHoldsItsPathFindings()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", GapShape);

        var (findings, known) = Checker.Check(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "mark-missing");
        Assert.Contains(known, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain("waiver-expired", TestModel.Codes(model));
    }

    /// <summary>A waiver naming a page reports waiver-invalid and holds none of the findings that page's provisions check.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void PageWaiverReportsInvalidAndHoldsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"" + MarkMissingPage + "\"]", GapShape);

        var (findings, known) = Checker.Check(model);

        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
        var invalid = Assert.Single(findings, finding => finding.Code == "waiver-invalid");
        Assert.Contains(MarkMissingPage, invalid.Message, StringComparison.Ordinal);
        Assert.Contains("provision or page", invalid.Message, StringComparison.Ordinal);
    }

    /// <summary>A waiver naming a provision reports waiver-invalid and holds none of the findings its Checked by line names.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void ProvisionWaiverReportsInvalidAndHoldsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"" + MarkMissingProvision + "\"]", GapShape);

        var (findings, known) = Checker.Check(model);

        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
        var invalid = Assert.Single(findings, finding => finding.Code == "waiver-invalid");
        Assert.Contains(MarkMissingProvision, invalid.Message, StringComparison.Ordinal);
        Assert.Contains("provision or page", invalid.Message, StringComparison.Ordinal);
    }

    /// <summary>A waiver holds findings only on the paths it names, so a file it does not name keeps its finding.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverHoldsNothingOnOtherPaths()
    {
        using var temp = TestCli.Temp("checks");
        var waiver = TestModel.Record(
            "waiver",
            "waiver/other-route",
            Path.Combine(temp.Path, "other-route.yaml"),
            "{\"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"waives\": [\"mark-missing\"], \"paths\": [\"src/OtherReaction.cs\"], \"reason\": \"Infrastructure.\", \"closedBy\": [\"waiver/other-route\"], \"exitWhen\": \"The route is marked.\", \"expiresOn\": \"" + LiveExpiry() + "\"}");
        var model = TestModel.Model(TestModel.Config(temp.Path), waiver);
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.EventHandler, "GhostReaction", null,
            Path.Combine(temp.Path, "src", "GhostReaction.cs"), 3, [], InTests: false));

        var (findings, known) = Checker.Check(model);

        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
    }

    /// <summary>A waiver naming a model-load code reports waiver-invalid and holds no finding.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverNamingAModelLoadCodeReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"record-invalid\"]", GapShape);

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");

        Assert.Equal("Waiver 'waiver/ghost-route' names 'record-invalid', which the model needs in order to load, so no waiver covers it.", finding.Message);
        Assert.Equal(waiver.Id, finding.Subject);
    }

    /// <summary>A waiver naming a code no check emits reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverNamingAnUnknownCodeReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"no-such-finding\"]", GapShape);

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");

        Assert.Equal("Waiver 'waiver/ghost-route' names 'no-such-finding', which no check emits, and which is no analyzer rule or MSBuild property.", finding.Message);
    }

    /// <summary>A waiver naming a provision the installed release does not ship reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverNamingAnUnshippedProvisionReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"litespec/core/layers#no-such-provision\"]", GapShape);

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-invalid");

        Assert.Contains("which names a provision or page, so no waiver covers it by provision or page", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A waiver past its expiry date reports waiver-expired and holds nothing.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverPastItsExpiresOnReportsExpiredAndHoldsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", ", \"kind\": \"gap\", \"created\": \"1999-12-20\", \"closedBy\": [\"waiver/ghost-route\"], \"expiresOn\": \"2000-01-01\", \"exitWhen\": \"The route is marked.\"");

        var expired = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-expired");

        Assert.Equal("Waiver 'waiver/ghost-route' stands past its expiresOn 2000-01-01.", expired.Message);
        Assert.Equal(waiver.Id, expired.Subject);
        Assert.Contains("mark-missing", TestModel.Codes(model));
    }

    /// <summary>A waiver before its expiry date reports no expiry.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverBeforeItsExpiresOnReportsNoExpiry()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", GapShape);

        Assert.DoesNotContain("waiver-expired", TestModel.Codes(model));
    }

    /// <summary>A waiver that sets an expiry date and names no exit reports record-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverWithExpiryAndNoExitReportsRecordInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", ", \"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"closedBy\": [\"waiver/ghost-route\"], \"expiresOn\": \"" + LiveExpiry() + "\"");

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-invalid" && found.Subject == waiver.Id);

        Assert.Contains("exit", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A waiver naming neither appliesTo nor paths reports record-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void WaiverNamingNeitherSubjectNorPathsReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("waiver", "waiver/list-loans-unimplemented", Path.Combine(temp.Path, "list-loans-unimplemented.yaml"), "{\"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"waives\": [\"use-case-unimplemented\"], \"reason\": \"Listing waits for the search index.\", \"closedBy\": [\"waiver/list-loans-unimplemented\"], \"exitWhen\": \"The search index ships.\", \"expiresOn\": \"" + LiveExpiry() + "\"}"));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-invalid" && found.Message.Contains("names neither appliesTo nor paths", StringComparison.Ordinal));
        Assert.Equal("Waiver 'waiver/list-loans-unimplemented' names neither appliesTo nor paths.", finding.Message);
        Assert.Equal("waiver/list-loans-unimplemented", finding.Subject);
    }

    /// <summary>A gap waiver naming no closing record reports record-invalid.</summary>
    /// <proves>litespec/core/waivers#name-the-records-that-close-a-gap</proves>
    [Fact]
    public void GapWithoutClosedByReportsRecordInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", ", \"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"exitWhen\": \"The route is marked.\", \"expiresOn\": \"" + LiveExpiry() + "\"");

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-invalid" && found.Subject == waiver.Id);

        Assert.Equal("Record 'waiver/ghost-route' has no closedBy.", finding.Message);
    }

    /// <summary>A gap waiver naming its closing record, exit and expiry reports no shape finding.</summary>
    /// <proves>litespec/core/waivers#name-the-records-that-close-a-gap</proves>
    [Fact]
    public void GapWithClosedByReportsNoShapeFinding()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", GapShape);

        Assert.DoesNotContain(
            Checker.Check(model).Findings,
            found => found.Code is "record-invalid" or "record-invalid" && found.Subject == waiver.Id);
    }

    /// <summary>A lasting waiver carrying an expiry date reports record-invalid.</summary>
    /// <proves>litespec/core/waivers#state-the-kind-of-every-waiver</proves>
    [Fact]
    public void LastingWithExpiresOnReportsRecordInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", LastingShape + ", \"expiresOn\": \"" + LiveExpiry() + "\"");

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-invalid" && found.Subject == waiver.Id);

        Assert.Equal("Waiver 'waiver/ghost-route' is lasting and holds expiresOn.", finding.Message);
    }

    /// <summary>A lasting waiver naming no consequences reports record-invalid.</summary>
    /// <proves>litespec/core/waivers#state-the-kind-of-every-waiver</proves>
    [Fact]
    public void LastingWithoutConsequencesReportsRecordInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", ", \"kind\": \"lasting\"");

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-invalid" && found.Subject == waiver.Id);

        Assert.Equal("Record 'waiver/ghost-route' has no consequences.", finding.Message);
    }

    /// <summary>A lasting waiver naming its consequences and no gap field reports no shape finding.</summary>
    /// <proves>litespec/core/waivers#state-the-kind-of-every-waiver</proves>
    [Fact]
    public void LastingWithConsequencesReportsNoShapeFinding()
    {
        using var temp = TestCli.Temp("checks");
        var (waiver, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\"]", LastingShape);

        Assert.DoesNotContain(
            Checker.Check(model).Findings,
            found => found.Code is "record-invalid" or "record-invalid" && found.Subject == waiver.Id);
    }

    /// <summary>Two live waivers covering one finding on one subject report waiver-duplicate on the later waiver.</summary>
    /// <proves>litespec/core/waivers#cover-each-finding-with-one-waiver</proves>
    [Fact]
    public void TwoWaiversCoveringOneFindingOnOneSubjectReportOverlap()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            GapWaiver(temp.Path, "waiver/early-route", "[\"mark-missing\"]", "[\"waiver/early-route\"]"),
            GapWaiver(temp.Path, "waiver/late-route", "[\"mark-missing\"]", "[\"waiver/early-route\"]"));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "waiver-duplicate");

        Assert.Equal("Waiver 'waiver/late-route' overlaps waiver 'waiver/early-route': both cover 'mark-missing' on 'waiver/early-route'.", finding.Message);
        Assert.Equal("waiver/late-route", finding.Subject);
    }

    /// <summary>Two live waivers covering one finding on different subjects report no overlap.</summary>
    /// <proves>litespec/core/waivers#cover-each-finding-with-one-waiver</proves>
    [Fact]
    public void TwoWaiversOnDifferentSubjectsReportNoOverlap()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            GapWaiver(temp.Path, "waiver/early-route", "[\"mark-missing\"]", "[\"waiver/early-route\"]"),
            GapWaiver(temp.Path, "waiver/late-route", "[\"mark-missing\"]", "[\"waiver/late-route\"]"));

        Assert.DoesNotContain(Checker.Check(model).Findings, found => found.Code == "waiver-duplicate");
    }

    /// <summary>Two live waivers covering different findings on one subject report no overlap.</summary>
    /// <proves>litespec/core/waivers#cover-each-finding-with-one-waiver</proves>
    [Fact]
    public void TwoWaiversCoveringDifferentFindingsReportNoOverlap()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            GapWaiver(temp.Path, "waiver/early-route", "[\"mark-missing\"]", "[\"waiver/early-route\"]"),
            GapWaiver(temp.Path, "waiver/late-route", "[\"mark-unknown\"]", "[\"waiver/early-route\"]"));

        Assert.DoesNotContain(Checker.Check(model).Findings, found => found.Code == "waiver-duplicate");
    }

    /// <summary>A gap waiver on the exact paths it names, closed by itself, with a live expiry date.</summary>
    /// <param name="temp">The temporary folder the model's files sit in.</param>
    /// <param name="id">The waiver record id.</param>
    /// <param name="covers">The waives items as a JSON array.</param>
    /// <param name="paths">The paths items as a JSON array.</param>
    /// <returns>The waiver record.</returns>
    private static LiteSpec.Cli.Model.Records.Record GapPathsWaiver(string temp, string id, string covers, string paths) =>
        TestModel.Record(
            "waiver",
            id,
            Path.Combine(temp, id.Split('/')[1] + ".yaml"),
            "{\"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"waives\": " + covers + ", \"paths\": " + paths + ", \"reason\": \"Infrastructure.\", \"closedBy\": [\"" + id + "\"], \"exitWhen\": \"The gap closes.\", \"expiresOn\": \"" + LiveExpiry() + "\"}");

    /// <summary>A model holding one marked code element with no mark and the given waiver.</summary>
    /// <param name="temp">The temporary folder the model's files sit in.</param>
    /// <param name="waiver">The waiver record.</param>
    /// <returns>The model holding the waiver.</returns>
    private static ProjectModel ModelWithWaiver(string temp, LiteSpec.Cli.Model.Records.Record waiver)
    {
        var model = TestModel.Model(TestModel.Config(temp), waiver);
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.EventHandler, "GhostReaction", null,
            Path.Combine(temp, "src", "GhostReaction.cs"), 3, [], InTests: false));

        return model;
    }

    /// <summary>A waiver naming more than one waives item reports waiver-invalid and holds nothing.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void MultipleWaivesItemsReportInvalidAndHoldNothing()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"mark-missing\", \"mark-unknown\"]", GapShape);

        var (findings, known) = Checker.Check(model);

        var invalid = Assert.Single(findings, finding => finding.Code == "waiver-invalid");
        Assert.Contains("more than one item", invalid.Message, StringComparison.Ordinal);
        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
    }

    /// <summary>A waiver whose path holds a glob character reports waiver-invalid and holds nothing.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void GlobPathReportsInvalidAndHoldsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithWaiver(temp.Path, GapPathsWaiver(temp.Path, "waiver/ghost-route", "[\"mark-missing\"]", "[\"src/**/*.cs\"]"));

        var (findings, known) = Checker.Check(model);

        var invalid = Assert.Single(findings, finding => finding.Code == "waiver-invalid");
        Assert.Contains("glob character", invalid.Message, StringComparison.Ordinal);
        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
    }

    /// <summary>A waiver whose path names a folder reports waiver-invalid and holds nothing.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void FolderPathReportsInvalidAndHoldsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithWaiver(temp.Path, GapPathsWaiver(temp.Path, "waiver/ghost-route", "[\"mark-missing\"]", "[\"src/\"]"));

        var (findings, known) = Checker.Check(model);

        var invalid = Assert.Single(findings, finding => finding.Code == "waiver-invalid");
        Assert.Contains("names a folder", invalid.Message, StringComparison.Ordinal);
        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
    }

    /// <summary>A gap waiver expiring thirty-one days from today reports waiver-invalid and holds nothing.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void GapWaiverSpanningMoreThanThirtyDaysReportsInvalidAndHoldsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var waiver = TestModel.Record(
            "waiver",
            "waiver/ghost-route",
            Path.Combine(temp.Path, "ghost-route.yaml"),
            "{\"kind\": \"gap\", \"created\": \"" + ExpiryIn(0) + "\", \"waives\": [\"mark-missing\"], \"paths\": [\"src/GhostReaction.cs\"], \"reason\": \"Infrastructure.\", \"closedBy\": [\"waiver/ghost-route\"], \"exitWhen\": \"The gap closes.\", \"expiresOn\": \"" + ExpiryIn(31) + "\"}");
        var model = ModelWithWaiver(temp.Path, waiver);

        var (findings, known) = Checker.Check(model);

        var invalid = Assert.Single(findings, finding => finding.Code == "waiver-invalid");
        Assert.Contains("30-day maximum", invalid.Message, StringComparison.Ordinal);
        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
    }

    /// <summary>A gap waiver created forty days ago and expiring in fourteen days spans more than thirty days from its created date, so it reports waiver-invalid and holds nothing.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void GapWaiverSpanningOverThirtyDaysFromCreatedReportsInvalidAndHoldsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var waiver = TestModel.Record(
            "waiver",
            "waiver/ghost-route",
            Path.Combine(temp.Path, "ghost-route.yaml"),
            "{\"kind\": \"gap\", \"created\": \"" + ExpiryIn(-40) + "\", \"waives\": [\"mark-missing\"], \"paths\": [\"src/GhostReaction.cs\"], \"reason\": \"Infrastructure.\", \"closedBy\": [\"waiver/ghost-route\"], \"exitWhen\": \"The gap closes.\", \"expiresOn\": \"" + LiveExpiry() + "\"}");
        var model = ModelWithWaiver(temp.Path, waiver);

        var (findings, known) = Checker.Check(model);

        var invalid = Assert.Single(findings, finding => finding.Code == "waiver-invalid");
        Assert.Contains("30-day maximum", invalid.Message, StringComparison.Ordinal);
        Assert.Contains(findings, finding => finding.Code == "mark-missing");
        Assert.DoesNotContain(known, finding => finding.Code == "mark-missing");
    }

    /// <summary>A lasting waiver naming a placement code reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void LastingPlacementWaiverReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"folder-ungrouped\"]", LastingShape);

        var invalid = Assert.Single(Checker.Check(model).Findings, finding => finding.Code == "waiver-invalid");

        Assert.Contains("folder-ungrouped", invalid.Message, StringComparison.Ordinal);
        Assert.Contains("lasting", invalid.Message, StringComparison.Ordinal);
    }

    /// <summary>A lasting waiver naming a naming code reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void LastingNamingWaiverReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"rule-name-invalid\"]", LastingShape);

        var invalid = Assert.Single(Checker.Check(model).Findings, finding => finding.Code == "waiver-invalid");

        Assert.Contains("rule-name-invalid", invalid.Message, StringComparison.Ordinal);
        Assert.Contains("lasting", invalid.Message, StringComparison.Ordinal);
    }

    /// <summary>A lasting waiver naming the analyzer finding code reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void LastingAnalyzerWaiverReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"analyzer-lowering-unrecorded\"]", LastingShape);

        var invalid = Assert.Single(Checker.Check(model).Findings, finding => finding.Code == "waiver-invalid");

        Assert.Contains("analyzer-lowering-unrecorded", invalid.Message, StringComparison.Ordinal);
        Assert.Contains("lasting", invalid.Message, StringComparison.Ordinal);
    }

    /// <summary>A lasting waiver naming an exact analyzer rule reports waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void LastingAnalyzerRuleWaiverReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var (_, model) = ModelWithUnmarkedHandler(temp.Path, "[\"LS1001\"]", LastingShape);

        var invalid = Assert.Single(Checker.Check(model).Findings, finding => finding.Code == "waiver-invalid");

        Assert.Contains("LS1001", invalid.Message, StringComparison.Ordinal);
        Assert.Contains("lasting", invalid.Message, StringComparison.Ordinal);
    }

    /// <summary>A gap waiver naming an exact analyzer rule or an MSBuild layer-claim property reports no waiver-invalid.</summary>
    /// <proves>litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver</proves>
    [Fact]
    public void AnalyzerRuleAndPropertyWaiversReportNoInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            GapPathsWaiver(temp.Path, "waiver/lower-rule", "[\"LS1001\"]", "[\".editorconfig\"]"),
            GapPathsWaiver(temp.Path, "waiver/lower-bus-rule", "[\"LB1029\"]", "[\".editorconfig\"]"),
            GapPathsWaiver(temp.Path, "waiver/set-layer", "[\"LiteSpecLayer\"]", "[\"src/Library.csproj\"]"));

        Assert.DoesNotContain("waiver-invalid", TestModel.Codes(model));
    }
}
