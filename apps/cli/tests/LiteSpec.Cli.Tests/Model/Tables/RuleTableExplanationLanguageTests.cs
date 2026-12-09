using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Tables;

/// <summary>Proves an explained rule-table row carries every language its reading screen's entry point declares.</summary>
/// <proves>litespec/core/rulebooks#localize-explained-rule-table-rows</proves>
public sealed class RuleTableExplanationLanguageTests
{
    /// <summary>A row explained in both declared languages passes.</summary>
    /// <proves>litespec/core/rulebooks#localize-explained-rule-table-rows</proves>
    [Fact]
    public void BilingualExplanationsPass()
    {
        using var temp = TestCli.Temp("tables");
        var model = Model(
            temp.Path,
            Row("""{"en": "A full workday abroad pays 30 EUR per day.", "nl": "Een volledige werkdag in het buitenland geeft 30 EUR per dag."}"""),
            "rule-table/travel.per-diem-rates");

        Assert.Empty(Findings(model));
    }

    /// <summary>A row explained in one of two declared languages reports the missing language at tier G.</summary>
    /// <proves>litespec/core/rulebooks#localize-explained-rule-table-rows</proves>
    [Fact]
    public void MissingLanguageReportsFinding()
    {
        using var temp = TestCli.Temp("tables");
        var model = Model(
            temp.Path,
            Row("""{"en": "A full workday abroad pays 30 EUR per day."}"""),
            "rule-table/travel.per-diem-rates");

        var finding = Assert.Single(Findings(model));
        Assert.Equal("G", finding.Tier);
        Assert.Equal("rule-table/travel.per-diem-rates", finding.Subject);
        Assert.Contains("row 0 (key 'full-day-2026')", finding.Message);
        Assert.Contains("missing 'nl'", finding.Message);
    }

    /// <summary>A blank explanation counts as missing, so a reader never meets an empty sentence.</summary>
    /// <proves>litespec/core/rulebooks#localize-explained-rule-table-rows</proves>
    [Fact]
    public void BlankExplanationReportsMissingLanguage()
    {
        using var temp = TestCli.Temp("tables");
        var model = Model(
            temp.Path,
            Row("""{"en": "A full workday abroad pays 30 EUR per day.", "nl": "   "}"""),
            "rule-table/travel.per-diem-rates");

        var finding = Assert.Single(Findings(model));
        Assert.Contains("missing 'nl'", finding.Message);
    }

    /// <summary>A table no screen reads draws no language finding, whatever its rows explain.</summary>
    /// <proves>litespec/core/rulebooks#localize-explained-rule-table-rows</proves>
    [Fact]
    public void TableNoScreenReadsPasses()
    {
        using var temp = TestCli.Temp("tables");
        var model = Model(temp.Path, Row("""{"en": "A full workday abroad pays 30 EUR per day."}"""));

        Assert.Empty(Findings(model));
    }

    /// <summary>The findings of a model that carry the explanation-language code.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings carrying the code.</returns>
    static List<Finding> Findings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(found => found.Code == "rule-table-explanation-language-missing").ToList();

    /// <summary>A model holding the entry point, a screen reading the given tables, and one rule table.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="row">The row as JSON.</param>
    /// <param name="tableIds">The rule tables the screen reads.</param>
    /// <returns>The model under test.</returns>
    static ProjectModel Model(string root, string row, params string[] tableIds) =>
        TestModel.Model(
            TestModel.Config(root),
            EntryPoint(root),
            Screen(root, tableIds),
            Table(root, row));

    /// <summary>The browser entry point declaring English and Dutch.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The entry-point record.</returns>
    static Record EntryPoint(string root) => TestModel.Record(
        "entry-point",
        "entry-point/claimwick-app",
        Path.Combine(root, ".litespec", "behavior", "entry-points", "claimwick-app", "entry-point.yaml"),
        """{"kind": "browser", "summary": "Employees reach spending through the expenses app.", "languages": ["en", "nl"]}""");

    /// <summary>The new-expense screen of that entry point.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="tableIds">The rule tables the screen reads.</param>
    /// <returns>The screen record.</returns>
    static Record Screen(string root, string[] tableIds) => TestModel.Record(
        "screen",
        "screen/claimwick-app.new-expense",
        Path.Combine(root, ".litespec", "behavior", "entry-points", "claimwick-app", "screens", "claimwick-app.new-expense", "claimwick-app.new-expense.yaml"),
        """{"summary": "An employee files a new expense.", "ruleTable": ["""
            + string.Join(", ", tableIds.Select(id => "\"" + id + "\""))
            + "]}");

    /// <summary>One rule table of the travel rulebook holding the row under test.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="row">The row as JSON.</param>
    /// <returns>The rule-table record.</returns>
    static Record Table(string root, string row) => TestModel.Record(
        "rule-table",
        "rule-table/travel.per-diem-rates",
        Path.Combine(root, ".litespec", "behavior", "rulebooks", "travel", "rule-tables", "per-diem-rates", "per-diem-rates.yaml"),
        """{"summary": "The daily allowance for work travel.", "rows": [""" + row + "]}");

    /// <summary>One dated row with its explanations as JSON.</summary>
    /// <param name="explanations">The explanations object as JSON.</param>
    /// <returns>The row as JSON.</returns>
    static string Row(string explanations) =>
        """{"value": 30, "key": "full-day-2026", "effectiveFrom": "2026-01-01", "source": "decision/0003-travel-rates", "explanations": """
            + explanations + "}";
}
