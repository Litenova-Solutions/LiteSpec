using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2046: a handler batches its asynchronous reads before a loop instead of reading inside it.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerLoopReadAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2046);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the handler loop read analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeLoop(c, scope), OperationKind.Loop);
    }

    /// <summary>Analyzes the loop.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeLoop(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var loop = (ILoopOperation)context.Operation;
        if (loop.LoopKind is not (LoopKind.For or LoopKind.ForEach or LoopKind.While))
        {
            return;
        }

        var holder = InnermostType(context.ContainingSymbol);
        if (holder == null || !IsHandler(holder))
        {
            return;
        }

        var reads = new List<IInvocationOperation>();
        CollectReads(loop.Body, reads);
        var model = context.Operation.SemanticModel;

        foreach (var read in reads)
        {
            if (IsDirectAsyncRead(read.TargetMethod)
                || (model is not null && read.Syntax.SyntaxTree is SyntaxTree tree
                    && IsHelperRead(read.TargetMethod, holder, model, tree)))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2046, MemberLocation(read), holder.Name, read.TargetMethod.Name));
            }
        }
    }

    /// <summary>Collects the reads.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="reads">The read operations collected so far.</param>
    private static void CollectReads(IOperation? operation, List<IInvocationOperation> reads)
    {
        if (operation == null)
        {
            return;
        }

        foreach (var child in operation.ChildOperations)
        {
            if (child is ILoopOperation)
            {
                // A nested loop reports its own reads, so this walk stops at its edge.
                continue;
            }

            if (child is IInvocationOperation invocation)
            {
                reads.Add(invocation);
            }

            CollectReads(child, reads);
        }
    }

    /// <summary>Returns true when the invocation is a direct asynchronous read; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>True for QueryAsync on IQueryMediator, any IReadDbContext call, or an Async call on a repository.</returns>
    private static bool IsDirectAsyncRead(IMethodSymbol method)
    {
        var receiver = method.ContainingType;
        if (receiver is null)
        {
            return false;
        }

        if (receiver.Name.Equals("IQueryMediator", StringComparison.Ordinal))
        {
            return method.Name.Equals("QueryAsync", StringComparison.Ordinal);
        }

        if (receiver.Name.Equals("IReadDbContext", StringComparison.Ordinal))
        {
            return true;
        }

        return receiver.Name.EndsWith("Repository", StringComparison.Ordinal)
            && method.Name.EndsWith("Async", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the call runs a private helper of the holder that reads asynchronously; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <param name="holder">The handler type holding the loop.</param>
    /// <param name="model">The semantic model of the tree holding the loop.</param>
    /// <param name="tree">The tree holding the loop.</param>
    /// <returns>True when a private helper of the holder in the same tree contains a direct asynchronous read.</returns>
    private static bool IsHelperRead(IMethodSymbol method, INamedTypeSymbol holder, SemanticModel model, SyntaxTree tree)
    {
        if (method.MethodKind != MethodKind.Ordinary
            || method.DeclaredAccessibility != Accessibility.Private
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, holder))
        {
            return false;
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree != tree)
            {
                continue;
            }

            var root = reference.GetSyntax();
            foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (model.GetSymbolInfo(invocation).Symbol is IMethodSymbol called && IsDirectAsyncRead(called))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type handles, reacts to, or runs backend work; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a command or query handler, a reaction, or a job.</returns>
    private static bool IsHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("QueryHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("Job", StringComparison.Ordinal)
            || type.Name.EndsWith("Worker", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "ICommandHandler" or "IQueryHandler" or "IEventHandler")
            {
                return true;
            }
        }

        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            if (current.Name.Equals("BackgroundService", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The type, or null when none applies.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingSymbol)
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
