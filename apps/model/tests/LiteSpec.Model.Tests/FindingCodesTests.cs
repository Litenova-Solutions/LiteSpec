using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LiteSpec.Model;
using LiteSpec.Model.Tests.Support;

namespace LiteSpec.Model.Tests;

/// <summary>Proves the finding code table holds every code the checkers emit and nothing else, so an unknown or dead code fails the build.</summary>
public sealed class FindingCodesTests
{
    /// <summary>Every mark finding code has a tier.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void MarkCodesHaveTiers()
    {
        var missing = MarkRules.FindingCodes
            .Where(code => !FindingCodes.IsKnown(code))
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>Every code the checkers emit in source has a tier.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void EmittedCodesHaveTiers()
    {
        var emitted = EmittedCodes(RepositoryRoot.Root);
        var missing = emitted
            .Where(code => !FindingCodes.IsKnown(code))
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>Every code in the table is emitted by a check, so the table holds no dead code.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void TableCodesAreEmitted()
    {
        var emitted = QuotedLiterals(RepositoryRoot.Root);
        emitted.UnionWith(MarkRules.FindingCodes);
        var dead = FindingCodes.All
            .Select(row => row.Code)
            .Where(code => !emitted.Contains(code))
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();

        Assert.Empty(dead);
    }

    /// <summary>Every row of the table names its level, meaning and fix, and no code appears twice.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void TableRowsAreCompleteAndUnique()
    {
        Assert.All(FindingCodes.All, row =>
        {
            Assert.Contains(row.Level, new[] { "G", "S", "R" });
            Assert.False(string.IsNullOrWhiteSpace(row.Meaning), row.Code);
            Assert.False(string.IsNullOrWhiteSpace(row.Fix), row.Code);
        });
        Assert.Equal(FindingCodes.All.Count, FindingCodes.All.Select(row => row.Code).Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>No finding code has level A: every code either blocks at G or S, or is reported by model review at R.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void NoCodeHasLevelA()
    {
        var advisory = FindingCodes.All
            .Select(row => row.Code)
            .Where(code => FindingCodes.Of(code).Level == "A")
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();

        Assert.Empty(advisory);
    }

    /// <summary>Each scope and term finding code added for rc.10 carries its contracted tier, layer and trace.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="tier">The tier the code must carry.</param>
    /// <param name="layer">The record layer the code must govern.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("module-reference-undeclared", "G", RecordLayer.Any)]
    [InlineData("tenant-setting-change-missing", "G", RecordLayer.Behavior)]
    [InlineData("on-failure-placement-invalid", "G", RecordLayer.Behavior)]
    [InlineData("rule-table-pack-missing", "G", RecordLayer.Behavior)]
    public void Rc10ScopeFindingCodesHaveTiers(string code, string tier, RecordLayer layer)
    {
        var row = FindingCodes.Of(code);
        Assert.Equal(tier, row.Level);
        Assert.Equal(layer, row.Layer);
        Assert.False(row.Trace);
    }

    /// <summary>Each new Intent finding code carries its contracted tier.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="tier">The tier the code must carry.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("requirement-cites-missing", "G")]
    [InlineData("constraint-unreached", "G")]
    public void NewIntentCodesHaveTiers(string code, string tier)
    {
        Assert.Equal(tier, FindingCodes.Of(code).Level);
    }

    /// <summary>Each new YAML finding code carries its contracted tier.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="tier">The tier the code must carry.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("format-drift", "G")]
    [InlineData("rule-statement-wide", "R")]
    public void NewYamlCodesHaveTiers(string code, string tier)
    {
        Assert.Equal(tier, FindingCodes.Of(code).Level);
    }

    /// <summary>Each YAML finding code about a link between files or records blocks at level G.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("link-direction-invalid")]
    public void YamlLinkCodesAreGeneral(string code)
    {
        Assert.Equal("G", FindingCodes.Of(code).Level);
    }

    /// <summary>Each new Behavior finding code carries its contracted tier.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="tier">The tier the code must carry.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("job-name-invalid", "G")]
    [InlineData("reaction-unimplemented", "S")]
    [InlineData("job-unimplemented", "S")]
    [InlineData("atomicity-drift", "G")]
    [InlineData("atomicity-invalid", "G")]
    [InlineData("rule-sibling-uncited", "R")]
    [InlineData("exercises-uncited", "G")]
    [InlineData("refusal-next-step-unknown", "G")]
    [InlineData("guard-module-foreign", "G")]
    [InlineData("command-target-invalid", "G")]
    [InlineData("command-consumer-missing", "G")]
    [InlineData("command-edge-invalid", "G")]
    [InlineData("use-case-writes-invalid", "G")]
    [InlineData("idempotency-key-uncarried", "G")]
    [InlineData("module-event-unused", "G")]
    [InlineData("enforcement-job-unreached", "G")]
    [InlineData("scenario-result-unknown", "G")]
    public void NewBehaviorCodesHaveTiers(string code, string tier)
    {
        Assert.Equal(tier, FindingCodes.Of(code).Level);
    }

    /// <summary>Each heuristic prose or naming finding code reports at review level, so it never blocks the check.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="tier">The tier the code must carry.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("term-missing", "R")]
    [InlineData("rule-sibling-uncited", "R")]
    [InlineData("rule-name-invalid", "R")]
    public void HeuristicCodesHaveReviewTiers(string code, string tier)
    {
        Assert.Equal(tier, FindingCodes.Of(code).Level);
    }

    /// <summary>Each new Proof and Governance finding code carries its contracted tier.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="tier">The tier the code must carry.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("waiver-expired", "G")]
    [InlineData("waiver-invalid", "G")]
    [InlineData("use-case-unverified", "S")]
    [InlineData("proof-invalid", "S")]
    public void NewGovernanceCodesHaveTiers(string code, string tier)
    {
        Assert.Equal(tier, FindingCodes.Of(code).Level);
    }

    /// <summary>Each code states the record layer it governs, whether it ties that layer to the records, and the extension that adds it.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <param name="layer">The record layer the code must govern.</param>
    /// <param name="trace">Whether the code must tie its layer to the records.</param>
    /// <param name="extension">The extension the code must name, or null for a core code.</param>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Theory]
    [InlineData("intent-unreached", RecordLayer.Behavior, false, null)]
    [InlineData("mark-missing", RecordLayer.Implementation, true, null)]
    [InlineData("code-placement-drift", RecordLayer.Implementation, false, null)]
    [InlineData("use-case-unverified", RecordLayer.Proof, true, null)]
    [InlineData("ui-route-suite-missing", RecordLayer.Proof, false, null)]
    [InlineData("ui-i18n-locale-missing", RecordLayer.Implementation, false, null)]
    [InlineData("ui-i18n-key-missing", RecordLayer.Implementation, false, null)]
    [InlineData("ui-i18n-key-duplicate", RecordLayer.Implementation, false, null)]
    [InlineData("ui-i18n-key-unknown", RecordLayer.Implementation, false, null)]
    [InlineData("ui-i18n-key-wide", RecordLayer.Implementation, false, null)]
    [InlineData("record-invalid", RecordLayer.Any, false, null)]
    [InlineData("quality-alert-missing", RecordLayer.Any, false, "delivery")]
    [InlineData("alert-link-missing", RecordLayer.Any, false, "delivery")]
    [InlineData("audit-missing", RecordLayer.Behavior, false, null)]
    [InlineData("statement-measure-missing", RecordLayer.Proof, false, null)]
    [InlineData("rule-sibling-uncited", RecordLayer.Behavior, false, null)]
    [InlineData("exercises-uncited", RecordLayer.Behavior, false, null)]
    [InlineData("refusal-next-step-unknown", RecordLayer.Behavior, false, null)]
    [InlineData("guard-module-foreign", RecordLayer.Behavior, false, null)]
    [InlineData("command-target-invalid", RecordLayer.Behavior, false, null)]
    [InlineData("command-consumer-missing", RecordLayer.Behavior, false, null)]
    [InlineData("command-edge-invalid", RecordLayer.Behavior, false, null)]
    [InlineData("use-case-writes-invalid", RecordLayer.Behavior, false, null)]
    [InlineData("idempotency-key-uncarried", RecordLayer.Behavior, false, null)]
    [InlineData("module-event-unused", RecordLayer.Behavior, false, null)]
    [InlineData("enforcement-job-unreached", RecordLayer.Behavior, false, null)]
    [InlineData("scenario-result-unknown", RecordLayer.Behavior, false, null)]
    [InlineData("link-direction-invalid", RecordLayer.Any, false, null)]
    [InlineData("folder-ungrouped", RecordLayer.Implementation, false, null)]
    [InlineData("tenant-reason-missing", RecordLayer.Behavior, false, null)]
    [InlineData("refusal-catalog-drift", RecordLayer.Implementation, true, null)]
    [InlineData("policy-undeclared", RecordLayer.Implementation, true, null)]
    [InlineData("frontend-refusal-unknown", RecordLayer.Implementation, true, null)]
    [InlineData("frontend-permission-unknown", RecordLayer.Implementation, true, null)]
    [InlineData("openapi-contract-drift", RecordLayer.Implementation, true, null)]
    [InlineData("screen-command-limit", RecordLayer.Behavior, false, null)]
    [InlineData("mcp-tool-unmounted", RecordLayer.Implementation, true, "ai-mcp")]
    [InlineData("sync-suppressed", RecordLayer.Implementation, false, null)]
    [InlineData("generated-partial-unauthorized", RecordLayer.Implementation, false, null)]
    public void CodesStateTheirLayerTraceAndExtension(string code, RecordLayer layer, bool trace, string? extension)
    {
        var row = FindingCodes.Of(code);

        Assert.Equal(layer, row.Layer);
        Assert.Equal(trace, row.Trace);
        Assert.Equal(extension, row.Extension);
    }

    /// <summary>Each sync suppression code blocks at level S on the implementation layer.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void SyncSuppressionCodesBlockAtLevelS()
    {
        Assert.Equal("S", FindingCodes.Of("sync-suppressed").Level);
        Assert.Equal(RecordLayer.Implementation, FindingCodes.Of("sync-suppressed").Layer);
        Assert.Equal("S", FindingCodes.Of("generated-partial-unauthorized").Level);
        Assert.Equal(RecordLayer.Implementation, FindingCodes.Of("generated-partial-unauthorized").Layer);
    }

    /// <summary>The backend folder drift code blocks where its reader is qualified.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void MarkFolderDriftCodeIsStack()
    {
        Assert.Equal("S", FindingCodes.Of("mark-folder-drift").Level);
    }

    /// <summary>Each rendered-page failure code blocks at level G on the implementation layer.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Theory]
    [InlineData("page-request-failed")]
    [InlineData("page-exception-unhandled")]
    public void RenderedPageFailureCodesBlock(string code)
    {
        var row = FindingCodes.Of(code);

        Assert.Equal("G", row.Level);
        Assert.Equal(RecordLayer.Implementation, row.Layer);
        Assert.False(row.Trace);
    }

    /// <summary>Every finding code reads subject-problem with one of the problem words.</summary>
    /// <proves>litespec/core/language#name-each-finding-code-by-subject-and-problem</proves>
    [Fact]
    public void CodesFollowSubjectProblemGrammar()
    {
        var bad = FindingCodes.All.Select(row => row.Code)
            .Where(code => !FollowsGrammar(code))
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();

        Assert.Empty(bad);
    }

    /// <summary>Every literal a checker passes as a finding code, across the CLI and model sources.</summary>
    /// <param name="repository">The path of the repository root.</param>
    /// <returns>The emitted finding codes in ordinal order.</returns>
    static IReadOnlyList<string> EmittedCodes(string repository)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var root in new[] { Path.Combine(repository, "apps", "cli", "src"), Path.Combine(repository, "apps", "model", "src") })
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (Match match in EmittedCode().Matches(File.ReadAllText(file)))
                {
                    found.Add(match.Groups["code"].Value);
                }
            }
        }

        return found.ToList();
    }

    /// <summary>Whether the code ends with one of the problem words of the finding-code grammar.</summary>
    /// <param name="code">The finding code under test.</param>
    /// <returns>True when the code follows the subject-problem grammar; otherwise false.</returns>
    static bool FollowsGrammar(string code)
    {
        return ProblemWords.Any(word => code.Length > word.Length + 1 && code.EndsWith("-" + word, StringComparison.Ordinal));
    }

    /// <summary>Gets the problem words of the finding-code grammar: the problem-word table on the record language page, with the v7 contract's new words.</summary>
    static HashSet<string> ProblemWords { get; } = new(StringComparer.Ordinal)
    {
        "missing", "unknown", "undeclared", "unrecorded", "unimplemented", "unreached",
        "drift", "invalid", "duplicate", "expired", "unverified", "break",
        "orphaned", "bare", "unused", "unlisted", "uncited", "unchanged",
        "foreign", "uncarried", "unexercised", "unhandled", "vague", "wide", "written",
        "unreachable", "alias", "failed", "dead-end", "unselected", "unbacked", "ungrouped", "unreserved",
        "shown", "limit", "unmounted", "unresolved",
        "small", "scale", "doubled", "repeated", "count", "zone", "height", "oversized",
        "unwaived", "uncaught", "unproduced", "mismatch", "disabled", "unscoped", "incomplete", "suppressed", "unauthorized", "file",
        "unreasoned", "activated", "degraded",
    };

    /// <summary>Every quoted kebab-case literal in the CLI, model and analyzer sources, outside the code table itself, including the browser scripts the CLI embeds, which emit the rendered-page codes.</summary>
    /// <param name="repository">The path of the repository root.</param>
    /// <returns>The literals found.</returns>
    static HashSet<string> QuotedLiterals(string repository)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);

        foreach (var root in new[] { "cli", "model", "analyzers" }.Select(app => Path.Combine(repository, "apps", app, "src")))
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".js", StringComparison.Ordinal)))
            {
                var name = Path.GetFileName(file);

                if (name is "FindingCodes.cs" or "FindingCode.cs"
                    || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (Match match in QuotedCode().Matches(File.ReadAllText(file)))
                {
                    found.Add(match.Groups["code"].Value);
                }
            }
        }

        return found;
    }

    static Regex QuotedCode() =>
        new("[\"'](?<code>[a-z0-9]+(?:-[a-z0-9]+)+)[\"']", RegexOptions.Compiled);

    static Regex EmittedCode() =>
        new("(?:new Finding\\(|Tiered\\()\"(?<code>[a-z0-9]+(?:-[a-z0-9]+)+)\"", RegexOptions.Compiled);

}
