using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Screens;

/// <summary>
///     The plain-label checks: a default-level screen showing a specialist wording reports
///     term-specialist-shown, and a used term without plain labels reports term-plain-label-missing.
/// </summary>
/// <proves>litespec/core/ui-detail-levels#use-plain-labels-on-default-level-screens</proves>
public sealed class UiDetailLevelWordingTests
{
    /// <summary>A default screen showing the specialist wording reports term-specialist-shown.</summary>
    /// <proves>litespec/core/ui-detail-levels#use-plain-labels-on-default-level-screens</proves>
    [Fact]
    public void SpecialistWordingAtDefaultLevelReportsTermSpecialistShown()
    {
        using var temp = TestCli.Temp("ui-detail-level-wording");
        var model = BaseModel(temp.Path, "The clerk files the Reimbursement Voucher.", withPlainLabels: true);

        var finding = Assert.Single(WithCode(model, "term-specialist-shown"));

        Assert.Contains("screen/app.loans", finding.Message, StringComparison.Ordinal);
        Assert.Contains("term/reimbursement-voucher", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A default screen showing only the plain label reports no term-specialist-shown.</summary>
    /// <proves>litespec/core/ui-detail-levels#use-plain-labels-on-default-level-screens</proves>
    [Fact]
    public void PlainLabelAtDefaultLevelReportsNothing()
    {
        using var temp = TestCli.Temp("ui-detail-level-wording");
        var model = BaseModel(temp.Path, "The clerk files the Travel claim.", withPlainLabels: true);

        Assert.Empty(WithCode(model, "term-specialist-shown"));
    }

    /// <summary>A used term without plain labels reports term-plain-label-missing once against the term.</summary>
    /// <proves>litespec/core/ui-detail-levels#use-plain-labels-on-default-level-screens</proves>
    [Fact]
    public void TermWithoutPlainLabelsAtDefaultLevelReportsTermPlainLabelMissing()
    {
        using var temp = TestCli.Temp("ui-detail-level-wording");
        var model = BaseModel(temp.Path, "The clerk files the Reimbursement Voucher.", withPlainLabels: false);
        model.Records.RemoveAll(record => record.Id == "screen/app.loans");
        model.Records.Add(Screen(
            "screen/app.loans", "/loans", "The clerk files the Reimbursement Voucher.", temp.Path, leadsTo: "screen/app.review"));
        model.Records.Add(Screen(
            "screen/app.review", "/review", "The clerk checks the Reimbursement Voucher.", temp.Path));

        var finding = Assert.Single(WithCode(model, "term-plain-label-missing"));

        Assert.Equal("term/reimbursement-voucher", finding.Subject);
    }

    /// <summary>A specialist wording on a screen above the default level reports no term-specialist-shown.</summary>
    /// <proves>litespec/core/ui-detail-levels#use-plain-labels-on-default-level-screens</proves>
    [Fact]
    public void SpecialistWordingAboveDefaultLevelReportsNothing()
    {
        using var temp = TestCli.Temp("ui-detail-level-wording");
        var model = BaseModel(temp.Path, "The loans are ready.", withPlainLabels: true);
        model.Records.RemoveAll(record => record.Id == "screen/app.loans");
        model.Records.Add(Screen(
            "screen/app.ledger", "/ledger", "Finance posts the Reimbursement Voucher.", temp.Path));

        Assert.Empty(WithCode(model, "term-specialist-shown"));
        Assert.Empty(WithCode(model, "term-plain-label-missing"));
    }

    static List<Finding> WithCode(ProjectModel model, string code) =>
        Checker.Check(model).Findings.Where(finding => finding.Code == code).ToList();

    static ProjectModel BaseModel(string root, string job, bool withPlainLabels)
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
            + "{\"name\":\"Daily work\",\"items\":[{\"label\":\"Loan list\",\"screen\":\"screen/app.loans\"}]},"
            + "{\"name\":\"Ledger\",\"detailLevel\":\"finance\",\"items\":[{\"label\":\"Ledger\",\"screen\":\"screen/app.ledger\"}]}]}",
            root));
        model.Records.Add(Screen("screen/app.loans", "/loans", job, root));
        model.Records.Add(Term(
            "term/reimbursement-voucher", "Reimbursement Voucher",
            withPlainLabels
                ? """{"meaning":"A claim for costs.","plainLabels":{"en":"Travel claim"}}"""
                : """{"meaning":"A claim for costs."}""",
            root));

        return model;
    }

    static Record Screen(string id, string route, string job, string root, string? leadsTo = null)
    {
        return Rec(
            "screen", id,
            "{\"route\":" + JsonSerializer.Serialize(route)
            + ",\"job\":" + JsonSerializer.Serialize(job)
            + ",\"archetype\":\"ListPage\",\"terms\":[\"term/reimbursement-voucher\"],"
            + "\"states\":[{\"name\":\"Ready\",\"shows\":\"The screen is ready.\"}]"
            + (leadsTo is null ? "}" : ",\"leadsTo\":[" + JsonSerializer.Serialize(leadsTo) + "]}"),
            root);
    }

    static Record Term(string id, string title, string fields, string root)
    {
        using var document = JsonDocument.Parse(fields);

        return new Record
        {
            Type = "term",
            Id = id,
            Title = title,
            File = Path.Combine(root, $"{id.Replace('/', '-')}.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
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
