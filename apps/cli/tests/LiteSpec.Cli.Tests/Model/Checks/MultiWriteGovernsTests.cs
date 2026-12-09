using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>
///     Proves the rule reach of a command that writes two aggregates: the rule its consistency boundBy names reaches both,
///     and any other rule it links reaches only the aggregate whose folder holds the command.
/// </summary>
public sealed class MultiWriteGovernsTests
{
    const string LendCopy = "use-case/lending.lend-copy";
    const string DueDate = "rule/loan.due-date-from-period";
    const string OneLoan = "rule/loan.one-open-loan-per-copy";

    /// <summary>An input rule governing the command and its own aggregate, and a bound rule governing both written aggregates, pass.</summary>
    /// <proves>litespec/core/domain-model#state-what-each-rule-governs</proves>
    [Fact]
    public void InputRuleReachesOnlyTheCommandsOwnAggregate()
    {
        var model = ModelWith(
            dueDateGoverns: [LendCopy, "aggregate/lending.loan"],
            oneLoanGoverns: [LendCopy, "aggregate/lending.loan", "aggregate/lending.copy"]);

        Assert.Empty(GovernsFindings(model));
    }

    /// <summary>An input rule that names no aggregate reports drift, because it still reaches the aggregate whose folder holds the command.</summary>
    /// <proves>litespec/core/domain-model#state-what-each-rule-governs</proves>
    [Fact]
    public void InputRuleNamingNoAggregateReportsDrift()
    {
        var model = ModelWith(
            dueDateGoverns: [LendCopy],
            oneLoanGoverns: [LendCopy, "aggregate/lending.loan", "aggregate/lending.copy"]);

        var finding = Assert.Single(GovernsFindings(model));
        Assert.Contains(DueDate, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A bound rule that governs only one of the two written aggregates reports drift.</summary>
    /// <proves>litespec/core/domain-model#state-what-each-rule-governs</proves>
    [Fact]
    public void BoundRuleGoverningOneWrittenAggregateReportsDrift()
    {
        var model = ModelWith(
            dueDateGoverns: [LendCopy, "aggregate/lending.loan"],
            oneLoanGoverns: [LendCopy, "aggregate/lending.loan"]);

        var finding = Assert.Single(GovernsFindings(model));
        Assert.Contains(OneLoan, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A rule under the loan aggregate that a module-level command writing the loan and the copy links reaches only the loan.</summary>
    /// <proves>litespec/core/domain-model#state-what-each-rule-governs</proves>
    [Fact]
    public void ModuleLevelCommandInputRuleReachesOnlyTheRulesOwnAggregate()
    {
        var model = ModuleLevelModelWith(
            dueDateGoverns: [LendCopy, "aggregate/lending.loan"],
            oneLoanGoverns: [LendCopy, "aggregate/lending.loan", "aggregate/lending.copy"],
            dueDateAtModuleLevel: false);

        Assert.Empty(GovernsFindings(model));
    }

    /// <summary>A bound rule that governs only one of the two aggregates a module-level command writes still reaches both.</summary>
    /// <proves>litespec/core/domain-model#state-what-each-rule-governs</proves>
    [Fact]
    public void ModuleLevelCommandBoundRuleGoverningOneWrittenAggregateReportsDrift()
    {
        var model = ModuleLevelModelWith(
            dueDateGoverns: [LendCopy, "aggregate/lending.loan"],
            oneLoanGoverns: [LendCopy, "aggregate/lending.loan"],
            dueDateAtModuleLevel: false);

        var finding = Assert.Single(GovernsFindings(model));
        Assert.Contains(OneLoan, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A rule at module level that a module-level command writing two aggregates links still reaches both.</summary>
    /// <proves>litespec/core/domain-model#state-what-each-rule-governs</proves>
    [Fact]
    public void ModuleLevelCommandModuleLevelRuleReachesEveryWrittenAggregate()
    {
        var model = ModuleLevelModelWith(
            dueDateGoverns: [LendCopy, "aggregate/lending.loan"],
            oneLoanGoverns: [LendCopy, "aggregate/lending.loan", "aggregate/lending.copy"],
            dueDateAtModuleLevel: true);

        var finding = Assert.Single(GovernsFindings(model));
        Assert.Contains(DueDate, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>The lend-copy command under the loan aggregate, writing the loan and the copy, with one input rule and one bound rule.</summary>
    /// <param name="dueDateGoverns">What the input rule states it governs.</param>
    /// <param name="oneLoanGoverns">What the bound rule states it governs.</param>
    /// <returns>The hand-built project model.</returns>
    static ProjectModel ModelWith(string[] dueDateGoverns, string[] oneLoanGoverns)
    {
        var temp = TestCli.Temp("checks");
        var lending = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates");

        return TestModel.Model(
            TestModel.Config(temp.Path),
            Placed(TestModel.Record(
                "aggregate",
                "aggregate/lending.loan",
                Path.Combine(lending, "loans", "aggregate.yaml"),
                """{"title": "Loan", "summary": "One copy lent to one member."}"""), "loans"),
            Placed(TestModel.Record(
                "aggregate",
                "aggregate/lending.copy",
                Path.Combine(lending, "copies", "aggregate.yaml"),
                """{"title": "Copy", "summary": "One physical copy of a title."}"""), "copies"),
            Placed(TestModel.Record(
                "use-case",
                LendCopy,
                Path.Combine(lending, "loans", "use-cases", "lend-copy", "lend-copy.yaml"),
                $$$"""{"kind": "command", "summary": "Lends a copy.", "writes": ["aggregate/lending.loan", "aggregate/lending.copy"], "inputs": [{"name": "copy", "rules": ["{{{DueDate}}}"]}], "consistency": {"mode": "atomic", "boundBy": ["{{{OneLoan}}}"]}}"""), "loans/use-cases/lend-copy"),
            Rule(lending, DueDate, "due-date-from-period", "The due date is the lend day plus the loan period.", dueDateGoverns),
            Rule(lending, OneLoan, "one-open-loan-per-copy", "A copy has at most one open loan.", oneLoanGoverns));
    }

    /// <summary>The record placed in the lending module folder the production reader states for it.</summary>
    /// <param name="record">The record as the file reader yields it.</param>
    /// <param name="folder">The folder under the lending aggregates folder.</param>
    /// <returns>The record with its folder and module.</returns>
    static LiteSpec.Cli.Model.Records.Record Placed(LiteSpec.Cli.Model.Records.Record record, string folder) =>
        new()
        {
            Type = record.Type,
            Id = record.Id,
            Title = record.Title,
            File = record.File,
            Line = record.Line,
            PageId = record.PageId,
            Raw = record.Raw,
            Folder = ".litespec/behavior/modules/lending/aggregates/" + folder,
            Module = "lending",
        };

    /// <summary>One invariant rule under the loan aggregate.</summary>
    /// <param name="lending">The lending module's aggregates folder.</param>
    /// <param name="id">The rule id.</param>
    /// <param name="name">The rule folder name.</param>
    /// <param name="statement">The rule statement.</param>
    /// <param name="governs">What the rule states it governs.</param>
    /// <returns>The rule record.</returns>
    static LiteSpec.Cli.Model.Records.Record Rule(string lending, string id, string name, string statement, string[] governs) =>
        TestModel.Record(
            "rule",
            id,
            Path.Combine(lending, "loans", "rules", name, name + ".yaml"),
            $$"""{"kind": "invariant", "statement": "{{statement}}", "governs": [{{string.Join(", ", governs.Select(entry => $"\"{entry}\""))}}]}""");

    /// <summary>The lend-copy command at module level, writing the loan and the copy, with one input rule and one bound rule.</summary>
    /// <param name="dueDateGoverns">What the input rule states it governs.</param>
    /// <param name="oneLoanGoverns">What the bound rule states it governs.</param>
    /// <param name="dueDateAtModuleLevel">Whether the input rule sits at module level instead of under the loan aggregate.</param>
    /// <returns>The hand-built project model.</returns>
    static ProjectModel ModuleLevelModelWith(string[] dueDateGoverns, string[] oneLoanGoverns, bool dueDateAtModuleLevel)
    {
        var temp = TestCli.Temp("checks");
        var module = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending");
        var lending = Path.Combine(module, "aggregates");

        return TestModel.Model(
            TestModel.Config(temp.Path),
            Placed(TestModel.Record(
                "aggregate",
                "aggregate/lending.loan",
                Path.Combine(lending, "loans", "aggregate.yaml"),
                """{"title": "Loan", "summary": "One copy lent to one member."}"""), "loans"),
            Placed(TestModel.Record(
                "aggregate",
                "aggregate/lending.copy",
                Path.Combine(lending, "copies", "aggregate.yaml"),
                """{"title": "Copy", "summary": "One physical copy of a title."}"""), "copies"),
            PlacedAt(TestModel.Record(
                "use-case",
                LendCopy,
                Path.Combine(module, "use-cases", "lend-copy", "lend-copy.yaml"),
                $$$"""{"kind": "command", "summary": "Lends a copy.", "writes": ["aggregate/lending.loan", "aggregate/lending.copy"], "inputs": [{"name": "copy", "rules": ["{{{DueDate}}}"]}], "consistency": {"mode": "atomic", "boundBy": ["{{{OneLoan}}}"]}}"""), ".litespec/behavior/modules/lending/use-cases/lend-copy"),
            PlacedAt(
                dueDateAtModuleLevel
                    ? ModuleRule(module, DueDate, "due-date-from-period", "The due date is the lend day plus the loan period.", dueDateGoverns)
                    : Rule(lending, DueDate, "due-date-from-period", "The due date is the lend day plus the loan period.", dueDateGoverns),
                dueDateAtModuleLevel
                    ? ".litespec/behavior/modules/lending/rules/due-date-from-period"
                    : ".litespec/behavior/modules/lending/aggregates/loans/rules/due-date-from-period"),
            PlacedAt(
                Rule(lending, OneLoan, "one-open-loan-per-copy", "A copy has at most one open loan.", oneLoanGoverns),
                ".litespec/behavior/modules/lending/aggregates/loans/rules/one-open-loan-per-copy"));
    }

    /// <summary>The record placed in the named folder of the lending module.</summary>
    /// <param name="record">The record as the file reader yields it.</param>
    /// <param name="folder">The folder under the lending module.</param>
    /// <returns>The record with its folder and module.</returns>
    static LiteSpec.Cli.Model.Records.Record PlacedAt(LiteSpec.Cli.Model.Records.Record record, string folder) =>
        new()
        {
            Type = record.Type,
            Id = record.Id,
            Title = record.Title,
            File = record.File,
            Line = record.Line,
            PageId = record.PageId,
            Raw = record.Raw,
            Folder = folder,
            Module = "lending",
        };

    /// <summary>One invariant rule at module level.</summary>
    /// <param name="module">The lending module folder.</param>
    /// <param name="id">The rule id.</param>
    /// <param name="name">The rule folder name.</param>
    /// <param name="statement">The rule statement.</param>
    /// <param name="governs">What the rule states it governs.</param>
    /// <returns>The rule record.</returns>
    static LiteSpec.Cli.Model.Records.Record ModuleRule(string module, string id, string name, string statement, string[] governs) =>
        TestModel.Record(
            "rule",
            id,
            Path.Combine(module, "rules", name, name + ".yaml"),
            $$"""{"kind": "invariant", "statement": "{{statement}}", "governs": [{{string.Join(", ", governs.Select(entry => $"\"{entry}\""))}}]}""");

    /// <summary>The rule-governs findings of a model.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings whose code is rule-governs-drift.</returns>
    static List<Finding> GovernsFindings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(found => found.Code == "rule-governs-drift").ToList();
}
