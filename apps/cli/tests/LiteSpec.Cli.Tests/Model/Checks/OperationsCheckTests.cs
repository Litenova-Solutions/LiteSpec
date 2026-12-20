using System.Globalization;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the operations checks: alerts, drills, operations files and the alert inventory.</summary>
public sealed class OperationsCheckTests
{
    /// <summary>An alert naming its requirement and runbook reports nothing.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertWithRequirementAndRunbookPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing);

        var check = TestCli.Run("check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("alert-link-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>A Grafana rule named by title reads like a Prometheus rule named by alert.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void TitleNamedRulePasses()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertGrafana);

        var check = TestCli.Run("check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("alert-link-missing", check.Output, StringComparison.Ordinal);
    }

    /// <summary>An alert without a requirement label reports the rule.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertWithoutRequirementLabelReports()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing.Replace("requirement: requirement/performance.list-loans-latency", "requirement:"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", unlinked, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", unlinked, StringComparison.Ordinal);
        Assert.Contains("carries no requirement label", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a missing requirement reports the id.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingNoRequirementReports()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing.Replace("requirement/performance.list-loans-latency", "requirement/performance.no-such-thing"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", unlinked, StringComparison.Ordinal);
        Assert.Contains("requirement/performance.no-such-thing", unlinked, StringComparison.Ordinal);
        Assert.Contains("matches no record", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a functional requirement reports the kind.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingAFunctionalRequirementReports()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing.Replace("requirement/performance.list-loans-latency", "requirement/borrowing.max-active-loans"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("not a quality requirement", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert without a runbook label reports the rule.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertWithoutRunbookLabelReports()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing.Replace("runbook: runbook/slow-listings", "runbook:"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", unlinked, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", unlinked, StringComparison.Ordinal);
        Assert.Contains("carries no runbook label", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a missing runbook reports the id.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingNoRunbookReports()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing.Replace("runbook/slow-listings", "runbook/no-such-runbook"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("runbook/no-such-runbook", unlinked, StringComparison.Ordinal);
        Assert.Contains("matches no record", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert naming a record that is no runbook reports the type.</summary>
    /// <proves>litespec/ext/delivery#name-the-requirement-and-runbook-on-every-alert</proves>
    [Fact]
    public void AlertNamingANonRunbookReports()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing.Replace("runbook: runbook/slow-listings", "runbook: requirement/borrowing.max-active-loans"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var unlinked = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-link-missing]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("not a runbook", unlinked, StringComparison.Ordinal);
    }

    /// <summary>An alert carrying its measure's numbers reports no drift.</summary>
    /// <proves>litespec/ext/delivery#tie-alert-thresholds-to-requirement-measures</proves>
    [Fact]
    public void ThresholdCarryingMeasureNumbersPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing);

        var check = TestCli.Run("check", "--root", temp.Path);

        Assert.True(check.Status == 0, check.Output);
        Assert.DoesNotContain("alert-threshold-drift", check.Output, StringComparison.Ordinal);
    }

    /// <summary>An alert carrying none of its measure's numbers reports blocking drift.</summary>
    /// <proves>litespec/ext/delivery#tie-alert-thresholds-to-requirement-measures</proves>
    [Fact]
    public void ThresholdMissingMeasureNumbersReports()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteWatchedSetup(temp.Path, AlertPassing.Replace("histogram_quantile(0.99, rate(list_loans_seconds_bucket[5m])) > 0.3", "up == 0"));

        var check = TestCli.Run("check", "--root", temp.Path);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[alert-threshold-drift]", StringComparison.Ordinal));

        Assert.Equal(1, check.Status);
        Assert.Contains("[G]", drift, StringComparison.Ordinal);
        Assert.Contains("listing-latency-high", drift, StringComparison.Ordinal);
        Assert.Contains("requirement/performance.list-loans-latency", drift, StringComparison.Ordinal);
    }

    // The latency requirement, the decision it names in basedOn, and the list-loans use case that
    // fulfills it, so the requirement reaches Behavior as every Intent record must.
    internal static void WriteLatencyRequirement(string root)
    {
        WriteRecord(root, ProblemFile, ProblemJson);
        WriteRecord(root, FeatureFile, FeatureJson, RequirementExplanation);
        WriteRecord(root, RequirementFile, RequirementJson);
        WriteRecord(root, OriginFile, OriginJson, OriginExplanation);
        var useCase = Path.Combine(root, ListLoansFile);
        var text = File.ReadAllText(useCase).Replace("\r\n", "\n", StringComparison.Ordinal);
        const string Fulfills = "fulfills:\n- requirement/borrowing.max-active-loans\n";
        File.WriteAllText(useCase, text.Replace(Fulfills, Fulfills + "- requirement/performance.list-loans-latency\n", StringComparison.Ordinal));
    }

    internal static void WriteWatchedSetup(string root, string alert)
    {
        WriteLatencyRequirement(root);
        WriteRecord(root, RunbookFile, RunbookJson);
        WriteRecord(root, DecisionFile, DecisionJson, DecisionExplanation);
        Write(root, AlertFile, alert);
        Write(root, ResultFile, ResultPassing);
        Write(root, CaddyFile, CaddyPassing);
        SelectDelivery(root);
        SetPaths(root, alerts: [AlertDir], operations: [CaddyFile], checkResults: CheckResultsDir);
    }

    /// <summary>Selects the delivery extension, whose alert and runbook codes the layer claim gates.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    internal static void SelectDelivery(string root)
    {
        var projectFile = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(projectFile)!.AsObject();
        project["selectedExtensions"] = new JsonArray(new JsonObject { ["id"] = "delivery", ["criterion"] = "The project runs alerts and runbooks in production." });
        File.WriteAllText(projectFile, project.ToJsonString());
    }

    internal static void SetPaths(string root, string[]? alerts = null, string[]? operations = null, string? checkResults = null)
    {
        var projectFile = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(projectFile)!.AsObject();
        var paths = project["paths"]!.AsObject();

        if (alerts is not null)
        {
            paths["alerts"] = new JsonArray(alerts.Select(alert => JsonValue.Create(alert)).ToArray());
        }

        if (operations is not null)
        {
            paths["operations"] = new JsonArray(operations.Select(entry => JsonValue.Create(entry)).ToArray());
        }

        if (checkResults is not null)
        {
            paths["checkResults"] = checkResults;
        }

        File.WriteAllText(projectFile, project.ToJsonString());
    }

    internal static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    internal static void WriteRecord(string root, string relative, string json, string? explanation = null)
    {
        TestRecords.Write(root, relative, json);

        if (explanation is not null)
        {
            TestRecords.Explain(root, Path.ChangeExtension(relative, ".md"), explanation);
        }
    }

    internal const string ProblemFile = ".litespec/intent/problems/slow-desk-loans/slow-desk-loans.yaml";
    internal const string FeatureFile = ".litespec/intent/problems/slow-desk-loans/features/performance/performance.yaml";
    internal const string RequirementFile = ".litespec/intent/problems/slow-desk-loans/features/performance/requirements/list-loans-latency/list-loans-latency.yaml";
    internal const string ListLoansFile = ".litespec/behavior/modules/lending/aggregates/loans/use-cases/list-loans/list-loans.yaml";
    internal const string RunbookFile = ".litespec/implementation/runbooks/slow-listings/slow-listings.yaml";
    internal const string OriginFile = ".litespec/intent/decisions/0003-term-start-listing/0003-term-start-listing.yaml";

    internal const string DecisionFile = ".litespec/implementation/decisions/0002-loan-index/0002-loan-index.yaml";
    internal const string AlertFile = "deploy/alerts/lending.yaml";
    internal const string AlertDir = "deploy/alerts";
    internal const string ResultFile = ".litespec/proof/checks/2026-11-20-list-loans-load.json";
    internal const string CheckResultsDir = ".litespec/proof/checks";
    internal const string CaddyFile = "deploy/Caddyfile";
    internal const string LimitsFile = ".litespec/implementation/operations/limits.md";
    internal const string WaiverFile = ".litespec/governance/waivers/list-loans-latency-unwatched/list-loans-latency-unwatched.yaml";

    internal const string ProblemJson = """
        {
          "type": "problem",
          "id": "problem/slow-desk-loans",
          "title": "Slow desk loans",
          "summary": "Readers wait at the desk while listings load.",
          "statement": "Readers wait too long for loan listings.",
          "affects": [
            "actor/reader"
          ],
          "failureCases": [
            "A reader waits past a minute for the loan listing at term start."
          ],
          "workaround": "Readers queue at the desk and staff read the loans aloud.",
          "cost": "Each slow listing costs the desk a queue of waiting readers.",
          "resolutionCriteria": [
            "Loan listings answer within 300 milliseconds at p95 during term start."
          ],
          "evidence": [
            {
              "claim": "Readers wait past a minute for the loan listing at term start.",
              "source": "https://example.org/library/desk-log",
              "readOn": "2026-10-01",
              "kind": "reported"
            }
          ]
        }
        """;

    internal const string FeatureJson = """
        {
          "type": "feature",
          "id": "feature/performance",
          "title": "Performance",
          "offering": "Loan listings answer within 300 milliseconds at p95 during term start.",
          "successCriteria": [
            "Readers list loans within 300 milliseconds at p95 during term start."
          ],
          "excludes": [
            "The feature lists loans only, and holds no checkout."
          ]
        }
        """;

    internal const string RequirementJson = """
        {
          "type": "requirement",
          "id": "requirement/performance.list-loans-latency",
          "title": "List loans latency",
          "kind": "quality",
          "statement": "Listing loans answers within 300 milliseconds at p95.",
          "rationale": "Term start floods the listing.",
          "stimulus": "Two hundred readers list their loans in the first hour of the term.",
          "environment": "Normal operation, the search index warm.",
          "response": "Each listing answers from the index.",
          "measure": "Share of listings answered within 300 milliseconds: at least 99 percent.",
          "check": "list-loans-load",
          "basedOn": [
            "decision/0003-term-start-listing",
            "problem/slow-desk-loans"
          ]
        }
        """;

    internal const string RequirementExplanation = """
        # Performance

        Term start floods the loan listing with readers listing at once.
        """;

    internal const string RunbookJson = """
        {
          "type": "runbook",
          "id": "runbook/slow-listings",
          "title": "Slow Listings",
          "trigger": "The listing-latency-high alert fires.",
          "impact": "Readers wait on listings past the promised time.",
          "prerequisites": "Access to the listing dashboard and the search index.",
          "procedure": "Check the index lag. Warm the index. Escalate to the search owner.",
          "verification": "Listings answer within 300 milliseconds again.",
          "recovery": "Roll the index back to its last warm snapshot and rewarm it.",
          "escalation": "Page the search owner when listings stay slow after rewarming."
        }
        """;

    // The product decision the latency requirement names in basedOn.
    internal const string OriginJson = """
        {
          "type": "decision",
          "id": "decision/0003-term-start-listing",
          "title": "Term Start Listing",
          "options": [
            {
              "name": "Answer within 300 milliseconds",
              "pros": "Readers list loans without waiting at term start.",
              "cons": "The listing needs an index."
            }
          ],
          "choice": "Answer within 300 milliseconds",
          "consequences": "The listing reads from an index.",
          "reopenedWhen": "Term start load changes.",
          "context": "Term start floods the loan listing."
        }
        """;

    internal const string OriginExplanation = """
        # Term Start Listing

        Term start is the busiest week of the loan listing.

        ## Context

        Term start floods the loan listing.

        ## Options

        Answer within 300 milliseconds, or queue readers behind a waiting page.

        ## Decision

        Listing loans answers within 300 milliseconds at p95.

        ## Consequences

        The listing keeps one warm index that the loan writes update.

        ## Evidence

        Term start drill, November 2026.

        ## Revisit Conditions

        Term start traffic grows past the drill's load.
        """;

    internal const string DecisionJson = """
        {
          "type": "decision",
          "id": "decision/0002-loan-index",
          "title": "Loan Index",
          "kind": "package",
          "options": [
            {
              "name": "Search index",
              "pros": "Listings read from one warm index.",
              "cons": "The index needs warming after deploys."
            }
          ],
          "choice": "Search index",
          "consequences": "The index needs warming after deploys.",
          "reopenedWhen": "Listing load changes shape.",
          "context": "Listings read loans one by one today.",
          "basedOn": [
            "requirement/performance.list-loans-latency"
          ]
        }
        """;

    internal const string LonelyDecisionJson = """
        {
          "type": "decision",
          "id": "decision/0002-loan-index",
          "title": "Loan Index",
          "kind": "package",
          "options": [
            {
              "name": "Search index",
              "pros": "Listings read from one warm index.",
              "cons": "The index needs warming after deploys."
            }
          ],
          "choice": "Search index",
          "consequences": "The index needs warming after deploys.",
          "reopenedWhen": "Listing load changes shape.",
          "context": "Listings read loans one by one today.",
          "basedOn": [
            "requirement/borrowing.max-active-loans"
          ]
        }
        """;

    internal const string DecisionExplanation = """
        # Loan Index

        The loan index decides how listings find loans.

        ## Context

        Listings read loans one by one today.

        ## Options

        One warm search index, or a read replica beside the loans.

        ## Decision

        Listings read from one warm search index.

        ## Consequences

        Listings read one index that the loan writes keep current.

        ## Evidence

        Term start drill, November 2026.

        ## Revisit Conditions

        Listings slow down past the index's size.
        """;

    internal const string AlertPassing = """
        groups:
          - name: lending
            rules:
              - alert: listing-latency-high
                expr: histogram_quantile(0.99, rate(list_loans_seconds_bucket[5m])) > 0.3
                for: 2m
                labels:
                  requirement: requirement/performance.list-loans-latency
                  runbook: runbook/slow-listings
                  severity: page
                annotations:
                  summary: Listings answer too slowly.
        """;

    internal const string AlertGrafana = """
        apiVersion: 1
        groups:
          - orgId: 1
            name: lending
            folder: Library
            interval: 1m
            rules:
              - title: listing-latency-high
                expr: histogram_quantile(0.99, rate(list_loans_seconds_bucket[5m])) > 0.3
                for: 2m
                labels:
                  requirement: requirement/performance.list-loans-latency
                  runbook: runbook/slow-listings
                  severity: page
        """;

    internal const string ResultPassing = """
        {
          "check": "list-loans-load",
          "passed": true,
          "value": "99.4 percent answered within 300 milliseconds",
          "ranOn": "2026-11-20"
        }
        """;

    internal const string CaddyPassing = """
        # <follows>decision/0002-loan-index</follows>
        # Library serves loans behind one proxy.

        loans.library.example {
            reverse_proxy localhost:8080
        }
        """;

    internal const string CaddyMissing = """
        # Library serves loans behind one proxy.

        loans.library.example {
            reverse_proxy localhost:8080
        }
        """;

    /// <summary>Gets the day ten days from today, in ISO form: inside the 30-day span a gap waiver may claim.</summary>
    internal static string ExpiresSoon => DateOnly.FromDateTime(DateTime.Today).AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Gets the latency waiver record, expiring inside the gap-waiver span from the day the check runs.</summary>
    internal static string WaiverJson => WaiverTemplate.Replace("__EXPIRES__", ExpiresSoon, StringComparison.Ordinal);

    const string WaiverTemplate = """
        {
          "type": "waiver",
          "id": "waiver/list-loans-latency-unwatched",
          "title": "List loans latency unwatched",
          "kind": "gap",
          "waives": [
            "quality-alert-missing"
          ],
          "appliesTo": [
            "requirement/performance.list-loans-latency"
          ],
          "closedBy": [
            "requirement/performance.list-loans-latency"
          ],
          "expiresOn": "__EXPIRES__",
          "reason": "The listing alert ships with the search index.",
          "exitWhen": "The listing-latency-high alert ships and watches the requirement."
        }
        """;

    internal const string WaiverExplanation = """
        # List loans latency unwatched

        Listing latency has no alert yet.
        """;

    internal const string LimitsPage = """
        # Limits

        <!-- generated:alert-inventory -->
        <!-- /generated:alert-inventory -->
        """;
}
