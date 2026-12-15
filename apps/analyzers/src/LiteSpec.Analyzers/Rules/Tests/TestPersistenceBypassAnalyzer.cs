using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4005: a scenario test reaches persistence directly instead of through the public boundary or the test harness.</summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestPersistenceBypassAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4005);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the test persistence bypass analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        context.RegisterSyntaxNodeAction(c => AnalyzeVariable(c, scope), SyntaxKind.VariableDeclarator, SyntaxKind.SingleVariableDesignation);
    }

    /// <summary>Analyzes one written name for a direct persistence type or call in a test file.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeName(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var node = (SimpleNameSyntax)context.Node;
        if (node is IdentifierNameSyntax { IsVar: true }
            || !scope.AppliesTo(node.SyntaxTree)
            || IsExempt(node))
        {
            return;
        }

        var name = node.Identifier.ValueText;
        var accessed = IsBannedName(name) ? name : PersistenceTypeOf(context, node)?.Name;
        if (accessed is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS4005, node.Identifier.GetLocation(), TestNameOf(node), accessed));
    }

    /// <summary>
    ///     Reports a <c>var</c> declaration whose inferred type is a persistence type, resolved
    ///     semantically from its initializer: <c>var ctx = CreateContext();</c> reports even
    ///     though no banned name is written, because the return type names the context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeVariable(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var node = context.Node;
        if (!scope.AppliesTo(node.SyntaxTree) || IsExempt(node) || !IsImplicitVariable(node))
        {
            return;
        }

        var symbol = context.SemanticModel.GetDeclaredSymbol(node, context.CancellationToken);
        var type = symbol switch
        {
            ILocalSymbol local => local.Type,
            IFieldSymbol field => field.Type,
            IParameterSymbol parameter => parameter.Type,
            _ => null,
        };
        if (type is null || !IsPersistenceType(type))
        {
            return;
        }

        var identifier = node switch
        {
            VariableDeclaratorSyntax declarator => declarator.Identifier,
            SingleVariableDesignationSyntax designation => designation.Identifier,
            _ => default,
        };
        if (identifier.IsMissing)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS4005, identifier.GetLocation(), TestNameOf(node), type.Name));
    }

    /// <summary>Returns true when the declaration writes its type with <c>var</c>; otherwise false.</summary>
    /// <param name="node">The declaration under inspection.</param>
    /// <returns>True when the declared type is the implicit <c>var</c> type; otherwise false.</returns>
    private static bool IsImplicitVariable(SyntaxNode node) => node switch
    {
        VariableDeclaratorSyntax declarator =>
            declarator.Parent is VariableDeclarationSyntax declaration
            && declaration.Type is IdentifierNameSyntax { IsVar: true },
        SingleVariableDesignationSyntax designation =>
            designation.Parent is DeclarationExpressionSyntax declaration
            && declaration.Type is IdentifierNameSyntax { IsVar: true }
            && designation.Parent.Parent is ForEachVariableStatementSyntax,
        _ => false,
    };

    /// <summary>Returns true when the type is or derives from a banned persistence type; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type or a base type or interface is a banned persistence type; otherwise false.</returns>
    private static bool IsPersistenceType(ITypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (IsBannedTypeName(current.Name))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(contract => IsBannedTypeName(contract.Name));
    }

    /// <summary>Returns true when the name is a persistence type or raw SQL call this rule bans; otherwise false.</summary>
    /// <param name="name">The name under inspection.</param>
    /// <returns>True when the name is banned; otherwise false.</returns>
    private static bool IsBannedName(string name) =>
        IsBannedTypeName(name)
        || name is "ExecuteSql" or "ExecuteSqlAsync" or "ExecuteSqlRaw";

    /// <summary>Returns true when the name is a persistence type this rule bans; otherwise false.</summary>
    /// <param name="name">The name under inspection.</param>
    /// <returns>True when the name is a banned persistence type; otherwise false.</returns>
    private static bool IsBannedTypeName(string name) =>
        name is "IDocumentSession" or "SqliteConnection"
        || name.EndsWith("DbContext", StringComparison.Ordinal);

    /// <summary>Returns the persistence type the name resolves to, when it derives from or implements a banned persistence type; otherwise null.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="node">The name under inspection.</param>
    /// <returns>The resolved persistence type, or null when the name resolves to no banned persistence type.</returns>
    private static INamedTypeSymbol? PersistenceTypeOf(SyntaxNodeAnalysisContext context, SimpleNameSyntax node)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol;
        var type = symbol switch
        {
            INamedTypeSymbol named => named,
            IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => constructor.ContainingType,
            _ => null,
        };
        if (type is null)
        {
            return null;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (IsBannedTypeName(current.Name))
            {
                return type;
            }
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (IsBannedTypeName(contract.Name))
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns true when the file or the enclosing type is test harness plumbing this rule exempts; otherwise false.</summary>
    /// <param name="node">The name under inspection.</param>
    /// <returns>True when the name sits in exempt plumbing; otherwise false.</returns>
    private static bool IsExempt(SyntaxNode node)
    {
        var segments = (node.SyntaxTree.FilePath ?? string.Empty).Replace('\\', '/').Split('/');
        foreach (var segment in segments)
        {
            if (segment.Equals("Support", StringComparison.Ordinal)
                || segment.Equals("Plumbing", StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var type in node.Ancestors().OfType<TypeDeclarationSyntax>())
        {
            if (IsExemptTypeName(type.Identifier.ValueText))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type name marks test harness plumbing this rule exempts; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True when the type is exempt plumbing; otherwise false.</returns>
    private static bool IsExemptTypeName(string name) =>
        name.EndsWith("Fixture", StringComparison.Ordinal)
        || name.EndsWith("Harness", StringComparison.Ordinal)
        || name.EndsWith("WorldBuilder", StringComparison.Ordinal)
        || name.EndsWith("Factory", StringComparison.Ordinal)
        || name.EndsWith("PlumbingTests", StringComparison.Ordinal)
        || name.EndsWith("ParityTests", StringComparison.Ordinal)
        || name.EndsWith("ConcurrencyTests", StringComparison.Ordinal)
        || name.EndsWith("AuditAppendOnlyTriggerTests", StringComparison.Ordinal);

    /// <summary>Returns the name of the test or member the name sits in, or the enclosing type name when it sits in no member.</summary>
    /// <param name="node">The name under inspection.</param>
    /// <returns>The enclosing member or type name, or an empty string when the name sits at file scope.</returns>
    private static string TestNameOf(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            switch (ancestor)
            {
                case MethodDeclarationSyntax method:
                    return method.Identifier.ValueText;
                case ConstructorDeclarationSyntax ctor:
                    return ctor.Identifier.ValueText;
                case DestructorDeclarationSyntax dtor:
                    return dtor.Identifier.ValueText;
                case TypeDeclarationSyntax type:
                    return type.Identifier.ValueText;
                case PropertyDeclarationSyntax property:
                    return property.Identifier.ValueText;
                case IndexerDeclarationSyntax:
                    return "Item";
                case EventDeclarationSyntax @event:
                    return @event.Identifier.ValueText;
                case VariableDeclaratorSyntax declarator:
                    return declarator.Identifier.ValueText;
                case ParameterSyntax parameter:
                    return parameter.Identifier.ValueText;
            }
        }

        var fileName = (node.SyntaxTree.FilePath ?? string.Empty).Replace('\\', '/');
        var slash = fileName.LastIndexOf('/');
        return slash >= 0 ? fileName.Substring(slash + 1) : fileName;
    }
}
