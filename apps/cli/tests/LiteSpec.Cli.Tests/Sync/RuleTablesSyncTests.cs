using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one static data table per rule-table record, holding its dated rows as literals.</summary>
public sealed class RuleTablesSyncTests
{
    /// <summary>One rule table renders its row record and one static table holding the unit and every dated row as written.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RuleTableRendersItsDatedRowsAsLiterals()
    {
        var text = RuleTablesRenderer.RenderDotnet(
            new RuleTablesRenderer.RuleTable(
                "rule-table/lending.loan-period",
                "loan-period",
                "How long a loan runs before it falls overdue.",
                Unit: "days",
                Visibility: "internal",
                Rows:
                [
                    new RuleTablesRenderer.RuleTableRow("standard", null, null, "number", "14", new DateOnly(2026, 1, 1), null, "requirement/borrowing.loan-period"),
                    new RuleTablesRenderer.RuleTableRow("extended", "renewal", null, "number", "28", new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), "requirement/borrowing.loan-period"),
                ]),
            "Library.Lending.Domain.Rulebooks");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("namespace Library.Lending.Domain.Rulebooks;", text);
        Assert.Contains("/// <implements>rule-table/lending.loan-period</implements>", text);
        Assert.Contains("/// <implements>rule-table/lending.loan-period#row</implements>", text);
        Assert.Contains("internal sealed partial record LoanPeriodTableRow(", text);
        Assert.Contains("    decimal Value,", text);
        Assert.Contains("internal static partial class LoanPeriodTable", text);
        Assert.Contains("public const string Unit = \"days\";", text);
        Assert.Contains("new(\"standard\", null, new DateOnly(2026, 1, 1), null, 14m, \"requirement/borrowing.loan-period\", null),", text);
        Assert.Contains("new(\"extended\", \"renewal\", new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), 28m, \"requirement/borrowing.loan-period\", null),", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>A table whose values are all boolean renders bool row values, and renders identically on a second render.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void BooleanRuleTableRendersBoolValuesDeterministically()
    {
        var table = new RuleTablesRenderer.RuleTable(
            "rule-table/lending.renewal-allowed",
            "renewal-allowed",
            "Whether a loan may be renewed.",
            Unit: null,
            Visibility: "internal",
            Rows:
            [
                new RuleTablesRenderer.RuleTableRow(null, null, null, "boolean", "true", new DateOnly(2026, 1, 1), null, "requirement/borrowing.loan-period"),
            ]);

        var first = RuleTablesRenderer.RenderDotnet(table, "Library.Lending.Domain.Rulebooks");
        var second = RuleTablesRenderer.RenderDotnet(table, "Library.Lending.Domain.Rulebooks");

        Assert.Equal(first, second);
        Assert.Contains("    bool Value,", first);
        Assert.Contains("new(null, null, new DateOnly(2026, 1, 1), null, true,", first);
        Assert.DoesNotContain("Unit", first);
    }

    /// <summary>The sync plan collects one table file per rule-table record under the module Domain Rulebooks folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneTablePerRuleTableRecord()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: rule-tables
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "rule-table",
            "rule-table/lending.loan-period",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "rule-tables", "loan-period", "loan-period.yaml"),
            """{"title": "Loan period", "summary": "How long a loan runs before it falls overdue.", "unit": "days", "rows": [{"key": "standard", "value": 14, "effectiveFrom": "2026-01-01", "source": "requirement/borrowing.loan-period"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Domain", "Rulebooks", "LoanPeriodTable.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Domain.Rulebooks;", file.Content);
        Assert.Contains("internal static partial class LoanPeriodTable", file.Content);
        Assert.Contains("14m", file.Content);
        Assert.Contains("/// <implements>rule-table/lending.loan-period</implements>", file.Content);
    }
}
