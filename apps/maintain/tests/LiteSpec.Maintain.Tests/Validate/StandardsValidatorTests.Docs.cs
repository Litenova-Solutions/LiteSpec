using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;
using LiteSpec.Standards;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Cases that bind the documentation to the tools, the templates, and the index.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>A page cites a finding code the table lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites a finding code the table lacks")]
    public void CitedFindingCodeUnknown() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The model reports `made-up-missing` for an unknown record.\n\n## Standards")),
        [MaintainerDiagnostics.Codes.FindingCodeUnknown]);

    /// <summary>A page cites a finding code the table holds.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites a finding code the table holds")]
    public void CitedFindingCodeKnown() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The model reports `record-invalid` for an unknown record.\n\n## Standards")),
        []);

    /// <summary>A page cites a code that ends in the limit problem word but the table lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites a limit-suffix code the table lacks")]
    public void CitedFindingCodeLimitSuffixUnknown() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The model reports `route-line-limit` for a long route.\n\n## Standards")),
        [MaintainerDiagnostics.Codes.FindingCodeUnknown]);

    /// <summary>A page cites ui audit finding codes the finding code table lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites ui audit finding codes the table lacks")]
    public void CitedUiAuditFindingCodesKnown() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The audit reports `default-locale-mismatch`, `overlay-escape-failed` and `overlay-open-failed` for a rendered page.\n\n## Standards")),
        []);

    /// <summary>A page cites the remaining ui audit finding codes the finding code table lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites the remaining ui audit codes the table lacks")]
    public void CitedUiAuditCodesOutsideTableKnown() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The audit reports `inner-vertical-scrollbar`, `horizontal-overflow`, `raw-text-leak`, `page-console-error`, `overlay-scroll-locked` and `overlay-focus-lost` for a rendered page.\n\n## Standards")),
        []);

    /// <summary>A page cites the reach enum values subject-wide and platform-wide, which are not finding codes.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites the reach enum values subject-wide and platform-wide")]
    public void CitedReachEnumValuesKnown() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "A rule table row states a reach of `subject-wide` or `platform-wide`.\n\n## Standards")),
        []);

    /// <summary>A page cites codes that end in unselected, unlisted, uncited and unbacked problem words the table lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites unselected, unlisted, uncited and unbacked codes the table lacks")]
    public void CitedGhostSuffixCodesUnknown()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The model reports `field-extension-unselected`, `constraint-effect-unlisted`, `constraint-effect-uncited` and `explanation-section-unbacked` for a topic outside its boundary.\n\n## Standards"));
        var result = StandardsValidator.Validate(temp.Path);
        var messages = result.Diagnostics
            .Where(item => item.Relative == "docs/core/topic.md" && item.Code == MaintainerDiagnostics.Codes.FindingCodeUnknown)
            .Select(item => item.Message)
            .ToList();
        Assert.Contains(messages, message => message.Contains("'field-extension-unselected'", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("'constraint-effect-unlisted'", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("'constraint-effect-uncited'", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("'explanation-section-unbacked'", StringComparison.Ordinal));
    }

    /// <summary>A page states a finding code at a level the table does not hold for it.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page states a finding code at the wrong level")]
    public void CitedFindingCodeWrongLevel() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The model reports `record-invalid` (level S) for an unknown record.\n\n## Standards")),
        [MaintainerDiagnostics.Codes.FindingCodeUnknown]);

    /// <summary>A page states a finding code at the level the table holds for it.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page states a finding code at its table level")]
    public void CitedFindingCodeRightLevel() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "The model reports `record-invalid` at level G for an unknown record.\n\n## Standards")),
        []);

    /// <summary>The agent protocol file cites a finding code the table lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "the agent protocol file cites a finding code the table lacks")]
    public void AgentsFileFindingCodeUnknown()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "AGENTS.md", "# Agent Protocol\n\nThe model reports `route-line-limit` for a long route.\n");
        var result = StandardsValidator.Validate(temp.Path);
        Assert.Contains(result.Diagnostics, item => item.Relative == "AGENTS.md" && item.Code == MaintainerDiagnostics.Codes.FindingCodeUnknown);
    }

    /// <summary>The agent protocol file cites an unknown finding code inside its Fuse-generated region, which stays exempt.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "the agent protocol file Fuse region stays exempt from finding code checks")]
    public void AgentsFileFuseRegionFindingExempt()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "AGENTS.md", "# Agent Protocol\n\nThe protocol states one topic.\n\n<!-- fuse:begin -->\nThe tool reports `route-line-limit` for a long route.\n<!-- fuse:end -->\n");
        var result = StandardsValidator.Validate(temp.Path);
        Assert.DoesNotContain(result.Diagnostics, item => item.Relative == "AGENTS.md" && item.Code == MaintainerDiagnostics.Codes.FindingCodeUnknown);
    }

    /// <summary>The agent protocol file cites a template the templates folder lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "the agent protocol file cites a template the templates folder lacks")]
    public void AgentsFileTemplateUnknown()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "AGENTS.md", "# Agent Protocol\n\nStart from `templates/consumer/missing.yaml`.\n");
        var result = StandardsValidator.Validate(temp.Path);
        Assert.Contains(result.Diagnostics, item => item.Relative == "AGENTS.md" && item.Code == MaintainerDiagnostics.Codes.TemplateCitedUnknown);
    }

    /// <summary>A research record names a finding code that was weighed and never adopted.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a research record may name a finding code the table lacks")]
    public void ResearchRecordMayNameUnadoptedCode()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/intent/research/sample-evidence.md", "# Sample Evidence\n\nThe study weighed `made-up-missing` and kept none.\n");
        var result = StandardsValidator.Validate(temp.Path);
        Assert.DoesNotContain(result.Diagnostics, item => item.Relative == "docs/intent/research/sample-evidence.md" && item.Code == MaintainerDiagnostics.Codes.FindingCodeUnknown);
    }

    /// <summary>A Checked by line for the check command names no finding code.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a Checked by line for the check command names no finding code")]
    public void CheckedByCheckWithoutCode() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "`litespec-maintain validate` confirms the topic stays inside its declared boundary.", "`litespec check` confirms the topic stays inside its declared boundary.")),
        [MaintainerDiagnostics.Codes.CheckedByFindingMissing]);

    /// <summary>A Checked by line for the check command names a finding code.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a Checked by line for the check command names a finding code")]
    public void CheckedByCheckWithCode() => Check(
        root =>
        {
            StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "`litespec-maintain validate` confirms the topic stays inside its declared boundary.", "`litespec check` reports `record-invalid` for a topic outside its boundary."));
            StandardsFixture.RebuildIndex(root);
        },
        []);

    /// <summary>The source of a sample command, whose usage text parses the --root, --check and --help options.</summary>
    const string SampleCommandSource = """"
        namespace LiteSpec.Authoring;

        internal static class SampleCommand
        {
            public const string Usage = """
                Usage: litespec-maintain sample [--root <path>] [--check] [--help]

                Checks one sample.
                """;
        }
        """";

    /// <summary>The command page of a sample command, which shows the named option in its Synopsis and Options.</summary>
    /// <param name="command">The command words after <c>litespec-maintain</c>.</param>
    /// <param name="shown">The option the page shows.</param>
    /// <returns>The page text.</returns>
    static string SampleCommandPage(string command, string shown)
    {
        var page = StandardsFixture.ReplaceFirst(StandardsFixture.CommandPage, "`node tools/sample.mjs` runs one sample check.", $"`litespec-maintain {command}` runs one sample check.");
        page = StandardsFixture.ReplaceFirst(page, "node tools/sample.mjs [root]", $"litespec-maintain {command} [--root <path>] [{shown}]");
        page = StandardsFixture.ReplaceFirst(page, "node tools/sample.mjs", $"litespec-maintain {command}");
        return StandardsFixture.ReplaceFirst(page, "## Options\n\nNone.", $"## Options\n\n| Option | Default | Effect |\n|:---|:---|:---|\n| `{shown}` | off | Shows one sample option. |");
    }

    /// <summary>Writes the sample command page, links it from the index, and regenerates the provision index.</summary>
    /// <param name="root">The temporary repository root folder.</param>
    /// <param name="command">The command words after <c>litespec-maintain</c>.</param>
    /// <param name="shown">The option the page shows.</param>
    static void WriteSamplePage(string root, string command, string shown)
    {
        StandardsFixture.Write(root, "docs/maintain/sample.md", SampleCommandPage(command, shown));
        StandardsFixture.Write(root, "docs/README.md", StandardsFixture.Readme(extra: "- [Sample Command](maintain/sample.md)\n"));
        StandardsFixture.RebuildIndex(root);
    }

    /// <summary>A command page shows an option its command does not parse.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a command page shows an option its command does not parse")]
    public void CommandPageShowsUnparsedOption() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/maintain/src/LiteSpec.Maintain", "SampleCommand.cs", SampleCommandSource);
            WriteSamplePage(root, "sample", "--bogus");
        },
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A command page shows only options its command parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a command page shows only options its command parses")]
    public void CommandPageShowsParsedOption() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/maintain/src/LiteSpec.Maintain", "SampleCommand.cs", SampleCommandSource);
            WriteSamplePage(root, "sample", "--check");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A command page names a LiteSpec command that no usage text in source declares.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a command page names a LiteSpec command no usage text declares")]
    public void CommandPageNamesUndeclaredCommand() => Check(
        root =>
        {
            WriteSamplePage(root, "missing", "--root");
        },
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>The command page of a sample LiteSpec command, which shows the named option in its Synopsis and Options.</summary>
    /// <param name="head">The command words the synopsis starts with.</param>
    /// <param name="shown">The option the page shows.</param>
    /// <returns>The page text.</returns>
    static string NamedCommandPage(string head, string shown)
    {
        var page = StandardsFixture.ReplaceFirst(StandardsFixture.CommandPage, "`node tools/sample.mjs` runs one sample check.", $"`{head}` runs one sample check.");
        page = StandardsFixture.ReplaceFirst(page, "node tools/sample.mjs [root]", $"{head} [{shown}]");
        page = StandardsFixture.ReplaceFirst(page, "node tools/sample.mjs", head);
        return StandardsFixture.ReplaceFirst(page, "## Options\n\nNone.", $"## Options\n\n| Option | Default | Effect |\n|:---|:---|:---|\n| `{shown}` | off | Shows one sample option. |");
    }

    /// <summary>Writes the named sample command page, links it from the index, and regenerates the provision index.</summary>
    /// <param name="root">The temporary repository root folder.</param>
    /// <param name="head">The command words the synopsis starts with.</param>
    /// <param name="shown">The option the page shows.</param>
    static void WriteNamedSamplePage(string root, string head, string shown)
    {
        StandardsFixture.Write(root, "docs/maintain/sample.md", NamedCommandPage(head, shown));
        StandardsFixture.Write(root, "docs/README.md", StandardsFixture.Readme(extra: "- [Sample Command](maintain/sample.md)\n"));
        StandardsFixture.RebuildIndex(root);
    }

    /// <summary>Builds the source of a sample command whose named usage constant holds the given usage text.</summary>
    /// <param name="constantName">The usage constant name.</param>
    /// <param name="usageText">The usage text, without its closing fence.</param>
    /// <returns>The source text.</returns>
    static string UsageSource(string constantName, string usageText) =>
        "namespace LiteSpec.Authoring;\n\ninternal static class SampleCommand\n{\n    public const string " + constantName + " = \"\"\"\n" + usageText + "\n        \"\"\";\n}\n";

    /// <summary>A check page shows the design lane option the design usage text parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a check page shows the design lane option")]
    public void CommandPageShowsDesignLaneOption() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli/Design", "DesignCheckCommand.cs", UsageSource("Usage", "        Usage: litespec design check --root <consumer> [--strict]\n\n        Checks one sample."));
            WriteNamedSamplePage(root, "litespec check", "--strict");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A check page shows the design selector the check usage text parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a check page shows the design selector")]
    public void CommandPageShowsDesignSelector() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli", "CliEntry.cs", UsageSource("CheckUsage", "        Usage: litespec check [--design] [--strict] [--root <consumer>]"));
            WriteNamedSamplePage(root, "litespec check", "--design");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A check page shows the semantic selector the check usage text parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a check page shows the semantic selector")]
    public void CommandPageShowsSemanticSelector() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli", "CliEntry.cs", UsageSource("CheckUsage", "        Usage: litespec check --semantic --since <ref> [--root <consumer>]"));
            WriteNamedSamplePage(root, "litespec check", "--semantic");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A record page shows the new subcommand option the new usage text parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a record page shows the new subcommand option")]
    public void CommandPageShowsNewOptionOnRecordPage() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli/RecordEditing", "NewCommand.cs", UsageSource("Usage", "        Usage: litespec new use-case <id> --kind command|query [--root <path>]"));
            WriteNamedSamplePage(root, "litespec record new", "--kind");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A record page shows the rename option the rename usage text parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a record page shows the rename option")]
    public void CommandPageShowsRenameOptionOnRecordPage() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli/RecordEditing", "RenameCommand.cs", UsageSource("Usage", "        Usage: litespec rename <old> <new> [--move] [--root <path>]"));
            WriteNamedSamplePage(root, "litespec record rename", "--move");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A record page shows the rules option the rules usage text parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a record page shows the rules option")]
    public void CommandPageShowsRulesOptionOnRecordPage() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli/Rules", "RulesCommand.cs", UsageSource("Usage", "        Usage: litespec rules [--root <consumer>] <path or record id> [--full] [--all]"));
            WriteNamedSamplePage(root, "litespec record rules", "--full");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A verify page shows the probes lane selector the top-level usage text lists.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a verify page shows the probes lane selector")]
    public void CommandPageShowsVerifyLaneSelector() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli", "CliEntry.cs", UsageSource("Usage", "        Usage: litespec <command> [options]\n\n          check     Run the check (--since <ref>, --review).\n          verify    Run verification (--probes, --adversarial)."));
            WriteNamedSamplePage(root, "litespec verify", "--probes");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A verify page shows the ui lane option the ui audit usage text parses.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a verify page shows the ui lane option")]
    public void CommandPageShowsUiLaneOption() => Check(
        root =>
        {
            StandardsFixture.WriteSource(root, "apps/cli/src/LiteSpec.Cli/Audit", "AuditCommand.cs", UsageSource("Usage", "        Usage: litespec verify --ui --base-url <url> [--routes <file>]"));
            WriteNamedSamplePage(root, "litespec verify", "--routes");
        },
        [],
        [MaintainerDiagnostics.Codes.CommandOptionUnknown]);

    /// <summary>A page cites a template the templates folder lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page cites a template the templates folder lacks")]
    public void CitedTemplateUnknown() => Check(
        root => StandardsFixture.Write(root, "docs/core/topic.md", StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "## Standards", "Start from `templates/consumer/missing.yaml`.\n\n## Standards")),
        [MaintainerDiagnostics.Codes.TemplateCitedUnknown]);

    /// <summary>A page that no index page reaches.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a page that no index page reaches")]
    public void UnindexedPage() => Check(
        root => StandardsFixture.Write(root, "docs/guide/orphan.md", "# Orphan Guide\n\nNo index links this page.\n"),
        [MaintainerDiagnostics.Codes.IndexPageMissing]);

    /// <summary>A packaged file whose path is too long for the tool package.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "a packaged file whose path is too long for the tool package")]
    public void PackagedPathTooLong() => Check(
        root => StandardsFixture.Write(root, "schemas/" + new string('a', 125) + ".yaml", "type: object\n"),
        [MaintainerDiagnostics.Codes.PackagedPathLong]);

    /// <summary>A manifest page without its pin table region is stale.</summary>
    /// <proves>litespec/core/authoring#regenerate-the-provision-index</proves>
    [Fact(DisplayName = "a manifest page without its pin table region is stale")]
    public void ManifestPageWithoutPinRegion() => Check(
        root => StandardsFixture.Write(root, "docs/reference/manifest.md", "# Release Manifest\n\nThe manifest lists the pins.\n"),
        [MaintainerDiagnostics.Codes.ProvisionsStale]);

    /// <summary>The provisions command writes the generated tables, and validate then finds them current.</summary>
    /// <proves>litespec/core/authoring#regenerate-the-provision-index</proves>
    [Fact(DisplayName = "the provisions command writes the generated tables the validator then finds current")]
    public void GeneratedTablesCurrentAfterWrite()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/reference/manifest.md", "# Release Manifest\n\nThe manifest lists the pins.\n\n<!-- generated:manifest-pins -->\n<!-- /generated:manifest-pins -->\n");
        Assert.Equal(0, Cli.Run("provisions", "--root", temp.Path).Status);
        Assert.Equal(0, Cli.Run("provisions", "--check", "--root", temp.Path).Status);
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ProvisionsStale, codes);
    }
}
