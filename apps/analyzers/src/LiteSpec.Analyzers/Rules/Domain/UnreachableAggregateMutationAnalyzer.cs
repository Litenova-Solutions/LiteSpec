using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1039: reports mutating aggregate root methods that have zero callers in Application or ModuleApi.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnreachableAggregateMutationAnalyzer : LayerAnalyzer
{
    /// <summary>Method name prefixes treated as non-mutating queries, guards, or projections.</summary>
    private static readonly string[] ExemptPrefixes =
    [
        "Ensure",
        "Is",
        "Has",
        "Can",
        "Get",
        "Try",
        "To",
        "Format",
        "Compute",
        "Calculate",
        "Describe",
        "Extract",
        "Map",
        "Build",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1039);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var domainScope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var callerScope = FileScope.For(
            context.Compilation,
            context.Options,
            layer => layer == ArchitectureLayer.Application || layer == ArchitectureLayer.ModuleApi);

        var hasDomainFile = false;
        var hasApplicationFile = false;
        foreach (var tree in context.Compilation.SyntaxTrees)
        {
            var layer = domainScope.LayerOf(tree);
            if (layer == ArchitectureLayer.Domain)
            {
                hasDomainFile = true;
            }
            else if (layer == ArchitectureLayer.Application)
            {
                hasApplicationFile = true;
            }

            if (hasDomainFile && hasApplicationFile)
            {
                break;
            }
        }

        if (!hasDomainFile || !hasApplicationFile)
        {
            return;
        }

        var candidateMethods = new ConcurrentBag<IMethodSymbol>();
        var invokedMethods = new ConcurrentDictionary<IMethodSymbol, byte>(SymbolEqualityComparer.Default);

        context.RegisterSymbolAction(c =>
        {
            var type = (INamedTypeSymbol)c.Symbol;
            if (type.TypeKind != TypeKind.Class
                || type.IsAbstract
                || !domainScope.AppliesTo(type)
                || !IsAggregateRoot(type))
            {
                return;
            }

            foreach (var member in type.GetMembers())
            {
                if (member is IMethodSymbol method && IsMutatingCandidate(method, type))
                {
                    candidateMethods.Add(method.OriginalDefinition);
                }
            }
        }, SymbolKind.NamedType);

        context.RegisterOperationAction(c =>
        {
            if (!callerScope.AppliesTo(c.Operation.Syntax.SyntaxTree))
            {
                return;
            }

            if (c.Operation is IInvocationOperation invocation)
            {
                invokedMethods.TryAdd(invocation.TargetMethod.OriginalDefinition, 0);
            }
        }, OperationKind.Invocation);

        context.RegisterCompilationEndAction(c =>
        {
            foreach (var method in candidateMethods)
            {
                if (invokedMethods.ContainsKey(method))
                {
                    continue;
                }

                var location = method.Locations.FirstOrDefault(l => l.IsInSource);
                if (location is not null)
                {
                    c.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1039,
                        location,
                        method.ContainingType.Name,
                        method.Name));
                }
            }
        });
    }

    /// <summary>Returns true when a method is a public/internal mutating aggregate method candidate.</summary>
    /// <param name="method">The method symbol.</param>
    /// <param name="owner">The declaring aggregate root.</param>
    /// <returns>True when it should be checked for Application/ModuleApi callers.</returns>
    private static bool IsMutatingCandidate(IMethodSymbol method, INamedTypeSymbol owner)
    {
        if (method.IsStatic
            || method.IsAbstract
            || method.IsOverride
            || method.IsImplicitlyDeclared
            || method.MethodKind != MethodKind.Ordinary
            || method.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
        {
            return false;
        }

        foreach (var prefix in ExemptPrefixes)
        {
            if (method.Name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }
        }

        var returnType = method.ReturnType;
        if (returnType.SpecialType == SpecialType.System_Void)
        {
            return true;
        }

        if (returnType.Name is "Task" or "ValueTask"
            && (returnType.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks"))
        {
            return true;
        }

        return SymbolEqualityComparer.Default.Equals(returnType, owner)
            || (returnType is INamedTypeSymbol namedReturn && IsAggregateRoot(namedReturn));
    }

    /// <summary>Returns true when the type is an aggregate root.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when deriving from AggregateRoot&lt;T&gt; or implementing IAggregateRoot.</returns>
    private static bool IsAggregateRoot(INamedTypeSymbol type) =>
        Aggregates.IsRoot(type)
        || type.AllInterfaces.Any(i => i.Name.Equals("IAggregateRoot", StringComparison.Ordinal));
}
