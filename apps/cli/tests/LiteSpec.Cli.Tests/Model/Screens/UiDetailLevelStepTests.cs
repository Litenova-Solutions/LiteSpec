using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Screens;

/// <summary>
///     The required-steps check: a flow step reports step-default-screen-missing only when no screen
///     serving it stays reachable at its actor's own default level, scoped per audience.
/// </summary>
/// <proves>litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level</proves>
public sealed class UiDetailLevelStepTests
{
    /// <summary>A manager step served only above the default level reports step-default-screen-missing.</summary>
    /// <proves>litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level</proves>
    [Fact]
    public void ManagerStepServedOnlyAboveDefaultReportsStepDefaultScreenMissing()
    {
        using var temp = TestCli.Temp("ui-detail-level-steps");
        var model = BaseModel(temp.Path, managerStep: true, financeStep: false, leadsToLedger: false);

        var finding = Assert.Single(WithCode(model, "step-default-screen-missing"));

        Assert.Contains("step/lending.review-batch", finding.Message, StringComparison.Ordinal);
        Assert.Contains("actor/manager", finding.Message, StringComparison.Ordinal);
        Assert.Contains("entry-point/app", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A finance step served at its own finance default level reports no step-default-screen-missing.</summary>
    /// <proves>litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level</proves>
    [Fact]
    public void FinanceStepServedAtItsOwnDefaultLevelReportsNothing()
    {
        using var temp = TestCli.Temp("ui-detail-level-steps");
        var model = BaseModel(temp.Path, managerStep: false, financeStep: true, leadsToLedger: false);

        Assert.Empty(WithCode(model, "step-default-screen-missing"));
    }

    /// <summary>A manager step served through a led-to screen reports no step-default-screen-missing.</summary>
    /// <proves>litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level</proves>
    [Fact]
    public void ManagerStepReachedThroughLedToReportsNothing()
    {
        using var temp = TestCli.Temp("ui-detail-level-steps");
        var model = BaseModel(temp.Path, managerStep: true, financeStep: false, leadsToLedger: true);

        Assert.Empty(WithCode(model, "step-default-screen-missing"));
    }

    /// <summary>
    ///     A navigation item naming a route opens the screen holding that route, so a manager step on a
    ///     screen led to from a route-named default item reports no step-default-screen-missing.
    /// </summary>
    /// <proves>litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level</proves>
    [Fact]
    public void RouteNamedNavigationItemOpensItsScreen()
    {
        using var temp = TestCli.Temp("ui-detail-level-steps");
        var model = BaseModel(temp.Path, managerStep: true, financeStep: false, leadsToLedger: true, routeItems: true, loansRoute: "/loans");

        Assert.Empty(WithCode(model, "step-default-screen-missing"));
    }

    /// <summary>A route-named item at the finance level still keeps a manager step above the manager's default level.</summary>
    /// <proves>litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level</proves>
    [Fact]
    public void RouteNamedFinanceItemKeepsManagerStepAboveDefault()
    {
        using var temp = TestCli.Temp("ui-detail-level-steps");
        var model = BaseModel(temp.Path, managerStep: true, financeStep: false, leadsToLedger: false, routeItems: true, loansRoute: "/loans");

        Assert.Single(WithCode(model, "step-default-screen-missing"));
    }

    static List<Finding> WithCode(ProjectModel model, string code) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == code).ToList();

    static ProjectModel BaseModel(string root, bool managerStep, bool financeStep, bool leadsToLedger, bool routeItems = false, string loansRoute = "/")
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            {
              "owners": ["lending-team"],
              "frontends": [
                  { "name": "web", "path": "apps/web", "platform": "svelte" }
                ], "paths": {
              }
            }
            """);

        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec(
            "entry-point", "entry-point/app",
            "{\"kind\":\"browser\","
            + "\"detailLevels\":["
            + "{\"id\":\"everyday\",\"label\":\"Everyday\",\"audiences\":[\"actor/employee\"]},"
            + "{\"id\":\"finance\",\"label\":\"Finance\",\"audiences\":[\"actor/finance\"]}],"
            + "\"detailLevelStorage\":\"person\","
            + "\"navigation\":["
            + "{\"name\":\"Daily work\",\"items\":[{\"label\":\"Loan list\"," + (routeItems ? "\"route\":\"" + loansRoute + "\"" : "\"screen\":\"screen/app.loans\"") + "}]},"
            + "{\"name\":\"Ledger\",\"detailLevel\":\"finance\",\"items\":[{\"label\":\"Ledger\"," + (routeItems ? "\"route\":\"/ledger\"" : "\"screen\":\"screen/app.ledger\"") + "}]}]}",
            root));
        model.Records.Add(Rec(
            "screen", "screen/app.loans",
            "{\"route\":\"" + loansRoute + "\",\"job\":\"The employee watches each loan.\",\"archetype\":\"ListPage\","
            + "\"offers\":[\"use-case/lending.list-loans\"],"
            + "\"serves\":[\"step/lending.watch-loans\"],"
            + "\"states\":[{\"name\":\"Ready\",\"shows\":\"The loans are ready.\"}]"
            + (leadsToLedger ? ",\"leadsTo\":[\"screen/app.ledger\"]" : "") + "}",
            root));

        var ledgerServes = "\"step/lending.review-batch\"";
        var ledgerUseServes = "\"step/lending.review-batch\"";

        if (financeStep)
        {
            ledgerServes = "\"step/lending.settle-batch\"";
            ledgerUseServes = "\"step/lending.settle-batch\"";
        }

        model.Records.Add(Rec(
            "screen", "screen/app.ledger",
            "{\"route\":\"/ledger\",\"job\":\"Finance reviews the batch.\",\"archetype\":\"RecordPage\","
            + "\"offers\":[\"use-case/lending.review-ledger\"],"
            + "\"serves\":[" + ledgerServes + "],"
            + "\"states\":[{\"name\":\"Ready\",\"shows\":\"The batch is ready.\"}]}",
            root));
        model.Records.Add(Rec(
            "use-case", "use-case/lending.list-loans",
            "{\"kind\":\"query\",\"via\":[\"entry-point/app\"],\"serves\":[\"step/lending.watch-loans\"]}",
            root));
        model.Records.Add(Rec(
            "use-case", "use-case/lending.review-ledger",
            "{\"kind\":\"query\",\"via\":[\"entry-point/app\"],\"serves\":[" + ledgerUseServes + "]}",
            root));

        var steps = "{\"id\":\"step/lending.watch-loans\",\"title\":\"Watch Loans\","
            + "\"statement\":\"The employee watches each loan.\",\"actor\":\"actor/employee\"}";

        if (managerStep)
        {
            steps += ",{\"id\":\"step/lending.review-batch\",\"title\":\"Review Batch\","
                + "\"statement\":\"The manager reviews the batch.\",\"actor\":\"actor/manager\"}";
        }

        if (financeStep)
        {
            steps += ",{\"id\":\"step/lending.settle-batch\",\"title\":\"Settle Batch\","
                + "\"statement\":\"Finance settles the batch.\",\"actor\":\"actor/finance\"}";
        }

        model.Records.Add(Rec(
            "flow", "flow/lending",
            "{\"summary\":\"A loan is watched, reviewed and settled.\",\"actor\":\"actor/employee\","
            + "\"startedWhen\":\"The loan is out.\",\"finishedWhen\":\"The batch is settled.\","
            + "\"steps\":[" + steps + "]}",
            root));

        return model;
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
