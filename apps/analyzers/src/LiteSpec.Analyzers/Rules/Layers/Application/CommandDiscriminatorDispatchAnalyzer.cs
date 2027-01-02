using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2107: flags command handlers that switch on a discriminator across 3 or more distinct aggregate mutations.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandDiscriminatorDispatchAnalyzer : LayerAnalyzer
{
    /// <summary>Minimum distinct mutating aggregate methods invoked across branches to report LS2107.</summary>
    private const int MutationThreshold = 3;

    /// <summary>Suffixes identifying discriminator properties or parameters in command handlers.</summary>
    private static readonly string[] DiscriminatorSuffixes =
    [
        "Status",
        "Kind",
        "Action",
        "Mode",
        "Operation",
        "Type",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2107);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(
            c => AnalyzeBranch(c, scope),
            SyntaxKind.SwitchStatement,
            SyntaxKind.SwitchExpression,
            SyntaxKind.IfStatement);
    }

    /// <summary>Inspects a switch or if/else-if branch inside a command handler for discriminator dispatch.</summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeBranch(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var path = context.Node.SyntaxTree.FilePath ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (context.ContainingSymbol?.ContainingType is not INamedTypeSymbol handler
            || handler.TypeKind != TypeKind.Class
            || handler.IsAbstract
            || !IsCommandHandler(handler))
        {
            return;
        }

        ExpressionSyntax condition;
        Location reportLocation;
        if (context.Node is SwitchStatementSyntax switchStmt)
        {
            condition = switchStmt.Expression;
            reportLocation = switchStmt.SwitchKeyword.GetLocation();
        }
        else if (context.Node is SwitchExpressionSyntax switchExpr)
        {
            condition = switchExpr.GoverningExpression;
            reportLocation = switchExpr.SwitchKeyword.GetLocation();
        }
        else if (context.Node is IfStatementSyntax ifStmt)
        {
            if (ifStmt.Parent is ElseClauseSyntax || ifStmt.Else is null)
            {
                return;
            }

            condition = ifStmt.Condition;
            reportLocation = ifStmt.IfKeyword.GetLocation();
        }
        else
        {
            return;
        }

        var discName = FindDiscriminatorName(condition, context.SemanticModel, context.CancellationToken);
        if (discName is null)
        {
            return;
        }

        var mutations = CollectAggregateMutations(context.Node, context.SemanticModel, context.CancellationToken);
        if (mutations.Count >= MutationThreshold)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2107,
                reportLocation,
                handler.Name,
                discName,
                mutations.Count));
        }
    }

    /// <summary>Collects distinct mutating method names invoked on AggregateRoot types within a branching construct.</summary>
    /// <param name="root">The switch or if-chain syntax node.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The distinct aggregate mutation identifiers.</returns>
    private static HashSet<string> CollectAggregateMutations(
        SyntaxNode root,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        var mutations = new HashSet<string>(StringComparer.Ordinal);
        foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (model.GetOperation(invocation, cancellationToken) is not IInvocationOperation op)
            {
                continue;
            }

            var target = op.TargetMethod;
            if (target.IsStatic || target.MethodKind != MethodKind.Ordinary)
            {
                continue;
            }

            var owner = target.ContainingType;
            if (owner is null || !IsAggregateRoot(owner))
            {
                continue;
            }

            mutations.Add(owner.Name + "." + target.Name);
        }

        return mutations;
    }

    /// <summary>Finds a discriminator property or parameter name referenced by an expression.</summary>
    /// <param name="expression">The expression to inspect.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The discriminator name, or null when none matches.</returns>
    private static string? FindDiscriminatorName(
        ExpressionSyntax expression,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        foreach (var node in expression.DescendantNodesAndSelf())
        {
            if (node is not (IdentifierNameSyntax or MemberAccessExpressionSyntax))
            {
                continue;
            }

            var symbol = model.GetSymbolInfo(node, cancellationToken).Symbol;
            if (symbol is IPropertySymbol or IParameterSymbol or ILocalSymbol)
            {
                if (HasDiscriminatorSuffix(symbol.Name))
                {
                    return symbol.Name;
                }
            }
        }

        return null;
    }

    /// <summary>Returns true when the name ends with a command discriminator suffix.</summary>
    /// <param name="name">The identifier name.</param>
    /// <returns>True when matched.</returns>
    private static bool HasDiscriminatorSuffix(string name)
    {
        foreach (var suffix in DiscriminatorSuffixes)
        {
            if (name.EndsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements ICommandHandler.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a command handler.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(i => i.Name.Equals("ICommandHandler", StringComparison.Ordinal));

    /// <summary>Returns true when the type is an aggregate root.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when deriving from AggregateRoot&lt;T&gt; or implementing IAggregateRoot.</returns>
    private static bool IsAggregateRoot(INamedTypeSymbol type) =>
        Aggregates.IsRoot(type)
        || type.AllInterfaces.Any(i => i.Name.Equals("IAggregateRoot", StringComparison.Ordinal));
}
