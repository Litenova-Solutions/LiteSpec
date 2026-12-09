using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2054: an event handler never adds, updates, removes or saves a read-model set by hand.</summary>
/// <follows>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReadModelHandWriteAnalyzer : LayerAnalyzer
{
    /// <summary>The set write methods the rule reports on a read-model set.</summary>
    private static readonly string[] WriteMethods =
    [
        "Add",
        "AddRange",
        "Update",
        "Remove",
        "RemoveRange",
        "ExecuteDeleteAsync",
        "ExecuteUpdateAsync",
    ];

    /// <summary>The context commit the rule reports when the context exposes a read-model set.</summary>
    private const string CommitMethod = "SaveChangesAsync";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2054);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the read model hand write analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeInvocation(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeInvocation(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!IsWriteMethod(method.Name) && !method.Name.Equals(CommitMethod, StringComparison.Ordinal))
        {
            return;
        }

        if (InnermostType(context.ContainingSymbol) is not INamedTypeSymbol handler || !IsEventHandler(handler))
        {
            return;
        }

        if (method.Name.Equals(CommitMethod, StringComparison.Ordinal))
        {
            if (ReadModelOfContext(invocation.Instance?.Type) is string committed)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2054, MemberLocation(invocation), handler.Name, method.Name, committed));
            }

            return;
        }

        if (invocation.Instance?.Type is not INamedTypeSymbol receiver || !IsWriteSet(receiver))
        {
            return;
        }

        foreach (var argument in receiver.TypeArguments)
        {
            if (argument is INamedTypeSymbol element && IsReadModel(element, context.Compilation))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2054, MemberLocation(invocation), handler.Name, method.Name, element.Name));
                return;
            }
        }
    }

    /// <summary>Returns true when the name is a set write method; otherwise false.</summary>
    /// <param name="name">The method name under inspection.</param>
    /// <returns>True when the name is a set write method; otherwise false.</returns>
    private static bool IsWriteMethod(string name)
    {
        foreach (var write in WriteMethods)
        {
            if (name.Equals(write, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the first read model the context exposes through a write set, or null when it exposes none.</summary>
    /// <param name="type">The receiver type of the commit call, or null when the call has none.</param>
    /// <returns>The read-model simple name, or null when no member holds a read-model set.</returns>
    private static string? ReadModelOfContext(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol context)
        {
            return null;
        }

        foreach (var member in context.GetMembers().OrderBy(static member => member.Name, StringComparer.Ordinal))
        {
            ITypeSymbol? held = member switch
            {
                IPropertySymbol property => property.Type,
                IFieldSymbol field => field.Type,
                _ => null,
            };

            if (held is INamedTypeSymbol set && IsWriteSet(set))
            {
                foreach (var argument in set.TypeArguments)
                {
                    if (argument is INamedTypeSymbol element && IsReadModelMember(element))
                    {
                        return element.Name;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Returns true when the type is a write set: a set by name, or a queryable surface; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the name ends in Set or the type implements IQueryable.</returns>
    private static bool IsWriteSet(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("Set", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IQueryable", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a read model: declared under a ReadModels folder or namespace; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the declaring file sits under ReadModels, or the namespace names ReadModels.</returns>
    private static bool IsReadModel(INamedTypeSymbol type, Compilation compilation)
    {
        if (CodeMap.SourceFileOf(type, compilation) is string file
            && file.Replace('\\', '/').Contains("/ReadModels/", StringComparison.Ordinal))
        {
            return true;
        }

        return IsReadModelMember(type);
    }

    /// <summary>Returns true when the namespace names a read model; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the namespace contains a ReadModels segment.</returns>
    private static bool IsReadModelMember(INamedTypeSymbol type) =>
        type.ContainingNamespace?.ToDisplayString().Split('.').Contains("ReadModels") == true;

    /// <summary>Returns true when the type is an event handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type implements IEventHandler.</returns>
    private static bool IsEventHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IEventHandler", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The type, or null when none applies.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol? symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location.</returns>
    private static Location MemberLocation(IInvocationOperation invocation)
    {
        if (invocation.Syntax is InvocationExpressionSyntax syntax)
        {
            if (syntax.Expression is MemberAccessExpressionSyntax access)
            {
                return access.Name.GetLocation();
            }

            if (syntax.Expression is MemberBindingExpressionSyntax binding)
            {
                return binding.Name.GetLocation();
            }

            return syntax.Expression.GetLocation();
        }

        return invocation.Syntax.GetLocation();
    }
}
