using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves the intent provenance review flags ungrounded research, orphaned intent and uncited decisions as advisories only.</summary>
/// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
public sealed class IntentProvenanceReviewTests
{
    /// <summary>Grounded Intent Graph Reports No Advisories.</summary>
    [Fact]
    public void GroundedIntentGraphReportsNoAdvisories()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"dated": true, "sources": [{"url": "https://example.com/loan-study", "name": "example-loan-study"}]}"""),
            TestModel.Record("problem", "problem/reader-delay", FileOf(temp.Path, "problem.yaml"), """{"statement": "Readers wait for a copy."}"""),
            TestModel.Record("goal", "goal/open-access", FileOf(temp.Path, "goal.yaml"), """{"statement": "Readers reach the catalog."}"""),
            TestModel.Record("feature", "feature/renew-online", FileOf(temp.Path, "feature.yaml"), """{"offering": "Renew a loan online."}"""),
            TestModel.Record("flow", "flow/place-hold", FileOf(temp.Path, "flow.yaml"), """{"solves": ["problem/reader-delay"], "serves": ["goal/open-access"]}"""),
            TestModel.Record("use-case", "use-case/lending.renew-loan", FileOf(temp.Path, "case.yaml"), """{"kind": "command", "steps": [{"cites": ["feature/renew-online"]}]}"""),
            Decision(temp.Path, """{"options": [{"name": "21 days", "pros": "Turns over fast.", "cons": "Holds wait."}], "choice": "21 days"}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Undated And Unsourced Research Reports.</summary>
    [Fact]
    public void UndatedAndUnsourcedResearchReports()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"question": "How long do libraries lend?", "conclusion": "Two to four weeks."}"""));

        var advisory = Assert.Single(IntentProvenanceReview.Evaluate(model, temp.Path));
        Assert.Equal("research/loan-periods", advisory.Id);
        Assert.EndsWith("research.yaml", advisory.File.Replace('\\', '/'), StringComparison.Ordinal);
        Assert.Contains("no date", advisory.Reason, StringComparison.Ordinal);
        Assert.Contains("no source citation", advisory.Reason, StringComparison.Ordinal);
    }

    /// <summary>Dated But Unsourced Research Passes.</summary>
    [Fact]
    public void DatedButUnsourcedResearchPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"dated": true}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Sourced But Undated Research Passes.</summary>
    [Fact]
    public void SourcedButUndatedResearchPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"source": "City library survey, spring count."}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Dated Research With A Date Value Passes.</summary>
    [Fact]
    public void DatedResearchWithDateValuePasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"date": "2026-01-15"}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Undated Research With A Path Source Passes.</summary>
    [Fact]
    public void UndatedResearchWithPathSourcePasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"sources": [{"name": "example-loan-study", "path": "research/loan-study.md"}]}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Undated Research With A Name Only Source Entry Reports.</summary>
    [Fact]
    public void UndatedResearchWithNameOnlySourceEntryReports()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"sources": [{"name": "example-loan-study"}]}"""));

        var advisory = Assert.Single(IntentProvenanceReview.Evaluate(model, temp.Path));
        Assert.Equal("research/loan-periods", advisory.Id);
        Assert.Contains("no source citation", advisory.Reason, StringComparison.Ordinal);
    }

    /// <summary>Undated Research Whose Finding Names A Source Without A Target Reports.</summary>
    [Fact]
    public void UndatedResearchWhoseFindingNamesSourceWithoutTargetReports()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var findingOnly = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"findings": [{"statement": "Loans run two to four weeks.", "sources": ["example-loan-study"]}]}"""));

        Assert.Single(IntentProvenanceReview.Evaluate(findingOnly, temp.Path));

        var nameOnlyHeld = TestModel.Model(
            TestModel.Config(temp.Path),
            Research(temp.Path, "research/loan-periods", """{"sources": [{"name": "example-loan-study"}], "findings": [{"statement": "Loans run two to four weeks.", "sources": ["example-loan-study"]}]}"""));

        Assert.Single(IntentProvenanceReview.Evaluate(nameOnlyHeld, temp.Path));
    }

    /// <summary>Orphaned Feature Reports.</summary>
    [Fact]
    public void OrphanedFeatureReports()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("feature", "feature/renew-online", FileOf(temp.Path, "feature.yaml"), """{"offering": "Renew a loan online."}"""),
            TestModel.Record("goal", "goal/open-access", FileOf(temp.Path, "goal.yaml"), """{"statement": "Readers reach the catalog."}"""));

        var advisories = IntentProvenanceReview.Evaluate(model, temp.Path);
        Assert.Contains(advisories, advisory => advisory.Id == "feature/renew-online" && advisory.Reason.Contains("no link to or from any behavior record", StringComparison.Ordinal));
        Assert.Contains(advisories, advisory => advisory.Id == "goal/open-access");
    }

    /// <summary>Problem Linked Only To Intent Records Reports, And A Behavior Link Clears It.</summary>
    [Fact]
    public void ProblemLinkedOnlyToIntentReportsAndBehaviorLinkClearsIt()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var orphan = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("problem", "problem/reader-delay", FileOf(temp.Path, "problem.yaml"), """{"basedOn": ["research/loan-periods"]}"""),
            Research(temp.Path, "research/loan-periods", """{"dated": true}"""));

        Assert.Contains(IntentProvenanceReview.Evaluate(orphan, temp.Path), advisory => advisory.Id == "problem/reader-delay");

        var linked = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("problem", "problem/reader-delay", FileOf(temp.Path, "problem.yaml"), """{}"""),
            TestModel.Record("flow", "flow/place-hold", FileOf(temp.Path, "flow.yaml"), """{"solves": ["problem/reader-delay"]}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(linked, temp.Path));
    }

    /// <summary>Problem And Goal Grounded Transitively Through Feature And Requirement To A Use Case Pass.</summary>
    [Fact]
    public void ProblemAndGoalGroundedTransitivelyThroughFeatureAndRequirementToUseCasePass()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("problem", "problem/reader-delay", FileOf(temp.Path, "problem.yaml"), """{}"""),
            TestModel.Record("goal", "goal/open-access", FileOf(temp.Path, "goal.yaml"), """{}"""),
            TestModel.Record("feature", "feature/renew-online", FileOf(temp.Path, "feature.yaml"), """{"solves": ["problem/reader-delay"], "advances": ["goal/open-access"]}"""),
            TestModel.Record("requirement", "requirement/lending.renew-online", FileOf(temp.Path, "requirement.yaml"), """{"basedOn": ["feature/renew-online"]}"""),
            TestModel.Record("use-case", "use-case/lending.renew-loan", FileOf(temp.Path, "case.yaml"), """{"kind": "command", "fulfills": ["requirement/lending.renew-online"]}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Feature Grounded Transitively Through A Requirement To A Process Passes.</summary>
    [Fact]
    public void FeatureGroundedTransitivelyThroughRequirementToProcessPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("feature", "feature/renew-online", FileOf(temp.Path, "feature.yaml"), """{}"""),
            TestModel.Record("requirement", "requirement/lending.renew-online", FileOf(temp.Path, "requirement.yaml"), """{"basedOn": ["feature/renew-online"]}"""),
            TestModel.Record("process", "process/lending.return-process", FileOf(temp.Path, "process.yaml"), """{"basedOn": ["requirement/lending.renew-online"]}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Problem Grounded Through Its Folder Feature And Held Requirement To A Screen Passes.</summary>
    [Fact]
    public void ProblemGroundedThroughFolderFeatureAndHeldRequirementToScreenPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var featureFile = Path.Combine(temp.Path, "problems", "reader-delay", "features", "renew-online", "renew-online.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("problem", "problem/reader-delay", FileOf(temp.Path, "problem.yaml"), """{}"""),
            TestModel.Record("feature", "feature/renew-online", featureFile, """{}"""),
            TestModel.Record("requirement", "requirement/renew-online.loan-period", FileOf(temp.Path, "requirement.yaml"), """{}"""),
            TestModel.Record("screen", "screen/lending.renew-loan", FileOf(temp.Path, "screen.yaml"), """{"fulfills": ["requirement/renew-online.loan-period"]}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Intent Chain That Never Reaches A Behavior Record Still Reports.</summary>
    [Fact]
    public void IntentChainThatNeverReachesBehaviorRecordStillReports()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var ungrounded = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("problem", "problem/reader-delay", FileOf(temp.Path, "problem.yaml"), """{"basedOn": ["research/loan-periods"]}"""),
            TestModel.Record("feature", "feature/renew-online", FileOf(temp.Path, "feature.yaml"), """{"solves": ["problem/reader-delay"]}"""),
            TestModel.Record("requirement", "requirement/lending.renew-online", FileOf(temp.Path, "requirement.yaml"), """{"basedOn": ["feature/renew-online", "research/loan-periods"]}"""),
            Research(temp.Path, "research/loan-periods", """{"dated": true}"""));

        var advisories = IntentProvenanceReview.Evaluate(ungrounded, temp.Path);
        Assert.Contains(advisories, advisory => advisory.Id == "problem/reader-delay");
        Assert.Contains(advisories, advisory => advisory.Id == "feature/renew-online");
        Assert.DoesNotContain(advisories, advisory => advisory.Id == "research/loan-periods");

        var bridgedOnlyByResearch = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("problem", "problem/reader-delay", FileOf(temp.Path, "problem.yaml"), """{"basedOn": ["research/loan-periods"]}"""),
            Research(temp.Path, "research/loan-periods", """{"dated": true}"""),
            TestModel.Record("requirement", "requirement/lending.renew-online", FileOf(temp.Path, "requirement.yaml"), """{"basedOn": ["research/loan-periods"]}"""),
            TestModel.Record("use-case", "use-case/lending.renew-loan", FileOf(temp.Path, "case.yaml"), """{"kind": "command", "fulfills": ["requirement/lending.renew-online"]}"""));

        Assert.Contains(IntentProvenanceReview.Evaluate(bridgedOnlyByResearch, temp.Path), advisory => advisory.Id == "problem/reader-delay");
    }

    /// <summary>Decision With No Rationale Or Alternatives And No Citation Reports.</summary>
    [Fact]
    public void DecisionWithNoRationaleOrAlternativesAndNoCitationReports()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"choice": "21 days"}"""));

        var advisory = Assert.Single(IntentProvenanceReview.Evaluate(model, temp.Path));
        Assert.Equal("decision/0001-loan-period", advisory.Id);
        Assert.Contains("no rationale or alternatives", advisory.Reason, StringComparison.Ordinal);
        Assert.Contains("no code follows mark and no record", advisory.Reason, StringComparison.Ordinal);
    }

    /// <summary>Decision With Alternatives And No Citation Passes.</summary>
    [Fact]
    public void DecisionWithAlternativesAndNoCitationPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"options": [{"name": "21 days", "pros": "Turns over fast.", "cons": "Holds wait."}], "choice": "21 days"}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Decision With Only Empty Options Or Alternatives Entries And No Citation Reports.</summary>
    [Fact]
    public void DecisionWithOnlyEmptyOptionsOrAlternativesEntriesAndNoCitationReports()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var emptyOptions = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"options": [{}], "choice": "21 days"}"""));

        Assert.Single(IntentProvenanceReview.Evaluate(emptyOptions, temp.Path));

        var emptyAlternatives = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"alternatives": [""], "choice": "21 days"}"""));

        Assert.Single(IntentProvenanceReview.Evaluate(emptyAlternatives, temp.Path));

        var blankNameOptions = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"options": [{"name": " "}], "choice": "21 days"}"""));

        Assert.Single(IntentProvenanceReview.Evaluate(blankNameOptions, temp.Path));

        var mixedOptions = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"options": [{}, {"name": "21 days", "pros": "Turns over fast.", "cons": "Holds wait."}], "choice": "21 days"}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(mixedOptions, temp.Path));
    }

    /// <summary>Decision With Rationale And No Citation Passes.</summary>
    [Fact]
    public void DecisionWithRationaleAndNoCitationPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"rationale": "Readers renew once a month, so three weeks covers one cycle.", "choice": "21 days"}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Decision With No Rationale But A Code Follows Mark Passes.</summary>
    [Fact]
    public void DecisionWithNoRationaleButFollowsMarkPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"choice": "21 days"}"""));
        var file = Path.Combine(temp.Path, "Handler.cs");
        model.Code.Elements.Add(new MarkedElement(
            CodeKind.Handler,
            "RenewLoanHandler",
            null,
            file,
            1,
            [new CodeMark("decision/0001-loan-period", MarkStyle.Xml, MarkVerb.Follows, file, 1)],
            false));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Decision With No Rationale But Cited By A Record Passes.</summary>
    [Fact]
    public void DecisionWithNoRationaleButCitedByRecordPasses()
    {
        using var temp = TestCli.Temp("intent-provenance");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Decision(temp.Path, """{"choice": "21 days"}"""),
            TestModel.Record("requirement", "requirement/lending.loan-period", FileOf(temp.Path, "requirement.yaml"), """{"basedOn": ["decision/0001-loan-period"]}"""));

        Assert.Empty(IntentProvenanceReview.Evaluate(model, temp.Path));
    }

    /// <summary>Review Intent Json Writes Advisories With Id, File And Reason.</summary>
    [Fact]
    public void ReviewIntentJsonWritesAdvisoriesWithIdFileAndReason()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--intent", "--format", "json");

        Assert.Equal(0, result.Status);
        var parsed = (JsonObject)JsonNode.Parse(result.Stdout)!;
        var advisories = parsed["intentProvenance"]!.AsArray();
        Assert.All(advisories, node =>
        {
            var advisory = (JsonObject)node!;
            Assert.False(string.IsNullOrWhiteSpace((string?)advisory["id"]));
            Assert.False(string.IsNullOrWhiteSpace((string?)advisory["file"]));
            Assert.False(string.IsNullOrWhiteSpace((string?)advisory["reason"]));
        });
    }

    /// <summary>Review Plain Json Includes Intent Provenance Advisories.</summary>
    [Fact]
    public void ReviewPlainJsonIncludesIntentProvenanceAdvisories()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--format", "json");

        Assert.Equal(0, result.Status);
        var parsed = (JsonObject)JsonNode.Parse(result.Stdout)!;
        var advisories = parsed["intentProvenance"]!.AsArray();
        Assert.All(advisories, node =>
        {
            var advisory = (JsonObject)node!;
            Assert.False(string.IsNullOrWhiteSpace((string?)advisory["id"]));
            Assert.False(string.IsNullOrWhiteSpace((string?)advisory["file"]));
            Assert.False(string.IsNullOrWhiteSpace((string?)advisory["reason"]));
        });
    }

    /// <summary>Review Intent Text Lists Advisories And Never Blocks.</summary>
    [Fact]
    public void ReviewIntentTextListsAdvisoriesAndNeverBlocks()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--intent");

        Assert.Equal(0, result.Status);
        Assert.Contains("intent provenance advisories, 0 blocking.", result.Output, StringComparison.Ordinal);
    }

    /// <summary>One research record at the file.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="id">The research identifier.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The research record.</returns>
    static Record Research(string root, string id, string json) =>
        TestModel.Record("research", id, FileOf(root, "research.yaml"), json);

    /// <summary>One decision record at the file.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The decision record.</returns>
    static Record Decision(string root, string json) =>
        TestModel.Record("decision", "decision/0001-loan-period", FileOf(root, "decision.yaml"), json);

    /// <summary>The fixture file path for one record.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The file name.</param>
    /// <returns>The full file path.</returns>
    static string FileOf(string root, string name) => Path.Combine(root, name);
}
