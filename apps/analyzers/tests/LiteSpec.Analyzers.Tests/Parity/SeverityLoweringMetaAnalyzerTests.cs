using LiteSpec.Analyzers.Rules.Parity;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Parity;

/// <summary>Tests for LS5019, the analyzer severity lowering meta rule.</summary>
public sealed class SeverityLoweringMetaAnalyzerTests
{
    /// <summary>The minimal project file text carrying the project presence signal.</summary>
    private const string ProjectYaml = "id: project/shop\nlayers:\n  implementation: litespec\n";

    /// <summary>LS5019 reports a rule lowered below error when a project file is present.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 reports a rule lowered below error when a project file is present")]
    public Task ReportsARuleLoweredBelowErrorWhenAProjectFileIsPresent() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5019:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(".litespec/project.yaml", ProjectYaml)],
            editorconfig: "dotnet_diagnostic.LS1001.severity = warning");

    /// <summary>LS5019 reports a rule lowered below error when only the generated model file is present.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 reports a rule lowered below error when only the generated model file is present")]
    public Task ReportsARuleLoweredBelowErrorWhenOnlyTheGeneratedModelFileIsPresent() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5019:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(".litespec/generated/litespec-model.json", "{}")],
            editorconfig: "dotnet_diagnostic.LS1001.severity = warning");

    /// <summary>LS5019 stays silent when the rule severity stays at error.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 stays silent when the rule severity stays at error")]
    public Task StaysSilentWhenTheRuleSeverityStaysAtError() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(".litespec/project.yaml", ProjectYaml)],
            editorconfig: "dotnet_diagnostic.LS1001.severity = error");

    /// <summary>LS5019 stays silent when no severity is lowered.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 stays silent when no severity is lowered")]
    public Task StaysSilentWhenNoSeverityIsLowered() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(".litespec/project.yaml", ProjectYaml)]);

    /// <summary>LS5019 stays silent when no project file is present.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 stays silent when no project file is present")]
    public Task StaysSilentWhenNoProjectFileIsPresent() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [],
            editorconfig: "dotnet_diagnostic.LS1001.severity = warning");

    /// <summary>LS5019 accepts a lowering covered by a live waiver naming the rule.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 accepts a lowering covered by a live waiver naming the rule")]
    public Task AcceptsALoweringCoveredByALiveWaiver() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [
                (".litespec/project.yaml", ProjectYaml),
                (".litespec/governance/waivers/lowered-severity/lowered-severity.yaml", Waiver("LS1001", "2099-01-01")),
            ],
            editorconfig: "dotnet_diagnostic.LS1001.severity = warning");

    /// <summary>LS5019 reports a lowering whose waiver has expired.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 reports a lowering whose waiver has expired")]
    public Task ReportsALoweringWhoseWaiverHasExpired() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5019:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [
                (".litespec/project.yaml", ProjectYaml),
                (".litespec/governance/waivers/lowered-severity/lowered-severity.yaml", Waiver("LS1001", "2000-01-01")),
            ],
            editorconfig: "dotnet_diagnostic.LS1001.severity = warning");

    /// <summary>LS5019 reports a lowering whose waiver names another rule.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 reports a lowering whose waiver names another rule")]
    public Task ReportsALoweringWhoseWaiverNamesAnotherRule() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5019:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [
                (".litespec/project.yaml", ProjectYaml),
                (".litespec/governance/waivers/lowered-severity/lowered-severity.yaml", Waiver("LS1002", "2099-01-01")),
            ],
            editorconfig: "dotnet_diagnostic.LS1001.severity = warning");

    /// <summary>LS5019 reports a rule lowered to silent severity.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5019 reports a rule lowered to silent severity")]
    public Task ReportsARuleLoweredToSilentSeverity() =>
        Verify.AnalyzerWithRecordsAsync<SeverityLoweringMetaAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5019:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(".litespec/project.yaml", ProjectYaml)],
            editorconfig: "dotnet_diagnostic.LS1001.severity = silent");

    /// <summary>Builds one waiver record text naming a rule.</summary>
    /// <param name="ruleId">The analyzer rule identifier the waiver names.</param>
    /// <param name="expiresOn">The waiver expiry date text.</param>
    /// <returns>The waiver record text.</returns>
    private static string Waiver(string ruleId, string expiresOn) =>
        "type: waiver\n"
        + "id: waiver/lowered-severity\n"
        + "kind: gap\n"
        + "waives:\n"
        + "- " + ruleId + "\n"
        + "expiresOn: " + expiresOn + "\n";
}
