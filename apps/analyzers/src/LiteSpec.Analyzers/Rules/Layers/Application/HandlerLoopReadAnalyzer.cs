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
        context.RegisterOperationAction(c => AnalyzeFanOut(c, scope), OperationKind.Invocation);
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

        foreach (var read in reads)
        {
            if (IsReadInvocation(read, holder, context.Compilation))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2046, MemberLocation(read), holder.Name, read.TargetMethod.Name));
            }
        }
    }

    /// <summary>Analyzes a Task.WhenAll fan-out for asynchronous reads in its tasks.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeFanOut(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (!invocation.TargetMethod.Name.Equals("WhenAll", StringComparison.Ordinal)
            || invocation.TargetMethod.ContainingType?.Name.Equals("Task", StringComparison.Ordinal) != true)
        {
            return;
        }

        if (HasLoopAncestor(invocation))
        {
            // The loop analysis already reports the reads in this fan-out.
            return;
        }

        var holder = InnermostType(context.ContainingSymbol);
        if (holder == null || !IsHandler(holder))
        {
            return;
        }

        foreach (var descendant in invocation.DescendantsAndSelf().OfType<IInvocationOperation>())
        {
            if (ReferenceEquals(descendant, invocation))
            {
                continue;
            }

            if (IsReadInvocation(descendant, holder, context.Compilation))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2046, MemberLocation(descendant), holder.Name, descendant.TargetMethod.Name));
            }
        }
    }

    /// <summary>Returns true when an ancestor operation is a loop; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <returns>True when a loop encloses the operation.</returns>
    private static bool HasLoopAncestor(IOperation operation)
    {
        for (IOperation? current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is ILoopOperation)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the invocation reads asynchronously, directly or through a handler helper; otherwise false.</summary>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    /// <param name="holder">The handler type holding the call.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <returns>True for a direct asynchronous read or a helper call that transitively reads.</returns>
    private static bool IsReadInvocation(IInvocationOperation invocation, INamedTypeSymbol holder, Compilation compilation) =>
        IsDirectAsyncRead(invocation)
        || (IsHandlerHelperCall(invocation, holder)
            && HelperContainsRead(invocation.TargetMethod, holder, compilation, new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default)));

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
    /// <param name="invocation">The invocation operation whose target and receiver the check reads.</param>
    /// <returns>True for QueryAsync on IQueryMediator, any read context call, an Async call on a repository, a document load, a set find, or a bag read.</returns>
    private static bool IsDirectAsyncRead(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        var receiver = method.ContainingType;
        if (receiver is null)
        {
            return false;
        }

        if (receiver.Name.Equals("IQueryMediator", StringComparison.Ordinal))
        {
            return method.Name.Equals("QueryAsync", StringComparison.Ordinal);
        }

        if (receiver.Name.Equals("IReadDbContext", StringComparison.Ordinal)
            || NamesReadContext(receiver)
            || invocation.Instance?.Type is { } instanceType && NamesReadContext(instanceType))
        {
            return true;
        }

        if (receiver.Name.Equals("IDocumentSession", StringComparison.Ordinal))
        {
            return method.Name is "LoadAsync" or "LoadManyAsync";
        }

        if (method.Name.Equals("FindAsync", StringComparison.Ordinal)
            && (receiver.Name.StartsWith("DbSet", StringComparison.Ordinal)
                || IsDbContextLike(receiver)
                || invocation.Instance?.Type is { } findReceiver && IsDbContextLike(findReceiver)))
        {
            return true;
        }

        if (receiver.Name.EndsWith("Repository", StringComparison.Ordinal)
            && method.Name.EndsWith("Async", StringComparison.Ordinal))
        {
            return true;
        }

        return invocation.Instance?.Type is { } bagReceiver
            && method.Name.EndsWith("Async", StringComparison.Ordinal)
            && HoldsStoreDependency(bagReceiver);
    }

    /// <summary>Returns true when the type is or implements the read context; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for the read context type and its implementors.</returns>
    private static bool NamesReadContext(ITypeSymbol type) =>
        type.Name.Equals("IReadDbContext", StringComparison.Ordinal)
        || (type is INamedTypeSymbol named
            && named.AllInterfaces.Any(contract => contract.Name.Equals("IReadDbContext", StringComparison.Ordinal)));

    /// <summary>Returns true when the type is a database context; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is DbContext, ends in DbContext, or derives from DbContext.</returns>
    private static bool IsDbContextLike(ITypeSymbol type)
    {
        for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("DbContext", StringComparison.Ordinal)
                || current.Name.EndsWith("DbContext", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type holds a store dependency through its members; otherwise false.</summary>
    /// <param name="type">The receiver type under inspection.</param>
    /// <returns>True when a member within three steps is a repository, session, or database context.</returns>
    private static bool HoldsStoreDependency(ITypeSymbol type) =>
        type is INamedTypeSymbol named
        && HoldsStoreDependency(named, depth: 0, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default));

    /// <summary>Returns true when the type holds a store dependency through its members; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="depth">The current unwrapping depth.</param>
    /// <param name="visited">The types already visited on this walk.</param>
    /// <returns>True when a member within three steps is a store dependency.</returns>
    private static bool HoldsStoreDependency(INamedTypeSymbol type, int depth, HashSet<INamedTypeSymbol> visited)
    {
        if (depth > 3 || !visited.Add(type.OriginalDefinition))
        {
            return false;
        }

        foreach (var member in type.GetMembers())
        {
            ITypeSymbol? held = member switch
            {
                IPropertySymbol { IsStatic: false } property => property.Type,
                IFieldSymbol { IsStatic: false } field => field.Type,
                _ => null,
            };
            if (held is null)
            {
                continue;
            }

            if (IsStoreLeaf(held))
            {
                return true;
            }

            if (held is INamedTypeSymbol nested && HoldsStoreDependency(nested, depth + 1, visited))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a store dependency; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, session, or database context type.</returns>
    private static bool IsStoreLeaf(ITypeSymbol type) =>
        type.Name.EndsWith("Repository", StringComparison.Ordinal)
        || type.Name.Equals("IDocumentSession", StringComparison.Ordinal)
        || type.Name.EndsWith("Session", StringComparison.Ordinal)
        || IsDbContextLike(type);

    /// <summary>Returns true when the invocation calls a private or internal helper of the holder, or a local function inside it; otherwise false.</summary>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    /// <param name="holder">The handler type holding the call.</param>
    /// <returns>True for a helper the holder declares.</returns>
    private static bool IsHandlerHelperCall(IInvocationOperation invocation, INamedTypeSymbol holder)
    {
        var target = invocation.TargetMethod;
        if (target.MethodKind == MethodKind.LocalFunction)
        {
            for (var current = target.ContainingSymbol; current is not null; current = current.ContainingSymbol)
            {
                if (SymbolEqualityComparer.Default.Equals(current, holder))
                {
                    return true;
                }
            }

            return false;
        }

        return target.MethodKind == MethodKind.Ordinary
            && target.DeclaredAccessibility is Accessibility.Private or Accessibility.Internal
            && (invocation.Instance is null || invocation.Instance is IInstanceReferenceOperation)
            && target.ContainingType is not null
            && SymbolEqualityComparer.Default.Equals(target.ContainingType, holder);
    }

    /// <summary>Returns true when a handler helper transitively reads asynchronously; otherwise false.</summary>
    /// <param name="method">The helper method under inspection.</param>
    /// <param name="holder">The handler type holding the call.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack.</param>
    /// <returns>True when the helper body, or a helper it calls, holds a direct asynchronous read.</returns>
    private static bool HelperContainsRead(IMethodSymbol method, INamedTypeSymbol holder, Compilation compilation, HashSet<IMethodSymbol> visited)
    {
        if (!visited.Add(method.OriginalDefinition))
        {
            return false;
        }

        var body = HelperBodyOf(method, compilation);
        if (body is null)
        {
            visited.Remove(method.OriginalDefinition);
            return false;
        }

        try
        {
            foreach (var descendant in body.DescendantsAndSelf().OfType<IInvocationOperation>())
            {
                if (IsDirectAsyncRead(descendant))
                {
                    return true;
                }

                if (IsHandlerHelperCall(descendant, holder)
                    && HelperContainsRead(descendant.TargetMethod, holder, compilation, visited))
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            visited.Remove(method.OriginalDefinition);
        }
    }

    /// <summary>Returns the body operation of a helper method or local function, or null when it has none.</summary>
    /// <param name="method">The helper method under inspection.</param>
    /// <param name="compilation">The compilation whose semantic model reads the body.</param>
    /// <returns>The body operation, or null.</returns>
    private static IOperation? HelperBodyOf(IMethodSymbol method, Compilation compilation)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax();
            SyntaxNode? body = syntax switch
            {
                MethodDeclarationSyntax declaration => declaration.Body ?? (SyntaxNode?)declaration.ExpressionBody?.Expression,
                LocalFunctionStatementSyntax local => local.Body ?? (SyntaxNode?)local.ExpressionBody?.Expression,
                _ => null,
            };
            if (body is null)
            {
                continue;
            }

#pragma warning disable RS1030 // The expansion reads only the handler own helper bodies.
            var model = compilation.GetSemanticModel(syntax.SyntaxTree);
#pragma warning restore RS1030
            return model.GetOperation(body);
        }

        return null;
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
