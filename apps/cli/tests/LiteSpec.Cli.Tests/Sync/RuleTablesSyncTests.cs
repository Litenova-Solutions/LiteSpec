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

    /// <summary>Generated EffectiveOn and TryFind helpers filter inclusive dated windows, keys, and roles deterministically.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedEffectiveOnAndTryFindHonorDatedWindowsKeysAndRoles()
    {
        var text = RuleTablesRenderer.RenderDotnet(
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

        var emptyText = RuleTablesRenderer.RenderDotnet(
            new RuleTablesRenderer.RuleTable(
                "rule-table/lending.grace-period",
                "grace-period",
                "Grace days after due date.",
                Unit: null,
                Visibility: "public",
                Rows: []),
            "Library.Lending.Domain.Rulebooks");

        var assembly = CompileTables(text, emptyText);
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
        var text = RuleTablesRenderer.RenderDotnet(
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
        var text = RuleTablesRenderer.RenderDotnet(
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

    /// <summary>Generated RefersTo helpers resolve local and cross-table chains, wire partial calculation hooks, and reject cycles and missing targets.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RefersToResolutionHandlesMultiHopChainsPartialHooksAndRejectsCyclesAndMissingTargets()
    {
        var primaryText = RuleTablesRenderer.RenderDotnet(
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
            "Claimwick.Spending.Domain.Rulebooks");

        var externalText = RuleTablesRenderer.RenderDotnet(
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
            "Claimwick.Spending.Domain.Rulebooks");

        // Hand-written partial class adding arithmetic calculation and cross-table hook.
        const string partialCalculation = """
            #nullable enable
            using System;

            namespace Claimwick.Spending.Domain.Rulebooks;

            public static partial class ApprovalLimitTable
            {
                /// <summary>Computes the multiplied approval limit using resolved lookup values.</summary>
                /// <param name="key">The row key.</param>
                /// <param name="multiplier">The arithmetic multiplier.</param>
                /// <param name="asOf">The evaluation date.</param>
                /// <returns>The calculated limit, or null when lookup fails.</returns>
                public static decimal? ComputeScaledLimit(string key, decimal multiplier, DateOnly asOf)
                {
                    var value = TryResolveValue(key, null, asOf);
                    return value is decimal amount ? amount * multiplier : null;
                }

                static partial void ResolveExternalRefersTo(
                    string tableId,
                    string key,
                    DateOnly asOf,
                    ref object? value,
                    ref string? nextRefersTo,
                    ref bool resolved)
                {
                    if (string.Equals(tableId, EscalationCapTable.RecordId, StringComparison.Ordinal))
                    {
                        var found = EscalationCapTable.TryFind(key, null, asOf);

                        if (found is not null)
                        {
                            value = found.Value;
                            nextRefersTo = found.RefersTo;
                            resolved = true;
                        }
                    }
                }
            }
            """;

        var assembly = CompileTables(primaryText, externalText, partialCalculation);
        var table = assembly.GetType("Claimwick.Spending.Domain.Rulebooks.ApprovalLimitTable")!;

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

        // Cross-table resolution via the compiled partial hook + ping-pong back to origin table (using non-null role).
        var (okCross, crossChain) = TryResolveChain(table, null, "delegated", new DateOnly(2026, 6, 1), resolver: null);
        Assert.True(okCross);
        Assert.Equal(3, crossChain.Count);
        Assert.Equal(Step("rule-table/spending.approval-limit", "external-linked", 0m, "rule-table/spending.escalation-cap#executive"), crossChain[0]);
        Assert.Equal(Step("rule-table/spending.escalation-cap", "executive", 0m, "rule-table/spending.approval-limit#base-cap"), crossChain[1]);
        Assert.Equal(Step("rule-table/spending.approval-limit", "base-cap", 750m, null), crossChain[2]);

        // Partial arithmetic method uses resolved lookup value.
        var scaled = (decimal?)table.GetMethod("ComputeScaledLimit")!.Invoke(null, ["external-linked", 2m, new DateOnly(2026, 6, 1)]);
        Assert.Equal(1500m, scaled);
        Assert.Null(table.GetMethod("ComputeScaledLimit")!.Invoke(null, ["cycle-a", 2m, new DateOnly(2026, 6, 1)]));

        // Cross-table resolution via explicit delegate, including cross-table cycle rejection.
        Func<string, string, DateOnly, (object? Value, string? RefersTo)?> cyclingResolver = (tableId, key, _) =>
            tableId == "rule-table/spending.escalation-cap" && key == "executive"
                ? (0m, "rule-table/spending.approval-limit#external-linked")
                : null;
        var (okCycle, emptyChain) = TryResolveChain(table, "external-linked", null, new DateOnly(2026, 6, 1), cyclingResolver);
        Assert.False(okCycle);
        Assert.Empty(emptyChain);

        // Unresolved external reference where neither delegate nor partial hook resolves the target table fails cleanly.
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
