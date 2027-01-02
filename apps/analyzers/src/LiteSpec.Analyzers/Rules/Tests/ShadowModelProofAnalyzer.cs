using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>
///     LS4003: prevents shadow-model proofs where <c>[Simulation]</c> or <c>[Property]</c> methods test
///     only test-local fake classes, or where a verification assembly declares <c>[Theorem]</c> methods
///     with no companion <c>[Property]</c> exercising real production code.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ShadowModelProofAnalyzer : LayerAnalyzer
{
    /// <summary>Infrastructure, runtime, and verification assembly prefixes excluded when identifying production references.</summary>
    private static readonly string[] NonProductionAssemblyPrefixes =
    [
        "System",
        "Microsoft.",
        "LiteVerify",
        "LiteBus",
        "LitePersist",
        "LiteSpec",
        "Npgsql",
        "Testcontainers",
        "Docker.",
        "YamlDotNet",
        "Markdig",
        "netstandard",
        "mscorlib",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4003);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the Test layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>Registers operation-block and compilation-end actions checking production-type binding.</summary>
    /// <param name="context">The compilation-start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var productionAssemblies = CollectProductionAssemblyNames(context.Compilation);
        if (productionAssemblies.Count == 0)
        {
            return;
        }

        var theoremMethods = new ConcurrentBag<IMethodSymbol>();
        var propertyMethodsCount = 0;

        context.RegisterOperationBlockAction(c =>
        {
            if (!scope.AppliesTo(c.OwningSymbol) || c.OwningSymbol is not IMethodSymbol method)
            {
                return;
            }

            var kind = VerificationKindOf(method);
            if (kind is null)
            {
                return;
            }

            if (kind == "Theorem")
            {
                theoremMethods.Add(method);
                return;
            }

            if (kind == "Property")
            {
                System.Threading.Interlocked.Increment(ref propertyMethodsCount);
            }

            if (kind is "Simulation" or "Property" && !ReferencesProductionType(c, productionAssemblies))
            {
                c.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS4003,
                    method.Locations[0],
                    method.Name,
                    $"[{kind}] references no production type from a referenced application assembly; prove real domain/module types instead of test-local shadow models"));
            }
        });

        context.RegisterCompilationEndAction(c =>
        {
            if (theoremMethods.IsEmpty || System.Threading.Volatile.Read(ref propertyMethodsCount) > 0)
            {
                return;
            }

            var firstTheorem = theoremMethods
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .First();
            c.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4003,
                firstTheorem.Locations[0],
                firstTheorem.Name,
                "assembly declares [Theorem] proofs without any companion [Property] verifying the same laws against real production code"));
        });
    }

    /// <summary>Collects names of referenced assemblies belonging to the product under verification.</summary>
    /// <param name="compilation">The verification compilation.</param>
    /// <returns>The set of referenced non-framework assembly names.</returns>
    private static ImmutableHashSet<string> CollectProductionAssemblyNames(Compilation compilation)
    {
        var builder = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var reference in compilation.ReferencedAssemblyNames)
        {
            var name = reference.Name;
            if (string.IsNullOrEmpty(name) || IsFrameworkAssembly(name))
            {
                continue;
            }

            builder.Add(name);
        }

        return builder.ToImmutable();
    }

    /// <summary>Determines whether <paramref name="assemblyName" /> is a runtime, test, or library assembly rather than product code.</summary>
    /// <param name="assemblyName">The referenced assembly simple name.</param>
    /// <returns>True when the assembly is framework/tooling infrastructure.</returns>
    private static bool IsFrameworkAssembly(string assemblyName)
    {
        foreach (var prefix in NonProductionAssemblyPrefixes)
        {
            if (assemblyName.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return assemblyName.EndsWith(".Verification", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Tests", StringComparison.Ordinal);
    }

    /// <summary>Returns the LiteVerify attribute kind (<c>Property</c>, <c>Simulation</c>, or <c>Theorem</c>), or null.</summary>
    /// <param name="method">The candidate method symbol.</param>
    /// <returns>The verification kind name, or null.</returns>
    private static string? VerificationKindOf(IMethodSymbol method)
    {
        foreach (var attr in method.GetAttributes())
        {
            var name = attr.AttributeClass?.Name;
            if (name is "PropertyAttribute" or "Property")
            {
                return "Property";
            }

            if (name is "SimulationAttribute" or "Simulation")
            {
                return "Simulation";
            }

            if (name is "TheoremAttribute" or "Theorem")
            {
                return "Theorem";
            }
        }

        return null;
    }

    /// <summary>Returns true when any operation in the method references a type or member from <paramref name="productionAssemblies" />.</summary>
    /// <param name="context">The operation block analysis context.</param>
    /// <param name="productionAssemblies">Referenced production assembly names.</param>
    /// <returns>True when real production code is exercised.</returns>
    private static bool ReferencesProductionType(
        OperationBlockAnalysisContext context,
        ImmutableHashSet<string> productionAssemblies)
    {
        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.DescendantsAndSelf())
            {
                if (IsProductionType(operation.Type, productionAssemblies))
                {
                    return true;
                }

                switch (operation)
                {
                    case IInvocationOperation invocation:
                        if (IsProductionSymbol(invocation.TargetMethod.ContainingType, productionAssemblies))
                        {
                            return true;
                        }

                        foreach (var typeArg in invocation.TargetMethod.TypeArguments)
                        {
                            if (IsProductionType(typeArg, productionAssemblies))
                            {
                                return true;
                            }
                        }

                        break;

                    case IObjectCreationOperation creation:
                        if (IsProductionType(creation.Type, productionAssemblies))
                        {
                            return true;
                        }

                        break;

                    case IMemberReferenceOperation memberRef:
                        if (IsProductionSymbol(memberRef.Member.ContainingType, productionAssemblies))
                        {
                            return true;
                        }

                        break;

                    case ITypeOfOperation typeOfOp:
                        if (IsProductionType(typeOfOp.TypeOperand, productionAssemblies))
                        {
                            return true;
                        }

                        break;
                }
            }
        }

        return false;
    }

    /// <summary>Determines whether <paramref name="type" /> or any of its generic type arguments comes from a production assembly.</summary>
    /// <param name="type">The type symbol to inspect.</param>
    /// <param name="productionAssemblies">Referenced production assembly names.</param>
    /// <returns>True when the type originates in a production assembly.</returns>
    private static bool IsProductionType(ITypeSymbol? type, ImmutableHashSet<string> productionAssemblies)
    {
        if (type is null)
        {
            return false;
        }

        if (IsProductionSymbol(type, productionAssemblies))
        {
            return true;
        }

        if (type is INamedTypeSymbol named)
        {
            foreach (var arg in named.TypeArguments)
            {
                if (IsProductionType(arg, productionAssemblies))
                {
                    return true;
                }
            }
        }
        else if (type is IArrayTypeSymbol array)
        {
            return IsProductionType(array.ElementType, productionAssemblies);
        }

        return false;
    }

    /// <summary>Determines whether <paramref name="symbol" /> is declared in one of <paramref name="productionAssemblies" />.</summary>
    /// <param name="symbol">The symbol to inspect.</param>
    /// <param name="productionAssemblies">Referenced production assembly names.</param>
    /// <returns>True when the containing assembly is a referenced production assembly.</returns>
    private static bool IsProductionSymbol(ISymbol? symbol, ImmutableHashSet<string> productionAssemblies)
    {
        var assemblyName = symbol?.ContainingAssembly?.Name;
        return !string.IsNullOrEmpty(assemblyName) && productionAssemblies.Contains(assemblyName!);
    }
}
