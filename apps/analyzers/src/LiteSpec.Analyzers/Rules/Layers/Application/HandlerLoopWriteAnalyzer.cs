using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2015: a command handler never changes records in a loop, unless its use case states per-record consistency.</summary>
/// <follows>litespec/core/backend-application#issue-per-record-work-from-a-job</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerLoopWriteAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2015);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the handler loop write analyzer rule with the compilation
    ///     context. The records load once per compilation, on the first loop write the rule reports on.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var options = context.Options;
        var cancellationToken = context.CancellationToken;
        var records = new Lazy<CompilationRecords?>(() => CompilationRecords.Load(options, cancellationToken));
        context.RegisterOperationAction(c => AnalyzeLoop(c, scope, records), OperationKind.Loop);
    }

    /// <summary>Analyzes the loop.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="records">The consumer's records, loaded once per compilation on the first loop write the rule reports on.</param>
    private static void AnalyzeLoop(OperationAnalysisContext context, FileScope scope, Lazy<CompilationRecords?> records)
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

        var handler = InnermostType(context.ContainingSymbol);
        if (handler == null || !IsCommandHandler(handler))
        {
            return;
        }

        var writes = new List<IInvocationOperation>();
        CollectWrites(loop.Body, handler, context.Compilation, writes);

        var reportable = new List<IInvocationOperation>(writes.Count);

        foreach (var write in writes)
        {
            if (!IsFollowedByLeave(write, loop))
            {
                reportable.Add(write);
            }
        }

        if (reportable.Count == 0)
        {
            return;
        }

        if (IsPerRecordCommand(handler, records.Value))
        {
            return;
        }

        foreach (var write in reportable)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2015, MemberLocation(write), handler.Name, write.TargetMethod.Name));
        }
    }

    // Whether the write runs at most once per invocation: a search loop that acts on
    // the first item with work and then leaves, so no batch rolls back together.
    /// <summary>Returns true when the write is followed by leave; otherwise false.</summary>
    /// <param name="write">The write operation under inspection.</param>
    /// <param name="loop">The loop statement under inspection.</param>
    /// <returns>True when the write is followed by leave; otherwise false.</returns>
    private static bool IsFollowedByLeave(IInvocationOperation write, ILoopOperation loop)
    {
        var child = (IOperation)write;
        for (var parent = write.Parent; parent != null && parent != loop; child = parent, parent = parent.Parent)
        {
            if (parent is IBlockOperation block)
            {
                var operations = block.Operations;
                for (var i = 0; i < operations.Length - 1; i++)
                {
                    if (operations[i] == child && Leaves(operations[i + 1]))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the leaves condition holds; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <returns>True when the leaves condition holds; otherwise false.</returns>
    private static bool Leaves(IOperation operation) =>
        operation switch
        {
            IReturnOperation or IThrowOperation => true,
            IExpressionStatementOperation { Operation: IThrowOperation } => true,
            IBlockOperation block => block.Operations.Length > 0 && Leaves(block.Operations[block.Operations.Length - 1]),
            _ => false,
        };

    /// <summary>Collects the writes, following handler helpers the loop calls.</summary>
    /// <param name="operation">The operation supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="handler">The handler type holding the loop.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="writes">The write operations collected so far.</param>
    private static void CollectWrites(IOperation? operation, INamedTypeSymbol handler, Compilation compilation, List<IInvocationOperation> writes)
    {
        if (operation == null)
        {
            return;
        }

        foreach (var child in operation.ChildOperations)
        {
            if (child is ILoopOperation)
            {
                // A nested loop reports its own writes, so this walk stops at its edge.
                continue;
            }

            if (child is IInvocationOperation invocation)
            {
                if (IsRepositoryWrite(invocation))
                {
                    writes.Add(invocation);
                }
                else if (IsHandlerHelperCall(invocation, handler)
                    && HelperContainsWrite(invocation.TargetMethod, handler, compilation, new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default)))
                {
                    // The helper call in the loop is the write the loop repeats.
                    writes.Add(invocation);
                }
            }

            CollectWrites(child, handler, compilation, writes);
        }
    }

    /// <summary>Returns true when a handler helper transitively writes; otherwise false.</summary>
    /// <param name="method">The helper method under inspection.</param>
    /// <param name="handler">The handler type holding the loop.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack.</param>
    /// <returns>True when the helper body, or a helper it calls, holds a repository write.</returns>
    private static bool HelperContainsWrite(IMethodSymbol method, INamedTypeSymbol handler, Compilation compilation, HashSet<IMethodSymbol> visited)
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
            return SubtreeContainsWrite(body, handler, compilation, visited);
        }
        finally
        {
            visited.Remove(method.OriginalDefinition);
        }
    }

    /// <summary>Returns true when the operation subtree holds a write or a helper call that writes; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <param name="handler">The handler type holding the loop.</param>
    /// <param name="compilation">The compilation whose semantic models resolve helper bodies.</param>
    /// <param name="visited">The helper methods on the current expansion stack.</param>
    /// <returns>True when a descendant invocation writes, directly or through a helper.</returns>
    private static bool SubtreeContainsWrite(IOperation operation, INamedTypeSymbol handler, Compilation compilation, HashSet<IMethodSymbol> visited)
    {
        foreach (var descendant in operation.DescendantsAndSelf())
        {
            if (descendant is not IInvocationOperation invocation)
            {
                continue;
            }

            if (IsRepositoryWrite(invocation))
            {
                return true;
            }

            if (IsHandlerHelperCall(invocation, handler)
                && HelperContainsWrite(invocation.TargetMethod, handler, compilation, visited))
            {
                return true;
            }
        }

        return false;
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

    /// <summary>Returns true when the invocation calls a private or internal helper of the handler, or a local function inside it; otherwise false.</summary>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    /// <param name="handler">The handler type holding the loop.</param>
    /// <returns>True for a helper the handler declares.</returns>
    private static bool IsHandlerHelperCall(IInvocationOperation invocation, INamedTypeSymbol handler)
    {
        var target = invocation.TargetMethod;
        if (target.MethodKind == MethodKind.LocalFunction)
        {
            for (var current = target.ContainingSymbol; current is not null; current = current.ContainingSymbol)
            {
                if (SymbolEqualityComparer.Default.Equals(current, handler))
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
            && SymbolEqualityComparer.Default.Equals(target.ContainingType, handler);
    }

    /// <summary>Returns true when the invocation is repository write; otherwise false.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>True for a store verb on a repository, a document session, a database context, or a dependency bag.</returns>
    private static bool IsRepositoryWrite(IInvocationOperation invocation)
    {
        var receiver = invocation.Instance?.Type;
        if (receiver is null && invocation.TargetMethod.IsExtensionMethod && invocation.Arguments.Length > 0)
        {
            receiver = invocation.Arguments[0].Value.Type;
        }

        if (receiver is null)
        {
            return false;
        }

        var unwrapped = Unwrap(receiver);
        var methodName = invocation.TargetMethod.Name;
        if (methodName.Equals("EraseWorkspaceAsync", StringComparison.Ordinal))
        {
            return true;
        }

        if (methodName is "StageAsync" or "StoreAll" or "RecordFacts")
        {
            return IsStoreReceiver(unwrapped);
        }

        if (methodName is not ("Store" or "Remove" or "Add" or "Update" or "Delete"
            or "StoreAsync" or "RemoveAsync" or "AddAsync" or "UpdateAsync" or "DeleteAsync"))
        {
            return false;
        }

        if (unwrapped.Name.EndsWith("Repository", StringComparison.Ordinal))
        {
            return true;
        }

        if (unwrapped.Name.Equals("IDocumentSession", StringComparison.Ordinal)
            && methodName is "Store" or "Delete" or "StoreAsync" or "DeleteAsync")
        {
            return true;
        }

        if (IsDbContextLike(unwrapped)
            && methodName is "Add" or "Update" or "Remove" or "AddAsync" or "UpdateAsync" or "RemoveAsync")
        {
            return true;
        }

        return HoldsStoreDependency(unwrapped);
    }

    /// <summary>Returns true when the type is a repository, a session, a database context, or a bag holding one; otherwise false.</summary>
    /// <param name="type">The receiver type under inspection.</param>
    /// <returns>True when a staged write on the receiver persists records.</returns>
    private static bool IsStoreReceiver(ITypeSymbol type) =>
        type.Name.EndsWith("Repository", StringComparison.Ordinal)
        || type.Name.Equals("IDocumentSession", StringComparison.Ordinal)
        || IsDbContextLike(type)
        || HoldsStoreDependency(type);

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

            var memberType = Unwrap(held);
            if (IsStoreLeaf(memberType))
            {
                return true;
            }

            if (memberType is INamedTypeSymbol nested && HoldsStoreDependency(nested, depth + 1, visited))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a store dependency; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, a session, or a database context type.</returns>
    private static bool IsStoreLeaf(ITypeSymbol type) =>
        type.Name.EndsWith("Repository", StringComparison.Ordinal)
        || type.Name.Equals("IDocumentSession", StringComparison.Ordinal)
        || type.Name.EndsWith("Session", StringComparison.Ordinal)
        || IsDbContextLike(type);

    /// <summary>Returns the unwrapped type behind a nullable wrapper.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The type behind the nullable wrapper, or the type itself.</returns>
    private static ITypeSymbol Unwrap(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return type;
    }

    /// <summary>Whether the handler's use case states per-record consistency, which stages several independent instances in one commit.</summary>
    /// <param name="handler">The command handler type whose marks name its use case.</param>
    /// <param name="records">The consumer's records, or null when no project file is in reach.</param>
    /// <returns>True when an implements mark names a use case whose consistency mode is per-record.</returns>
    private static bool IsPerRecordCommand(INamedTypeSymbol handler, CompilationRecords? records)
    {
        if (records is null)
        {
            return false;
        }

        foreach (var reference in handler.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not MemberDeclarationSyntax member)
            {
                continue;
            }

            foreach (var mark in MarkReader.Read(member))
            {
                if (mark.Verb != MarkVerb.Implements
                    || !mark.ProvesImplementation
                    || !mark.RecordId.StartsWith(RecordTypes.UseCase + "/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (records.Index.ById(mark.RecordId) is IndexRecord page
                    && page.Type == RecordTypes.UseCase
                    && page.Tree.TryGetProperty(RecordFields.Consistency, out var consistency)
                    && consistency.Kind == JsonKind.Object
                    && consistency.TryGetProperty(RecordFields.Mode, out var mode)
                    && mode.GetString() == "per-record")
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is command handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is command handler; otherwise false.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "ICommandHandler")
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
