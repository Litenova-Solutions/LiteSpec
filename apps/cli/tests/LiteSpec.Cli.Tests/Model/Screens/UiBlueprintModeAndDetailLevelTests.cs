using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Screens;

/// <summary>
///     The decision branch budget and browser navigation detail levels, each proved on a
///     small model that holds one passing, one failing and one boundary case.
/// </summary>
/// <proves>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</proves>
/// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
public sealed class UiBlueprintModeAndDetailLevelTests
{
    /// <summary>A WorkPage with two modes of three commands each reports no command-limit finding.</summary>
    /// <proves>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</proves>
    [Fact]
    public void TwoModesOfThreeCommandsReportNothing()
    {
        using var temp = TestCli.Temp("ui-blueprint-modes");
        var model = BaseModel(temp.Path);
        var approve = AddCommands(model, temp.Path, "approve", 3);
        var refuse = AddCommands(model, temp.Path, "refuse", 3);
        model.Records.Add(Screen(
            "screen/app.expense-decision", "WorkPage", [.. approve, .. refuse],
            GroupsJson(Mode("Approve", approve), Mode("Refuse", refuse))));

        Assert.Empty(WithCode(model, "screen-command-limit"));
    }

    /// <summary>A WorkPage mode with five commands reports screen-command-limit.</summary>
    /// <proves>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</proves>
    [Fact]
    public void ModeWithFiveCommandsReportsScreenCommandLimit()
    {
        using var temp = TestCli.Temp("ui-blueprint-modes");
        var model = BaseModel(temp.Path);
        var commands = AddCommands(model, temp.Path, "decide", 5);
        model.Records.Add(Screen(
            "screen/app.expense-decision", "WorkPage", commands, GroupsJson(Mode("Decide", commands))));

        var finding = Assert.Single(WithCode(model, "screen-command-limit"));

        Assert.Contains("5 commands", finding.Message, StringComparison.Ordinal);
        Assert.Contains("4 commands", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A WorkPage mode holding exactly four commands reports no command-limit finding.</summary>
    /// <proves>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</proves>
    [Fact]
    public void ModeAtTheCommandLimitReportsNothing()
    {
        using var temp = TestCli.Temp("ui-blueprint-modes");
        var model = BaseModel(temp.Path);
        var commands = AddCommands(model, temp.Path, "decide", 4);
        model.Records.Add(Screen(
            "screen/app.expense-decision", "WorkPage", commands, GroupsJson(Mode("Decide", commands))));

        Assert.Empty(WithCode(model, "screen-command-limit"));
    }

    /// <summary>A screen whose project sets a two-command limit reports a three-command screen.</summary>
    /// <proves>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</proves>
    [Fact]
    public void ConfiguredOfferLimitReplacesTheDefault()
    {
        using var temp = TestCli.Temp("ui-blueprint-modes");
        var model = BaseModel(temp.Path, 2);
        var commands = AddCommands(model, temp.Path, "decide", 3);
        model.Records.Add(Screen("screen/app.expense-decision", "ListPage", commands));

        var finding = Assert.Single(WithCode(model, "screen-command-limit"));

        Assert.Contains("3 commands", finding.Message, StringComparison.Ordinal);
        Assert.Contains("2 commands", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A ListPage screen filling a modes slot reports screen-slot-unknown.</summary>
    /// <proves>litespec/core/ui-page-types#fill-only-regions-the-page-type-defines</proves>
    [Fact]
    public void ModesSlotOnListPageReportsSlotUnknown()
    {
        using var temp = TestCli.Temp("ui-blueprint-modes");
        var model = BaseModel(temp.Path);
        var commands = AddCommands(model, temp.Path, "decide", 2);
        model.Records.Add(Screen(
            "screen/app.expense-decision", "ListPage", commands, GroupsJson(Mode("Decide", commands))));

        var finding = Assert.Single(WithCode(model, "screen-slot-unknown"));

        Assert.Contains("modes", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A RecordPage may name the commands each record state allows in modes.</summary>
    /// <proves>litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands</proves>
    [Fact]
    public void RecordPageScreenWithModesIsAccepted()
    {
        using var temp = TestCli.Temp("ui-blueprint-modes");
        var model = BaseModel(temp.Path);
        var commands = AddCommands(model, temp.Path, "decide", 2);
        model.Records.Add(Screen(
            "screen/app.expense-record", "RecordPage", commands, GroupsJson(Mode("Submitted", commands))));

        Assert.Empty(WithInvalidContaining(model, "declares modes"));
    }

    /// <summary>A WorkPage mode naming a use case the screen does not offer reports screen-slot-unresolved.</summary>
    /// <proves>litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source</proves>
    [Fact]
    public void ModeNamingAnUnofferedUseCaseReportsSlotUnresolved()
    {
        using var temp = TestCli.Temp("ui-blueprint-modes");
        var model = BaseModel(temp.Path);
        var offered = AddCommands(model, temp.Path, "offered", 1);
        var unoffered = AddCommands(model, temp.Path, "unoffered", 1);
        model.Records.Add(Screen(
            "screen/app.expense-decision", "WorkPage", offered, GroupsJson(Mode("Decide", unoffered))));

        var finding = Assert.Single(WithCode(model, "screen-slot-unresolved"));

        Assert.Contains("does not offer", finding.Message, StringComparison.Ordinal);
        Assert.Contains("use-case/lending.unoffered-1", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Three default groups beside one finance group report no navigation finding.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void ThreeDefaultGroupsAndOneFinanceGroupReportNothing()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            Group("Daily work", null, "Loan list"),
            Group("Periodic work", null, "Loan review"),
            Group("Settings", null, "Loan settings"),
            Group("Finance audit", "finance", "Loan audit")));

        Assert.Empty(WithInvalidContaining(model, "navigation"));
    }

    /// <summary>Four default navigation groups report record-invalid.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void FourDefaultGroupsReportRecordInvalid()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            Group("Daily work", null, "Loan list"),
            Group("Periodic work", null, "Loan review"),
            Group("Settings", null, "Loan settings"),
            Group("Reports", null, "Loan report")));

        var finding = Assert.Single(WithInvalidContaining(model, "navigation"));

        Assert.Contains("4 groups at the default level", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A second group above the default level reports record-invalid.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void TwoGroupsAboveTheDefaultLevelReportRecordInvalid()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            Group("Daily work", null, "Loan list"),
            Group("Finance audit", "finance", "Loan audit"),
            Group("Nightly close", "finance", "Loan close")));

        var finding = Assert.Single(WithInvalidContaining(model, "navigation"));

        Assert.Contains("2 groups above the default level", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Ten default navigation items beside finance items report no navigation finding.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void TenDefaultItemsReportNothing()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            Group("Daily work", null, Items(4)),
            Group("Periodic work", null, Items(4)),
            Group("Settings", null, Items(2)),
            Group("Finance audit", "finance", "Loan audit")));

        Assert.Empty(WithInvalidContaining(model, "navigation"));
    }

    /// <summary>Eleven default navigation items report record-invalid.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void ElevenDefaultItemsReportRecordInvalid()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            Group("Daily work", null, Items(4)),
            Group("Periodic work", null, Items(4)),
            Group("Settings", null, Items(3)),
            Group("Finance audit", "finance", "Loan audit")));

        var finding = Assert.Single(WithInvalidContaining(model, "navigation"));

        Assert.Contains("11 default items", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A group naming a level the entry point does not declare reports detail-level-unknown.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void UnknownGroupLevelReportsDetailLevelUnknown()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            Group("Daily work", null, "Loan list"),
            Group("Nightly close", "nightly", "Loan close")));

        var finding = Assert.Single(WithCode(model, "detail-level-unknown"));

        Assert.Contains("nightly", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Nightly close", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An item naming a level the entry point does not declare reports detail-level-unknown.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void UnknownItemLevelReportsDetailLevelUnknown()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            GroupWithItems("Daily work", null, [Item("Loan list"), LeveledItem("Nightly close", "screen/app.loans", "nightly")])));

        var finding = Assert.Single(WithCode(model, "detail-level-unknown"));

        Assert.Contains("nightly", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Nightly close", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A screen state naming a level the entry point does not declare reports detail-level-unknown.</summary>
    /// <proves>litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point</proves>
    [Fact]
    public void UnknownStateLevelReportsDetailLevelUnknown()
    {
        using var temp = TestCli.Temp("ui-blueprint-navigation");
        var model = BaseModel(temp.Path);
        SetLeveledNavigation(model, temp.Path, GroupsJson(
            Group("Daily work", null, "Loan list")));
        model.Records.Add(Rec(
            "screen", "screen/app.loans",
            """{"route":"/loans","job":"The reader handles one loan.","pageType":"ListPage","states":[{"name":"Ready","shows":"The loan is ready."},{"name":"Nightly","shows":"The nightly figures.","detailLevel":"nightly"}]}""",
            temp.Path));

        var finding = Assert.Single(WithCode(model, "detail-level-unknown"));

        Assert.Contains("nightly", finding.Message, StringComparison.Ordinal);
        Assert.Contains("screen/app.loans", finding.Message, StringComparison.Ordinal);
    }

    static List<Finding> WithCode(ProjectModel model, string code) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == code).ToList();

    static List<Finding> WithInvalidContaining(ProjectModel model, string text) =>
        WithCode(model, "record-invalid")
            .Where(finding => finding.Message.Contains(text, StringComparison.OrdinalIgnoreCase))
            .ToList();

    static List<string> AddCommands(ProjectModel model, string root, string prefix, int count)
    {
        var ids = new List<string>();

        for (var index = 1; index <= count; index++)
        {
            var id = $"use-case/lending.{prefix}-{index}";
            ids.Add(id);
            model.Records.Add(Rec("use-case", id, """{"kind":"command","via":["entry-point/app"]}""", root));
        }

        return ids;
    }

    static string Mode(string name, IReadOnlyList<string> offers) =>
        "{\"name\":" + JsonSerializer.Serialize(name)
        + ",\"label\":" + JsonSerializer.Serialize(name)
        + ",\"offers\":" + JsonSerializer.Serialize(offers) + "}";

    static string Group(string name, string? level, params string[] labels) =>
        GroupWithItems(name, level, labels.Select(Item).ToArray());

    static string GroupWithItems(string name, string? level, string[] items) =>
        "{\"name\":" + JsonSerializer.Serialize(name)
        + (level is null ? "" : ",\"detailLevel\":" + JsonSerializer.Serialize(level))
        + ",\"items\":" + GroupsJson(items) + "}";

    static string Item(string label) =>
        "{\"label\":" + JsonSerializer.Serialize(label)
        + ",\"screen\":\"screen/app.loans\"}";

    static string LeveledItem(string label, string screen, string level) =>
        "{\"label\":" + JsonSerializer.Serialize(label)
        + ",\"screen\":" + JsonSerializer.Serialize(screen)
        + ",\"detailLevel\":" + JsonSerializer.Serialize(level) + "}";

    static string[] Items(int count) =>
        [.. Enumerable.Range(1, count).Select(index => $"Loan {index}")];

    static string GroupsJson(params string[] entries) => "[" + string.Join(",", entries) + "]";

    static void SetNavigation(ProjectModel model, string root, string navigation)
    {
        model.Records.RemoveAll(record => record.Id == "entry-point/app");
        model.Records.Add(Rec(
            "entry-point", "entry-point/app", "{\"kind\":\"browser\",\"navigation\":" + navigation + "}", root));
    }

    static void SetLeveledNavigation(ProjectModel model, string root, string navigation)
    {
        model.Records.RemoveAll(record => record.Id == "entry-point/app");
        model.Records.Add(Rec(
            "entry-point", "entry-point/app",
            "{\"kind\":\"browser\","
            + "\"detailLevels\":["
            + "{\"id\":\"everyday\",\"label\":\"Everyday\",\"audiences\":[\"actor/employee\"]},"
            + "{\"id\":\"finance\",\"label\":\"Finance\",\"audiences\":[\"actor/finance\"]}],"
            + "\"detailLevelStorage\":\"person\","
            + "\"navigation\":" + navigation + "}",
            root));
    }

    static ProjectModel BaseModel(string root, int? offerLimit = null)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        var limits = offerLimit is null
            ? ""
            : $",\"ui\":{{\"limits\":{{\"offers\":{offerLimit.Value}}}}}";
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "{\"owners\":[\"lending-team\"],\"frontends\":[{\"name\":\"web\",\"path\":\"apps/web\",\"platform\":\"svelte\"}],\"paths\":{}"
            + limits + "}");

        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        var navigation = GroupsJson(Group("Work", null, "Loan list"));
        model.Records.Add(Rec(
            "entry-point", "entry-point/app", "{\"kind\":\"browser\",\"navigation\":" + navigation + "}", root));

        return model;
    }

    static Record Screen(string id, string pageType, IReadOnlyList<string> offers, string? modes = null)
    {
        var slots = pageType switch
        {
            "WorkPage" => "{\"decision\":" + (modes ?? "[]") + "}",
            "RecordPage" => "{\"modes\":" + (modes ?? "[]") + "}",
            _ => modes is null ? "{}" : "{\"modes\":" + modes + "}",
        };
        var fields = "{\"entryPoint\":\"entry-point/app\",\"route\":\"/loans\",\"offers\":"
            + JsonSerializer.Serialize(offers)
            + ",\"job\":\"The reader handles one loan.\",\"pageType\":" + JsonSerializer.Serialize(pageType)
            + ",\"states\":[{\"name\":\"Ready\",\"shows\":\"The loan is ready.\"}]"
            + ",\"slots\":" + slots + "}";

        return Rec("screen", id, fields, "");
    }

    static Record Rec(string type, string id, string fields, string root)
    {
        using var document = JsonDocument.Parse(fields);

        return new Record
        {
            Type = type,
            Id = id,
            Title = id,
            File = Path.Combine(root, $"{type}.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}
