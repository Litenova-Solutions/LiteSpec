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

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2075: a handler builds no large inline mapping: no creation initializes ten or more members inline, and no initializer nests three levels deep.</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InlineMappingBagAnalyzer : LayerAnalyzer
{
    /// <summary>The inline member count at which a creation counts as a mapping bag.</summary>
    private const int MaxInlineMembers = 10;

    /// <summary>The initializer nesting depth at which a creation counts as a mapping bag.</summary>
    private const int MaxInitializerDepth = 3;

    /// <summary>The field count a one-line returned result may hold without counting as a mapping bag.</summary>
    private const int MaxReturnedResultFields = 8;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2075);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the inline mapping bag analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxTreeAction(c => Analyze(c, scope));
    }

    /// <summary>Analyzes every handler method of the tree for large inline creations.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SyntaxTreeAnalysisContext context, FileScope scope)
    {
        var path = context.Tree.FilePath?.Replace('\\', '/') ?? string.Empty;
        if (!scope.AppliesTo(context.Tree) || path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var root = context.Tree.GetRoot(context.CancellationToken);
        foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (!IsHandler(type) || HasGeneratedCodeAttribute(type))
            {
                continue;
            }

            foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            {
                if (!IsHandleAsync(method) && !IsPrivateHelper(method))
                {
                    continue;
                }

                foreach (var creation in CreationsIn(method))
                {
                    AnalyzeCreation(context, type, creation);
                }
            }
        }
    }

    /// <summary>Reports one creation when it inlines ten or more members, or nests initializers three levels deep.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="handler">The handler declaration holding the creation.</param>
    /// <param name="creation">The creation under inspection.</param>
    private static void AnalyzeCreation(SyntaxTreeAnalysisContext context, TypeDeclarationSyntax handler, ExpressionSyntax creation)
    {
        var depth = CreationDepth(creation);
        if (depth >= MaxInitializerDepth)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2075, creation.GetLocation(), handler.Identifier.Text,
                "builds '" + CreatedTypeName(creation) + "' with object initializers nested " + depth + " levels deep; extract a static factory on the result type"));
            return;
        }

        var members = InlineMemberCount(creation);
        if (members >= MaxInlineMembers && !IsReturnedResult(creation, members))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2075, creation.GetLocation(), handler.Identifier.Text,
                "builds '" + CreatedTypeName(creation) + "' with " + members + " inline members; extract a static factory on the result type"));
        }
    }

    /// <summary>Returns every object creation of a method, target-typed creations included.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The creation expressions in source order.</returns>
    private static IEnumerable<ExpressionSyntax> CreationsIn(MethodDeclarationSyntax method) =>
        method.DescendantNodes().OfType<ExpressionSyntax>().Where(node => node is ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax);

    /// <summary>Counts the members one creation initializes directly: positional arguments plus initializer assignments.</summary>
    /// <param name="creation">The creation under inspection.</param>
    /// <returns>The direct inline member count.</returns>
    private static int InlineMemberCount(ExpressionSyntax creation)
    {
        var (arguments, initializer) = creation switch
        {
            ObjectCreationExpressionSyntax objectCreation => (objectCreation.ArgumentList?.Arguments.Count ?? 0, objectCreation.Initializer),
            ImplicitObjectCreationExpressionSyntax implicitCreation => (implicitCreation.ArgumentList?.Arguments.Count ?? 0, implicitCreation.Initializer),
            _ => (0, null),
        };

        return arguments + (initializer?.Expressions.Count(node => node.IsKind(SyntaxKind.SimpleAssignmentExpression)) ?? 0);
    }

    /// <summary>Counts the creation nesting depth of one creation within its enclosing creations.</summary>
    /// <param name="creation">The creation under inspection.</param>
    /// <returns>One plus the number of enclosing creations.</returns>
    private static int CreationDepth(ExpressionSyntax creation)
    {
        var depth = 1;
        foreach (var ancestor in creation.Ancestors().TakeWhile(ancestor => ancestor is not MethodDeclarationSyntax))
        {
            if (ancestor is ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax)
            {
                depth++;
            }
        }

        return depth;
    }

    /// <summary>Returns true when the creation is a one-line returned result with eight or fewer fields; otherwise false.</summary>
    /// <param name="creation">The creation under inspection.</param>
    /// <param name="members">The inline members the creation initializes.</param>
    /// <returns>True when the creation returns directly, names a result type, spans one line, and initializes at most eight fields.</returns>
    private static bool IsReturnedResult(ExpressionSyntax creation, int members)
    {
        if (members > MaxReturnedResultFields
            || !CreatedTypeName(creation).EndsWith("Result", StringComparison.Ordinal)
            || creation.ToString().IndexOf('\n') >= 0)
        {
            return false;
        }

        var current = creation.Parent;
        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Parent;
        }

        return current is ReturnStatementSyntax;
    }

    /// <summary>Returns the simple name of the type one creation builds.</summary>
    /// <param name="creation">The creation under inspection.</param>
    /// <returns>The last identifier of the created type name, or an empty string for a target-typed creation.</returns>
    private static string CreatedTypeName(ExpressionSyntax creation) => creation switch
    {
        ObjectCreationExpressionSyntax objectCreation => LastIdentifier(objectCreation.Type),
        _ => string.Empty,
    };

    /// <summary>Returns the last identifier of a written type name.</summary>
    /// <param name="type">The written type name.</param>
    /// <returns>The last identifier text.</returns>
    private static string LastIdentifier(TypeSyntax type) => type switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
        SimpleNameSyntax simple => simple.Identifier.Text,
        _ => type.ToString(),
    };

    /// <summary>Returns true when the method is HandleAsync; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method name is HandleAsync.</returns>
    private static bool IsHandleAsync(MethodDeclarationSyntax method) =>
        method.Identifier.Text.Equals("HandleAsync", StringComparison.Ordinal);

    /// <summary>Returns true when the method is a private helper; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method declares the private modifier.</returns>
    private static bool IsPrivateHelper(MethodDeclarationSyntax method) =>
        method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword));

    /// <summary>Returns true when the type is a command or query handler declaration; otherwise false.</summary>
    /// <param name="type">The type declaration under inspection.</param>
    /// <returns>True when the declared name ends in CommandHandler or QueryHandler.</returns>
    private static bool IsHandler(TypeDeclarationSyntax type) =>
        type.Identifier.Text.EndsWith("CommandHandler", StringComparison.Ordinal)
        || type.Identifier.Text.EndsWith("QueryHandler", StringComparison.Ordinal);

    /// <summary>Returns true when the declaration carries a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="type">The type declaration under inspection.</param>
    /// <returns>True when one attribute list names GeneratedCode.</returns>
    private static bool HasGeneratedCodeAttribute(TypeDeclarationSyntax type) =>
        type.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => LastIdentifier(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal));
}
