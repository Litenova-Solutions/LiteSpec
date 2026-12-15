using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves a check whose every finding code belongs to an unclaimed layer does not run, and the findings it would have raised stay absent.</summary>
public sealed class CheckerLayerSkipTests
{
    /// <summary>The Implementation checks a project that claims no Implementation layer skips.</summary>
    private static readonly string[] ImplementationChecksSkipped =
    [
        "ClosedFolderChecks.Run",
        "ReasonlessNameChecks.Run",
        "MarkChecks.Run",
        "Checker.RunAggregateStateParityBridge",
    ];

    /// <summary>The Proof checks a project that claims no Proof layer skips.</summary>
    private static readonly string[] ProofChecksSkipped =
    [
        "ProofChecks.RunUnverified",
        "MeasuredChecks.Run",
    ];

    /// <summary>An intent-and-behavior project runs no Implementation or Proof check, and no timing names a skipped check.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void IntentAndBehaviorProjectSkipsTaggedChecks()
    {
        using var fixture = PrepareWithLayers(implementation: null, proof: null);
        var (model, _) = CheckModel(fixture);

        var ran = Checker.RanCheckNamesOf(model);

        foreach (var name in ImplementationChecksSkipped.Concat(ProofChecksSkipped))
        {
            Assert.DoesNotContain(name, ran);
            Assert.DoesNotContain(name, ModelBuilder.TimingsOf(model).SlowestChecks.Select(entry => entry.Name));
        }

        Assert.Contains("SchemaChecks.Run", ran);
    }

    /// <summary>An intent-and-behavior project reports exactly the findings the all-layers model reports for the codes its claim covers, except a missing HTTP contract, which the behavior check reports only when the Implementation layer is claimed or an http block stands. Holds on the clean fixture and on overlays that break an Any check and a skipped Implementation check.</summary>
    /// <param name="overlay">The broken overlay to apply, or null for the clean fixture.</param>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Theory]
    [InlineData(null)]
    [InlineData("folder-ungrouped")]
    [InlineData("record-invalid")]
    public void SkippedChecksLeaveFindingsUnchanged(string? overlay)
    {
        using var claimed = PrepareWithLayers(implementation: null, proof: null, overlay);
        var (claimedModel, claimedResult) = CheckModel(claimed);

        using var allLayers = ModelFixture.Prepare("large", overlay);
        var (_, allResult) = CheckModel(allLayers);

        var claims = claimedModel.Config.Layers;
        var extensions = claimedModel.Config.Extensions;

        Assert.Equal(
            Describe(allResult.Findings.Where(finding => ExpectedInClaimed(finding, claimedModel, claims, extensions)), allLayers.Path),
            Describe(claimedResult.Findings, claimed.Path));
        Assert.Equal(
            Describe(allResult.Covered.Where(finding => ExpectedInClaimed(finding, claimedModel, claims, extensions)), allLayers.Path),
            Describe(claimedResult.Covered, claimed.Path));

        if (overlay == "folder-ungrouped")
        {
            Assert.DoesNotContain(claimedResult.Findings, finding => finding.Code == "folder-ungrouped");
            Assert.Contains(allResult.Findings, finding => finding.Code == "folder-ungrouped");
        }

        if (overlay == "record-invalid")
        {
            Assert.Contains(claimedResult.Findings, finding => finding.Code == "record-invalid");
            Assert.Contains(
                allResult.Findings,
                finding => finding.Code == "http-contract-missing" && finding.Subject == "use-case/lending.borrow-copy");
            Assert.DoesNotContain(
                claimedResult.Findings,
                finding => finding.Code == "http-contract-missing" && finding.Subject == "use-case/lending.borrow-copy");
        }
    }

    /// <summary>A project claiming every layer runs every tagged check.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void AllLayersProjectRunsTaggedChecks()
    {
        using var fixture = ModelFixture.Prepare("large");
        var (model, _) = CheckModel(fixture);

        var ran = Checker.RanCheckNamesOf(model);

        foreach (var name in ImplementationChecksSkipped.Concat(ProofChecksSkipped))
        {
            Assert.Contains(name, ran);
        }
    }

    /// <summary>A project claiming Implementation under its own practice still runs the Implementation checks, and still skips the Proof checks it does not claim.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void OwnImplementationRunsImplementationChecks()
    {
        using var fixture = PrepareWithLayers(implementation: "own", proof: null);
        var (model, result) = CheckModel(fixture);

        var ran = Checker.RanCheckNamesOf(model);

        Assert.Contains("ClosedFolderChecks.Run", ran);
        Assert.DoesNotContain("ProofChecks.RunUnverified", ran);
        Assert.All(
            result.Findings,
            finding => Assert.True(
                model.Config.Layers.Covers(finding.Code, model.Config.Extensions),
                $"Finding {finding.Code} is not covered by the project's layer claims."));
    }

    /// <summary>Copies the large fixture, applies a broken overlay when one is named, and rewrites its layer claims; a null practice removes the layer claim.</summary>
    /// <param name="implementation">The Implementation practice to claim, or null to claim no Implementation layer.</param>
    /// <param name="proof">The Proof practice to claim, or null to claim no Proof layer.</param>
    /// <param name="overlay">The broken overlay to apply, or null for the clean fixture.</param>
    /// <returns>The prepared fixture folder.</returns>
    private static TempFolder PrepareWithLayers(string? implementation, string? proof, string? overlay = null)
    {
        var fixture = ModelFixture.Prepare("large", overlay);
        var projectFile = Path.Combine(fixture.Path, ".litespec", "project.yaml");
        var lines = File.ReadAllLines(projectFile)
            .Where(line => !IsLayerLine(line, "implementation") && !IsLayerLine(line, "proof"))
            .ToList();
        var behaviorIndex = lines.FindIndex(line => IsLayerLine(line, "behavior"));

        if (proof is not null)
        {
            lines.Insert(behaviorIndex + 1, $"  proof: {proof}");
        }

        if (implementation is not null)
        {
            lines.Insert(behaviorIndex + 1, $"  implementation: {implementation}");
        }

        File.WriteAllLines(projectFile, lines);
        return fixture;
    }

    /// <summary>Whether a project file line claims the named layer.</summary>
    /// <param name="line">The project file line.</param>
    /// <param name="layer">The layer name.</param>
    /// <returns>True when the line claims the layer.</returns>
    private static bool IsLayerLine(string line, string layer) =>
        line.TrimStart().StartsWith($"{layer}:", StringComparison.Ordinal);

    /// <summary>Builds the model of a fixture and runs every check with timings.</summary>
    /// <param name="fixture">The prepared fixture folder.</param>
    /// <returns>The built model and the findings the check reports.</returns>
    private static (ProjectModel Model, (IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) Result) CheckModel(TempFolder fixture)
    {
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        return (model, Checker.Check(model, collectTimings: true));
    }

    /// <summary>Whether an all-layers finding stands in the claimed run: covered by the claims, except a missing HTTP contract finding for a use case with no http block, which the behavior check raises only when the Implementation layer is claimed, so a project claiming no Implementation layer never reports it.</summary>
    /// <param name="finding">The all-layers finding to judge.</param>
    /// <param name="claimedModel">The claimed project model, whose records say whether the finding subject declares an http block.</param>
    /// <param name="claims">The layers the claimed project claims.</param>
    /// <param name="extensions">The extensions the claimed project selects.</param>
    /// <returns>True when the finding stands in the claimed run.</returns>
    private static bool ExpectedInClaimed(Finding finding, ProjectModel claimedModel, LayerClaims claims, IReadOnlyCollection<string> extensions)
    {
        if (!claims.Covers(finding.Code, extensions))
        {
            return false;
        }

        if (claims.Implementation is not null
            || finding.Code != "http-contract-missing"
            || !finding.Message.Contains("declares no http method and route", StringComparison.Ordinal))
        {
            return true;
        }

        var useCase = claimedModel.Records.FirstOrDefault(record =>
            record.Type == RecordTypes.UseCase && record.Id == finding.Subject);

        return useCase is not null
            && useCase.Raw.ValueKind == JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Http, out _);
    }

    /// <summary>Findings as comparable lines: code, root-relative path, line, subject and message.</summary>
    /// <param name="findings">The findings to describe.</param>
    /// <param name="root">The fixture root a finding path is made relative to.</param>
    /// <returns>One line per finding, in order.</returns>
    private static List<string> Describe(IEnumerable<Finding> findings, string root) =>
        findings
            .Select(finding => $"{finding.Code}|{Relative(finding.Path, root)}|{finding.Line}|{finding.Subject}|{finding.Message.Replace(root, "", StringComparison.Ordinal)}")
            .ToList();

    /// <summary>A finding path relative to the fixture root, or the path itself when it sits outside the root.</summary>
    /// <param name="path">The finding path.</param>
    /// <param name="root">The fixture root.</param>
    /// <returns>The relative path.</returns>
    private static string Relative(string path, string root) =>
        path.StartsWith(root, StringComparison.Ordinal) ? path[root.Length..] : path;
}
