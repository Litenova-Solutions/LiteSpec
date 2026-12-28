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
                Path.Combine(resultsDir, "ordering.liteverify.json"),
                """
                {
                  "schemaVersion": 1,
                  "generatedAtUtc": "2026-12-28T10:15:00.0000000Z",
                  "assembly": "Storefront.Ordering.Verification",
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
                      "id": "Storefront.Ordering.Verification.Theorems.OrderMathTheorems.VatIsNonNegative",
                      "displayName": "VatIsNonNegative",
                      "kind": "Theorem",
                      "tags": ["proves:rule/order.vat-and-total-calculation"],
                      "assembly": "Storefront.Ordering.Verification",
                      "namespace": "Storefront.Ordering.Verification.Theorems",
                      "typeName": "OrderMathTheorems",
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
                      "location": { "file": "OrderMathTheorems.cs", "line": 12 }
                    },
                    {
                      "id": "Storefront.Ordering.Verification.Properties.OrderMathProperties.VatMatchesFormula",
                      "displayName": "VatMatchesFormula",
                      "kind": "Property",
                      "tags": ["proves:rule/order.vat-and-total-calculation"],
                      "assembly": "Storefront.Ordering.Verification",
                      "namespace": "Storefront.Ordering.Verification.Properties",
                      "typeName": "OrderMathProperties",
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
                      "location": { "file": "OrderMathProperties.cs", "line": 22 }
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
            Expect.That(run.OutcomeByMethod["Storefront.Ordering.Verification.Theorems.OrderMathTheorems.VatIsNonNegative"]).IsEqualTo("Passed");
            Expect.That(run.OutcomeByMethod["Storefront.Ordering.Verification.Properties.OrderMathProperties.VatMatchesFormula"]).IsEqualTo("Failed");
            Expect.That(run.OutcomeByScenario["rule/order.vat-and-total-calculation"]).IsEqualTo("Failed");

            var propRecord = run.LiteVerifyByMethod["Storefront.Ordering.Verification.Properties.OrderMathProperties.VatMatchesFormula"];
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
              name: Storefront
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
        var moduleDir = Path.Combine(root, ".litespec", "behavior", "modules", "ordering");
        var rulesDir = Path.Combine(moduleDir, "rules");
        var aggDir = Path.Combine(moduleDir, "aggregates");
        var testsDir = Path.Combine(root, "apps", "api", "Modules", "Ordering", "Storefront.Ordering.Verification");

        Directory.CreateDirectory(rulesDir);
        Directory.CreateDirectory(aggDir);
        Directory.CreateDirectory(testsDir);

        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Storefront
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
              - apps/api/Modules/Ordering/Storefront.Ordering.Verification
              testResults: TestResults
            """);

        File.WriteAllText(
            Path.Combine(moduleDir, "module.yaml"),
            """
            type: module
            id: module/ordering
            title: Ordering
            summary: Tracks customer orders, VAT totals, and capped refunds.
            """);

        File.WriteAllText(
            Path.Combine(aggDir, "order.yaml"),
            """
            type: aggregate
            id: aggregate/ordering.order
            title: Order
            summary: Tracks one customer order lifecycle.
            states:
            - name: Draft
              meaning: Placed order awaiting confirmation.
            - name: Confirmed
              meaning: Confirmed order eligible for refunds.
            - name: Refunded
              meaning: Fully refunded order.
            """);

        File.WriteAllText(
            Path.Combine(rulesDir, "vat-calculation.yaml"),
            """
            type: rule
            id: rule/order.vat-calculation
            title: VAT Calculation
            kind: calculation
            statement: Order gross total equals subtotal plus half-up VAT.
            governs:
            - aggregate/ordering.order
            """);

        File.WriteAllText(
            Path.Combine(rulesDir, "no-over-refund.yaml"),
            """
            type: rule
            id: rule/order.no-over-refund
            title: No Over Refund
            kind: atomicity
            statement: Concurrent refunds never exceed the order gross total.
            governs:
            - aggregate/ordering.order
            """);

        File.WriteAllText(
            Path.Combine(rulesDir, "positive-gross-total.yaml"),
            """
            type: rule
            id: rule/order.positive-gross-total
            title: Positive Gross Total
            kind: invariant
            statement: Confirmed orders always carry a strictly positive gross total.
            governs:
            - aggregate/ordering.order
            """);

        var testCode = strongProofs
            ? """
              namespace Storefront.Ordering.Verification;

              public sealed class OrderingProofs
              {
                  /// <proves>rule/order.vat-calculation</proves>
                  [Theorem]
                  public static void VatCalculationTheorem() => SmtSolver.Prove(() => true);

                  /// <proves>rule/order.vat-calculation</proves>
                  [Property(Cases = 200)]
                  public static void VatCalculationProperty(int amount) => Expect.That(Order.Calculate(amount)).IsEqualTo(amount);

                  /// <proves>rule/order.no-over-refund</proves>
                  [Test]
                  [UseFixture<OrderingDbFixture>(Isolation = IsolationMode.ClonedDatabase)]
                  public static async Task ConcurrentRefundRaceAsync(OrderingDbFixture db)
                  {
                      var results = await Verify.RaceAsync(2, _ => db.RefundAsync());
                      Expect.That(results.Count).IsEqualTo(2);
                  }

                  /// <proves>rule/order.positive-gross-total</proves>
                  [Simulation(Runs = 100)]
                  public static async Task PositiveGrossTotalSimulationAsync()
                  {
                      await StateMachine.For(() => new Order()).RunAsync();
                  }
              }
              """
            : """
              namespace Storefront.Ordering.Verification;

              public sealed class WeakOrderingProofs
              {
                  /// <proves>rule/order.vat-calculation</proves>
                  [Test]
                  public static void VatCalculationExample() => Expect.That(Order.Calculate(10)).IsEqualTo(10);

                  /// <proves>rule/order.no-over-refund</proves>
                  [Test]
                  public static void SequentialRefundExample() => Expect.That(Order.RefundOnce()).IsTrue();

                  /// <proves>rule/order.positive-gross-total</proves>
                  [Test]
                  public static void SingleGrossTotalExample() => Expect.That(Order.GrossAmount()).IsEqualTo(100);
              }
              """;

        File.WriteAllText(Path.Combine(testsDir, "OrderingProofs.cs"), testCode);
        return root;
    }
}
