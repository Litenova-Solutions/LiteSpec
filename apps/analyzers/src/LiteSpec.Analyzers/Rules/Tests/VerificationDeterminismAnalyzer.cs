using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>
///     LS4004: enforces determinism across all verification methods in <c>*.Verification</c>, rejecting
///     wall-clock reads, real sleeps, and unseeded randomness in favor of <c>DeterministicClock</c>,
///     <c>SimulatedClock</c>, <c>PropertyContext.Random</c>, and <c>OutboxDriver</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class VerificationDeterminismAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4004);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the Test layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>Registers an operation-block action inspecting verification methods for non-deterministic APIs.</summary>
    /// <param name="context">The compilation-start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationBlockAction(c => Analyze(c, scope));
    }

    /// <summary>Analyzes one verification method for wall-clock reads, sleeps, and unseeded randomness.</summary>
    /// <param name="context">The operation block analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void Analyze(OperationBlockAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.OwningSymbol)
            || context.OwningSymbol is not IMethodSymbol method
            || !IsVerificationMethod(method))
        {
            return;
        }

        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.Descendants())
            {
                if (operation is IInvocationOperation invocation)
                {
                    var containing = invocation.TargetMethod.ContainingType?.ToDisplayString() ?? string.Empty;
                    var name = invocation.TargetMethod.Name;
                    if ((containing == "System.Threading.Tasks.Task" && name == "Delay")
                        || (containing == "System.Threading.Thread" && name == "Sleep"))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            Descriptors.LS4004,
                            invocation.Syntax.GetLocation(),
                            method.Name,
                            $"{containing}.{name}"));
                    }
                }
                else if (operation is IPropertyReferenceOperation propRef)
                {
                    var containing = propRef.Property.ContainingType?.ToDisplayString() ?? string.Empty;
                    var name = propRef.Property.Name;
                    if ((containing is "System.DateTime" or "System.DateTimeOffset" && name is "Now" or "UtcNow" or "Today")
                        || (containing == "System.Random" && name == "Shared"))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            Descriptors.LS4004,
                            propRef.Syntax.GetLocation(),
                            method.Name,
                            $"{containing}.{name}"));
                    }
                }
            }
        }
    }

    /// <summary>Determines whether <paramref name="method" /> carries a LiteVerify verification attribute.</summary>
    /// <param name="method">The method symbol to inspect.</param>
    /// <returns>True when the method is a LiteVerify verification entry point.</returns>
    private static bool IsVerificationMethod(IMethodSymbol method)
    {
        foreach (var attr in method.GetAttributes())
        {
            var name = attr.AttributeClass?.Name;
            if (name is "TestAttribute" or "CaseAttribute" or "PropertyAttribute" or "SimulationAttribute" or "TheoremAttribute")
            {
                return true;
            }
        }

        return false;
    }
}
