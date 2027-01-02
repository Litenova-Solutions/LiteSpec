using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1033: warns on raw string properties for format-invariant domain concepts and Regex usage directly inside aggregate roots.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainPrimitiveObsessionAnalyzer : LayerAnalyzer
{
    /// <summary>High-confidence format-invariant PascalCase property suffixes that belong in value objects.</summary>
    private static readonly HashSet<string> FormatInvariantSuffixes = new(StringComparer.Ordinal)
    {
        "Iban",
        "Email",
        "EmailAddress",
        "VatNumber",
        "Currency",
        "CurrencyCode",
        "CountryCode",
        "PostalCode",
        "PhoneNumber",
        "Url",
        "Uri",
        "Hash",
        "Sha256",
        "Sha256Hex",
        "KvkNumber",
        "Scope",
        "ContentType",
        "MediaType",
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1033);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to Domain; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>Registers symbol and syntax actions for primitive-obsession warnings in Domain.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeProperty(c, scope), SymbolKind.Property);
        context.RegisterSyntaxNodeAction(
            c => AnalyzeRegexUsage(c, scope),
            SyntaxKind.ObjectCreationExpression,
            SyntaxKind.InvocationExpression,
            SyntaxKind.Attribute);
    }

    /// <summary>Warns when a raw <c>string</c> property uses a format-invariant suffix on a Domain model type.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeProperty(SymbolAnalysisContext context, FileScope scope)
    {
        var property = (IPropertySymbol)context.Symbol;
        if (property.IsStatic
            || property.IsImplicitlyDeclared
            || property.IsOverride
            || property.IsIndexer
            || property.Type.SpecialType != SpecialType.System_String
            || !scope.AppliesTo(property)
            || IsGeneratedFile(property))
        {
            return;
        }

        var owner = property.ContainingType;
        if (owner is null || !IsDomainModelType(owner))
        {
            return;
        }

        if (property.Name.Equals("Code", StringComparison.Ordinal)
            && (ImplementsInterface(owner, "IClosedCode") || ImplementsInterface(owner, "IDomainState")))
        {
            return;
        }

        if (ImplementsInterface(owner, "IValueObject") && IsSingleScalarWrapper(owner))
        {
            return;
        }

        if (MatchesFormatInvariantSuffix(property.Name) is not string matched)
        {
            return;
        }

        foreach (var location in property.Locations)
        {
            if (location.IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1033,
                    location,
                    property.Name,
                    "is a raw string matching format-invariant concept '" + matched + "'; wrap it in a value object"));
                return;
            }
        }
    }

    /// <summary>Warns when <c>Regex</c> or <c>[GeneratedRegex]</c> is declared or invoked directly inside an aggregate root.</summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeRegexUsage(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var tree = context.Node.SyntaxTree;
        if (tree is null
            || !scope.AppliesTo(tree)
            || (!string.IsNullOrEmpty(tree.FilePath) && tree.FilePath.Contains(".generated.", StringComparison.Ordinal)))
        {
            return;
        }

        var enclosingRoot = FindEnclosingAggregateRoot(context.Node, context.SemanticModel, context.CancellationToken);
        if (enclosingRoot is null)
        {
            return;
        }

        switch (context.Node)
        {
            case AttributeSyntax attribute:
                if (context.SemanticModel.GetTypeInfo(attribute, context.CancellationToken).Type is INamedTypeSymbol attrType
                    && IsFullTypeName(attrType, "System.Text.RegularExpressions", "GeneratedRegexAttribute"))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1033,
                        attribute.GetLocation(),
                        enclosingRoot.Name,
                        "uses [GeneratedRegex] directly inside an aggregate root; move format validation into an IValueObject"));
                }

                break;

            case ObjectCreationExpressionSyntax creation:
                if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is INamedTypeSymbol createdType
                    && IsFullTypeName(createdType, "System.Text.RegularExpressions", "Regex"))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1033,
                        creation.GetLocation(),
                        enclosingRoot.Name,
                        "constructs Regex directly inside an aggregate root; move format validation into an IValueObject"));
                }

                break;

            case InvocationExpressionSyntax invocation:
                if (invocation.Expression is MemberAccessExpressionSyntax memberAccess
                    && memberAccess.Expression is ObjectCreationExpressionSyntax)
                {
                    break;
                }

                if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
                    && IsFullTypeName(method.ContainingType, "System.Text.RegularExpressions", "Regex"))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1033,
                        invocation.GetLocation(),
                        enclosingRoot.Name,
                        "invokes Regex directly inside an aggregate root; move format validation into an IValueObject"));
                }

                break;
        }
    }

    /// <summary>Matches the last 1 or 2 PascalCase tokens of a property name against high-confidence format-invariant suffixes.</summary>
    /// <param name="propertyName">The property identifier.</param>
    /// <returns>The matched suffix, or null when no suffix matches.</returns>
    private static string? MatchesFormatInvariantSuffix(string propertyName)
    {
        var tokens = SplitPascalTokens(propertyName);
        if (tokens.Count == 0)
        {
            return null;
        }

        var lastOne = tokens[tokens.Count - 1];
        if (FormatInvariantSuffixes.Contains(lastOne))
        {
            return lastOne;
        }

        if (tokens.Count >= 2)
        {
            var lastTwo = tokens[tokens.Count - 2] + lastOne;
            if (FormatInvariantSuffixes.Contains(lastTwo))
            {
                return lastTwo;
            }
        }

        return null;
    }

    /// <summary>Splits a PascalCase identifier into word tokens (keeping digits attached to their preceding word).</summary>
    /// <param name="name">The identifier text.</param>
    /// <returns>The tokens in left-to-right order.</returns>
    private static List<string> SplitPascalTokens(string name)
    {
        var tokens = new List<string>();
        var start = 0;

        for (var i = 1; i < name.Length; i++)
        {
            var current = name[i];
            var prev = name[i - 1];
            var nextIsLower = i + 1 < name.Length && char.IsLower(name[i + 1]);

            var startsNewToken = char.IsUpper(current) && (char.IsLower(prev) || char.IsDigit(prev) || (char.IsUpper(prev) && nextIsLower));
            if (startsNewToken)
            {
                tokens.Add(name.Substring(start, i - start));
                start = i;
            }
        }

        if (start < name.Length)
        {
            tokens.Add(name.Substring(start));
        }

        return tokens;
    }

    /// <summary>Returns true when a value object has exactly one stored instance property named <c>Value</c> or <c>Code</c>.</summary>
    /// <param name="type">The value object type symbol.</param>
    /// <returns>True when the type is a single-scalar wrapper value object; otherwise false.</returns>
    private static bool IsSingleScalarWrapper(INamedTypeSymbol type)
    {
        IPropertySymbol? single = null;
        var count = 0;

        foreach (var member in type.GetMembers())
        {
            if (member is not IPropertySymbol property
                || property.IsStatic
                || property.IsImplicitlyDeclared
                || property.IsIndexer
                || !HasBackingField(property, type))
            {
                continue;
            }

            single = property;
            count++;
            if (count > 1)
            {
                return false;
            }
        }

        return count == 1 && single is not null && single.Name is "Value" or "Code";
    }

    /// <summary>Returns true when the property has a compiler-synthesized backing field on its owner.</summary>
    /// <param name="property">The property symbol.</param>
    /// <param name="owner">The declaring type symbol.</param>
    /// <returns>True when backed by a field; otherwise false.</returns>
    private static bool HasBackingField(IPropertySymbol property, INamedTypeSymbol owner)
    {
        foreach (var member in owner.GetMembers())
        {
            if (member is IFieldSymbol field
                && !field.IsStatic
                && field.IsImplicitlyDeclared
                && SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds the nearest enclosing type declaration that is an aggregate root.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The aggregate root symbol, or null when not inside an aggregate root.</returns>
    private static INamedTypeSymbol? FindEnclosingAggregateRoot(
        SyntaxNode node,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is TypeDeclarationSyntax typeDeclaration
                && model.GetDeclaredSymbol(typeDeclaration, cancellationToken) is INamedTypeSymbol symbol)
            {
                if (Aggregates.IsRoot(symbol))
                {
                    return symbol;
                }

                return null;
            }
        }

        return null;
    }

    /// <summary>Returns true when the type matches the given namespace and metadata name.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="namespaceName">The expected full namespace.</param>
    /// <param name="typeName">The expected simple type name.</param>
    /// <returns>True when matched; otherwise false.</returns>
    private static bool IsFullTypeName(INamedTypeSymbol? type, string namespaceName, string typeName) =>
        type is not null
        && type.Name.Equals(typeName, StringComparison.Ordinal)
        && type.ContainingNamespace is not null
        && type.ContainingNamespace.ToDisplayString().Equals(namespaceName, StringComparison.Ordinal);

    /// <summary>Returns true when the type is an aggregate root, entity, value object, or domain state.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when inspected by LS1033; otherwise false.</returns>
    private static bool IsDomainModelType(INamedTypeSymbol type)
    {
        if (Aggregates.IsRoot(type) || Aggregates.IsEntity(type))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IEntity" or "IValueObject" or "IDomainState")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements the named interface; otherwise false.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="interfaceName">The simple interface name.</param>
    /// <returns>True when implemented; otherwise false.</returns>
    private static bool ImplementsInterface(INamedTypeSymbol type, string interfaceName)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals(interfaceName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the property is declared in a generated source file.</summary>
    /// <param name="property">The property symbol.</param>
    /// <returns>True when its path contains <c>.generated.</c>; otherwise false.</returns>
    private static bool IsGeneratedFile(IPropertySymbol property)
    {
        foreach (var reference in property.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath;
            if (!string.IsNullOrEmpty(path) && path.Contains(".generated.", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
