using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one static data table per rule-table record, holding its dated rows as literals.</summary>
public sealed class RuleTablesSyncTests
{
    /// <summary>One rule table renders its row record file and its static table file holding the unit and every dated row as written.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RuleTableRendersItsDatedRowsAsLiterals()
    {
        var files = RuleTablesRenderer.RenderDotnetFiles(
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
        Assert.Equal(
            ["LoanPeriodTableRow.generated.cs", "LoanPeriodTable.generated.cs"],
            files.Select(file => file.FileName));

        var rowText = files.Single(file => file.FileName == "LoanPeriodTableRow.generated.cs").Content;
        var tableText = files.Single(file => file.FileName == "LoanPeriodTable.generated.cs").Content;

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", rowText);
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", tableText);
        Assert.Contains("namespace Library.Lending.Domain.Rulebooks;", rowText);
        Assert.Contains("namespace Library.Lending.Domain.Rulebooks;", tableText);
        Assert.Contains("/// <implements>rule-table/lending.loan-period#row</implements>", rowText);
        Assert.Contains("internal sealed record LoanPeriodTableRow(", rowText);
        Assert.Contains("    decimal Value,", rowText);
        Assert.DoesNotContain("static class LoanPeriodTable", rowText);
        Assert.Contains("/// <implements>rule-table/lending.loan-period</implements>", tableText);
        Assert.Contains("internal static class LoanPeriodTable", tableText);
        Assert.Contains("public const string Unit = \"days\";", tableText);
        Assert.DoesNotContain("sealed record LoanPeriodTableRow", tableText);
        Assert.Contains("new(\"standard\", null, new DateOnly(2026, 1, 1), null, 14m, \"requirement/borrowing.loan-period\", null),", tableText);
        Assert.Contains("new(\"extended\", \"renewal\", new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), 28m, \"requirement/borrowing.loan-period\", null),", tableText);
        Assert.DoesNotContain('\r', rowText);
        Assert.DoesNotContain('\r', tableText);
        Assert.EndsWith("string? RefersTo);\n", rowText);
        Assert.EndsWith("}\n", tableText);
    }

    /// <summary>Each emitted rule-table file holds exactly one primary top-level type matching its file stem, and the row and table files compile cleanly together in the same namespace.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EachGeneratedRuleTableFileHoldsOneTopLevelTypeMatchingItsStemAndCompilesWithItsSibling()
    {
        var files = RuleTablesRenderer.RenderDotnetFiles(
            new RuleTablesRenderer.RuleTable(
                "rule-table/lending.loan-period",
                "loan-period",
                "How long a loan runs before it falls overdue.",
                Unit: "days",
                Visibility: "public",
                Rows:
                [
                    new RuleTablesRenderer.RuleTableRow("standard", null, null, "number", "14", new DateOnly(2026, 1, 1), null, "requirement/borrowing.loan-period"),
                    new RuleTablesRenderer.RuleTableRow("extended", "renewal", null, "number", "28", new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), "requirement/borrowing.loan-period"),
                ]),
            "Library.Lending.Domain.Rulebooks");

        Assert.Equal(
            ["LoanPeriodTableRow.generated.cs", "LoanPeriodTable.generated.cs"],
            files.Select(file => file.FileName));

        foreach (var file in files)
        {
            var stem = file.FileName[..^".generated.cs".Length];
            Assert.Equal([stem], TopLevelTypeNames(file.Content, file.FileName));
            Assert.Contains("namespace Library.Lending.Domain.Rulebooks;", file.Content);
        }

        var rowText = files.Single(file => file.FileName == "LoanPeriodTableRow.generated.cs").Content;
        var tableText = files.Single(file => file.FileName == "LoanPeriodTable.generated.cs").Content;
        Assert.Contains("/// <param name=\"Key\">", rowText);
        Assert.Contains("/// <param name=\"Value\">", rowText);
        Assert.Contains("/// <param name=\"RefersTo\">", rowText);

        var assembly = CompileTables(rowText, tableText);
        Assert.NotNull(assembly.GetType("Library.Lending.Domain.Rulebooks.LoanPeriodTableRow"));
        Assert.NotNull(assembly.GetType("Library.Lending.Domain.Rulebooks.LoanPeriodTable"));
    }

    /// <summary>A hand-written row file suppresses only the generated row file, and a bypassed build renders it again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenRowFileSuppressesOnlyTheGeneratedRowFile()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanPeriodRecord(temp.Path));
        var firstPlan = SyncPlan.Build(model);
        var rowPath = Assert.Single(firstPlan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTableRow.generated.cs", StringComparison.Ordinal)).AbsolutePath;
        var folder = Path.GetDirectoryName(rowPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "LoanPeriodTableRow.cs"),
            "using System;\n\nnamespace Library.Lending.Domain.Rulebooks;\n\ninternal sealed record LoanPeriodTableRow(\n    string? Key,\n    string? Role,\n    DateOnly EffectiveFrom,\n    DateOnly? EffectiveTo,\n    decimal Value,\n    string Source,\n    string? RefersTo);\n");

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.DoesNotContain(plan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTableRow.generated.cs", StringComparison.Ordinal));
        Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith(Path.Combine("Domain", "Rulebooks", "LoanPeriodTable.generated.cs"), StringComparison.Ordinal));
        var suppressed = Assert.Single(audit, entry => entry.Status == "suppressed" && entry.TargetPath.EndsWith("LoanPeriodTableRow.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith("LoanPeriodTableRow.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));
        Assert.Single(bypassPlan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTableRow.generated.cs", StringComparison.Ordinal));
        Assert.Single(bypassPlan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTable.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written table file suppresses only the generated table file, while the generated row file still renders.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenTableFileSuppressesOnlyTheGeneratedTableFile()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanPeriodRecord(temp.Path));
        var firstPlan = SyncPlan.Build(model);
        var tablePath = Assert.Single(firstPlan.Files, candidate => candidate.AbsolutePath.EndsWith(Path.Combine("Domain", "Rulebooks", "LoanPeriodTable.generated.cs"), StringComparison.Ordinal)).AbsolutePath;
        var folder = Path.GetDirectoryName(tablePath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "LoanPeriodTable.cs"),
            "namespace Library.Lending.Domain.Rulebooks;\n\ninternal static class LoanPeriodTable\n{\n}\n");

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.DoesNotContain(plan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTable.generated.cs", StringComparison.Ordinal));
        Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTableRow.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(audit, entry => entry.Status == "suppressed" && entry.TargetPath.EndsWith("LoanPeriodTable.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith("LoanPeriodTable.cs", suppressed.SuppressorPath);
    }

    /// <summary>One loan-period rule-table record for the suppression tests.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The loan-period rule-table record.</returns>
    static LiteSpec.Cli.Model.Records.Record LoanPeriodRecord(string root) =>
        TestModel.Record(
            "rule-table",
            "rule-table/lending.loan-period",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "rule-tables", "loan-period", "loan-period.yaml"),
            """{"title": "Loan period", "summary": "How long a loan runs before it falls overdue.", "unit": "days", "rows": [{"key": "standard", "value": 14, "effectiveFrom": "2026-01-01", "source": "requirement/borrowing.loan-period"}]}""");

    /// <summary>The names of the primary top-level types one generated source text declares, in declaration order.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="path">The file path the syntax tree carries, such as its generated file name.</param>
    /// <returns>The top-level type names.</returns>
    static List<string> TopLevelTypeNames(string source, string path) =>
        CSharpSyntaxTree.ParseText(source, path: path, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot()
            .DescendantNodes()
            .OfType<BaseTypeDeclarationSyntax>()
            .Where(node => node.Parent is CompilationUnitSyntax or FileScopedNamespaceDeclarationSyntax)
            .Select(node => node.Identifier.ValueText)
            .ToList();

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

        var first = RuleTablesRenderer.RenderDotnetFiles(table, "Library.Lending.Domain.Rulebooks");
        var second = RuleTablesRenderer.RenderDotnetFiles(table, "Library.Lending.Domain.Rulebooks");

        Assert.Equal(first, second);

        var rowText = first.Single(file => file.FileName.EndsWith("TableRow.generated.cs", StringComparison.Ordinal)).Content;
        var tableText = first.Single(file => file.FileName.EndsWith("Table.generated.cs", StringComparison.Ordinal)
            && !file.FileName.EndsWith("TableRow.generated.cs", StringComparison.Ordinal)).Content;

        Assert.Contains("    bool Value,", rowText);
        Assert.Contains("new(null, null, new DateOnly(2026, 1, 1), null, true,", tableText);
        Assert.DoesNotContain("public const string Unit", rowText);
        Assert.DoesNotContain("public const string Unit", tableText);
    }

    /// <summary>The sync plan collects the row file and the table file per rule-table record under the module Domain Rulebooks folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneTablePerRuleTableRecord()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "rule-table",
            "rule-table/lending.loan-period",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "rule-tables", "loan-period", "loan-period.yaml"),
            """{"title": "Loan period", "summary": "How long a loan runs before it falls overdue.", "unit": "days", "rows": [{"key": "standard", "value": 14, "effectiveFrom": "2026-01-01", "source": "requirement/borrowing.loan-period"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        var rowFile = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTableRow.generated.cs", StringComparison.Ordinal));
        var tableFile = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith(
            Path.Combine("Domain", "Rulebooks", "LoanPeriodTable.generated.cs"), StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Domain", "Rulebooks", "LoanPeriodTableRow.generated.cs"),
            rowFile.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Domain.Rulebooks;", rowFile.Content);
        Assert.Contains("internal sealed record LoanPeriodTableRow(", rowFile.Content);
        Assert.Contains("/// <implements>rule-table/lending.loan-period#row</implements>", rowFile.Content);
        Assert.Contains("namespace Library.Lending.Domain.Rulebooks;", tableFile.Content);
        Assert.Contains("internal static class LoanPeriodTable", tableFile.Content);
        Assert.Contains("14m", tableFile.Content);
        Assert.Contains("/// <implements>rule-table/lending.loan-period</implements>", tableFile.Content);
    }

    /// <summary>Generated EffectiveOn and TryFind helpers filter inclusive dated windows, keys, and roles deterministically.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedEffectiveOnAndTryFindHonorDatedWindowsKeysAndRoles()
    {
        var text = ContentsOf(
            new RuleTablesRenderer.RuleTable(
                "rule-table/lending.loan-period",
                "loan-period",
                "How long a loan runs before it falls overdue.",
                Unit: "days",
                Visibility: "public",
                Rows:
                [
                    new RuleTablesRenderer.RuleTableRow("standard", "default", null, "number", "10", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), "decision/0001-loan-period"),
                    new RuleTablesRenderer.RuleTableRow("standard", "default", null, "number", "14", new DateOnly(2026, 2, 1), null, "decision/0001-loan-period"),
                    new RuleTablesRenderer.RuleTableRow("extended", "renewal", null, "number", "28", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), "decision/0001-loan-period"),
                ]),
            "Library.Lending.Domain.Rulebooks");

        var emptyText = ContentsOf(
            new RuleTablesRenderer.RuleTable(
                "rule-table/lending.grace-period",
                "grace-period",
                "Grace days after due date.",
                Unit: null,
                Visibility: "public",
                Rows: []),
            "Library.Lending.Domain.Rulebooks");

        var assembly = CompileTables([.. text, .. emptyText]);
        var table = assembly.GetType("Library.Lending.Domain.Rulebooks.LoanPeriodTable")!;
        var emptyTable = assembly.GetType("Library.Lending.Domain.Rulebooks.GracePeriodTable")!;

        // Inclusive start and end boundaries, plus open-ended span.
        Assert.Equal(new decimal[] { 10m }, EffectiveDecimals(table, new DateOnly(2025, 1, 1)));
        Assert.Equal(new decimal[] { 10m }, EffectiveDecimals(table, new DateOnly(2025, 12, 31)));
        Assert.Equal(new decimal[] { 28m }, EffectiveDecimals(table, new DateOnly(2026, 1, 15)));
        Assert.Equal(new decimal[] { 14m, 28m }, EffectiveDecimals(table, new DateOnly(2026, 2, 1)));
        Assert.Equal(new decimal[] { 14m }, EffectiveDecimals(table, new DateOnly(2027, 6, 1)));

        // Negative: outside all windows or empty table.
        Assert.Empty(EffectiveDecimals(table, new DateOnly(2024, 12, 31)));
        Assert.Empty(EffectiveDecimals(emptyTable, new DateOnly(2026, 6, 1)));

        // Key-only, role-only, key+role, and wildcard lookups.
        Assert.Equal(10m, (decimal)RowValue(TryFind(table, "standard", null, new DateOnly(2025, 6, 1)))!);
        Assert.Equal(14m, (decimal)RowValue(TryFind(table, "standard", null, new DateOnly(2026, 6, 1)))!);
        Assert.Equal(28m, (decimal)RowValue(TryFind(table, null, "renewal", new DateOnly(2026, 6, 1)))!);
        Assert.Equal(28m, (decimal)RowValue(TryFind(table, "extended", "renewal", new DateOnly(2026, 6, 1)))!);
        Assert.Equal(14m, (decimal)RowValue(TryFind(table, null, null, new DateOnly(2026, 6, 1)))!);

        // Negative TryFind cases: gap between spans, wrong key/role, empty strings, empty table.
        Assert.Null(TryFind(table, "standard", null, new DateOnly(2026, 1, 15)));
        Assert.Null(TryFind(table, "missing", null, new DateOnly(2026, 6, 1)));
        Assert.Null(TryFind(table, "standard", "renewal", new DateOnly(2026, 6, 1)));
        Assert.Null(TryFind(table, "", null, new DateOnly(2026, 6, 1)));
        Assert.Null(TryFind(table, null, "", new DateOnly(2026, 6, 1)));
        Assert.Null(TryFind(emptyTable, null, null, new DateOnly(2026, 6, 1)));
    }

    /// <summary>Generated TryFind supports unkeyed single-timeline boolean tables with null key and role.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnkeyedBooleanTableSupportsNullKeyAndRoleLookup()
    {
        var text = ContentsOf(
            new RuleTablesRenderer.RuleTable(
                "rule-table/lending.renewal-allowed",
                "renewal-allowed",
                "Whether a loan may be renewed.",
                Unit: null,
                Visibility: "public",
                Rows:
                [
                    new RuleTablesRenderer.RuleTableRow(null, null, null, "boolean", "false", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), "decision/0001-loan-period"),
                    new RuleTablesRenderer.RuleTableRow(null, null, null, "boolean", "true", new DateOnly(2026, 1, 1), null, "decision/0001-loan-period"),
                ]),
            "Library.Lending.Domain.Rulebooks");

        var assembly = CompileTables(text);
        var table = assembly.GetType("Library.Lending.Domain.Rulebooks.RenewalAllowedTable")!;

        Assert.False((bool)RowValue(TryFind(table, null, null, new DateOnly(2025, 6, 1)))!);
        Assert.True((bool)RowValue(TryFind(table, null, null, new DateOnly(2026, 1, 1)))!);
        Assert.Null(TryFind(table, null, null, new DateOnly(2024, 12, 31)));
        Assert.Null(TryFind(table, "any-key", null, new DateOnly(2026, 1, 1)));
    }

    /// <summary>Generated EffectiveOn, TryFind, and RefersTo helpers work on string-valued rule tables.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void StringValuedTableSupportsDatedLookupsAndRefersToResolution()
    {
        var text = ContentsOf(
            new RuleTablesRenderer.RuleTable(
                "rule-table/lending.loan-policy",
                "loan-policy",
                "Text policies for loans.",
                Unit: null,
                Visibility: "public",
                Rows:
                [
                    new RuleTablesRenderer.RuleTableRow("branch-alias", "alias", "rule-table/lending.loan-policy#default-policy", "string", "alias", new DateOnly(2026, 1, 1), null, "decision/0001-loan-period"),
                    new RuleTablesRenderer.RuleTableRow("default-policy", "standard", null, "string", "standard-terms", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), "decision/0001-loan-period"),
                    new RuleTablesRenderer.RuleTableRow("default-policy", "standard", null, "string", "updated-terms", new DateOnly(2027, 1, 1), null, "decision/0001-loan-period"),
                ]),
            "Library.Lending.Domain.Rulebooks");

        var assembly = CompileTables(text);
        var table = assembly.GetType("Library.Lending.Domain.Rulebooks.LoanPolicyTable")!;

        var effective2026 = (IEnumerable)table.GetMethod("EffectiveOn")!.Invoke(null, [new DateOnly(2026, 6, 1)])!;
        var values2026 = effective2026.Cast<object>().Select(RowValue).Cast<string>().ToList();
        Assert.Equal(["alias", "standard-terms"], values2026);

        Assert.Equal("standard-terms", (string?)RowValue(TryFind(table, null, "standard", new DateOnly(2026, 6, 1))));
        Assert.Equal("updated-terms", (string?)RowValue(TryResolve(table, null, "alias", new DateOnly(2027, 2, 1))));
        Assert.Equal("standard-terms", (string?)TryResolveValue(table, null, "alias", new DateOnly(2026, 6, 1), null));
        var (ok, chain) = TryResolveChain(table, null, "alias", new DateOnly(2026, 6, 1), null);
        Assert.True(ok);
        Assert.Equal(2, chain.Count);
        Assert.Equal(Step("rule-table/lending.loan-policy", "default-policy", "standard-terms", null), chain[1]);
    }

    /// <summary>Generated RefersTo helpers resolve local and cross-table chains through the caller-supplied external resolver, and reject cycles and missing targets.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RefersToResolutionHandlesMultiHopChainsExternalResolversAndRejectsCyclesAndMissingTargets()
    {
        var primaryText = ContentsOf(
            new RuleTablesRenderer.RuleTable(
                "rule-table/spending.approval-limit",
                "approval-limit",
                "Approval limit tiers.",
                Unit: "EUR",
                Visibility: "public",
                Rows:
                [
                    new RuleTablesRenderer.RuleTableRow("team-lead", "lead", "rule-table/spending.approval-limit#department-head", "number", "0", new DateOnly(2025, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("department-head", "head", "rule-table/spending.approval-limit#base-cap", "number", "0", new DateOnly(2025, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("base-cap", "base", null, "number", "500", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("base-cap", "base", null, "number", "750", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("external-linked", "delegated", "rule-table/spending.escalation-cap#executive", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("expired-target", null, "rule-table/spending.approval-limit#retired", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("retired", null, null, "number", "100", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("self-cycle", null, "rule-table/spending.approval-limit#self-cycle", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("cycle-a", null, "rule-table/spending.approval-limit#cycle-b", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("cycle-b", null, "rule-table/spending.approval-limit#cycle-a", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("missing-target", null, "rule-table/spending.approval-limit#does-not-exist", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("unresolved-external", "external-miss", "rule-table/spending.other-table#missing", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("bad-ref", null, "malformed-reference", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                ]),
            "Library.Spending.Domain.Rulebooks");

        var externalText = ContentsOf(
            new RuleTablesRenderer.RuleTable(
                "rule-table/spending.escalation-cap",
                "escalation-cap",
                "Escalation caps.",
                Unit: "EUR",
                Visibility: "public",
                Rows:
                [
                    new RuleTablesRenderer.RuleTableRow("executive", "executive", "rule-table/spending.approval-limit#base-cap", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                    new RuleTablesRenderer.RuleTableRow("loop-back", "loop", "rule-table/spending.approval-limit#external-loop", "number", "0", new DateOnly(2026, 1, 1), null, "decision/0002-limits"),
                ]),
            "Library.Spending.Domain.Rulebooks");

        var assembly = CompileTables([.. primaryText, .. externalText]);
        var table = assembly.GetType("Library.Spending.Domain.Rulebooks.ApprovalLimitTable")!;

        // Same-table 3-hop chain resolves across dated windows.
        var resolved2025 = TryResolve(table, "team-lead", null, new DateOnly(2025, 6, 1));
        Assert.Equal("base-cap", RowKey(resolved2025));
        Assert.Equal(500m, (decimal)RowValue(resolved2025)!);

        var resolved2026 = TryResolve(table, "team-lead", null, new DateOnly(2026, 6, 1));
        Assert.Equal("base-cap", RowKey(resolved2026));
        Assert.Equal(750m, (decimal)RowValue(resolved2026)!);

        // Role-based resolution via non-null role parameter.
        var resolvedByRole = TryResolve(table, null, "lead", new DateOnly(2026, 6, 1));
        Assert.Equal("base-cap", RowKey(resolvedByRole));
        Assert.Equal(750m, (decimal)RowValue(resolvedByRole)!);
        Assert.Equal(750m, (decimal)TryResolveValue(table, null, "lead", new DateOnly(2026, 6, 1), null)!);

        // TryResolve(row, asOf) and TryResolveChain(row, asOf) work directly on a found row, and fail on null or out-of-window rows.
        var row2025 = TryFind(table, "team-lead", null, new DateOnly(2025, 6, 1));
        Assert.Equal(500m, (decimal)RowValue(TryResolveRow(table, row2025, new DateOnly(2025, 6, 1)))!);
        var (okRowChain, rowChain) = TryResolveChainRow(table, row2025, new DateOnly(2025, 6, 1), null);
        Assert.True(okRowChain);
        Assert.Equal(3, rowChain.Count);
        Assert.Equal(Step("rule-table/spending.approval-limit", "base-cap", 500m, null), rowChain[2]);
        Assert.Null(TryResolveRow(table, null, new DateOnly(2026, 6, 1)));
        Assert.False(TryResolveChainRow(table, null, new DateOnly(2026, 6, 1), null).Ok);
        var row2026Only = TryFind(table, "external-linked", null, new DateOnly(2026, 6, 1));
        Assert.Null(TryResolveRow(table, row2026Only, new DateOnly(2025, 6, 1)));
        Assert.False(TryResolveChainRow(table, row2026Only, new DateOnly(2025, 6, 1), null).Ok);

        // Same-table TryResolve returns null on external references, cycles, missing targets, expired targets, and malformed refs.
        Assert.Null(TryResolve(table, "external-linked", null, new DateOnly(2026, 6, 1)));
        Assert.Null(TryResolve(table, "expired-target", null, new DateOnly(2026, 6, 1)));
        Assert.Null(TryResolve(table, "self-cycle", null, new DateOnly(2026, 6, 1)));
        Assert.Null(TryResolve(table, "cycle-a", null, new DateOnly(2026, 6, 1)));
        Assert.Null(TryResolve(table, "missing-target", null, new DateOnly(2026, 6, 1)));
        Assert.Null(TryResolve(table, "bad-ref", null, new DateOnly(2026, 6, 1)));

        // Cross-table resolution via the caller-supplied external resolver, ping-ponging back to the origin table (using non-null role).
        Func<string, string, DateOnly, (object? Value, string? RefersTo)?> escalationResolver = (tableId, key, _) =>
            tableId == "rule-table/spending.escalation-cap" && key == "executive"
                ? (0m, "rule-table/spending.approval-limit#base-cap")
                : null;
        var (okCross, crossChain) = TryResolveChain(table, null, "delegated", new DateOnly(2026, 6, 1), escalationResolver);
        Assert.True(okCross);
        Assert.Equal(3, crossChain.Count);
        Assert.Equal(Step("rule-table/spending.approval-limit", "external-linked", 0m, "rule-table/spending.escalation-cap#executive"), crossChain[0]);
        Assert.Equal(Step("rule-table/spending.escalation-cap", "executive", 0m, "rule-table/spending.approval-limit#base-cap"), crossChain[1]);
        Assert.Equal(Step("rule-table/spending.approval-limit", "base-cap", 750m, null), crossChain[2]);

        // The terminal value of the cross-table chain resolves through the same external resolver.
        Assert.Equal(750m, (decimal)TryResolveValue(table, "external-linked", null, new DateOnly(2026, 6, 1), escalationResolver)!);
        Assert.Null(TryResolveValue(table, "cycle-a", null, new DateOnly(2026, 6, 1), escalationResolver));

        // Cross-table resolution via explicit delegate, including cross-table cycle rejection.
        Func<string, string, DateOnly, (object? Value, string? RefersTo)?> cyclingResolver = (tableId, key, _) =>
            tableId == "rule-table/spending.escalation-cap" && key == "executive"
                ? (0m, "rule-table/spending.approval-limit#external-linked")
                : null;
        var (okCycle, emptyChain) = TryResolveChain(table, "external-linked", null, new DateOnly(2026, 6, 1), cyclingResolver);
        Assert.False(okCycle);
        Assert.Empty(emptyChain);

        // Unresolved external reference where the delegate does not resolve the target table fails cleanly.
        Func<string, string, DateOnly, (object? Value, string? RefersTo)?> missingResolver = (_, _, _) => null;
        var (okMissingExternal, missingExternalChain) = TryResolveChain(table, "unresolved-external", null, new DateOnly(2026, 6, 1), missingResolver);
        Assert.False(okMissingExternal);
        Assert.Empty(missingExternalChain);
        Assert.Null(TryResolveValue(table, "unresolved-external", "external-miss", new DateOnly(2026, 6, 1), missingResolver));

        // TryParseRefersTo positive and negative checks.
        Assert.True(TryParseRefersTo(table, "rule-table/spending.approval-limit#base-cap", out var parsedTable, out var parsedKey));
        Assert.Equal("rule-table/spending.approval-limit", parsedTable);
        Assert.Equal("base-cap", parsedKey);

        foreach (var bad in new string?[]
                 {
                     null,
                     "",
                     "   ",
                     "base-cap",
                     "rule-table/spending.approval-limit",
                     "rule-table/spending.approval-limit#",
                     "#base-cap",
                     "other/spending.approval-limit#base-cap",
                     "rule-table/a.b#c#d",
                     "rule-table/nodot#key",
                     "rule-table/ #key",
                     "rule-table/.b#key",
                     "rule-table/a.#key",
                     "rule-table/a.b.c#key",
                     "rule-table/a.b# key ",
                     "rule-table/a. b#key",
                 })
        {
            Assert.False(TryParseRefersTo(table, bad, out var badTable, out var badKey));
            Assert.Equal("", badTable);
            Assert.Equal("", badKey);
        }
    }

    /// <summary>The sync plan routes a variant rule table into the existing rulebook set folder under the rulebooks root.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanRoutesVariantRuleTableIntoExistingRulebookSetFolder()
    {
        using var temp = ModelFixture.Prepare("small");
        var setFolder = Path.Combine(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Lending.Standard");
        Directory.CreateDirectory(setFolder);
        File.WriteAllText(
            Path.Combine(setFolder, "Library.Lending.Standard.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n");
        var record = VariantLoanPeriodRecord(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);

        var rowFile = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith("LoanPeriodTableRow.generated.cs", StringComparison.Ordinal));
        var tableFile = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith(
            Path.Combine("Rulebooks", "Library.Lending.Standard", "LoanPeriodTable.generated.cs"), StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Rulebooks", "Library.Lending.Standard", "LoanPeriodTableRow.generated.cs"),
            rowFile.AbsolutePath);
        Assert.DoesNotContain(
            plan.Files,
            candidate => candidate.AbsolutePath.Contains(
                Path.Combine("Modules", "Library.Lending", "Rulebooks"),
                StringComparison.Ordinal));
        Assert.Contains("namespace Library.Rulebooks.Lending.Standard;", tableFile.Content);
        Assert.Contains("public static class LoanPeriodTable", tableFile.Content);
        Assert.Contains("14m", tableFile.Content);
    }

    /// <summary>The sync plan routes a variant rule table under the rulebooks root by product, model and variant when its set folder does not stand yet.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanRoutesVariantRuleTableUnderRulebookRootWhenSetFolderMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Rulebooks"));
        var record = VariantLoanPeriodRecord(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);

        var tableFile = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith(
            Path.Combine("Rulebooks", "Library.Lending.Standard", "LoanPeriodTable.generated.cs"), StringComparison.Ordinal));
        var rowFile = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith(
            Path.Combine("Rulebooks", "Library.Lending.Standard", "LoanPeriodTableRow.generated.cs"), StringComparison.Ordinal));
        Assert.Contains("namespace Library.Rulebooks.Lending.Standard;", rowFile.Content);
        Assert.Contains("public sealed record LoanPeriodTableRow(", rowFile.Content);
        Assert.Contains("public static class LoanPeriodTable", tableFile.Content);
    }

    /// <summary>The sync plan keeps a variant rule table under its module rulebooks folder when no rulebooks root stands on disk.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanKeepsVariantRuleTableUnderModuleWhenNoRulebookRootExists()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = VariantLoanPeriodRecord(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);

        var tableFile = Assert.Single(plan.Files, candidate => candidate.AbsolutePath.EndsWith(
            Path.Combine("Rulebooks", "Lending.Standard", "LoanPeriodTable.generated.cs"), StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Modules", "Library.Lending", "Rulebooks", "Lending.Standard", "LoanPeriodTable.generated.cs"),
            tableFile.AbsolutePath);
        Assert.Contains("public static class LoanPeriodTable", tableFile.Content);
    }

    /// <summary>One variant loan-period rule-table record for the variant routing tests.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The variant rule-table record.</returns>
    static LiteSpec.Cli.Model.Records.Record VariantLoanPeriodRecord(string root) =>
        TestModel.Record(
            "rule-table",
            "rule-table/lending.loan-period",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "rule-tables", "loan-period", "loan-period.yaml"),
            """{"title": "Loan period", "summary": "How long a loan runs before it falls overdue.", "unit": "days", "rows": [{"key": "standard", "value": 14, "effectiveFrom": "2026-01-01", "source": "requirement/borrowing.loan-period", "variant": "standard"}]}""");

    /// <summary>The generated texts of one rule table: its row file text and its table file text.</summary>
    /// <param name="table">The rule table to render.</param>
    /// <param name="namespace">The C# namespace of the synced file set.</param>
    /// <returns>The row file text and the table file text, in that order.</returns>
    static string[] ContentsOf(RuleTablesRenderer.RuleTable table, string @namespace) =>
        [.. RuleTablesRenderer.RenderDotnetFiles(table, @namespace).Select(file => file.Content)];

    /// <summary>Compiles one or more C# files with warnings treated as errors and loads the resulting assembly.</summary>
    /// <param name="sources">The C# source texts.</param>
    /// <returns>The compiled and loaded assembly.</returns>
    static Assembly CompileTables(params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            "RuleTablesProbe",
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));

        var context = new ProbeContext();
        return context.LoadFromStream(new MemoryStream(stream.ToArray()));
    }

    /// <summary>Invokes <c>EffectiveOn</c> on a compiled table and extracts the decimal <c>Value</c> properties.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="asOf">The evaluation date.</param>
    /// <returns>The decimal values of effective rows in record order.</returns>
    static decimal[] EffectiveDecimals(Type table, DateOnly asOf)
    {
        var rows = (IEnumerable)table.GetMethod("EffectiveOn")!.Invoke(null, [asOf])!;
        var values = new List<decimal>();

        foreach (var row in rows)
        {
            values.Add((decimal)RowValue(row)!);
        }

        return [.. values];
    }

    /// <summary>Creates a typed chain step expectation for assertions.</summary>
    /// <param name="tableId">The rule-table identifier.</param>
    /// <param name="key">The row key, or null.</param>
    /// <param name="value">The row value.</param>
    /// <param name="refersTo">The next reference, or null.</param>
    /// <returns>The typed chain step tuple.</returns>
    static (string TableId, string? Key, object? Value, string? RefersTo) Step(string tableId, string? key, object? value, string? refersTo) =>
        (tableId, key, value, refersTo);

    /// <summary>Invokes <c>TryFind</c> on a compiled table.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="key">The row key, or null.</param>
    /// <param name="role">The row role, or null.</param>
    /// <param name="asOf">The evaluation date.</param>
    /// <returns>The matching row, or null.</returns>
    static object? TryFind(Type table, string? key, string? role, DateOnly asOf) =>
        table.GetMethod("TryFind")!.Invoke(null, [key, role, asOf]);

    /// <summary>Invokes <c>TryResolve(key, role, asOf)</c> on a compiled table.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="key">The row key, or null.</param>
    /// <param name="role">The row role, or null.</param>
    /// <param name="asOf">The evaluation date.</param>
    /// <returns>The resolved row, or null.</returns>
    static object? TryResolve(Type table, string? key, string? role, DateOnly asOf) =>
        table.GetMethod("TryResolve", [typeof(string), typeof(string), typeof(DateOnly)])!.Invoke(null, [key, role, asOf]);

    /// <summary>Invokes <c>TryResolve(row, asOf)</c> on a compiled table.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="row">The starting row, or null.</param>
    /// <param name="asOf">The evaluation date.</param>
    /// <returns>The resolved row, or null.</returns>
    static object? TryResolveRow(Type table, object? row, DateOnly asOf)
    {
        var rowType = table.GetMethod("EffectiveOn")!.ReturnType.GetGenericArguments()[0];
        return table.GetMethod("TryResolve", [rowType, typeof(DateOnly)])!.Invoke(null, [row, asOf]);
    }

    /// <summary>Invokes <c>TryResolveChain(key, role, asOf, ...)</c> on a compiled table.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="key">The row key, or null.</param>
    /// <param name="role">The row role, or null.</param>
    /// <param name="asOf">The evaluation date.</param>
    /// <param name="resolver">The optional external resolver delegate.</param>
    /// <returns>Whether resolution succeeded and the traversed chain steps.</returns>
    static (bool Ok, List<(string TableId, string? Key, object? Value, string? RefersTo)> Chain) TryResolveChain(
        Type table,
        string? key,
        string? role,
        DateOnly asOf,
        Func<string, string, DateOnly, (object? Value, string? RefersTo)?>? resolver)
    {
        var method = table.GetMethods()
            .Single(candidate => candidate.Name == "TryResolveChain" && candidate.GetParameters()[0].ParameterType == typeof(string));
        var args = new object?[] { key, role, asOf, null, resolver };
        var ok = (bool)method.Invoke(null, args)!;
        return (ok, ExtractChain(args[3]!));
    }

    /// <summary>Invokes <c>TryResolveChain(row, asOf, ...)</c> on a compiled table.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="row">The starting row, or null.</param>
    /// <param name="asOf">The evaluation date.</param>
    /// <param name="resolver">The optional external resolver delegate.</param>
    /// <returns>Whether resolution succeeded and the traversed chain steps.</returns>
    static (bool Ok, List<(string TableId, string? Key, object? Value, string? RefersTo)> Chain) TryResolveChainRow(
        Type table,
        object? row,
        DateOnly asOf,
        Func<string, string, DateOnly, (object? Value, string? RefersTo)?>? resolver)
    {
        var rowType = table.GetMethod("EffectiveOn")!.ReturnType.GetGenericArguments()[0];
        var method = table.GetMethods()
            .Single(candidate => candidate.Name == "TryResolveChain" && candidate.GetParameters()[0].ParameterType == rowType);
        var args = new object?[] { row, asOf, null, resolver };
        var ok = (bool)method.Invoke(null, args)!;
        return (ok, ExtractChain(args[2]!));
    }

    /// <summary>Converts a reflected chain enumerable into typed step tuples.</summary>
    /// <param name="chainValue">The reflected chain object.</param>
    /// <returns>The chain steps as typed tuples.</returns>
    static List<(string TableId, string? Key, object? Value, string? RefersTo)> ExtractChain(object chainValue)
    {
        var steps = new List<(string, string?, object?, string?)>();

        foreach (var item in (IEnumerable)chainValue)
        {
            var tuple = (ITuple)item!;
            steps.Add(((string)tuple[0]!, (string?)tuple[1], tuple[2], (string?)tuple[3]));
        }

        return steps;
    }

    /// <summary>Invokes <c>TryResolveValue</c> on a compiled table.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="key">The row key, or null.</param>
    /// <param name="role">The row role, or null.</param>
    /// <param name="asOf">The evaluation date.</param>
    /// <param name="resolver">The optional external resolver delegate.</param>
    /// <returns>The terminal resolved value, or null.</returns>
    static object? TryResolveValue(
        Type table,
        string? key,
        string? role,
        DateOnly asOf,
        Func<string, string, DateOnly, (object? Value, string? RefersTo)?>? resolver) =>
        table.GetMethod("TryResolveValue")!.Invoke(null, [key, role, asOf, resolver]);

    /// <summary>Invokes <c>TryParseRefersTo</c> on a compiled table.</summary>
    /// <param name="table">The compiled table type.</param>
    /// <param name="refersTo">The reference string to parse.</param>
    /// <param name="tableId">Receives the parsed table identifier.</param>
    /// <param name="key">Receives the parsed row key.</param>
    /// <returns>True when parsed; otherwise false.</returns>
    static bool TryParseRefersTo(Type table, string? refersTo, out string tableId, out string key)
    {
        var args = new object?[] { refersTo, null, null };
        var ok = (bool)table.GetMethod("TryParseRefersTo")!.Invoke(null, args)!;
        tableId = (string)args[1]!;
        key = (string)args[2]!;
        return ok;
    }

    /// <summary>Reads the <c>Value</c> property of a compiled table row.</summary>
    /// <param name="row">The row instance, or null.</param>
    /// <returns>The row value, or null.</returns>
    static object? RowValue(object? row) => row?.GetType().GetProperty("Value")!.GetValue(row);

    /// <summary>Reads the <c>Key</c> property of a compiled table row.</summary>
    /// <param name="row">The row instance, or null.</param>
    /// <returns>The row key, or null.</returns>
    static string? RowKey(object? row) => (string?)row?.GetType().GetProperty("Key")!.GetValue(row);

    /// <summary>Isolated load context for compiled rule-table probe assemblies.</summary>
    sealed class ProbeContext : AssemblyLoadContext
    {
        /// <summary>Initializes a new instance of the <see cref="ProbeContext"/> class.</summary>
        public ProbeContext()
            : base("RuleTablesProbe", isCollectible: false)
        {
        }

        /// <inheritdoc />
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (Default.Assemblies.Any(loaded => string.Equals(loaded.GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            var path = Path.Combine(AppContext.BaseDirectory, assemblyName.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}
