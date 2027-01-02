using System;
using System.Collections.Concurrent;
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

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1036: flags LSP-violating discriminator refusal guards and passive entity-type discriminators on aggregate roots.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateDiscriminatorSmellAnalyzer : LayerAnalyzer
{
    /// <summary>Suffixes identifying discriminator properties or types.</summary>
    private static readonly string[] DiscriminatorSuffixes =
    [
        "Kind",
        "Type",
        "Role",
        "Category",
        "LegalForm",
    ];

    /// <summary>Exact names identifying passive entity-type discriminator properties.</summary>
    private static readonly HashSet<string> ExactPassiveNames = new(StringComparer.Ordinal)
    {
        "Kind",
        "Type",
        "Role",
        "Category",
        "DocumentKind",
    };

    /// <summary>Suffixes identifying passive entity-type discriminator properties prefixed by the aggregate name.</summary>
    private static readonly string[] PassiveAggregateSuffixes =
    [
        "Kind",
        "Type",
        "Role",
        "Category",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1036);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolStartAction(c => AnalyzeTypeStart(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Starts per-aggregate analysis using symbol-scoped syntax and operation callbacks.</summary>
    /// <param name="context">The symbol start analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeTypeStart(SymbolStartAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type
            || type.TypeKind != TypeKind.Class
            || type.IsAbstract
            || !scope.AppliesTo(type)
            || !IsAggregateRoot(type))
        {
            return;
        }

        var readInBehavioralMethod = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

        context.RegisterOperationAction(c =>
        {
            if (c.ContainingSymbol is not IMethodSymbol method
                || method.IsStatic
                || method.MethodKind != MethodKind.Ordinary
                || IsGeneratedTree(c.Operation.Syntax.SyntaxTree))
            {
                return;
            }

            if (c.Operation is IPropertyReferenceOperation propRef
                && !propRef.Property.IsStatic
                && SymbolEqualityComparer.Default.Equals(propRef.Property.ContainingType, type))
            {
                readInBehavioralMethod.TryAdd(propRef.Property.Name, 0);
            }
        }, OperationKind.PropertyReference);

        context.RegisterSyntaxNodeAction(c =>
        {
            if (c.ContainingSymbol is not IMethodSymbol method
                || method.IsStatic
                || method.MethodKind != MethodKind.Ordinary
                || IsGeneratedTree(c.Node.SyntaxTree))
            {
                return;
            }

            if (c.Node is IfStatementSyntax ifStatement && UnconditionallyThrows(ifStatement.Statement))
            {
                if (FindDiscriminatorReference(ifStatement.Condition, c.SemanticModel, type, c.CancellationToken) is string discName)
                {
                    c.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1036,
                        ifStatement.IfKeyword.GetLocation(),
                        type.Name + "." + discName,
                        "drives an LSP-violating throw guard in '" + method.Name + "'; split into separate aggregate roots"));
                }
            }
            else if (c.Node is SwitchStatementSyntax switchStatement
                && switchStatement.Sections.Any(section => UnconditionallyThrows(section.Statements)))
            {
                if (FindDiscriminatorReference(switchStatement.Expression, c.SemanticModel, type, c.CancellationToken) is string discName)
                {
                    c.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1036,
                        switchStatement.SwitchKeyword.GetLocation(),
                        type.Name + "." + discName,
                        "drives an LSP-violating throw arm in '" + method.Name + "'; split into separate aggregate roots"));
                }
            }
            else if (c.Node is SwitchExpressionSyntax switchExpr
                && switchExpr.Arms.Any(arm => arm.Expression is ThrowExpressionSyntax))
            {
                if (FindDiscriminatorReference(switchExpr.GoverningExpression, c.SemanticModel, type, c.CancellationToken) is string discName)
                {
                    c.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1036,
                        switchExpr.SwitchKeyword.GetLocation(),
                        type.Name + "." + discName,
                        "drives an LSP-violating throw arm in '" + method.Name + "'; split into separate aggregate roots"));
                }
            }
        }, SyntaxKind.IfStatement, SyntaxKind.SwitchStatement, SyntaxKind.SwitchExpression);

        context.RegisterSymbolEndAction(c =>
        {
            foreach (var member in type.GetMembers())
            {
                if (member is not IPropertySymbol property
                    || property.IsStatic
                    || property.IsImplicitlyDeclared
                    || !IsPassiveDiscriminatorCandidate(type.Name, property)
                    || IsComputedStateProjection(property, c.CancellationToken)
                    || readInBehavioralMethod.ContainsKey(property.Name))
                {
                    continue;
                }

                var location = property.Locations.FirstOrDefault(l => l.IsInSource);
                if (location is not null)
                {
                    c.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1036,
                        location,
                        type.Name + "." + property.Name,
                        "is a passive entity-type discriminator never read inside any behavioral method; split distinct aggregate roots instead"));
                }
            }
        });
    }

    /// <summary>Finds a discriminator property referenced in a condition or switch governing expression.</summary>
    /// <param name="expression">The expression to inspect.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="owner">The aggregate root type.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The matched discriminator name, or null when none matches.</returns>
    private static string? FindDiscriminatorReference(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol owner,
        System.Threading.CancellationToken cancellationToken)
    {
        foreach (var node in expression.DescendantNodesAndSelf())
        {
            if (node is not (IdentifierNameSyntax or MemberAccessExpressionSyntax))
            {
                continue;
            }

            if (model.GetSymbolInfo(node, cancellationToken).Symbol is not IPropertySymbol property || property.IsStatic)
            {
                continue;
            }

            if (IsProvenanceName(property.Name) || IsStateProperty(property))
            {
                continue;
            }

            if (!IsOwnedOrDirectValueObjectProperty(property, owner))
            {
                continue;
            }

            if (HasDiscriminatorSuffix(property.Name) || HasDiscriminatorSuffix(property.Type.Name))
            {
                return property.Name;
            }
        }

        return null;
    }

    /// <summary>Returns true when the property is declared on the aggregate root or on a direct property type of the root.</summary>
    /// <param name="property">The referenced property.</param>
    /// <param name="owner">The aggregate root type.</param>
    /// <returns>True when owned by the root or a direct VO property.</returns>
    private static bool IsOwnedOrDirectValueObjectProperty(IPropertySymbol property, INamedTypeSymbol owner)
    {
        if (SymbolEqualityComparer.Default.Equals(property.ContainingType, owner))
        {
            return true;
        }

        foreach (var member in owner.GetMembers())
        {
            if (member is IPropertySymbol rootProp
                && !rootProp.IsStatic
                && SymbolEqualityComparer.Default.Equals(rootProp.Type, property.ContainingType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a statement unconditionally throws an exception.</summary>
    /// <param name="statement">The statement to inspect.</param>
    /// <returns>True for a throw statement or block ending in a throw statement.</returns>
    private static bool UnconditionallyThrows(StatementSyntax statement) =>
        statement switch
        {
            ThrowStatementSyntax => true,
            BlockSyntax block when block.Statements.Count > 0 && block.Statements.Last() is ThrowStatementSyntax => true,
            _ => false,
        };

    /// <summary>Returns true when a switch section unconditionally throws.</summary>
    /// <param name="statements">The switch section statements.</param>
    /// <returns>True when the section ends in a throw statement.</returns>
    private static bool UnconditionallyThrows(SyntaxList<StatementSyntax> statements) =>
        statements.Count > 0 && statements.Last() is ThrowStatementSyntax;

    /// <summary>Returns true when the property matches a passive entity-type discriminator name.</summary>
    /// <param name="aggregateName">The aggregate root type name.</param>
    /// <param name="property">The property symbol.</param>
    /// <returns>True when it is a passive discriminator candidate.</returns>
    private static bool IsPassiveDiscriminatorCandidate(string aggregateName, IPropertySymbol property)
    {
        if (IsProvenanceName(property.Name) || IsStateProperty(property))
        {
            return false;
        }

        if (ExactPassiveNames.Contains(property.Name))
        {
            return true;
        }

        foreach (var suffix in PassiveAggregateSuffixes)
        {
            if (property.Name.Equals(aggregateName + suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the property is a computed expression-bodied projection delegating to State.</summary>
    /// <param name="property">The property symbol.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when it delegates directly to State via an expression body.</returns>
    private static bool IsComputedStateProjection(IPropertySymbol property, System.Threading.CancellationToken cancellationToken)
    {
        foreach (var reference in property.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is PropertyDeclarationSyntax propSyntax
                && propSyntax.ExpressionBody is not null
                && propSyntax.ExpressionBody.Expression.DescendantNodesAndSelf()
                    .OfType<IdentifierNameSyntax>()
                    .Any(id => id.Identifier.ValueText.Equals("State", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the name represents provenance (Origin or Source) rather than an entity type.</summary>
    /// <param name="name">The identifier name.</param>
    /// <returns>True when it contains Origin or Source.</returns>
    private static bool IsProvenanceName(string name) =>
        name.Contains("Origin", StringComparison.Ordinal)
        || name.Contains("Source", StringComparison.Ordinal);

    /// <summary>Returns true when the property represents the aggregate lifecycle State.</summary>
    /// <param name="property">The property symbol.</param>
    /// <returns>True when named State or typed as IDomainState.</returns>
    private static bool IsStateProperty(IPropertySymbol property) =>
        property.Name.Equals("State", StringComparison.Ordinal)
        || property.Type.AllInterfaces.Any(i => i.Name.Equals("IDomainState", StringComparison.Ordinal))
        || property.Type.Name.Equals("IDomainState", StringComparison.Ordinal);

    /// <summary>Returns true when the identifier ends with a discriminator suffix.</summary>
    /// <param name="name">The identifier name.</param>
    /// <returns>True when a discriminator suffix matches.</returns>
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

    /// <summary>Returns true when the type is an aggregate root.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when deriving from AggregateRoot&lt;T&gt; or implementing IAggregateRoot.</returns>
    private static bool IsAggregateRoot(INamedTypeSymbol type) =>
        Aggregates.IsRoot(type)
        || type.AllInterfaces.Any(i => i.Name.Equals("IAggregateRoot", StringComparison.Ordinal));

    /// <summary>Returns true when the syntax tree belongs to a generated file.</summary>
    /// <param name="tree">The syntax tree.</param>
    /// <returns>True for generated files.</returns>
    private static bool IsGeneratedTree(SyntaxTree tree)
    {
        var path = tree.FilePath ?? string.Empty;
        return path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase);
    }
}
