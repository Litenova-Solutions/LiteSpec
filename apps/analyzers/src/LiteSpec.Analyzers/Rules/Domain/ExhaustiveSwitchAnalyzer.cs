using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1013: a switch over a state or closed-set record hierarchy gives every sealed case its own arm and throws in its discard arm.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExhaustiveSwitchAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1013);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True for every production layer; false for None and Test.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the exhaustive switch analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var hierarchies = BuildHierarchies(context.Compilation.Assembly);
        var externalHierarchies = new ConcurrentDictionary<INamedTypeSymbol, List<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        context.RegisterSyntaxNodeAction(
            nodeContext => Analyze(nodeContext, scope, hierarchies, externalHierarchies),
            SyntaxKind.SwitchExpression,
            SyntaxKind.SwitchStatement);
    }

    /// <summary>Analyzes a switch expression or switch statement.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="hierarchies">The sealed cases of each abstract record base in the current assembly.</param>
    /// <param name="externalHierarchies">On-demand cache of sealed cases for closed unions defined in referenced assemblies.</param>
    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        FileScope scope,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> hierarchies,
        ConcurrentDictionary<INamedTypeSymbol, List<INamedTypeSymbol>> externalHierarchies)
    {
        var layer = scope.LayerOf(context.Node.SyntaxTree);
        if (!AppliesToLayer(layer))
        {
            return;
        }

        switch (context.Node)
        {
            case SwitchExpressionSyntax expression:
                AnalyzeSwitchExpression(context, layer, expression, hierarchies, externalHierarchies);
                break;
            case SwitchStatementSyntax statement:
                AnalyzeSwitchStatement(context, layer, statement, hierarchies, externalHierarchies);
                break;
        }
    }

    /// <summary>Returns true when the layer is a production layer inspected by LS1013.</summary>
    /// <param name="layer">The classified architecture layer.</param>
    /// <returns>True for production layers; false otherwise.</returns>
    private static bool AppliesToLayer(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>Analyzes the switch expression.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="layer">The architecture layer of the file containing the switch.</param>
    /// <param name="expression">The switch expression under inspection.</param>
    /// <param name="hierarchies">The sealed cases of each abstract record base in the current assembly.</param>
    /// <param name="externalHierarchies">On-demand cache for referenced assemblies.</param>
    private static void AnalyzeSwitchExpression(
        SyntaxNodeAnalysisContext context,
        ArchitectureLayer layer,
        SwitchExpressionSyntax expression,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> hierarchies,
        ConcurrentDictionary<INamedTypeSymbol, List<INamedTypeSymbol>> externalHierarchies)
    {
        SwitchExpressionArmSyntax? discardArm = null;
        var coveredTypes = new List<ITypeSymbol>();
        foreach (var arm in expression.Arms)
        {
            if (IsDiscardPattern(arm.Pattern))
            {
                discardArm ??= arm;
                continue;
            }

            if (arm.WhenClause is not null)
            {
                continue;
            }

            CollectPatternTypes(arm.Pattern, context.SemanticModel, coveredTypes);
        }

        if (discardArm is null)
        {
            return;
        }

        var inputType = context.SemanticModel
            .GetTypeInfo(expression.GoverningExpression, context.CancellationToken).Type;
        var discardThrows = ExpressionAlwaysThrows(discardArm.Expression);
        Report(context, layer, inputType, coveredTypes, discardArm.Pattern, discardThrows, hierarchies, externalHierarchies);
    }

    /// <summary>Analyzes the switch statement.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="layer">The architecture layer of the file containing the switch.</param>
    /// <param name="statement">The switch statement under inspection.</param>
    /// <param name="hierarchies">The sealed cases of each abstract record base in the current assembly.</param>
    /// <param name="externalHierarchies">On-demand cache for referenced assemblies.</param>
    private static void AnalyzeSwitchStatement(
        SyntaxNodeAnalysisContext context,
        ArchitectureLayer layer,
        SwitchStatementSyntax statement,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> hierarchies,
        ConcurrentDictionary<INamedTypeSymbol, List<INamedTypeSymbol>> externalHierarchies)
    {
        SyntaxNode? discard = null;
        SwitchSectionSyntax? discardSection = null;
        var coveredTypes = new List<ITypeSymbol>();
        foreach (var section in statement.Sections)
        {
            var guarded = false;
            foreach (var label in section.Labels)
            {
                if (label is CasePatternSwitchLabelSyntax patternLabel && patternLabel.WhenClause is not null)
                {
                    guarded = true;
                }
            }

            foreach (var label in section.Labels)
            {
                switch (label)
                {
                    case DefaultSwitchLabelSyntax:
                        if (discard is null)
                        {
                            discard = label;
                            discardSection = section;
                        }

                        break;
                    case CaseSwitchLabelSyntax caseLabel:
                        AddPatternExpressionType(caseLabel.Value, context.SemanticModel, coveredTypes);
                        break;
                    case CasePatternSwitchLabelSyntax patternLabel:
                        if (IsDiscardPattern(patternLabel.Pattern))
                        {
                            if (discard is null)
                            {
                                discard = patternLabel.Pattern;
                                discardSection = section;
                            }
                        }
                        else if (!guarded)
                        {
                            CollectPatternTypes(patternLabel.Pattern, context.SemanticModel, coveredTypes);
                        }

                        break;
                }
            }
        }

        if (discard is null || discardSection is null)
        {
            return;
        }

        var inputType = context.SemanticModel
            .GetTypeInfo(statement.Expression, context.CancellationToken).Type;
        var discardThrows = SectionAlwaysThrows(discardSection);
        Report(context, layer, inputType, coveredTypes, discard, discardThrows, hierarchies, externalHierarchies);
    }

    /// <summary>Reports missing sealed cases or a non-throwing discard arm.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="layer">The architecture layer of the file containing the switch.</param>
    /// <param name="inputType">The type the switch branches on, or null when it does not resolve.</param>
    /// <param name="coveredTypes">The pattern types the switch names without a guard.</param>
    /// <param name="discard">The discard arm or default label under inspection.</param>
    /// <param name="discardThrows">Whether the discard arm unconditionally throws an exception.</param>
    /// <param name="hierarchies">The sealed cases of each abstract record base in the current assembly.</param>
    /// <param name="externalHierarchies">On-demand cache for referenced assemblies.</param>
    private static void Report(
        SyntaxNodeAnalysisContext context,
        ArchitectureLayer layer,
        ITypeSymbol? inputType,
        List<ITypeSymbol> coveredTypes,
        SyntaxNode discard,
        bool discardThrows,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> hierarchies,
        ConcurrentDictionary<INamedTypeSymbol, List<INamedTypeSymbol>> externalHierarchies)
    {
        if (inputType is not INamedTypeSymbol baseType)
        {
            return;
        }

        var isDomainUnion = IsDomainClosedRecord(baseType);
        if (layer != ArchitectureLayer.Domain && !isDomainUnion)
        {
            return;
        }

        if (!hierarchies.TryGetValue(baseType, out var sealedCases))
        {
            if (!isDomainUnion)
            {
                return;
            }

            sealedCases = externalHierarchies.GetOrAdd(baseType, BuildCasesInContainingAssembly);
        }

        if (sealedCases.Count == 0)
        {
            return;
        }

        var missing = new List<string>();
        foreach (var sealedCase in sealedCases)
        {
            if (!IsCovered(sealedCase, coveredTypes))
            {
                missing.Add(sealedCase.Name);
            }
        }

        string? detail = null;
        if (missing.Count > 0 && !discardThrows)
        {
            detail = "leaves '" + string.Join(", ", missing) + "' to its discard arm and does not throw; handle every sealed case explicitly and throw UnreachableException in the discard arm";
        }
        else if (missing.Count > 0)
        {
            detail = "leaves '" + string.Join(", ", missing) + "' to its discard arm; handle every sealed case explicitly";
        }
        else if (!discardThrows)
        {
            detail = "uses a non-throwing discard arm; throw UnreachableException instead of returning a fallback value";
        }

        if (detail is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS1013,
            discard.GetLocation(),
            baseType.Name,
            detail));
    }

    /// <summary>Returns true when the type is an abstract record implementing IDomainState or IValueObject.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type is a closed domain union hierarchy; otherwise false.</returns>
    private static bool IsDomainClosedRecord(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || !type.IsRecord || !type.IsAbstract)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IDomainState" or "IValueObject")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a switch expression arm body unconditionally throws an exception.</summary>
    /// <param name="expression">The switch arm result expression.</param>
    /// <returns>True when the expression is a throw expression; otherwise false.</returns>
    private static bool ExpressionAlwaysThrows(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression is ThrowExpressionSyntax;
    }

    /// <summary>Returns true when a switch statement section unconditionally throws an exception.</summary>
    /// <param name="section">The switch section under inspection.</param>
    /// <returns>True when the section throws without returning or breaking; otherwise false.</returns>
    private static bool SectionAlwaysThrows(SwitchSectionSyntax section) =>
        StatementsAlwaysThrow(section.Statements);

    /// <summary>Returns true when a statement list unconditionally throws before returning or breaking.</summary>
    /// <param name="statements">The statement list under inspection.</param>
    /// <returns>True when execution always reaches a throw statement; otherwise false.</returns>
    private static bool StatementsAlwaysThrow(SyntaxList<StatementSyntax> statements)
    {
        foreach (var statement in statements)
        {
            switch (statement)
            {
                case ThrowStatementSyntax:
                    return true;
                case BlockSyntax block:
                    if (StatementsAlwaysThrow(block.Statements))
                    {
                        return true;
                    }

                    break;
                case ReturnStatementSyntax:
                case BreakStatementSyntax:
                case ContinueStatementSyntax:
                case GotoStatementSyntax:
                    return false;
            }
        }

        return false;
    }

    /// <summary>Finds all sealed record cases deriving from the given abstract record in its containing assembly.</summary>
    /// <param name="baseType">The abstract record base type.</param>
    /// <returns>The sealed derived cases sorted by name.</returns>
    private static List<INamedTypeSymbol> BuildCasesInContainingAssembly(INamedTypeSymbol baseType)
    {
        var assembly = baseType.ContainingAssembly;
        if (assembly is null)
        {
            return new List<INamedTypeSymbol>();
        }

        var map = BuildHierarchies(assembly);
        return map.TryGetValue(baseType, out var cases) ? cases : new List<INamedTypeSymbol>();
    }

    /// <summary>Returns the hierarchies declared in the given assembly.</summary>
    /// <param name="assembly">The assembly whose namespace tree the check scans.</param>
    /// <returns>The hierarchies, in the order this method builds them, or an empty collection when none apply.</returns>
    private static Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> BuildHierarchies(IAssemblySymbol assembly)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(assembly.GlobalNamespace, types);

        var hierarchies = new Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        foreach (var type in types)
        {
            if (type.TypeKind != TypeKind.Class || !type.IsRecord || type.IsAbstract)
            {
                continue;
            }

            for (var ancestor = type.BaseType; ancestor is not null; ancestor = ancestor.BaseType)
            {
                if (ancestor is not INamedTypeSymbol baseType
                    || baseType.TypeKind != TypeKind.Class
                    || !baseType.IsRecord
                    || !baseType.IsAbstract)
                {
                    continue;
                }

                if (!type.IsSealed)
                {
                    continue;
                }

                if (!hierarchies.TryGetValue(baseType, out var cases))
                {
                    cases = new List<INamedTypeSymbol>();
                    hierarchies.Add(baseType, cases);
                }

                if (!cases.Contains(type))
                {
                    cases.Add(type);
                }
            }
        }

        foreach (var cases in hierarchies.Values)
        {
            cases.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
        }

        return hierarchies;
    }

    /// <summary>Collects the types.</summary>
    /// <param name="space">The namespace that contains the types under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectTypes(INamespaceSymbol space, List<INamedTypeSymbol> types)
    {
        foreach (var member in space.GetTypeMembers())
        {
            CollectType(member, types);
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectTypes(child, types);
        }
    }

    /// <summary>Collects the type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectType(INamedTypeSymbol type, List<INamedTypeSymbol> types)
    {
        types.Add(type);
        foreach (var nested in type.GetTypeMembers())
        {
            CollectType(nested, types);
        }
    }

    /// <summary>Returns true when the pattern is discard pattern; otherwise false.</summary>
    /// <param name="pattern">The pattern under inspection.</param>
    /// <returns>True when the pattern is discard pattern; otherwise false.</returns>
    private static bool IsDiscardPattern(PatternSyntax pattern) =>
        pattern is DiscardPatternSyntax or VarPatternSyntax;

    /// <summary>Collects the pattern types.</summary>
    /// <param name="pattern">The pattern under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="coveredTypes">The pattern types the switch names without a guard.</param>
    private static void CollectPatternTypes(PatternSyntax pattern, SemanticModel model, List<ITypeSymbol> coveredTypes)
    {
        switch (pattern)
        {
            case ConstantPatternSyntax constant:
                AddPatternExpressionType(constant.Expression, model, coveredTypes);
                break;
            case DeclarationPatternSyntax declaration:
                AddPatternType(declaration.Type, model, coveredTypes);
                break;
            case RecursivePatternSyntax recursive:
                if (recursive.Type is not null)
                {
                    AddPatternType(recursive.Type, model, coveredTypes);
                }

                break;
            case TypePatternSyntax typePattern:
                AddPatternType(typePattern.Type, model, coveredTypes);
                break;
            case ParenthesizedPatternSyntax parenthesized:
                CollectPatternTypes(parenthesized.Pattern, model, coveredTypes);
                break;
            case BinaryPatternSyntax binary:
                CollectPatternTypes(binary.Left, model, coveredTypes);
                CollectPatternTypes(binary.Right, model, coveredTypes);
                break;
        }
    }

    /// <summary>Adds the type a type-only pattern names, ignoring value constants.</summary>
    /// <param name="expression">The constant pattern expression under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="coveredTypes">The pattern types the switch names without a guard.</param>
    private static void AddPatternExpressionType(ExpressionSyntax expression, SemanticModel model, List<ITypeSymbol> coveredTypes)
    {
        if (model.GetSymbolInfo(expression).Symbol is ITypeSymbol symbol)
        {
            coveredTypes.Add(symbol);
        }
    }

    /// <summary>Adds the pattern type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="coveredTypes">The pattern types the switch names without a guard.</param>
    private static void AddPatternType(TypeSyntax type, SemanticModel model, List<ITypeSymbol> coveredTypes)
    {
        if (model.GetSymbolInfo(type).Symbol is ITypeSymbol symbol)
        {
            coveredTypes.Add(symbol);
        }
    }

    /// <summary>Returns true when the sealed case is covered; otherwise false.</summary>
    /// <param name="sealedCase">The sealed case under inspection.</param>
    /// <param name="coveredTypes">The pattern types the switch names without a guard.</param>
    /// <returns>True when the sealed case is covered; otherwise false.</returns>
    private static bool IsCovered(INamedTypeSymbol sealedCase, List<ITypeSymbol> coveredTypes)
    {
        foreach (var covered in coveredTypes)
        {
            if (covered is INamedTypeSymbol coveredType && DerivesFromOrEquals(sealedCase, coveredType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type derives from or equals the ancestor; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="ancestor">The ancestor type the check compares against.</param>
    /// <returns>True when the type derives from or equals the ancestor; otherwise false.</returns>
    private static bool DerivesFromOrEquals(INamedTypeSymbol type, INamedTypeSymbol ancestor)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }
}
