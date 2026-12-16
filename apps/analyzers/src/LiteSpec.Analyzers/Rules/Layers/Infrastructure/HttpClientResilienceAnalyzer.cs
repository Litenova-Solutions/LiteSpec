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

/// <summary>LS2068: production code never constructs a raw HttpClient, and every AddHttpClient registration in a port adapter folder or Platform configures an explicit Timeout and a resilience handler.</summary>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HttpClientResilienceAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2068);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None
        && layer != ArchitectureLayer.Domain
        && layer != ArchitectureLayer.Test
        && layer != ArchitectureLayer.Unknown;

    /// <summary>
    ///     Registers the analysis actions for the HTTP client resilience analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => AnalyzeCreation(c, scope), SyntaxKind.ObjectCreationExpression);
        context.RegisterSyntaxNodeAction(c => AnalyzeRegistration(c, scope), SyntaxKind.InvocationExpression);
    }

    /// <summary>Reports a raw HttpClient construction in production code.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var creation = (ObjectCreationExpressionSyntax)context.Node;
        if (!IsRawHttpClientCreation(creation, context.SemanticModel))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2068, creation.Type.GetLocation(), OwnerNameOf(context.Node),
            "constructs a raw HttpClient; register the client with AddHttpClient and inject the factory or a typed client"));
    }

    /// <summary>Reports an AddHttpClient registration in a port adapter folder or Platform without an explicit Timeout, a resilience handler, or both.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeRegistration(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var invocation = (InvocationExpressionSyntax)context.Node;
        if (MemberNameOf(invocation) != "AddHttpClient")
        {
            return;
        }

        if (!IsResilienceRegistrationFile(context.Node.SyntaxTree.FilePath))
        {
            return;
        }

        var names = ChainNamesOf(invocation);
        var hasTimeout = HasTimeoutMember(invocation, names);
        var hasResilience = HasResilienceCall(names);

        if (hasTimeout && hasResilience)
        {
            return;
        }

        var missing = !hasTimeout && !hasResilience
            ? "registers an HTTP client without an explicit Timeout and without a resilience handler"
            : !hasTimeout
                ? "registers an HTTP client without an explicit Timeout"
                : "registers an HTTP client without a resilience handler";
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2068, MemberLocationOf(invocation), OwnerNameOf(context.Node), missing));
    }

    /// <summary>Returns true when the file sits in a port adapter folder or under Platform: below Infrastructure outside Persistence, Messaging and Pipeline, or below a Platform segment; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when an HTTP client registration in the file must configure timeout and resilience.</returns>
    private static bool IsResilienceRegistrationFile(string filePath)
    {
        var segments = filePath.Replace('\\', '/').Split('/');
        for (var index = 0; index < segments.Length; index++)
        {
            if (segments[index].Equals("Platform", StringComparison.Ordinal)
                || segments[index].EndsWith(".Platform", StringComparison.Ordinal))
            {
                return true;
            }

            if (segments[index].Equals("Infrastructure", StringComparison.Ordinal) && index + 1 < segments.Length)
            {
                var next = segments[index + 1];
                return !next.Equals("Persistence", StringComparison.Ordinal)
                    && !next.Equals("Messaging", StringComparison.Ordinal)
                    && !next.Equals("Pipeline", StringComparison.Ordinal);
            }
        }

        return false;
    }

    /// <summary>Returns the member names of the fluent chain from the registration call outward, in call order.</summary>
    /// <param name="invocation">The AddHttpClient invocation under inspection.</param>
    /// <returns>The chain member names, starting with AddHttpClient.</returns>
    private static List<string> ChainNamesOf(InvocationExpressionSyntax invocation)
    {
        var names = new List<string>();
        for (SyntaxNode? current = invocation; current is InvocationExpressionSyntax link; current = OuterLinkOf(link))
        {
            names.Add(MemberNameOf(link));
        }

        return names;
    }

    /// <summary>Returns true when the creation constructs System.Net.Http.HttpClient, resolved by symbol when the model resolves it and by simple name otherwise; otherwise false.</summary>
    /// <param name="creation">The object creation under inspection.</param>
    /// <param name="model">The semantic model of the creation tree.</param>
    /// <returns>True for a raw HttpClient construction, qualified or not.</returns>
    private static bool IsRawHttpClientCreation(ObjectCreationExpressionSyntax creation, SemanticModel model)
    {
        if (model.GetTypeInfo(creation).Type is INamedTypeSymbol constructed)
        {
            return constructed.Name.Equals("HttpClient", StringComparison.Ordinal)
                && constructed.ContainingNamespace.ToDisplayString().Equals("System.Net.Http", StringComparison.Ordinal);
        }

        return SimpleTypeNameOf(creation.Type).Equals("HttpClient", StringComparison.Ordinal);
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

    /// <summary>Returns true when the registration chain names a Timeout member, in a fluent link or inside a configuration lambda; otherwise false.</summary>
    /// <param name="invocation">The AddHttpClient invocation under inspection.</param>
    /// <param name="names">The chain member names, starting with AddHttpClient.</param>
    /// <returns>True when a chain link or a member access in the whole chain is named exactly Timeout.</returns>
    private static bool HasTimeoutMember(InvocationExpressionSyntax invocation, List<string> names)
    {
        if (names.Contains("Timeout"))
        {
            return true;
        }

        var outermost = invocation;
        while (OuterLinkOf(outermost) is { } outer)
        {
            outermost = outer;
        }

        return outermost.DescendantNodesAndSelf()
            .OfType<MemberAccessExpressionSyntax>()
            .Any(access => access.Name.Identifier.ValueText.Equals("Timeout", StringComparison.Ordinal));
    }

    /// <summary>Returns the invocation chained directly from this link, or null when the chain ends.</summary>
    /// <param name="link">One fluent call in the chain.</param>
    /// <returns>The outer invocation, or null.</returns>
    private static InvocationExpressionSyntax? OuterLinkOf(InvocationExpressionSyntax link)
    {
        if (link.Parent is MemberAccessExpressionSyntax access
            && access.Expression == link
            && access.Parent is InvocationExpressionSyntax outer)
        {
            return outer;
        }

        return null;
    }

    /// <summary>Returns true when any chain name configures resilience: a standard resilience handler, a retry or circuit breaker policy, or a policy message handler; otherwise false.</summary>
    /// <param name="names">The chain member names.</param>
    /// <returns>True when the chain configures a resilience handler.</returns>
    private static bool HasResilienceCall(List<string> names)
    {
        foreach (var name in names)
        {
            if (name.Contains("Resilience", StringComparison.Ordinal)
                || name.Contains("Retry", StringComparison.Ordinal)
                || name.Contains("CircuitBreaker", StringComparison.Ordinal)
                || name.Equals("AddPolicyHandler", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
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

    /// <summary>Returns the location of the invoked member name.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The member name location.</returns>
    private static Location MemberLocationOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.GetLocation(),
        MemberBindingExpressionSyntax binding => binding.Name.GetLocation(),
        _ => invocation.Expression.GetLocation(),
    };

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
}
