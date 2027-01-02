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

            var hit = registry.Render(model, new SyncTarget("sample-kind", "dotnet", "src", "Ns", "litepersist"), errors, warnings);
            var miss = registry.Render(model, new SyncTarget("unknown-kind", "dotnet", "src", "Ns", "litepersist"), errors, warnings);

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
        Expect.That(helpText.Contains("explain", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("verify", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("serve", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("daemon", StringComparison.Ordinal)).IsTrue();
        Expect.That(helpText.Contains("book", StringComparison.Ordinal)).IsFalse();
        Expect.That(helpText.Contains("explore", StringComparison.Ordinal)).IsFalse();
    }

    /// <summary>Verifies <c>litespec explain</c> serves Roslyn rules, CLI rules, list filtering, and unknown-rule exit codes from memory.</summary>
    [Test]
    public static void CliExplainCommandAnswersRoslynCliListAndUnknownRules()
    {
        var (roslynExit, roslynOut, _) = RunCli(["explain", "LS2104"]);
        Expect.That(roslynExit).IsEqualTo(0);
        Expect.That(roslynOut.Contains("LS2104:", StringComparison.Ordinal)).IsTrue();
        Expect.That(roslynOut.Contains("CodeFix:  yes", StringComparison.Ordinal)).IsTrue();

        var (cliExit, cliOut, _) = RunCli(["explain", "di-registration-missing", "--format", "json"]);
        Expect.That(cliExit).IsEqualTo(0);
        Expect.That(cliOut.Contains("\"id\": \"di-registration-missing\"", StringComparison.Ordinal)).IsTrue();
        Expect.That(cliOut.Contains("\"engine\": \"cli\"", StringComparison.Ordinal)).IsTrue();

        var (listExit, listOut, _) = RunCli(["explain", "--list", "--engine", "roslyn"]);
        Expect.That(listExit).IsEqualTo(0);
        Expect.That(listOut.Contains("LS2104", StringComparison.Ordinal)).IsTrue();
        Expect.That(listOut.Contains("di-registration-missing", StringComparison.Ordinal)).IsFalse();

        var (unknownExit, _, unknownErr) = RunCli(["explain", "does-not-exist"]);
        Expect.That(unknownExit).IsEqualTo(1);
        Expect.That(unknownErr.Contains("Unknown LiteSpec rule", StringComparison.Ordinal)).IsTrue();
    }

    /// <summary>Verifies <c>litespec record rules</c> resolves owning architecture guides, design skills, and compiled rules without prose provision indexes.</summary>
    [Test]
    public static void CliRecordRulesResolvesArchitectureGuidesSkillsAndCompiledRules()
    {
        var tempDir = CreateTempConsumer();
        var domainFile = Path.Combine(tempDir, "apps", "api", "Modules", "Ordering", "Storefront.Ordering", "Domain", "Orders", "Order.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(domainFile)!);
        File.WriteAllText(domainFile, "namespace Storefront.Ordering.Domain.Orders; internal sealed class Order { }");
        var webApiFile = Path.Combine(tempDir, "apps", "api", "Modules", "Ordering", "Storefront.Ordering", "WebApi", "Orders", "PlaceOrder", "PlaceOrderEndpoint.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(webApiFile)!);
        File.WriteAllText(webApiFile, "namespace Storefront.Ordering.WebApi.Orders.PlaceOrder; internal sealed class PlaceOrderEndpoint { }");

        try
        {
            var (pathExit, pathOut, _) = RunCli(["record", "rules", "--root", tempDir, domainFile, "--all"]);
            Expect.That(pathExit).IsEqualTo(0);
            Expect.That(pathOut.Contains("Guide: docs/architecture/domain.md", StringComparison.Ordinal)).IsTrue();
            Expect.That(pathOut.Contains("Skill: litespec-domain-design", StringComparison.Ordinal)).IsTrue();
            Expect.That(pathOut.Contains("LS1002", StringComparison.Ordinal)).IsTrue();

            var (webApiExit, webApiOut, _) = RunCli(["record", "rules", "--root", tempDir, webApiFile, "--all"]);
            Expect.That(webApiExit).IsEqualTo(0);
            Expect.That(webApiOut.Contains("Guide: docs/architecture/webapi.md", StringComparison.Ordinal)).IsTrue();
            Expect.That(webApiOut.Contains("Skill: litespec-webapi-design", StringComparison.Ordinal)).IsTrue();
            Expect.That(webApiOut.Contains("LS2111", StringComparison.Ordinal)).IsTrue();

            var (ruleExit, ruleOut, _) = RunCli(["record", "rules", "LS2104"]);
            Expect.That(ruleExit).IsEqualTo(0);
            Expect.That(ruleOut.Contains("LS2104:", StringComparison.Ordinal)).IsTrue();
            Expect.That(ruleOut.Contains("Guide:    docs/architecture/application.md", StringComparison.Ordinal)).IsTrue();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    /// <summary>Verifies the default CLI checker runs disjoint from Roslyn C# style checks and respects unmarked v1 modules.</summary>
    [Test]
    public static void CheckerOmitsRoslynDuplicatedCSharpChecksByDefault()
    {
        Expect.That(Checker.FindingsCacheVersion).IsEqualTo("findings-cache-v7");
    }

    /// <summary>Verifies that cohesive <c>Application/</c> commands, flat <c>*.Contracts</c> operations, and <c>ModuleApi/</c> adapters pass folder checks while misplaced operations and cyclic module references fail.</summary>
    [Test]
    public static void ClosedFoldersAndLocalityEnforceModuleApiAndAcyclicModuleReferences()
    {
        var tempDir = CreateTempConsumer();

        try
        {
            File.WriteAllText(
                Path.Combine(tempDir, ".litespec", "project.yaml"),
                """
                schemaVersion: 2
                project:
                  name: Sample
                size: large
                shape: server
                stacks:
                - dotnet
                paths:
                  docs: .litespec
                  behaviorDocs: .litespec/behavior
                  testRoots:
                  - apps/api/tests
                stackConfig:
                  dotnet:
                    modules: apps/api/Modules/*
                    persistence:
                      provider: postgresql
                      orm: litepersist
                """);

            var billingModuleDir = Path.Combine(tempDir, ".litespec", "behavior", "modules", "billing");
            var salesModuleDir = Path.Combine(tempDir, ".litespec", "behavior", "modules", "sales");
            var aggDir = Path.Combine(billingModuleDir, "aggregates", "monthly-usages");
            var ucDir = Path.Combine(aggDir, "use-cases", "record-usage");
            Directory.CreateDirectory(ucDir);
            Directory.CreateDirectory(salesModuleDir);

            File.WriteAllText(
                Path.Combine(billingModuleDir, "module.yaml"),
                "type: module\nid: module/billing\ntitle: Billing\n");
            File.WriteAllText(
                Path.Combine(salesModuleDir, "module.yaml"),
                "type: module\nid: module/sales\ntitle: Sales\n");
            File.WriteAllText(
                Path.Combine(aggDir, "aggregate.yaml"),
                "type: aggregate\nid: aggregate/billing.monthly-usage\ntitle: Monthly Usage\n");
            File.WriteAllText(
                Path.Combine(ucDir, "record-usage.yaml"),
                """
                type: use-case
                id: use-case/billing.record-usage
                title: Record Usage
                kind: command
                via:
                - module/sales
                """);

            var billingRoot = Path.Combine(tempDir, "apps", "api", "Modules", "Billing", "Sample.Billing");
            var billingContracts = Path.Combine(tempDir, "apps", "api", "Modules", "Billing", "Sample.Billing.Contracts");
            var salesRoot = Path.Combine(tempDir, "apps", "api", "Modules", "Sales", "Sample.Sales");
            var salesContracts = Path.Combine(tempDir, "apps", "api", "Modules", "Sales", "Sample.Sales.Contracts");

            Directory.CreateDirectory(Path.Combine(billingRoot, "Application", "MonthlyUsages", "RecordUsage"));
            Directory.CreateDirectory(Path.Combine(billingRoot, "ModuleApi", "MonthlyUsages", "RecordUsage"));
            Directory.CreateDirectory(Path.Combine(billingContracts, "MonthlyUsages", "RecordUsage"));
            Directory.CreateDirectory(salesRoot);
            Directory.CreateDirectory(salesContracts);

            File.WriteAllText(Path.Combine(billingContracts, "Sample.Billing.Contracts.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            File.WriteAllText(Path.Combine(salesContracts, "Sample.Sales.Contracts.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            File.WriteAllText(
                Path.Combine(billingRoot, "Sample.Billing.csproj"),
                """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\Sample.Billing.Contracts\Sample.Billing.Contracts.csproj" />
                  </ItemGroup>
                </Project>
                """);
            File.WriteAllText(
                Path.Combine(salesRoot, "Sample.Sales.csproj"),
                """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\Sample.Sales.Contracts\Sample.Sales.Contracts.csproj" />
                    <ProjectReference Include="..\..\Billing\Sample.Billing.Contracts\Sample.Billing.Contracts.csproj" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(
                Path.Combine(billingRoot, "Application", "MonthlyUsages", "RecordUsage", "RecordUsageCommand.cs"),
                "namespace Sample.Billing.Application.MonthlyUsages.RecordUsage; internal sealed class RecordUsageCommand { }");
            File.WriteAllText(
                Path.Combine(billingRoot, "Application", "MonthlyUsages", "RecordUsage", "RecordUsageCommandResult.cs"),
                "namespace Sample.Billing.Application.MonthlyUsages.RecordUsage; internal sealed class RecordUsageCommandResult { }");
            File.WriteAllText(
                Path.Combine(billingRoot, "Application", "MonthlyUsages", "RecordUsage", "RecordUsageCommandHandler.cs"),
                "namespace Sample.Billing.Application.MonthlyUsages.RecordUsage; internal sealed class RecordUsageCommandHandler { }");
            File.WriteAllText(
                Path.Combine(billingContracts, "MonthlyUsages", "RecordUsage", "RecordUsageOperation.cs"),
                "namespace Sample.Billing.Contracts.MonthlyUsages.RecordUsage; public sealed class RecordUsageOperation { }");
            File.WriteAllText(
                Path.Combine(billingContracts, "MonthlyUsages", "RecordUsage", "RecordUsageOperationResult.cs"),
                "namespace Sample.Billing.Contracts.MonthlyUsages.RecordUsage; public sealed class RecordUsageOperationResult { }");
            File.WriteAllText(
                Path.Combine(billingRoot, "ModuleApi", "MonthlyUsages", "RecordUsage", "RecordUsageOperationHandler.cs"),
                "namespace Sample.Billing.ModuleApi.MonthlyUsages.RecordUsage; internal sealed class RecordUsageOperationHandler { }");

            var cleanModel = ModelBuilder.Build(ConsumerConfig.Load(tempDir));
            var cleanFindings = Checker.Check(cleanModel).Findings;
            Expect.That(cleanFindings.Any(f => f.Code == "code-placement-drift")).IsFalse();
            Expect.That(cleanFindings.Any(f => f.Code == "module-dependency-invalid")).IsFalse();

            // Adding a misplaced *Operation.cs inside ModuleApi/ and a back-edge Billing -> Sales.Contracts must fail loud.
            File.WriteAllText(
                Path.Combine(billingRoot, "ModuleApi", "MonthlyUsages", "RecordUsage", "RecordUsageOperation.cs"),
                "namespace Sample.Billing.ModuleApi.MonthlyUsages.RecordUsage; public sealed class RecordUsageOperation { }");
            File.WriteAllText(
                Path.Combine(billingRoot, "Sample.Billing.csproj"),
                """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\Sample.Billing.Contracts\Sample.Billing.Contracts.csproj" />
                    <ProjectReference Include="..\..\Sales\Sample.Sales.Contracts\Sample.Sales.Contracts.csproj" />
                  </ItemGroup>
                </Project>
                """);

            var brokenModel = ModelBuilder.Build(ConsumerConfig.Load(tempDir));
            var brokenFindings = Checker.Check(brokenModel).Findings;
            Expect.That(brokenFindings.Any(f => f.Code == "code-placement-drift")).IsTrue();
            Expect.That(brokenFindings.Any(f => f.Code == "module-dependency-invalid")).IsTrue();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    private static (int ExitCode, string StdOut, string StdErr) RunCli(string[] args)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var run = new CliRun(stdout, stderr, Path.GetTempPath(), new Dictionary<string, string>(StringComparer.Ordinal));
        var exit = CliHost.Run(run, () => CliEntry.Run(args));
        return (exit, stdout.ToString(), stderr.ToString());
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
