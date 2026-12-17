using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1019: Domain declares no asynchronous method; only repository interfaces declare asynchronous members.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainAsyncMethodAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1019);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the domain async method analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;
        var scope = FileScope.For(compilation, context.Options, AppliesTo);
        var task = compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
        var genericTask = compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1");
        var valueTask = compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask");
        var genericValueTask = compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask`1");
        var asyncEnumerable = compilation.GetTypeByMetadataName("System.Collections.Generic.IAsyncEnumerable`1");
        context.RegisterSymbolAction(
            symbolContext => Analyze(symbolContext, scope, task, genericTask, valueTask, genericValueTask, asyncEnumerable),
            SymbolKind.Method);
    }

    /// <summary>Analyzes the method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="task">The task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="genericTask">The generic task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="valueTask">The value task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="genericValueTask">The generic value task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="asyncEnumerable">The async enumerable supplied for the check, or null when the compilation does not provide it.</param>
    private static void Analyze(
        SymbolAnalysisContext context,
        FileScope scope,
        INamedTypeSymbol? task,
        INamedTypeSymbol? genericTask,
        INamedTypeSymbol? valueTask,
        INamedTypeSymbol? genericValueTask,
        INamedTypeSymbol? asyncEnumerable)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var method = (IMethodSymbol)context.Symbol;
        if (method.MethodKind != MethodKind.Ordinary
            || method.IsImplicitlyDeclared
            || method.DeclaringSyntaxReferences.Length == 0)
        {
            return;
        }

        if (!method.IsAsync
            && !ReturnsTaskLike(method.ReturnType, task, genericTask, valueTask, genericValueTask, asyncEnumerable))
        {
            return;
        }

        if (IsRepositoryMember(method))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1019, method.Locations[0], method.Name));
    }

    /// <summary>Returns true when the return type is an asynchronous task-like type; otherwise false.</summary>
    /// <param name="returns">The return type under inspection.</param>
    /// <param name="task">The task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="genericTask">The generic task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="valueTask">The value task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="genericValueTask">The generic value task supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="asyncEnumerable">The async enumerable supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the return type is Task, Task of T, ValueTask, ValueTask of T, or IAsyncEnumerable of T.</returns>
    private static bool ReturnsTaskLike(
        ITypeSymbol returns,
        INamedTypeSymbol? task,
        INamedTypeSymbol? genericTask,
        INamedTypeSymbol? valueTask,
        INamedTypeSymbol? genericValueTask,
        INamedTypeSymbol? asyncEnumerable)
    {
        if (returns is not INamedTypeSymbol named)
        {
            return false;
        }

        var definition = named.OriginalDefinition;
        return IsDefinition(definition, task)
            || IsDefinition(definition, genericTask)
            || IsDefinition(definition, valueTask)
            || IsDefinition(definition, genericValueTask)
            || IsDefinition(definition, asyncEnumerable);
    }

    /// <summary>Returns true when the candidate is the known type definition; otherwise false.</summary>
    /// <param name="candidate">The type declaration that may carry the mark.</param>
    /// <param name="known">The known supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the candidate is the known type definition.</returns>
    private static bool IsDefinition(INamedTypeSymbol candidate, INamedTypeSymbol? known) =>
        known is not null && SymbolEqualityComparer.Default.Equals(candidate, known);

    /// <summary>Returns true when the method belongs to a repository contract; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method is declared on a repository interface or implements one of its members.</returns>
    private static bool IsRepositoryMember(IMethodSymbol method)
    {
        var containing = method.ContainingType;
        if (containing is not null
            && containing.TypeKind == TypeKind.Interface
            && IsRepositoryInterface(containing))
        {
            return true;
        }

        foreach (var explicitMember in method.ExplicitInterfaceImplementations)
        {
            if (explicitMember.ContainingType is not null && IsRepositoryInterface(explicitMember.ContainingType))
            {
                return true;
            }
        }

        if (containing is null)
        {
            return false;
        }

        foreach (var face in containing.AllInterfaces)
        {
            if (!IsRepositoryInterface(face))
            {
                continue;
            }

            foreach (var member in face.GetMembers(method.Name))
            {
                if (member is IMethodSymbol interfaceMethod
                    && SymbolEqualityComparer.Default.Equals(
                        containing.FindImplementationForInterfaceMember(interfaceMethod), method))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a repository interface; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the interface name starts with I and ends with Repository.</returns>
    private static bool IsRepositoryInterface(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Interface
        && type.Name.StartsWith("I", StringComparison.Ordinal)
        && type.Name.EndsWith("Repository", StringComparison.Ordinal);
}
