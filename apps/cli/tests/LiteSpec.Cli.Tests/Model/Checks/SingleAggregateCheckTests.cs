using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the single-aggregate checks: a command writing more than one aggregate without a boundBy rule governing it and naming a decision, and a command use case at module level.</summary>
public sealed class SingleAggregateCheckTests
{
    /// <summary>Command Writing Two Aggregates Without A Decision Reports Writes Invalid.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandWritingTwoAggregatesWithoutDecisionReportsWritesInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/spending.receipt", Path.Combine(temp.Path, "receipt.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.attach-receipt", Path.Combine(temp.Path, "attach.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense", "aggregate/spending.receipt"]}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "use-case-writes-invalid");

        Assert.Equal("use-case/spending.attach-receipt", finding.Subject);
        Assert.Contains("aggregate/spending.expense", finding.Message, StringComparison.Ordinal);
        Assert.Contains("aggregate/spending.receipt", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Command Writing Two Aggregates Under A Bound Rule Based On A Decision Passes.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandWritingTwoAggregatesUnderRuleBasedOnDecisionPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/spending.receipt", Path.Combine(temp.Path, "receipt.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.attach-receipt", Path.Combine(temp.Path, "attach.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense", "aggregate/spending.receipt"], "consistency": {"mode": "atomic", "boundBy": ["rule/spending.receipt-attached-atomically"]}}"""),
            TestModel.Record("rule", "rule/spending.receipt-attached-atomically", Path.Combine(temp.Path, "rules.yaml"), """{"kind": "atomicity", "governs": ["use-case/spending.attach-receipt"], "basedOn": ["decision/0002-attach-receipt-writes-two-aggregates"]}"""),
            TestModel.Record("decision", "decision/0002-attach-receipt-writes-two-aggregates", Path.Combine(temp.Path, "decisions.yaml"), """{"consequences": "Attaching a receipt writes both aggregates in one transaction."}"""));

        Assert.DoesNotContain("use-case-writes-invalid", TestModel.Codes(model));
    }

    /// <summary>Command Writing Two Aggregates With A Decision Outside Bound By Reports.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandWritingTwoAggregatesWithDecisionOutsideBoundByReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/spending.receipt", Path.Combine(temp.Path, "receipt.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.attach-receipt", Path.Combine(temp.Path, "attach.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense", "aggregate/spending.receipt"], "consistency": {"mode": "atomic", "boundBy": ["rule/spending.receipt-attached-atomically"]}}"""),
            TestModel.Record("rule", "rule/spending.receipt-attached-atomically", Path.Combine(temp.Path, "atomic.yaml"), """{"kind": "atomicity", "governs": ["use-case/spending.attach-receipt"], "basedOn": []}"""),
            TestModel.Record("rule", "rule/spending.receipt-filed-once", Path.Combine(temp.Path, "invariant.yaml"), """{"kind": "invariant", "governs": ["use-case/spending.attach-receipt"], "basedOn": ["decision/0002-attach-receipt-writes-two-aggregates"]}"""),
            TestModel.Record("decision", "decision/0002-attach-receipt-writes-two-aggregates", Path.Combine(temp.Path, "decisions.yaml"), """{"consequences": "Attaching a receipt writes both aggregates in one transaction."}"""));

        Assert.Contains("use-case-writes-invalid", TestModel.Codes(model));
    }

    /// <summary>Command Writing No Aggregate Passes.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandWritingNoAggregatePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.verify-receipt", Path.Combine(temp.Path, "verify.yaml"), """{"kind": "command", "writes": []}"""));

        Assert.DoesNotContain("use-case-writes-invalid", TestModel.Codes(model));
    }

    /// <summary>Command Writing Two Aggregates That A Decision Only Mentions Reports.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandWritingTwoAggregatesOnlyMentionedByDecisionReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/spending.receipt", Path.Combine(temp.Path, "receipt.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.attach-receipt", Path.Combine(temp.Path, "attach.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense", "aggregate/spending.receipt"]}"""),
            TestModel.Record("decision", "decision/0002-attach-receipt-writes-two-aggregates", Path.Combine(temp.Path, "decisions.yaml"), """{"consequences": "use-case/spending.attach-receipt writes both aggregates in one transaction."}"""));

        Assert.Contains("use-case-writes-invalid", TestModel.Codes(model));
    }

    /// <summary>Command Writing One Aggregate Passes.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandWritingOneAggregatePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.submit-expense", Path.Combine(temp.Path, "submit.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense"]}"""));

        Assert.DoesNotContain("use-case-writes-invalid", TestModel.Codes(model));
    }

    /// <summary>Command Writing One Aggregate Twice Passes.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandWritingOneAggregateTwicePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.submit-expense", Path.Combine(temp.Path, "submit.yaml"), """{"kind": "command", "writes": ["aggregate/spending.expense", "aggregate/spending.expense"]}"""));

        Assert.DoesNotContain("use-case-writes-invalid", TestModel.Codes(model));
    }

    /// <summary>Query Naming Two Aggregates Passes.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void QueryNamingTwoAggregatesPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/spending.receipt", Path.Combine(temp.Path, "receipt.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/spending.export-expenses", Path.Combine(temp.Path, "export.yaml"), """{"kind": "query", "writes": ["aggregate/spending.expense", "aggregate/spending.receipt"]}"""));

        Assert.DoesNotContain("use-case-writes-invalid", TestModel.Codes(model));
    }

    /// <summary>Command At Module Level Reports Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandAtModuleLevelReportsPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = ModuleUseCaseFile(temp.Path, "lending", "purge-loans");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", Path.Combine(temp.Path, "loan.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/lending.purge-loans", file, """{"kind": "command", "writes": ["aggregate/lending.loan"]}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/lending.purge-loans");

        Assert.Equal(file, finding.Path);
    }

    /// <summary>Query At Module Level Passes Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void QueryAtModuleLevelPassesPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = ModuleUseCaseFile(temp.Path, "lending", "list-loans");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("use-case", "use-case/lending.list-loans", file, """{"kind": "query"}"""));

        Assert.DoesNotContain(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/lending.list-loans");
    }

    /// <summary>Command Under Its Aggregate Passes Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void CommandUnderItsAggregatePassesPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = AggregateUseCaseFile(temp.Path, "lending", "loans", "borrow-copy");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", Path.Combine(temp.Path, "loan.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", file, """{"kind": "command", "writes": ["aggregate/lending.loan"]}"""));

        Assert.DoesNotContain(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/lending.borrow-copy");
    }

    /// <summary>Two Aggregate Atomic Command At Module Level Passes Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void TwoAggregateAtomicCommandAtModuleLevelPassesPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = ModuleUseCaseFile(temp.Path, "lending", "move-copy");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", Path.Combine(temp.Path, "loan.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/lending.copy", Path.Combine(temp.Path, "copy.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/lending.move-copy", file, """{"kind": "command", "writes": ["aggregate/lending.loan", "aggregate/lending.copy"], "consistency": {"mode": "atomic", "boundBy": ["rule/lending.move-keeps-loan"]}}"""),
            TestModel.Record("rule", "rule/lending.move-keeps-loan", Path.Combine(temp.Path, "rules.yaml"), """{"kind": "atomicity", "governs": ["use-case/lending.move-copy"], "basedOn": ["decision/0002-move-writes-two-aggregates"]}"""),
            TestModel.Record("decision", "decision/0002-move-writes-two-aggregates", Path.Combine(temp.Path, "decisions.yaml"), """{"consequences": "Moving a copy writes both aggregates in one transaction."}"""));

        Assert.DoesNotContain(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/lending.move-copy");
    }

    /// <summary>Two Aggregate Command Under One Aggregate Reports Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void TwoAggregateCommandUnderOneAggregateReportsPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = AggregateUseCaseFile(temp.Path, "lending", "loans", "move-copy");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", Path.Combine(temp.Path, "loan.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/lending.copy", Path.Combine(temp.Path, "copy.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/lending.move-copy", file, """{"kind": "command", "writes": ["aggregate/lending.loan", "aggregate/lending.copy"]}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/lending.move-copy");

        Assert.Equal(file, finding.Path);
    }

    /// <summary>Atomic Co-Written Command Under Primary Aggregate Passes Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void AtomicCoWrittenCommandUnderPrimaryAggregatePassesPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = AggregateUseCaseFile(temp.Path, "books", "entries", "post-entry");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/books", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/books.entry", Path.Combine(temp.Path, "entry.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/books.chart-of-accounts", Path.Combine(temp.Path, "chart.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/books.post-entry", file, """{"kind": "command", "writes": ["aggregate/books.entry", "aggregate/books.chart-of-accounts"], "consistency": {"mode": "atomic", "boundBy": ["rule/books.post-updates-carry"]}}"""),
            TestModel.Record("rule", "rule/books.post-updates-carry", Path.Combine(temp.Path, "rules.yaml"), """{"kind": "atomicity", "governs": ["use-case/books.post-entry"], "basedOn": ["decision/0002-post-updates-carry"]}"""),
            TestModel.Record("decision", "decision/0002-post-updates-carry", Path.Combine(temp.Path, "decisions.yaml"), """{"consequences": "Posting writes entry and carry together."}"""));

        Assert.DoesNotContain(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/books.post-entry");
    }

    /// <summary>Atomic Co-Written Command Missing Primary Aggregate Reports Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void AtomicCoWrittenCommandMissingPrimaryAggregateReportsPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = AggregateUseCaseFile(temp.Path, "lending", "loans", "move-copy");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", Path.Combine(temp.Path, "loan.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/lending.copy", Path.Combine(temp.Path, "copy.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/lending.hold", Path.Combine(temp.Path, "hold.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/lending.move-copy", file, """{"kind": "command", "writes": ["aggregate/lending.copy", "aggregate/lending.hold"], "consistency": {"mode": "atomic", "boundBy": ["rule/lending.move-keeps-hold"]}}"""),
            TestModel.Record("rule", "rule/lending.move-keeps-hold", Path.Combine(temp.Path, "rules.yaml"), """{"kind": "atomicity", "governs": ["use-case/lending.move-copy"], "basedOn": ["decision/0002-move-writes-two-aggregates"]}"""),
            TestModel.Record("decision", "decision/0002-move-writes-two-aggregates", Path.Combine(temp.Path, "decisions.yaml"), """{"consequences": "Moving writes copy and hold together."}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/lending.move-copy");

        Assert.Equal(file, finding.Path);
    }

    /// <summary>Single Aggregate Command Under Wrong Aggregate Reports Placement.</summary>
    /// <proves>litespec/core/use-cases#change-one-aggregate-in-each-command</proves>
    [Fact]
    public void SingleAggregateCommandUnderWrongAggregateReportsPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = AggregateUseCaseFile(temp.Path, "lending", "loans", "retire-copy");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", Path.Combine(temp.Path, "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", Path.Combine(temp.Path, "loan.yaml"), "{}"),
            TestModel.Record("aggregate", "aggregate/lending.copy", Path.Combine(temp.Path, "copy.yaml"), "{}"),
            TestModel.Record("use-case", "use-case/lending.retire-copy", file, """{"kind": "command", "writes": ["aggregate/lending.copy"]}"""));

        var finding = Assert.Single(Checker.Check(model).Findings, found => found.Code == "record-placement-invalid" && found.Subject == "use-case/lending.retire-copy");

        Assert.Equal(file, finding.Path);
    }

    /// <summary>A module-level use-case file under the record root, with its folders created.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="module">The module name.</param>
    /// <param name="name">The use-case name.</param>
    /// <returns>The use-case file path.</returns>
    static string ModuleUseCaseFile(string root, string module, string name)
    {
        var file = Path.Combine(root, ".litespec", "behavior", "modules", module, "use-cases", name, name + ".yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        return file;
    }

    /// <summary>An aggregate use-case file under the record root, with its folders created.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="module">The module name.</param>
    /// <param name="aggregate">The aggregate folder name.</param>
    /// <param name="name">The use-case name.</param>
    /// <returns>The use-case file path.</returns>
    static string AggregateUseCaseFile(string root, string module, string aggregate, string name)
    {
        var file = Path.Combine(root, ".litespec", "behavior", "modules", module, "aggregates", aggregate, "use-cases", name, name + ".yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        return file;
    }
}
