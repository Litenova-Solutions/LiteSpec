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

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2094: HttpClient and IHttpClientFactory live only in declared external-system adapter folders, and one client name registers once per compilation.</summary>
/// <follows>litespec/core/backend-application#build-collaborators-through-the-container</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UndeclaredHttpClientAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2094);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer is ArchitectureLayer.Domain
            or ArchitectureLayer.Application
            or ArchitectureLayer.Ports
            or ArchitectureLayer.ReadModels
            or ArchitectureLayer.Infrastructure
            or ArchitectureLayer.RulebookSet
            or ArchitectureLayer.Mcp;

    /// <summary>
    ///     Registers the analysis actions for the undeclared HTTP client analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeSymbol(c, scope), SymbolKind.Parameter, SymbolKind.Field, SymbolKind.Property);
        context.RegisterSyntaxNodeAction(c => AnalyzeCreation(c, scope), SyntaxKind.ObjectCreationExpression);
        context.RegisterCompilationEndAction(c => AnalyzeRegistrations(c));
    }

    /// <summary>Reports an injected HttpClient or IHttpClientFactory outside a declared external-system adapter folder.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeSymbol(SymbolAnalysisContext context, FileScope scope)
    {
        var symbol = context.Symbol;
        if (symbol.IsImplicitlyDeclared || !scope.AppliesTo(symbol))
        {
            return;
        }

        ITypeSymbol? held = symbol switch
        {
            IParameterSymbol parameter => parameter.Type,
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null,
        };
        if (held is null)
        {
            return;
        }
        var dependency = Unwrap(held);
        if (!IsHttpClientType(dependency, out var dependencyName))
        {
            return;
        }

        Location? location = null;
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            var tree = reference.SyntaxTree;
            if (IsSkippedTree(tree.FilePath) || IsSanctionedAdapterFolder(tree.FilePath))
            {
                continue;
            }

            TypeSyntax? declaredType = reference.GetSyntax() switch
            {
                ParameterSyntax parameter => parameter.Type,
                VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } => declaration.Type,
                PropertyDeclarationSyntax property => property.Type,
                _ => null,
            };
            if (declaredType is not null)
            {
                location = declaredType.GetLocation();
                break;
            }
        }

        if (location is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2094, location, OwnerNameOf(symbol),
            "injects " + dependencyName + " outside a declared external-system adapter folder"));
    }

    /// <summary>Reports a constructed HttpClient outside a declared external-system adapter folder.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree) || IsSanctionedAdapterFolder(context.Node.SyntaxTree.FilePath))
        {
            return;
        }

        var creation = (ObjectCreationExpressionSyntax)context.Node;
        if (ModelTypeOf(creation, context.SemanticModel) is { } constructed)
        {
            if (!constructed.Name.Equals("HttpClient", StringComparison.Ordinal)
                || !constructed.ContainingNamespace.ToDisplayString().Equals("System.Net.Http", StringComparison.Ordinal))
            {
                return;
            }
        }
        else if (!SimpleTypeNameOf(creation.Type).Equals("HttpClient", StringComparison.Ordinal))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2094, creation.Type.GetLocation(), OwnerNameOf(context.Node),
            "constructs HttpClient outside a declared external-system adapter folder"));
    }

    /// <summary>Reports every named-client registration after the first for a client name registered more than once in the compilation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private static void AnalyzeRegistrations(CompilationAnalysisContext context)
    {
        var registrations = new List<(string Name, string Path, int Position, Location Location)>();
        foreach (var tree in context.Compilation.SyntaxTrees)
        {
            if (IsSkippedTree(tree.FilePath))
            {
                continue;
            }

            var root = tree.GetRoot(context.CancellationToken);
            foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (MemberNameOf(invocation).Equals("AddHttpClient", StringComparison.Ordinal)
                    && FirstLiteralArgumentOf(invocation) is { } literal)
                {
                    registrations.Add((literal.ValueText, tree.FilePath, literal.SpanStart, literal.GetLocation()));
                }
            }
        }

        foreach (var group in registrations.GroupBy(registration => registration.Name, StringComparer.Ordinal))
        {
            var ordered = group
                .OrderBy(registration => registration.Path, StringComparer.Ordinal)
                .ThenBy(registration => registration.Position)
                .ToList();
            for (var index = 1; index < ordered.Count; index++)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2094, ordered[index].Location, group.Key,
                    "is registered more than once with AddHttpClient"));
            }
        }
    }

    /// <summary>Returns the constructed type of an object creation, or null when the model leaves it unresolved.</summary>
    /// <param name="creation">The object creation under inspection.</param>
    /// <param name="model">The semantic model of the creation tree.</param>
    /// <returns>The constructed type, or null.</returns>
    private static INamedTypeSymbol? ModelTypeOf(ObjectCreationExpressionSyntax creation, SemanticModel model) =>
        model.GetTypeInfo(creation).Type as INamedTypeSymbol;

    /// <summary>Returns the unwrapped type: the element type behind a nullable wrapper.</summary>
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

    /// <summary>Returns true when the type is HttpClient or IHttpClientFactory in its home namespace, or unresolved under that name; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="dependencyName">The dependency simple name when the type matches.</param>
    /// <returns>True for an HTTP client dependency type.</returns>
    private static bool IsHttpClientType(ITypeSymbol type, out string dependencyName)
    {
        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (type.Name.Equals("HttpClient", StringComparison.Ordinal)
            && (type.TypeKind == TypeKind.Error
                || space.Length == 0
                || space.Equals("System.Net.Http", StringComparison.Ordinal)))
        {
            dependencyName = "HttpClient";
            return true;
        }

        if (type.Name.Equals("IHttpClientFactory", StringComparison.Ordinal)
            && (type.TypeKind == TypeKind.Error
                || space.Length == 0
                || space.Equals("Microsoft.Extensions.Http", StringComparison.Ordinal)))
        {
            dependencyName = "IHttpClientFactory";
            return true;
        }

        dependencyName = string.Empty;
        return false;
    }

    /// <summary>Returns true when the file sits below a per-port folder under Infrastructure: a folder below Infrastructure other than Persistence, Messaging, or Pipeline; otherwise false. External adapter folders are per-port folders such as Infrastructure/MailClient/, which also covers External, Adapters, and Integrations homes.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the file belongs to a declared external-system adapter home.</returns>
    private static bool IsSanctionedAdapterFolder(string? filePath)
    {
        if (IsSkippedTree(filePath) || string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        var segments = filePath!.Replace('\\', '/').Split('/');
        for (var index = 0; index + 2 < segments.Length; index++)
        {
            if (!segments[index].Equals("Infrastructure", StringComparison.Ordinal))
            {
                continue;
            }

            var next = segments[index + 1];
            return !next.Equals("Persistence", StringComparison.Ordinal)
                && !next.Equals("Messaging", StringComparison.Ordinal)
                && !next.Equals("Pipeline", StringComparison.Ordinal);
        }

        return false;
    }

    /// <summary>Returns true when the tree is generated, platform, host, or test code the rule never reads; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the rule skips the file.</returns>
    private static bool IsSkippedTree(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return true;
        }

        if (filePath!.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var segment in filePath.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("Platform", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Hosts", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Tests", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Test", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.Ordinal)
                || segment.EndsWith(".Tests", StringComparison.Ordinal)
                || segment.EndsWith(".Test", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the name of the type holding the symbol, or the symbol name when no type does.</summary>
    /// <param name="symbol">The symbol under inspection.</param>
    /// <returns>The holding type name, or the symbol name.</returns>
    private static string OwnerNameOf(ISymbol symbol)
    {
        for (var current = symbol.ContainingSymbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type.Name;
            }
        }

        return symbol.Name;
    }

    /// <summary>Returns the name of the type holding the node, or the file stem when no type does.</summary>
    /// <param name="node">The node under inspection.</param>
    /// <returns>The holding type name, or the file stem.</returns>
    private static string OwnerNameOf(SyntaxNode node)
    {
        for (SyntaxNode? current = node; current is not null; current = current.Parent)
        {
            if (current is TypeDeclarationSyntax type)
            {
                return type.Identifier.ValueText;
            }
        }

        var file = node.SyntaxTree.FilePath.Replace('\\', '/');
        var stem = file.Substring(file.LastIndexOf('/') + 1);
        return stem.EndsWith(".cs", StringComparison.Ordinal) ? stem.Substring(0, stem.Length - 3) : stem;
    }

    /// <summary>Returns the simple name of the invoked member, or an empty string when the invocation has none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The invoked member name.</returns>
    private static string MemberNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };

    /// <summary>Returns the token of the first argument when it is a non-empty string literal; otherwise null.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The string literal token, or null.</returns>
    private static SyntaxToken? FirstLiteralArgumentOf(InvocationExpressionSyntax invocation)
    {
        if (invocation.ArgumentList.Arguments.Count == 0
            || invocation.ArgumentList.Arguments[0].Expression is not LiteralExpressionSyntax literal
            || !literal.IsKind(SyntaxKind.StringLiteralExpression)
            || literal.Token.ValueText.Length == 0)
        {
            return null;
        }

        return literal.Token;
    }

    /// <summary>Returns the rightmost identifier of a written type name.</summary>
    /// <param name="type">The written type syntax.</param>
    /// <returns>The simple name the type writes.</returns>
    private static string SimpleTypeNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => type.ToString(),
    };
}
