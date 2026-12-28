using LiteSpec.Cli;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet.Scenarios;
using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Verification;

/// <summary>End-to-end verification of the modular LiteSpec software factory (Workspace, CodeGen, Checks, Mcp, and Cli).</summary>
public sealed class FactoryArchitectureVerification
{
    /// <summary>Verifies that sync target derivation emits only deterministic constant-table and typed-id targets with zero imperative codegen targets.</summary>
    [Test]
    public static void DeriveTargetsEmitsCleanFactoryTargetsOnly()
    {
        var tempDir = CreateTempConsumer();

        try
        {
            var config = ConsumerConfig.Load(tempDir);
            var targets = SyncTargetDerivation.DeriveTargets(config);
            var kinds = targets.Select(t => t.Kind).ToHashSet(StringComparer.Ordinal);

            Expect.That(kinds.Count).IsEqualTo(3);
            Expect.That(kinds.Contains("refusal-codes")).IsTrue();
            Expect.That(kinds.Contains("permissions")).IsTrue();
            Expect.That(kinds.Contains("typed-ids")).IsTrue();

            Expect.That(kinds.Contains("efcore-repositories")).IsFalse();
            Expect.That(kinds.Contains("efcore-configurations")).IsFalse();
            Expect.That(kinds.Contains("marten-repositories")).IsFalse();
            Expect.That(kinds.Contains("marten-configurations")).IsFalse();
            Expect.That(kinds.Contains("command-handlers")).IsFalse();
            Expect.That(kinds.Contains("query-handlers")).IsFalse();
            Expect.That(kinds.Contains("webapi-transport")).IsFalse();
            Expect.That(kinds.Contains("domain-events")).IsFalse();
            Expect.That(kinds.Contains("domain-exceptions")).IsFalse();
            Expect.That(kinds.Contains("aggregate-states")).IsFalse();
            Expect.That(kinds.Contains("svelte-use-case-hooks")).IsFalse();
            Expect.That(targets.All(t => t.PersistenceDialect == "litepersist")).IsTrue();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    /// <summary>Verifies that <see cref="SyncTargetRegistry"/> dispatches registered renderers and ignores unknown kinds cleanly.</summary>
    [Test]
    public static void SyncTargetRegistryDispatchesByKind()
    {
        var tempDir = CreateTempConsumer();

        try
        {
            var registry = new SyncTargetRegistry(
            [
                new DelegateSyncTargetRenderer("sample-kind", ctx => ctx.Files.Add(new SyncPlan.SyncedFile("out.cs", "// ok\n"))),
            ]);

            var config = ConsumerConfig.Load(tempDir);
            var model = new ProjectModel { Config = config };
            var errors = new List<string>();
            var warnings = new List<string>();

            var hit = registry.Render(model, new SyncTarget("sample-kind", "dotnet", "src", "Ns", "efcore"), errors, warnings);
            var miss = registry.Render(model, new SyncTarget("unknown-kind", "dotnet", "src", "Ns", "efcore"), errors, warnings);

            Expect.That(hit.Count).IsEqualTo(1);
            Expect.That(hit[0].AbsolutePath).IsEqualTo("out.cs");
            Expect.That(miss.Count).IsEqualTo(0);
            Expect.That(errors.Count).IsEqualTo(0);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    /// <summary>Verifies that <see cref="DotnetScenarioReader"/> recognizes LiteVerify test attributes and Expect assertions.</summary>
    [Test]
    public static void DotnetScenarioReaderRecognizesLiteVerifyTestsAndAssertions()
    {
        var tempDir = CreateTempConsumer();
        var testDir = Path.Combine(tempDir, "apps", "api", "tests", "Sample.Billing.Verification");
        Directory.CreateDirectory(testDir);

        try
        {
            var file = Path.Combine(testDir, "PlanVerification.cs");
            File.WriteAllText(
                file,
                """
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;

                namespace Sample.Billing.Verification;

                public sealed class PlanVerification
                {
                    /// <summary>Proves drafting a plan.</summary>
                    /// <proves>scenario/draft-plan.valid-input-creates-draft</proves>
                    [Test]
                    public void DraftPlanSucceeds()
                    {
                        var count = 1;
                        Expect.That(count).IsEqualTo(1);
                    }
                }
                """);

            var config = ConsumerConfig.Load(tempDir);
            var read = new DotnetScenarioReader().ReadWithProblems(config);

            Expect.That(read.Problems.Count).IsEqualTo(0);
            Expect.That(read.Tests.Scenarios.Count).IsEqualTo(1);
            Expect.That(read.Tests.Scenarios[0].HasAssertion).IsTrue();
            Expect.That(read.Tests.Scenarios[0].HasNonTrivialAssertion).IsTrue();
            Expect.That(read.Tests.Scenarios[0].Claims.Contains("scenario/draft-plan.valid-input-creates-draft")).IsTrue();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    /// <summary>Verifies that <see cref="CliEntry"/> exposes the de-bloated command surface and omits deleted commands.</summary>
    [Test]
    public static void CliEntryExposesLeanFactoryCommandsOnly()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var run = new CliRun(stdout, stderr, Path.GetTempPath(), new Dictionary<string, string>(StringComparer.Ordinal));

        var helpExit = CliHost.Run(run, () => CliEntry.Run(["--help"]));
        var helpText = stdout.ToString();

        Expect.That(helpExit).IsEqualTo(0);
        Expect.That(helpText.Contains("sync", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("check", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("verify", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("serve", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("book", StringComparison.Ordinal)).IsFalse();
        Expect.That(helpText.Contains("explore", StringComparison.Ordinal)).IsFalse();
    }

    /// <summary>Creates a minimal temporary LiteSpec consumer directory with a valid <c>project.yaml</c>.</summary>
    /// <returns>The absolute path of the created temporary consumer directory.</returns>
    private static string CreateTempConsumer()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-verify-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        Directory.CreateDirectory(Path.Combine(root, "apps", "api", "tests"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Sample
            size: large
            shape: server
            stacks:
            - dotnet
            - svelte
            paths:
              docs: .litespec
              testRoots:
              - apps/api/tests
            stackConfig:
              dotnet:
                persistence:
                  provider: postgresql
                  orm: litepersist
            """);
        return root;
    }
}
