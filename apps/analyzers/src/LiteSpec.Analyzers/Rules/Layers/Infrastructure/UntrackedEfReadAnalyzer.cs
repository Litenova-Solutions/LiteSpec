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

/// <summary>LS2096: an EF Core read in a query handler or an Infrastructure reader materializes untracked results through AsNoTracking or AsNoTrackingWithIdentityResolution. Set and DbSet roots and FindAsync reads are reported when neither operator appears in the chain. A Query root is exempt: the read surface behind it already returns untracked queries, and the generated handlers emit Query without AsNoTracking. Projectors are exempt.</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UntrackedEfReadAnalyzer : LayerAnalyzer
{
    /// <summary>The read terminator method names the rule inspects.</summary>
    private static readonly ImmutableHashSet<string> ReadTerminators = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "FirstOrDefaultAsync",
        "SingleOrDefaultAsync",
        "ToListAsync",
        "ToArrayAsync",
        "FirstAsync",
        "SingleAsync",
        "FindAsync");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2096);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure;

    /// <summary>
    ///     Registers the analysis actions for the untracked EF read analyzer rule with the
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
        if (!ReadTerminators.Contains(invocation.TargetMethod.Name))
        {
            return;
        }

        var containingType = InnermostType(context.ContainingSymbol);
        if (containingType is null || !IsInScope(context.Operation.Syntax.SyntaxTree.FilePath, containingType))
        {
            return;
        }

        if (!IsTrackedRead(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2096, MemberLocation(invocation), containingType.Name));
    }

    /// <summary>Returns true when the file and type place the read inside a query handler or an Infrastructure reader, outside every projector home; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <param name="type">The type holding the read.</param>
    /// <returns>True when the rule applies to the read.</returns>
    private static bool IsInScope(string filePath, INamedTypeSymbol type)
    {
        var unified = filePath.Replace('\\', '/');
        if (unified.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (type.Name.EndsWith("Projector", StringComparison.Ordinal))
        {
            return false;
        }

        var segments = unified.Split('/');
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index].Equals("Infrastructure", StringComparison.Ordinal)
                && segments[index + 1].Equals("Projections", StringComparison.Ordinal))
            {
                return false;
            }
        }

        if (HasConsecutiveSegments(segments, "Infrastructure", "Readers"))
        {
            return true;
        }

        return IsQueryHandlerType(type) && HasSegment(segments, "Application");
    }

    /// <summary>Returns true when the type names a query handler by suffix or by an implemented query handler contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a query handler.</returns>
    private static bool IsQueryHandlerType(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("QueryHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.IndexOf("QueryHandler", StringComparison.Ordinal) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the terminator reads tracked entities: a FindAsync read, or a chain rooted at Set or a DbSet member with no untracked operator; otherwise false. A Query root reads untracked and stays exempt.</summary>
    /// <param name="invocation">The terminator invocation whose receiver chain the check reads.</param>
    /// <returns>True when the read tracks entities.</returns>
    private static bool IsTrackedRead(IInvocationOperation invocation)
    {
        var containingNamespace = invocation.TargetMethod.ContainingType?.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (containingNamespace.StartsWith("LitePersist.", StringComparison.Ordinal))
        {
            return false;
        }

        if (invocation.TargetMethod.Name.Equals("FindAsync", StringComparison.Ordinal))
        {
            return true;
        }

        var operators = new HashSet<string>(StringComparer.Ordinal);
        var current = Unwrap(ReceiverOf(invocation));
        while (current is IInvocationOperation step)
        {
            if (step.TargetMethod.Name.Equals("Query", StringComparison.Ordinal))
            {
                return false;
            }

            if (step.TargetMethod.Name.Equals("Set", StringComparison.Ordinal))
            {
                return !HasUntrackedOperator(operators);
            }

            operators.Add(step.TargetMethod.Name);
            current = Unwrap(ReceiverOf(step));
        }

        return IsDbSetRoot(current) && !HasUntrackedOperator(operators);
    }

    /// <summary>Returns true when the chain carries an untracked operator; otherwise false.</summary>
    /// <param name="operators">The operator names between the table root and the terminator.</param>
    /// <returns>True when AsNoTracking or AsNoTrackingWithIdentityResolution appears.</returns>
    private static bool HasUntrackedOperator(HashSet<string> operators) =>
        operators.Contains("AsNoTracking") || operators.Contains("AsNoTrackingWithIdentityResolution");

    /// <summary>Returns true when the chain root is a DbSet value; otherwise false.</summary>
    /// <param name="root">The operation at the end of the receiver chain, or null when the chain has none.</param>
    /// <returns>True when the root type is a DbSet.</returns>
    private static bool IsDbSetRoot(IOperation? root)
    {
        var type = root?.Type as INamedTypeSymbol;
        return type is not null && type.Name.Equals("DbSet", StringComparison.Ordinal);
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

    /// <summary>Returns the innermost type holding the symbol, or null when none does.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The holding type.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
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

    /// <summary>Returns true when the segments hold the named segment; otherwise false.</summary>
    /// <param name="segments">The path segments.</param>
    /// <param name="segment">The segment to find.</param>
    /// <returns>True when the segment appears.</returns>
    private static bool HasSegment(string[] segments, string segment)
    {
        foreach (var part in segments)
        {
            if (part.Equals(segment, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the segments hold the two names consecutively; otherwise false.</summary>
    /// <param name="segments">The path segments.</param>
    /// <param name="first">The first segment name.</param>
    /// <param name="second">The following segment name.</param>
    /// <returns>True when the pair appears consecutively.</returns>
    private static bool HasConsecutiveSegments(string[] segments, string first, string second)
    {
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index].Equals(first, StringComparison.Ordinal)
                && segments[index + 1].Equals(second, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the underlying operation after stripping conversions.</summary>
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

    /// <summary>Returns the location of the invoked member name.</summary>
    /// <param name="invocation">The invocation operation whose target the check reads.</param>
    /// <returns>The location of the member name.</returns>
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
