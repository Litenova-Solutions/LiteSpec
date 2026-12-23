using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2053: a load call over Set, Query or a DbSet property filters with a Where predicate before LoadListAsync, LoadListForWriteAsync, ToListAsync or ToList, unless a Take bounds it (for list loads only inside a cursor-paged job).</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnfilteredFullTableLoadAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2053);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the unfiltered full table load analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => Analyze(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (!IsBulkLoad(invocation.TargetMethod))
        {
            return;
        }

        if (!StartsFromTableQuery(invocation, out var operators))
        {
            return;
        }

        if (operators.Contains("Where"))
        {
            return;
        }

        if (IsEFListLoad(invocation.TargetMethod) && operators.Contains("Take"))
        {
            return;
        }

        if (IsBoundedJobLoad(context.ContainingSymbol, operators))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2053, MemberLocation(invocation), OwnerName(context.ContainingSymbol), invocation.TargetMethod.Name));
    }

    /// <summary>Returns true when the method is a bulk list load; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>True for LoadListAsync, LoadListForWriteAsync, ToListAsync or ToList.</returns>
    private static bool IsBulkLoad(IMethodSymbol method) =>
        method.Name.Equals("LoadListAsync", StringComparison.Ordinal)
        || method.Name.Equals("LoadListForWriteAsync", StringComparison.Ordinal)
        || IsEFListLoad(method);

    /// <summary>Returns true when the method materializes a query with ToListAsync or ToList; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>True for ToListAsync or ToList.</returns>
    private static bool IsEFListLoad(IMethodSymbol method) =>
        method.Name.Equals("ToListAsync", StringComparison.Ordinal)
        || method.Name.Equals("ToList", StringComparison.Ordinal);

    /// <summary>Returns true when the receiver chain starts at a Set or Query table call or at a DbSet member, collecting the operator names between it and the load; otherwise false.</summary>
    /// <param name="invocation">The load invocation operation whose receiver chain the check reads.</param>
    /// <param name="operators">The operator names between the table call and the load.</param>
    /// <returns>True when a Set or Query call or a DbSet member roots the receiver chain.</returns>
    private static bool StartsFromTableQuery(IInvocationOperation invocation, out HashSet<string> operators)
    {
        operators = new HashSet<string>(StringComparer.Ordinal);
        var current = Unwrap(ReceiverOf(invocation));
        while (current is IInvocationOperation step)
        {
            if (step.TargetMethod.Name.Equals("Set", StringComparison.Ordinal)
                || step.TargetMethod.Name.Equals("Query", StringComparison.Ordinal))
            {
                return true;
            }

            operators.Add(step.TargetMethod.Name);
            current = Unwrap(ReceiverOf(step));
        }

        return IsDbSetRoot(current);
    }

    /// <summary>Returns true when the chain root is a DbSet value; otherwise false.</summary>
    /// <param name="root">The operation at the end of the receiver chain, or null when the chain has none.</param>
    /// <returns>True when the root type is a DbSet.</returns>
    private static bool IsDbSetRoot(IOperation? root)
    {
        var type = root?.Type as INamedTypeSymbol;
        return type is not null
            && type.Name.Equals("DbSet", StringComparison.Ordinal);
    }

    /// <summary>Returns the receiver of the invocation: its instance, or the first argument for a static extension call.</summary>
    /// <param name="invocation">The invocation whose receiver the check reads.</param>
    /// <returns>The receiver operation, or null when the invocation has none.</returns>
    private static IOperation? ReceiverOf(IInvocationOperation invocation)
    {
        if (invocation.Instance is not null)
        {
            return invocation.Instance;
        }

        if (invocation.TargetMethod.IsExtensionMethod && invocation.Arguments.Length > 0)
        {
            return invocation.Arguments[0].Value;
        }

        return null;
    }

    /// <summary>Returns true when a job bounds the load with a cursor page; otherwise false.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="operators">The operator names between the table call and the load.</param>
    /// <returns>True when a reaction or job holds the load and the chain takes or skips a page.</returns>
    private static bool IsBoundedJobLoad(ISymbol symbol, HashSet<string> operators)
    {
        if (!operators.Contains("Take") && !operators.Contains("Skip"))
        {
            return false;
        }

        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type && TriggerTypes.IsReactionOrJob(type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the name of the type holding the load, or the method when no type does.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The holding type name.</returns>
    private static string OwnerName(ISymbol symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type.Name;
            }
        }

        return symbol.Name;
    }

    /// <summary>Returns the underlying operation after stripping conversions and parentheses.</summary>
    /// <param name="operation">The operation to unwrap.</param>
    /// <returns>The unwrapped operation, or null.</returns>
    private static IOperation? Unwrap(IOperation? operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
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
