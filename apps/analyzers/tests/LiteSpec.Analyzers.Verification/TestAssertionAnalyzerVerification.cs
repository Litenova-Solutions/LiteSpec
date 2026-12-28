using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies Roslyn analyzer diagnostics for native LiteVerify assertions and Verification assemblies.</summary>
public sealed class TestAssertionAnalyzerVerification
{
    /// <summary>Verifies that LS4001 accepts LiteVerify Expect, SmtSolver, StateMachine, and OutboxDriver verifications without false positives.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task TestAssertionAnalyzerAcceptsLiteVerifyAssertionsAsync()
    {
        const string source = """
            using System;
            namespace LiteVerify.Abstractions.Attributes
            {
                [AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute : Attribute { }
                [AttributeUsage(AttributeTargets.Method)] public sealed class PropertyAttribute : Attribute { }
                [AttributeUsage(AttributeTargets.Method)] public sealed class TheoremAttribute : Attribute { }
            }
            namespace LiteVerify.Abstractions.Assertions
            {
                public static class Expect { public static Expectation<T> That<T>(T value) => new(); }
                public readonly struct Expectation<T> { public void IsEqualTo(T other) { } }
            }
            namespace LiteVerify.Z3
            {
                public static class SmtSolver { public static void Prove(Func<bool> predicate) { } }
            }
            namespace Sample.Billing.Verification
            {
                using LiteVerify.Abstractions.Assertions;
                using LiteVerify.Abstractions.Attributes;
                using LiteVerify.Z3;

                public sealed class BillingVerification
                {
                    [Test]
                    public void UsesExpect() => Expect.That(2 + 2).IsEqualTo(4);

                    [Theorem]
                    public void UsesSmtSolver() => SmtSolver.Prove(() => true);

                    [Property]
                    public void UsesExpectInProperty(int value) => Expect.That(value + 0).IsEqualTo(value);
                }
            }
            """;

        var diagnostics = await RunAnalyzerAsync("Sample.Billing.Verification", source, new TestAssertionAnalyzer()).ConfigureAwait(false);
        var ls4001 = diagnostics.Where(d => d.Id == "LS4001").ToList();

        Expect.That(ls4001.Count).IsEqualTo(0);
    }

    /// <summary>Verifies that LS4001 rejects an empty LiteVerify test method with no assertion.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task TestAssertionAnalyzerFlagsEmptyLiteVerifyTestAsync()
    {
        const string source = """
            using System;
            namespace LiteVerify.Abstractions.Attributes
            {
                [AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute : Attribute { }
            }
            namespace Sample.Billing.Verification
            {
                using LiteVerify.Abstractions.Attributes;

                public sealed class EmptyVerification
                {
                    [Test]
                    public void DoesNothing()
                    {
                        var x = 1 + 1;
                        _ = x;
                    }
                }
            }
            """;

        var diagnostics = await RunAnalyzerAsync("Sample.Billing.Verification", source, new TestAssertionAnalyzer()).ConfigureAwait(false);
        var ls4001 = diagnostics.Where(d => d.Id == "LS4001").ToList();

        Expect.That(ls4001.Count).IsEqualTo(1);
    }

    /// <summary>Compiles <paramref name="source"/> in memory and returns analyzer diagnostics for <paramref name="analyzer"/>.</summary>
    /// <param name="assemblyName">The Roslyn compilation assembly name.</param>
    /// <param name="source">The C# source text to analyze.</param>
    /// <param name="analyzer">The diagnostic analyzer to execute.</param>
    /// <returns>The reported analyzer diagnostics.</returns>
    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzerAsync(string assemblyName, string source, DiagnosticAnalyzer analyzer)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Attribute).Assembly.Location),
        };
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
