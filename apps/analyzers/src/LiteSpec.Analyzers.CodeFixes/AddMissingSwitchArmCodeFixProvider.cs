using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.CodeFixes;

/// <summary>
///     Adds an arm for every sealed case LS1013 leaves to the discard arm of a
///     switch over a state or closed-set record hierarchy. Each added arm
///     throws, so the switch compiles before the handler writes the case
///     behavior. Fix All adds the missing arms in every reported switch.
/// </summary>
/// <follows>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</follows>
/// <follows>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</follows>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddMissingSwitchArmCodeFixProvider))]
[Shared]
public sealed class AddMissingSwitchArmCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create("LS1013");

    /// <inheritdoc />
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        var plan = await PlanAsync(context.Document, diagnostic, context.CancellationToken).ConfigureAwait(false);

        if (plan is null)
        {
            return;
        }

        var title = plan.Missing.Count == 1
            ? "Add missing switch arm"
            : "Add " + plan.Missing.Count + " missing switch arms";

        context.RegisterCodeFix(
            CodeAction.Create(
                title,
                createChangedSolution: token => FixAsync(context.Document, diagnostic, token),
                equivalenceKey: "AddMissingSwitchArm"),
            diagnostic);
    }

    /// <summary>Returns the solution with an arm for every missing sealed case.</summary>
    /// <param name="document">The document that holds the element being fixed.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>A task whose result is the solution.</returns>
    private static async Task<Solution> FixAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var plan = await PlanAsync(document, diagnostic, token).ConfigureAwait(false);
        var text = await document.GetTextAsync(token).ConfigureAwait(false);

        if (plan is null || text is null)
        {
            return document.Project.Solution;
        }

        var line = text.Lines.GetLineFromPosition(plan.Discard.SpanStart);
        var indent = IndentOf(text, line.Start);
        var newline = NewLineOf(text);
        var insertion = plan.IsStatement
            ? string.Concat(plan.Missing.Select(missing =>
                "case " + Display(missing) + ":" + newline + indent + "    " + Throw(missing) + ";" + newline + indent))
            : string.Concat(plan.Missing.Select(missing =>
                Display(missing) + " => " + Throw(missing) + "," + newline + indent));

        return document.WithText(text.WithChanges(new TextChange(
            new TextSpan(plan.Discard.SpanStart, 0), insertion))).Project.Solution;
    }

    /// <summary>The throw expression an added arm holds, naming the case it leaves unhandled.</summary>
    /// <param name="missing">The sealed case the arm must handle.</param>
    /// <returns>The throw expression text.</returns>
    private static string Throw(INamedTypeSymbol missing) =>
        "throw new global::System.InvalidOperationException(\"Case '" + missing.Name + "' is not handled.\")";

    /// <summary>The fully qualified display name of a sealed case type.</summary>
    /// <param name="type">The sealed case under inspection.</param>
    /// <returns>The display name a pattern can name without a using directive.</returns>
    private static string Display(INamedTypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>The whitespace that opens the line holding the discard arm.</summary>
    /// <param name="text">The document text under inspection.</param>
    /// <param name="lineStart">The position where the line starts.</param>
    /// <returns>The indent text.</returns>
    private static string IndentOf(SourceText text, int lineStart)
    {
        var indent = string.Empty;
        for (var position = lineStart; position < text.Length; position++)
        {
            var character = text[position];
            if (character != ' ' && character != '\t')
            {
                break;
            }

            indent += character;
        }

        return indent;
    }

    /// <summary>The line ending the document uses, or a line feed when it uses none.</summary>
    /// <param name="text">The document text under inspection.</param>
    /// <returns>The line ending text.</returns>
    private static string NewLineOf(SourceText text)
    {
        var body = text.ToString();
        var index = body.IndexOf('\n');
        return index > 0 && body[index - 1] == '\r' ? "\r\n" : "\n";
    }

    /// <summary>
    ///     The missing sealed cases and the discard arm they reach, or null when
    ///     the diagnostic span names no switch with a missing case.
    /// </summary>
    /// <param name="document">The document holding the diagnostic.</param>
    /// <param name="diagnostic">The diagnostic the fix answers.</param>
    /// <param name="token">The token that cancels the operation when the host aborts it.</param>
    /// <returns>The fix plan, or null when no fix applies.</returns>
    private static async Task<Plan?> PlanAsync(
        Document document, Diagnostic diagnostic, CancellationToken token)
    {
        var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);

        if (root is null || model is null)
        {
            return null;
        }

        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        var hierarchies = BuildHierarchies(model.Compilation);

        if (node.FirstAncestorOrSelf<SwitchExpressionSyntax>() is SwitchExpressionSyntax expression)
        {
            return PlanForExpression(expression, model, hierarchies);
        }

        if (node.FirstAncestorOrSelf<SwitchStatementSyntax>() is SwitchStatementSyntax statement)
        {
            return PlanForStatement(statement, model, hierarchies);
        }

        return null;
    }

    /// <summary>The fix plan for a switch expression, or null when no sealed case is missing.</summary>
    /// <param name="expression">The switch expression under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="hierarchies">The sealed cases of each abstract record base, by base.</param>
    /// <returns>The fix plan, or null when no fix applies.</returns>
    private static Plan? PlanForExpression(
        SwitchExpressionSyntax expression,
        SemanticModel model,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> hierarchies)
    {
        SyntaxNode? discard = null;
        var covered = new List<ITypeSymbol>();
        foreach (var arm in expression.Arms)
        {
            if (IsDiscardPattern(arm.Pattern))
            {
                discard ??= arm.Pattern;
                continue;
            }

            if (arm.WhenClause is null)
            {
                CollectPatternTypes(arm.Pattern, model, covered);
            }
        }

        if (discard is null)
        {
            return null;
        }

        var inputType = model.GetTypeInfo(expression.GoverningExpression).Type;
        var missing = Missing(inputType, covered, hierarchies);
        return missing.Count == 0 ? null : new Plan(missing, discard, false);
    }

    /// <summary>The fix plan for a switch statement, or null when no sealed case is missing.</summary>
    /// <param name="statement">The switch statement under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="hierarchies">The sealed cases of each abstract record base, by base.</param>
    /// <returns>The fix plan, or null when no fix applies.</returns>
    private static Plan? PlanForStatement(
        SwitchStatementSyntax statement,
        SemanticModel model,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> hierarchies)
    {
        SyntaxNode? discard = null;
        var covered = new List<ITypeSymbol>();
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
                        discard ??= label;
                        break;
                    case CaseSwitchLabelSyntax caseLabel:
                        AddPatternExpressionType(caseLabel.Value, model, covered);
                        break;
                    case CasePatternSwitchLabelSyntax patternLabel:
                        if (IsDiscardPattern(patternLabel.Pattern))
                        {
                            discard ??= patternLabel;
                        }
                        else if (!guarded)
                        {
                            CollectPatternTypes(patternLabel.Pattern, model, covered);
                        }

                        break;
                }
            }
        }

        if (discard is null)
        {
            return null;
        }

        var inputType = model.GetTypeInfo(statement.Expression).Type;
        var missing = Missing(inputType, covered, hierarchies);
        return missing.Count == 0 ? null : new Plan(missing, discard, true);
    }

    /// <summary>The sealed cases of the governing type that no unguarded pattern names.</summary>
    /// <param name="inputType">The type the switch branches on, or null when it does not resolve.</param>
    /// <param name="covered">The pattern types the switch names without a guard.</param>
    /// <param name="hierarchies">The sealed cases of each abstract record base, by base.</param>
    /// <returns>The missing sealed cases, in name order.</returns>
    private static List<INamedTypeSymbol> Missing(
        ITypeSymbol? inputType,
        List<ITypeSymbol> covered,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> hierarchies)
    {
        var missing = new List<INamedTypeSymbol>();

        if (inputType is not INamedTypeSymbol baseTypeName
            || !hierarchies.TryGetValue(baseTypeName, out var sealedCases))
        {
            return missing;
        }

        foreach (var sealedCase in sealedCases)
        {
            if (!IsCovered(sealedCase, covered))
            {
                missing.Add(sealedCase);
            }
        }

        return missing;
    }

    /// <summary>Returns true when the sealed case is covered; otherwise false.</summary>
    /// <param name="sealedCase">The sealed case under inspection.</param>
    /// <param name="covered">The pattern types the switch names without a guard.</param>
    /// <returns>True when an unguarded pattern names the case or a base of it; otherwise false.</returns>
    private static bool IsCovered(INamedTypeSymbol sealedCase, List<ITypeSymbol> covered)
    {
        foreach (var candidate in covered)
        {
            if (candidate is INamedTypeSymbol coveredType && DerivesFromOrEquals(sealedCase, coveredType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type derives from or equals the ancestor; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="ancestor">The ancestor type the comparison reads.</param>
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

    /// <summary>Returns true when the pattern discards every value; otherwise false.</summary>
    /// <param name="pattern">The pattern under inspection.</param>
    /// <returns>True for a discard or bare variable pattern; otherwise false.</returns>
    private static bool IsDiscardPattern(PatternSyntax pattern) =>
        pattern is DiscardPatternSyntax or VarPatternSyntax;

    /// <summary>Collects the pattern types.</summary>
    /// <param name="pattern">The pattern under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="covered">The pattern types the switch names without a guard.</param>
    private static void CollectPatternTypes(PatternSyntax pattern, SemanticModel model, List<ITypeSymbol> covered)
    {
        switch (pattern)
        {
            case ConstantPatternSyntax constant:
                AddPatternExpressionType(constant.Expression, model, covered);
                break;
            case DeclarationPatternSyntax declaration:
                AddPatternType(declaration.Type, model, covered);
                break;
            case RecursivePatternSyntax recursive:
                if (recursive.Type is not null)
                {
                    AddPatternType(recursive.Type, model, covered);
                }

                break;
            case TypePatternSyntax typePattern:
                AddPatternType(typePattern.Type, model, covered);
                break;
            case ParenthesizedPatternSyntax parenthesized:
                CollectPatternTypes(parenthesized.Pattern, model, covered);
                break;
            case BinaryPatternSyntax binary:
                CollectPatternTypes(binary.Left, model, covered);
                CollectPatternTypes(binary.Right, model, covered);
                break;
        }
    }

    /// <summary>Adds the type a type-only pattern names, ignoring value constants.</summary>
    /// <param name="expression">The constant pattern expression under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="covered">The pattern types the switch names without a guard.</param>
    private static void AddPatternExpressionType(ExpressionSyntax expression, SemanticModel model, List<ITypeSymbol> covered)
    {
        if (model.GetSymbolInfo(expression).Symbol is ITypeSymbol symbol)
        {
            covered.Add(symbol);
        }
    }

    /// <summary>Adds the pattern type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="covered">The pattern types the switch names without a guard.</param>
    private static void AddPatternType(TypeSyntax type, SemanticModel model, List<ITypeSymbol> covered)
    {
        if (model.GetSymbolInfo(type).Symbol is ITypeSymbol symbol)
        {
            covered.Add(symbol);
        }
    }

    /// <summary>Returns the hierarchies.</summary>
    /// <param name="compilation">The compilation whose types the check reads.</param>
    /// <returns>The hierarchies, in the order this method builds them, or an empty collection when none apply.</returns>
    private static Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> BuildHierarchies(Compilation compilation)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(compilation.Assembly.GlobalNamespace, types);

        var hierarchies = new Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        foreach (var type in types)
        {
            if (type.TypeKind != TypeKind.Class || !type.IsRecord || type.IsAbstract || !type.IsSealed)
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

    /// <summary>What one fix adds: the missing sealed cases, the discard they precede, and the switch kind.</summary>
    private sealed class Plan
    {
        /// <summary>Initializes a new instance of the <see cref="Plan"/> class.</summary>
        /// <param name="missing">The sealed cases no arm handles, in name order.</param>
        /// <param name="discard">The discard pattern, default label, or discard label the cases reach today.</param>
        /// <param name="isStatement">True for a switch statement; false for a switch expression.</param>
        public Plan(List<INamedTypeSymbol> missing, SyntaxNode discard, bool isStatement)
        {
            Missing = missing;
            Discard = discard;
            IsStatement = isStatement;
        }

        /// <summary>Gets the sealed cases no arm handles, in name order.</summary>
        public List<INamedTypeSymbol> Missing { get; }

        /// <summary>Gets the discard pattern, default label, or discard label the cases reach.</summary>
        public SyntaxNode Discard { get; }

        /// <summary>Gets a value indicating whether the switch is a statement rather than an expression.</summary>
        public bool IsStatement { get; }
    }
}
