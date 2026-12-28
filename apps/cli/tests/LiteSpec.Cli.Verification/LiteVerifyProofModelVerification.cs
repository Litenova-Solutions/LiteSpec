using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet.Scenarios;

namespace LiteSpec.Cli.Verification;

/// <summary>Verifies NativeAOT LiteVerify JSON report ingestion and Contract-to-Primitive CLI proof checks.</summary>
public sealed class LiteVerifyProofModelVerification
{
    /// <summary>Verifies <see cref="LiteVerifyReportReader" /> ingests schema v1 JSON reports, falsification outcomes, and proves tags.</summary>
    [Test]
    public static void LiteVerifyReportReaderIngestsStructuredJsonReport()
    {
        var root = CreateTempWorkspace();
        try
        {
            var resultsDir = Path.Combine(root, "TestResults");
            Directory.CreateDirectory(resultsDir);
            File.WriteAllText(
                Path.Combine(resultsDir, "spending.liteverify.json"),
                """
                {
                  "schemaVersion": 1,
                  "generatedAtUtc": "2026-12-28T10:15:00.0000000Z",
                  "assembly": "Claimwick.Spending.Verification",
                  "summary": {
                    "total": 2,
                    "passed": 1,
                    "failed": 0,
                    "skipped": 0,
                    "falsified": 1,
                    "refuted": 0
                  },
                  "results": [
                    {
                      "id": "Claimwick.Spending.Verification.Theorems.VatTheorems.VatIsNonNegative",
                      "displayName": "VatIsNonNegative",
                      "kind": "Theorem",
                      "tags": ["proves:rule/spending/vat-rounding"],
                      "assembly": "Claimwick.Spending.Verification",
                      "namespace": "Claimwick.Spending.Verification.Theorems",
                      "typeName": "VatTheorems",
                      "methodName": "VatIsNonNegative",
                      "isolationMode": "None",
                      "fixtureType": null,
                      "runs": 1,
                      "maxSteps": 0,
                      "rootSeed": null,
                      "durationMs": 4.2,
                      "outcome": "Passed",
                      "summary": "proved",
                      "message": null,
                      "shrinkSteps": 0,
                      "traceLines": [],
                      "counterexample": null,
                      "location": { "file": "VatTheorems.cs", "line": 12 }
                    },
                    {
                      "id": "Claimwick.Spending.Verification.Properties.VatProperties.VatMatchesFormula",
                      "displayName": "VatMatchesFormula",
                      "kind": "Property",
                      "tags": ["proves:rule/spending/vat-rounding"],
                      "assembly": "Claimwick.Spending.Verification",
                      "namespace": "Claimwick.Spending.Verification.Properties",
                      "typeName": "VatProperties",
                      "methodName": "VatMatchesFormula",
                      "isolationMode": "None",
                      "fixtureType": null,
                      "runs": 200,
                      "maxSteps": 0,
                      "rootSeed": "0x1234",
                      "durationMs": 12.5,
                      "outcome": "Falsified",
                      "summary": "counterexample found",
                      "message": "expected 10",
                      "shrinkSteps": 4,
                      "traceLines": [],
                      "counterexample": { "amount": "100" },
                      "location": { "file": "VatProperties.cs", "line": 22 }
                    }
                  ]
                }
                """);

            var config = ConsumerConfig.Load(root);
            var reader = new LiteVerifyReportReader();
            var run = reader.Read(config);

            Expect.That(run).IsNotNull();
            Expect.That(run!.Total).IsEqualTo(2);
            Expect.That(run.Passed).IsEqualTo(1);
            Expect.That(run.Failed).IsEqualTo(1);
            Expect.That(run.Date).IsEqualTo("2026-12-28");
            Expect.That(run.OutcomeByMethod["Claimwick.Spending.Verification.Theorems.VatTheorems.VatIsNonNegative"]).IsEqualTo("Passed");
            Expect.That(run.OutcomeByMethod["Claimwick.Spending.Verification.Properties.VatProperties.VatMatchesFormula"]).IsEqualTo("Failed");
            Expect.That(run.OutcomeByScenario["rule/spending/vat-rounding"]).IsEqualTo("Failed");

            var propRecord = run.LiteVerifyByMethod["Claimwick.Spending.Verification.Properties.VatProperties.VatMatchesFormula"];
            Expect.That(propRecord.Kind).IsEqualTo("Property");
            Expect.That(propRecord.Runs).IsEqualTo(200);
            Expect.That(propRecord.Outcome).IsEqualTo("Falsified");
            Expect.That(propRecord.ShrinkSteps).IsEqualTo(4);
            Expect.That(propRecord.CounterexampleCount).IsEqualTo(1);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Verifies weak example proofs emit calculation-proof-weak, concurrency-proof-sequential, and invariant-proof-example-only.</summary>
    [Test]
    public static void PrimitiveFitChecksFlagWeakProofsAndAcceptStrongPrimitives()
    {
        var weakRoot = CreateContractWorkspace(strongProofs: false);
        var strongRoot = CreateContractWorkspace(strongProofs: true);

        try
        {
            var weakFindings = CollectFindings(weakRoot);
            var weakCodes = weakFindings.Select(f => f.Code).ToHashSet(StringComparer.Ordinal);

            Expect.That(weakCodes.Contains("calculation-proof-weak")).IsTrue();
            Expect.That(weakCodes.Contains("concurrency-proof-sequential")).IsTrue();
            Expect.That(weakCodes.Contains("invariant-proof-example-only")).IsTrue();

            var strongFindings = CollectFindings(strongRoot);
            var strongCodes = strongFindings.Select(f => f.Code).ToHashSet(StringComparer.Ordinal);

            Expect.That(strongCodes.Contains("calculation-proof-weak")).IsFalse();
            Expect.That(strongCodes.Contains("calculation-table-missing")).IsFalse();
            Expect.That(strongCodes.Contains("concurrency-proof-sequential")).IsFalse();
            Expect.That(strongCodes.Contains("invariant-proof-example-only")).IsFalse();
        }
        finally
        {
            Directory.Delete(weakRoot, recursive: true);
            Directory.Delete(strongRoot, recursive: true);
        }
    }

    private static List<LiteSpec.Model.Finding> CollectFindings(string root)
    {
        var config = ConsumerConfig.Load(root);
        var model = ModelBuilder.Build(config);
        return [.. Checker.Check(model).Findings];
    }

    private static string CreateTempWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), $"litespec-lv-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Claimwick
            size: small
            shape: server
            stacks:
            - dotnet
            paths:
              testResults: TestResults
            """);
        return root;
    }

    private static string CreateContractWorkspace(bool strongProofs)
    {
        var root = Path.Combine(Path.GetTempPath(), $"litespec-fit-{Guid.NewGuid():N}");
        var moduleDir = Path.Combine(root, ".litespec", "behavior", "modules", "spending");
        var rulesDir = Path.Combine(moduleDir, "rules");
        var aggDir = Path.Combine(moduleDir, "aggregates");
        var testsDir = Path.Combine(root, "apps", "api", "Modules", "Spending", "Claimwick.Spending.Verification");

        Directory.CreateDirectory(rulesDir);
        Directory.CreateDirectory(aggDir);
        Directory.CreateDirectory(testsDir);

        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Claimwick
            size: small
            shape: server
            stacks:
            - dotnet
            layers:
              behavior: litespec
              implementation: litespec
              proof: litespec
            paths:
              docs: .litespec
              behaviorDocs: .litespec/behavior
              testRoots:
              - apps/api/Modules/Spending/Claimwick.Spending.Verification
              testResults: TestResults
            """);

        File.WriteAllText(
            Path.Combine(moduleDir, "module.yaml"),
            """
            type: module
            id: module/spending
            title: Spending
            summary: Tracks employee expense claims.
            """);

        File.WriteAllText(
            Path.Combine(aggDir, "expense-claim.yaml"),
            """
            type: aggregate
            id: aggregate/spending.expense-claim
            title: Expense Claim
            summary: Tracks one expense claim lifecycle.
            states:
            - name: Draft
              meaning: Prepared claim.
            - name: Submitted
              meaning: Submitted claim.
            - name: Approved
              meaning: Approved claim.
            """);

        File.WriteAllText(
            Path.Combine(rulesDir, "total-calculation.yaml"),
            """
            type: rule
            id: rule/expense-claim.total-calculation
            title: Total Calculation
            kind: calculation
            statement: Claim total equals the sum of its line amounts.
            governs:
            - aggregate/spending.expense-claim
            """);

        File.WriteAllText(
            Path.Combine(rulesDir, "no-double-approval.yaml"),
            """
            type: rule
            id: rule/expense-claim.no-double-approval
            title: No Double Approval
            kind: atomicity
            statement: Concurrent approvals leave exactly one approved decision.
            governs:
            - aggregate/spending.expense-claim
            """);

        File.WriteAllText(
            Path.Combine(rulesDir, "positive-balance.yaml"),
            """
            type: rule
            id: rule/expense-claim.positive-balance
            title: Positive Balance
            kind: invariant
            statement: Approved claims always carry a positive amount.
            governs:
            - aggregate/spending.expense-claim
            """);

        var testCode = strongProofs
            ? """
              namespace Claimwick.Spending.Verification;

              public sealed class SpendingProofs
              {
                  /// <proves>rule/expense-claim.total-calculation</proves>
                  [Theorem]
                  public static void TotalCalculationTheorem() => SmtSolver.Prove(() => true);

                  /// <proves>rule/expense-claim.total-calculation</proves>
                  [Property(Cases = 200)]
                  public static void TotalCalculationProperty(int amount) => Expect.That(ExpenseClaim.Calculate(amount)).IsEqualTo(amount);

                  /// <proves>rule/expense-claim.no-double-approval</proves>
                  [Test]
                  [UseFixture<SpendingDbFixture>(Isolation = IsolationMode.ClonedDatabase)]
                  public static async Task ConcurrentApprovalRaceAsync(SpendingDbFixture db)
                  {
                      var results = await Verify.RaceAsync(2, _ => db.ApproveAsync());
                      Expect.That(results.Count).IsEqualTo(2);
                  }

                  /// <proves>rule/expense-claim.positive-balance</proves>
                  [Simulation(Runs = 100)]
                  public static async Task PositiveBalanceSimulationAsync()
                  {
                      await StateMachine.For(() => new ExpenseClaim()).RunAsync();
                  }
              }
              """
            : """
              namespace Claimwick.Spending.Verification;

              public sealed class WeakSpendingProofs
              {
                  /// <proves>rule/expense-claim.total-calculation</proves>
                  [Test]
                  public static void TotalCalculationExample() => Expect.That(ExpenseClaim.Calculate(10)).IsEqualTo(10);

                  /// <proves>rule/expense-claim.no-double-approval</proves>
                  [Test]
                  public static void SequentialApprovalExample() => Expect.That(ExpenseClaim.ApproveOnce()).IsTrue();

                  /// <proves>rule/expense-claim.positive-balance</proves>
                  [Test]
                  public static void SingleBalanceExample() => Expect.That(ExpenseClaim.ApprovedAmount()).IsEqualTo(100);
              }
              """;

        File.WriteAllText(Path.Combine(testsDir, "SpendingProofs.cs"), testCode);
        return root;
    }
}
