using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves rule-sibling-uncited exempts a command that only steps of a tenant-erasure process run, and excludes it from the sibling counts.</summary>
public sealed class RuleSiblingTeardownTests
{
    /// <summary>Tenant Erasure Step Command Without Citation Passes.</summary>
    /// <proves>litespec/core/use-cases#cite-the-invariants-most-writers-cite</proves>
    [Fact]
    public void TenantErasureStepCommandWithoutCitationPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), """{}"""),
            TestModel.Record("rule", "rule/expense.reimbursed-once", Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "rules", "reimbursed-once", "reimbursed-once.yaml"), """{"kind": "invariant", "statement": "An expense is reimbursed at most once.", "governs": ["aggregate/spending.expense"]}"""),
            TestModel.Record("use-case", "use-case/spending.approve-expense", Path.Combine(temp.Path, "approve-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending approves the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending reimburses the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.erase-expense", Path.Combine(temp.Path, "erase-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending erases the expense."}]}"""),
            TestModel.Record("process", "process/spending.purge-tenant", Path.Combine(temp.Path, "purge-tenant.yaml"), """{"participants": ["module/spending"], "steps": [{"id": "erase-expense", "runs": "use-case/spending.erase-expense"}], "erases": "tenant"}"""));

        Assert.DoesNotContain("rule-sibling-uncited", TestModel.Codes(model));
    }

    /// <summary>Ordinary Command In A Plain Process Step Without Citation Still Reports.</summary>
    /// <proves>litespec/core/use-cases#cite-the-invariants-most-writers-cite</proves>
    [Fact]
    public void OrdinaryCommandInPlainProcessStepWithoutCitationStillReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), """{}"""),
            TestModel.Record("rule", "rule/expense.reimbursed-once", Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "rules", "reimbursed-once", "reimbursed-once.yaml"), """{"kind": "invariant", "statement": "An expense is reimbursed at most once.", "governs": ["aggregate/spending.expense"]}"""),
            TestModel.Record("use-case", "use-case/spending.approve-expense", Path.Combine(temp.Path, "approve-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending approves the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending reimburses the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.refuse-expense", Path.Combine(temp.Path, "refuse-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending refuses the expense."}]}"""),
            TestModel.Record("process", "process/spending.archive-expenses", Path.Combine(temp.Path, "archive-expenses.yaml"), """{"participants": ["module/spending"], "steps": [{"id": "refuse-expense", "runs": "use-case/spending.refuse-expense"}]}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "rule-sibling-uncited");
        Assert.Equal("Command 'use-case/spending.refuse-expense' writes 'aggregate/spending.expense' without citing invariant 'rule/expense.reimbursed-once', which 2 of 3 commands writing 'aggregate/spending.expense' cite.", finding.Message);
        Assert.Equal("use-case/spending.refuse-expense", finding.Subject);
    }

    /// <summary>Tenant Erasure Step Command Excluded From Sibling Counts.</summary>
    /// <proves>litespec/core/use-cases#cite-the-invariants-most-writers-cite</proves>
    [Fact]
    public void TenantErasureStepCommandExcludedFromSiblingCounts()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), """{}"""),
            TestModel.Record("rule", "rule/expense.reimbursed-once", Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "rules", "reimbursed-once", "reimbursed-once.yaml"), """{"kind": "invariant", "statement": "An expense is reimbursed at most once.", "governs": ["aggregate/spending.expense"]}"""),
            TestModel.Record("use-case", "use-case/spending.approve-expense", Path.Combine(temp.Path, "approve-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending approves the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending reimburses the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.refuse-expense", Path.Combine(temp.Path, "refuse-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending refuses the expense."}]}"""),
            TestModel.Record("use-case", "use-case/spending.erase-expense", Path.Combine(temp.Path, "erase-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending erases the expense."}]}"""),
            TestModel.Record("process", "process/spending.purge-tenant", Path.Combine(temp.Path, "purge-tenant.yaml"), """{"participants": ["module/spending"], "steps": [{"id": "erase-expense", "runs": "use-case/spending.erase-expense"}], "erases": "tenant"}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "rule-sibling-uncited");
        Assert.Equal("Command 'use-case/spending.refuse-expense' writes 'aggregate/spending.expense' without citing invariant 'rule/expense.reimbursed-once', which 2 of 3 commands writing 'aggregate/spending.expense' cite.", finding.Message);
        Assert.Equal("use-case/spending.refuse-expense", finding.Subject);
    }

    /// <summary>Command Run By Tenant Erasure And Plain Process Steps Still Reports.</summary>
    /// <proves>litespec/core/use-cases#cite-the-invariants-most-writers-cite</proves>
    [Fact]
    public void CommandRunByTenantErasureAndPlainProcessStepsStillReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), """{}"""),
            TestModel.Record("rule", "rule/expense.reimbursed-once", Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "rules", "reimbursed-once", "reimbursed-once.yaml"), """{"kind": "invariant", "statement": "An expense is reimbursed at most once.", "governs": ["aggregate/spending.expense"]}"""),
            TestModel.Record("use-case", "use-case/spending.approve-expense", Path.Combine(temp.Path, "approve-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending approves the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending reimburses the expense.", "cites": ["rule/expense.reimbursed-once"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.recycle-expense", Path.Combine(temp.Path, "recycle-expense.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"], "steps": [{"statement": "Spending recycles the expense."}]}"""),
            TestModel.Record("process", "process/spending.purge-tenant", Path.Combine(temp.Path, "purge-tenant.yaml"), """{"participants": ["module/spending"], "steps": [{"id": "recycle-expense", "runs": "use-case/spending.recycle-expense"}], "erases": "tenant"}"""),
            TestModel.Record("process", "process/spending.archive-expenses", Path.Combine(temp.Path, "archive-expenses.yaml"), """{"participants": ["module/spending"], "steps": [{"id": "recycle-expense", "runs": "use-case/spending.recycle-expense"}]}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "rule-sibling-uncited");
        Assert.Equal("use-case/spending.recycle-expense", finding.Subject);
    }
}
