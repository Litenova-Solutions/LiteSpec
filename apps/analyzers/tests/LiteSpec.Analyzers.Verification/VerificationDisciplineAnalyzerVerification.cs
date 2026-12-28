using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies LS4002-LS4007 verification discipline analyzers on *.Verification compilations.</summary>
public sealed class VerificationDisciplineAnalyzerVerification
{
    private const string LiteVerifyStubs = """
        using System;
        using System.Threading.Tasks;

        namespace LiteVerify.Abstractions.Attributes
        {
            [AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute : Attribute { }
            [AttributeUsage(AttributeTargets.Method)] public sealed class PropertyAttribute : Attribute { public int Cases { get; set; } = 100; }
            [AttributeUsage(AttributeTargets.Method)] public sealed class SimulationAttribute : Attribute { public int Runs { get; set; } = 100; }
            [AttributeUsage(AttributeTargets.Method)] public sealed class TheoremAttribute : Attribute { }
        }
        namespace LiteVerify.Abstractions.Assertions
        {
            public static class Expect { public static Expectation<T> That<T>(T value) => new(); }
            public readonly struct Expectation<T>
            {
                public void IsEqualTo(T other) { }
                public void IsNotEqualTo(T other) { }
                public void IsTrue() { }
                public void IsFalse() { }
            }
        }
        namespace LiteVerify.Z3
        {
            public static class SmtSolver { public static void Prove(Func<bool> predicate) { } }
        }
        namespace LiteVerify.PostgreSql
        {
            public abstract class PostgresTemplate<TState> { }
        }
        """;

    /// <summary>Verifies LS4002 flags mocking namespaces and hand-rolled InMemory repositories while allowing real PostgresTemplate tests.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS4002_FlagsMocksAndInMemoryRepositoriesAsync()
    {
        const string badSource = """
            namespace Moq { public sealed class Mock<T> { } }
            namespace Claimwick.Spending.Domain.Claims { public interface IExpenseClaimRepository { } }
            namespace Claimwick.Spending.Verification
            {
                using Moq;
                using Claimwick.Spending.Domain.Claims;

                internal sealed class InMemoryExpenseClaimRepository : IExpenseClaimRepository { }
                public sealed class BadTest
                {
                    public void UsesMock() => _ = new Mock<IExpenseClaimRepository>();
                }
            }
            """;

        const string goodSource = LiteVerifyStubs + """
            namespace Claimwick.Spending.Verification
            {
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;

                public sealed class GoodTest
                {
                    [Test]
                    public void UsesRealBoundary(int amount) => Expect.That(amount + 1).IsEqualTo(amount + 1);
                }
            }
            """;

        var bad = await RunAnalyzerAsync("Claimwick.Spending.Verification", badSource, new MockOrFakeInVerificationAnalyzer()).ConfigureAwait(false);
        var good = await RunAnalyzerAsync("Claimwick.Spending.Verification", goodSource, new MockOrFakeInVerificationAnalyzer()).ConfigureAwait(false);

        Expect.That(bad.Count(d => d.Id == "LS4002") >= 2).IsTrue();
        Expect.That(good.Count(d => d.Id == "LS4002")).IsEqualTo(0);
    }

    /// <summary>Verifies LS4003 flags shadow-model simulations and unpaired theorems while allowing real production types and paired properties.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS4003_FlagsShadowModelSimulationAndUnpairedTheoremAsync()
    {
        var productionRef = CompileReference(
            "Claimwick.Spending",
            """
            namespace Claimwick.Spending.Domain.Claims
            {
                public sealed class ExpenseClaim
                {
                    public int AmountCents { get; private set; }
                    public static ExpenseClaim Draft(int amountCents) => new() { AmountCents = amountCents };
                }
            }
            """);

        const string shadowOnlySource = LiteVerifyStubs + """
            namespace Claimwick.Spending.Verification
            {
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;
                using LiteVerify.Z3;

                internal sealed class FakeClaimModel { public int Amount { get; set; } }

                public sealed class ShadowTests
                {
                    [Simulation]
                    public void SimulatesFakeOnly()
                    {
                        var fake = new FakeClaimModel { Amount = 10 };
                        Expect.That(fake.Amount).IsEqualTo(10);
                    }

                    [Theorem]
                    public void OrphanTheorem() => SmtSolver.Prove(() => true);
                }
            }
            """;

        const string realSource = LiteVerifyStubs + """
            namespace Claimwick.Spending.Verification
            {
                using Claimwick.Spending.Domain.Claims;
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;
                using LiteVerify.Z3;

                public sealed class RealTests
                {
                    [Simulation]
                    public void SimulatesRealClaim()
                    {
                        var claim = ExpenseClaim.Draft(500);
                        Expect.That(claim.AmountCents).IsEqualTo(500);
                    }

                    [Theorem]
                    public void PairedTheorem() => SmtSolver.Prove(() => true);

                    [Property]
                    public void PairedProperty(int cents)
                    {
                        var claim = ExpenseClaim.Draft(cents);
                        Expect.That(claim.AmountCents).IsEqualTo(cents);
                    }
                }
            }
            """;

        var bad = await RunAnalyzerAsync("Claimwick.Spending.Verification", shadowOnlySource, new ShadowModelProofAnalyzer(), [productionRef]).ConfigureAwait(false);
        var good = await RunAnalyzerAsync("Claimwick.Spending.Verification", realSource, new ShadowModelProofAnalyzer(), [productionRef]).ConfigureAwait(false);

        Expect.That(bad.Count(d => d.Id == "LS4003")).IsEqualTo(2);
        Expect.That(good.Count(d => d.Id == "LS4003")).IsEqualTo(0);
    }

    /// <summary>Verifies LS4004 flags wall-clock time, sleeps, and Random.Shared in verification suites while accepting deterministic clocks.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS4004_FlagsWallClockAndSleepInVerificationAsync()
    {
        const string badSource = LiteVerifyStubs + """
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Claimwick.Spending.Verification
            {
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;

                public sealed class FlakyTests
                {
                    [Test]
                    public async Task UsesWallClockAndDelayAsync()
                    {
                        var now = DateTimeOffset.UtcNow;
                        await Task.Delay(1);
                        var pick = Random.Shared.Next(1, 5);
                        Expect.That(now.Year + pick > 0).IsTrue();
                    }
                }
            }
            """;

        const string goodSource = LiteVerifyStubs + """
            using System;

            namespace Claimwick.Spending.Verification
            {
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;

                public sealed class DeterministicTests
                {
                    [Test]
                    public void UsesFixedTimestamp()
                    {
                        var fixedNow = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
                        Expect.That(fixedNow.Year).IsEqualTo(2026);
                    }
                }
            }
            """;

        var bad = await RunAnalyzerAsync("Claimwick.Spending.Verification", badSource, new VerificationDeterminismAnalyzer()).ConfigureAwait(false);
        var good = await RunAnalyzerAsync("Claimwick.Spending.Verification", goodSource, new VerificationDeterminismAnalyzer()).ConfigureAwait(false);

        Expect.That(bad.Count(d => d.Id == "LS4004")).IsEqualTo(3);
        Expect.That(good.Count(d => d.Id == "LS4004")).IsEqualTo(0);
    }

    /// <summary>Verifies LS4005 flags ad-hoc PostgreSqlBuilder construction inside tests while allowing it inside PostgresTemplate subclasses.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS4005_FlagsAdHocContainerOutsidePostgresTemplateAsync()
    {
        const string source = LiteVerifyStubs + """
            namespace Testcontainers.PostgreSql
            {
                public sealed class PostgreSqlBuilder { }
            }
            namespace Claimwick.Spending.Verification
            {
                using LiteVerify.Abstractions.Attributes;
                using LiteVerify.PostgreSql;
                using Testcontainers.PostgreSql;

                public sealed class SpendingTemplate : PostgresTemplate<string>
                {
                    public PostgreSqlBuilder CreateAllowed() => new();
                }

                public sealed class AdHocTests
                {
                    [Test]
                    public void SpinsUpRawContainer()
                    {
                        var builder = new PostgreSqlBuilder();
                        _ = builder;
                    }
                }
            }
            """;

        var diagnostics = await RunAnalyzerAsync("Claimwick.Spending.Verification", source, new AdHocContainerInVerificationAnalyzer()).ConfigureAwait(false);
        var ls4005 = diagnostics.Where(d => d.Id == "LS4005").ToList();

        Expect.That(ls4005.Count).IsEqualTo(1);
    }

    /// <summary>Verifies LS4007 flags LiteVerify tautologies and negated refusal assertions while accepting positive refusal assertions.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS4007_FlagsExpectTautologiesAndNegatedRefusalsAsync()
    {
        const string source = LiteVerifyStubs + """
            namespace Claimwick.Spending.Verification
            {
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;

                internal static class SpendingRefusalCodes
                {
                    public const string ReceiptRequired = "spending.claim.receipt-required";
                }

                public sealed class RefusalTests
                {
                    [Test]
                    public void BadAssertions(string code)
                    {
                        Expect.That(true).IsTrue();
                        Expect.That(code).IsEqualTo(code);
                        Expect.That(code).IsNotEqualTo(SpendingRefusalCodes.ReceiptRequired);
                    }

                    [Test]
                    public void GoodAssertion(string code)
                    {
                        Expect.That(code).IsEqualTo(SpendingRefusalCodes.ReceiptRequired);
                    }
                }
            }
            """;

        var diagnostics = await RunAnalyzerAsync("Claimwick.Spending.Verification", source, new TautologicalAssertionAnalyzer()).ConfigureAwait(false);
        var ls4007 = diagnostics.Where(d => d.Id == "LS4007").ToList();

        Expect.That(ls4007.Count).IsEqualTo(3);
    }

    private static MetadataReference CompileReference(string assemblyName, string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            BaseReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        Expect.That(emit.Success).IsTrue();
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzerAsync(
        string assemblyName,
        string source,
        DiagnosticAnalyzer analyzer,
        IEnumerable<MetadataReference>? extraReferences = null)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: $"/repo/apps/api/Modules/Spending/{assemblyName}/Tests.cs");
        var references = extraReferences is null
            ? BaseReferences()
            : BaseReferences().Concat(extraReferences);

        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }

    private static IEnumerable<MetadataReference> BaseReferences()
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        yield return MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
        yield return MetadataReference.CreateFromFile(typeof(Attribute).Assembly.Location);
        yield return MetadataReference.CreateFromFile(typeof(Task).Assembly.Location);

        var systemRuntime = Path.Combine(runtimeDir, "System.Runtime.dll");
        if (File.Exists(systemRuntime))
        {
            yield return MetadataReference.CreateFromFile(systemRuntime);
        }
    }
}
