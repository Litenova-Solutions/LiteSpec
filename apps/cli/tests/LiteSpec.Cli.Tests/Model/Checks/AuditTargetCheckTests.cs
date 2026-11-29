using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the audit target checks: an audited use case that changes a record names its target input, the target resolves to an input carrying identifies, and the target kind matches what that input identifies.</summary>
public sealed class AuditTargetCheckTests
{
    /// <summary>An audited command changing a record with no target reports audit-target-missing.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void AuditedCommandChangingRecordWithoutTargetReportsMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "audit": {"level": "required", "category": "monetary-action", "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-missing", TestModel.Codes(model));
    }

    /// <summary>An audited command changing no record with no target passes the target rule.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void AuditedCommandWithoutWritesAndTargetPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.export-expenses", Path.Combine(temp.Path, "export.yaml"),
                """{"kind": "command", "audit": {"level": "required", "category": "bulk-export", "targetKind": "aggregate/spending.expense"}}"""));

        Assert.DoesNotContain("audit-target-missing", TestModel.Codes(model));
    }

    /// <summary>An exempt command passes the target rules.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void ExemptCommandPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.approve-expense", Path.Combine(temp.Path, "approve.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "audit": {"exemptBecause": "Approvals leave their trail in the expense states and events."}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A command with level none passes the target rules.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void LevelNoneCommandPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.list-expenses", Path.Combine(temp.Path, "list.yaml"),
                """{"kind": "query", "audit": {"level": "none", "targetKind": "No audit entry."}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A target naming no input reports audit-target-unknown.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void TargetNamingNoInputReportsUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "expense", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": "payment", "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-unknown", TestModel.Codes(model));
    }

    /// <summary>A target naming an input with no identifies reports audit-target-unknown.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void TargetNamingInputWithoutIdentifiesReportsUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "note", "meaning": "The payment note.", "type": "text", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": "note", "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-unknown", TestModel.Codes(model));
    }

    /// <summary>A target kind differing from what the target input identifies reports audit-target-kind-drift.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void TargetKindDifferingFromIdentifiesReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "expense", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": "expense", "targetKind": "aggregate/spending.payment"}}"""));

        Assert.Contains("audit-target-kind-drift", TestModel.Codes(model));
    }

    /// <summary>A target resolving to an identified input with a matching kind passes every target rule.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void MatchingTargetPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "expense", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": "expense", "targetKind": "aggregate/spending.expense"}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>An audited shape without the audit extension selected passes the target rules, because audit is core.</summary>
    /// <proves>litespec/core/audit#declare-which-commands-are-audited</proves>
    [Fact]
    public void AuditedShapeWithoutExtensionPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "expense", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": "expense", "targetKind": "aggregate/spending.expense"}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("field-extension-unselected", codes);
        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A composite target naming two identified inputs with a stated kind passes every target rule.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void CompositeTargetWithTwoIdentifiedInputsPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.attach-receipt", Path.Combine(temp.Path, "attach.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.receipt"], "inputs": [{"name": "expense", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "origin": "caller", "classification": "internal"}, {"name": "receipt", "meaning": "The receipt.", "type": "id", "identifies": "aggregate/spending.receipt", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": ["expense", "receipt"], "targetKind": "aggregate/spending.receipt"}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A composite target naming an input with no identifies reports audit-target-unknown.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void CompositeTargetNamingInputWithoutIdentifiesReportsUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.attach-receipt", Path.Combine(temp.Path, "attach.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.receipt"], "inputs": [{"name": "expense", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "origin": "caller", "classification": "internal"}, {"name": "note", "meaning": "The note.", "type": "text", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": ["expense", "note"], "targetKind": "aggregate/spending.receipt"}}"""));

        Assert.Contains("audit-target-unknown", TestModel.Codes(model));
    }

    /// <summary>A composite target whose stated kind differs from each input still passes the kind rule.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void CompositeTargetWithStatedKindPassesDrift()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.attach-receipt", Path.Combine(temp.Path, "attach.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.receipt"], "inputs": [{"name": "expense", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "origin": "caller", "classification": "internal"}, {"name": "receipt", "meaning": "The receipt.", "type": "id", "identifies": "aggregate/spending.receipt", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "monetary-action", "target": ["expense", "receipt"], "targetKind": "aggregate/spending.attachment"}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A target read from an output field the handler determines passes every target rule.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void FromOutputTargetNamingOutputFieldPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.submit-expense", Path.Combine(temp.Path, "submit.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "outputs": [{"name": "expenseId", "meaning": "The submitted expense.", "type": "id", "identifies": "aggregate/spending.expense"}], "audit": {"level": "required", "category": "monetary-action", "target": {"from": "outputs", "field": "expenseId"}, "targetKind": "aggregate/spending.expense"}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A target read from an output field the use case declares no outputs for reports audit-target-unknown.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void FromOutputTargetNamingNoOutputFieldReportsUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.submit-expense", Path.Combine(temp.Path, "submit.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "outputs": [{"name": "expenseId", "meaning": "The submitted expense.", "type": "id", "identifies": "aggregate/spending.expense"}], "audit": {"level": "required", "category": "monetary-action", "target": {"from": "outputs", "field": "connectionId"}, "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-unknown", TestModel.Codes(model));
    }

    /// <summary>A batch target naming an input field without identifies passes every target rule.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void BatchTargetNamingInputWithoutIdentifiesPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.purge-expired-drafts", Path.Combine(temp.Path, "purge.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "cutoffDate", "meaning": "The retention cutoff date.", "type": "date", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "retention-purge", "target": {"kind": "batch", "by": "cutoffDate"}, "targetKind": "aggregate/spending.expense"}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A batch target with a missing or empty selector field reports audit-target-missing.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void BatchTargetWithoutByFieldReportsMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.purge-expired-drafts", Path.Combine(temp.Path, "purge.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "cutoffDate", "meaning": "The retention cutoff date.", "type": "date", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "retention-purge", "target": {"kind": "batch"}, "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-missing", TestModel.Codes(model));
    }

    /// <summary>A batch target naming a field not carried by any input reports audit-target-unknown.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void BatchTargetNamingMissingInputReportsUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.purge-expired-drafts", Path.Combine(temp.Path, "purge.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "inputs": [{"name": "cutoffDate", "meaning": "The retention cutoff date.", "type": "date", "origin": "caller", "classification": "internal"}], "audit": {"level": "required", "category": "retention-purge", "target": {"kind": "batch", "by": "batchWindow"}, "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-unknown", TestModel.Codes(model));
    }

    /// <summary>A per-record target naming a declared aggregate passes every target rule.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void PerRecordTargetNamingDeclaredAggregatePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), """{"status": "reviewed"}"""),
            TestModel.Record("use-case", "use-case/spending.import-expenses", Path.Combine(temp.Path, "import.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "audit": {"level": "required", "category": "bulk-import", "target": {"kind": "per-record", "aggregate": "aggregate/spending.expense"}, "targetKind": "aggregate/spending.expense"}}"""));

        var codes = TestModel.Codes(model);

        Assert.DoesNotContain("audit-target-missing", codes);
        Assert.DoesNotContain("audit-target-unknown", codes);
        Assert.DoesNotContain("audit-target-kind-drift", codes);
    }

    /// <summary>A per-record target missing its aggregate field reports audit-target-missing.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void PerRecordTargetWithoutAggregateReportsMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.import-expenses", Path.Combine(temp.Path, "import.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "audit": {"level": "required", "category": "bulk-import", "target": {"kind": "per-record"}, "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-missing", TestModel.Codes(model));
    }

    /// <summary>A per-record target naming an undeclared aggregate reports audit-target-unknown.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void PerRecordTargetNamingUnknownAggregateReportsUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.import-expenses", Path.Combine(temp.Path, "import.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "audit": {"level": "required", "category": "bulk-import", "target": {"kind": "per-record", "aggregate": "aggregate/spending.missing"}, "targetKind": "aggregate/spending.expense"}}"""));

        Assert.Contains("audit-target-unknown", TestModel.Codes(model));
    }

    /// <summary>A per-record target whose aggregate differs from targetKind reports audit-target-kind-drift.</summary>
    /// <proves>litespec/core/use-cases#state-the-audit-position-of-every-command</proves>
    [Fact]
    public void PerRecordTargetDifferingFromTargetKindReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(temp.Path, "expense.yaml"), """{"status": "reviewed"}"""),
            TestModel.Record("use-case", "use-case/spending.import-expenses", Path.Combine(temp.Path, "import.yaml"),
                """{"kind": "command", "writes": ["aggregate/spending.expense"], "audit": {"level": "required", "category": "bulk-import", "target": {"kind": "per-record", "aggregate": "aggregate/spending.expense"}, "targetKind": "aggregate/spending.payment"}}"""));

        Assert.Contains("audit-target-kind-drift", TestModel.Codes(model));
    }
}
