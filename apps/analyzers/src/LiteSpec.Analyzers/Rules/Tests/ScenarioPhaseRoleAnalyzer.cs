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

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4002: a scenario phase performs only the work its role allows.</summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ScenarioPhaseRoleAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4002);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the scenario phase role analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(
            c => Analyze(c, scope),
            SyntaxKind.MethodDeclaration,
            SyntaxKind.ConstructorDeclaration);
    }

    /// <summary>Analyzes the method body for calls that break the role of the phase they sit in.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var method = (BaseMethodDeclarationSyntax)context.Node;
        var regions = PhaseRegions(method, context.SemanticModel);
        var reported = new HashSet<SyntaxNode>();
        foreach (var (region, phase) in regions)
        {
            ReportRegionViolations(region, phase, MethodName(method), regions, reported, context);
        }
    }

    /// <summary>Returns the name a method or constructor declaration writes.</summary>
    /// <param name="method">The declaration under inspection.</param>
    /// <returns>The declared name, or an empty string when the declaration writes none.</returns>
    private static string MethodName(BaseMethodDeclarationSyntax method) => method switch
    {
        MethodDeclarationSyntax declaration => declaration.Identifier.ValueText,
        ConstructorDeclarationSyntax declaration => declaration.Identifier.ValueText,
        _ => string.Empty,
    };

    /// <summary>Returns the phase regions a method holds: its own step phase, when it has one, and one region per lambda a Given, When or Then call receives.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="semanticModel">The semantic model of the method's tree.</param>
    /// <returns>The phase regions, each with the phase its calls must keep.</returns>
    private static List<(SyntaxNode Region, string Phase)> PhaseRegions(BaseMethodDeclarationSyntax method, SemanticModel semanticModel)
    {
        var regions = new List<(SyntaxNode Region, string Phase)>();
        if (PhaseOfMethodName(MethodName(method)) is string stepPhase
            && !IsTestMethod(method, semanticModel))
        {
            regions.Add((method, stepPhase));
        }

        foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var name = InvokedName(invocation.Expression)?.Identifier.ValueText;
            if (name is not ("Given" or "When" or "Then"))
            {
                continue;
            }

            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                if (argument.Expression is AnonymousFunctionExpressionSyntax lambda)
                {
                    regions.Add((lambda, name));
                }
            }
        }

        return regions;
    }

    /// <summary>Reports every call inside one phase region that the phase role forbids.</summary>
    /// <param name="region">The syntax node that holds the phase body.</param>
    /// <param name="phase">The phase the region holds: Given, When or Then.</param>
    /// <param name="testName">The name of the method that holds the region.</param>
    /// <param name="regions">Every phase region in the method, so a nested phase keeps its own role.</param>
    /// <param name="reported">The call nodes already reported, so no call reports twice.</param>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private static void ReportRegionViolations(
        SyntaxNode region,
        string phase,
        string testName,
        List<(SyntaxNode Region, string Phase)> regions,
        HashSet<SyntaxNode> reported,
        SyntaxNodeAnalysisContext context)
    {
        var candidates = new List<(SyntaxNode Node, string Performed, Location Location)>();
        foreach (var invocation in region.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (IsInsideNestedRegion(invocation, region, regions))
            {
                continue;
            }

            if (ViolationOf(invocation, phase, context.SemanticModel) is (SyntaxNode node, string performed, Location location))
            {
                candidates.Add((node, performed, location));
            }
        }

        if (phase == "When")
        {
            foreach (var creation in region.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                if (!IsInsideNestedRegion(creation, region, regions)
                    && CreatedTypeName(creation) is string created
                    && created.Contains("Builder", StringComparison.Ordinal))
                {
                    candidates.Add((creation, created, creation.Type.GetLocation()));
                }
            }
        }

        foreach (var candidate in candidates)
        {
            if (reported.Contains(candidate.Node) || IsInsideCandidate(candidate, candidates))
            {
                continue;
            }

            reported.Add(candidate.Node);
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4002, candidate.Location, testName, candidate.Performed, phase));
        }
    }

    /// <summary>Returns the phase role a call breaks, when it breaks one; otherwise null.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="phase">The phase the invocation sits in: Given, When or Then.</param>
    /// <param name="semanticModel">The semantic model of the invocation's tree.</param>
    /// <returns>The call node, the performed name and the name location, or null when the call keeps its phase role.</returns>
    private static (SyntaxNode Node, string Performed, Location Location)? ViolationOf(
        InvocationExpressionSyntax invocation,
        string phase,
        SemanticModel semanticModel)
    {
        var nameSyntax = InvokedName(invocation.Expression);
        var target = semanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        var name = nameSyntax?.Identifier.ValueText ?? target?.Name;
        if (name is null || nameSyntax is null)
        {
            return null;
        }

        if ((phase == "Given" || phase == "When")
            && IsAssertion(invocation, target, name))
        {
            return (invocation, PerformedLabel(invocation, name), nameSyntax.GetLocation());
        }

        if (phase == "When" && IsWorldBuilderSetup(invocation, target, name))
        {
            return (invocation, PerformedLabel(invocation, name), nameSyntax.GetLocation());
        }

        if (phase == "Then" && name is "SendAsync" or "TrySendAsync")
        {
            return (invocation, PerformedLabel(invocation, name), nameSyntax.GetLocation());
        }

        return null;
    }

    /// <summary>Returns true when the invocation is an assertion; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="target">The method the invocation calls, when the compilation resolves it.</param>
    /// <param name="name">The name the invocation writes.</param>
    /// <returns>True when the invocation is an assertion; otherwise false.</returns>
    private static bool IsAssertion(InvocationExpressionSyntax invocation, IMethodSymbol? target, string name)
    {
        if (target is not null)
        {
            var containingType = target.ContainingType;
            if (containingType is not null
                && (containingType.Name == "Assert"
                    || containingType.Name.EndsWith("Assertions", StringComparison.Ordinal)
                    || IsAssertionLibraryNamespace(containingType.ContainingNamespace)))
            {
                return true;
            }

            if (IsAssertionName(target.Name))
            {
                return true;
            }
        }

        return IsAssertionName(name)
            || invocation.Expression is MemberAccessExpressionSyntax
            {
                Expression: IdentifierNameSyntax { Identifier.ValueText: "Assert" }
            }
            || IsFluentAssertionChain(invocation, name);
    }

    /// <summary>Returns true when the namespace is or sits under AwesomeAssertions or FluentAssertions; otherwise false.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection, or null.</param>
    /// <returns>True when the namespace belongs to an assertion library; otherwise false.</returns>
    private static bool IsAssertionLibraryNamespace(INamespaceSymbol? namespaceSymbol)
    {
        for (var current = namespaceSymbol; current is { IsGlobalNamespace: false }; current = current.ContainingNamespace)
        {
            if (current.Name is "AwesomeAssertions" or "FluentAssertions")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The terminal method names a fluent assertion chain may end with.</summary>
    private static readonly HashSet<string> FluentAssertionNames = new(StringComparer.Ordinal)
    {
        "Be", "BeTrue", "BeFalse", "BeEquivalentTo", "NotBe", "NotBeEquivalentTo",
        "ContainSingle", "Throw", "ThrowAsync", "ThrowExactly", "ThrowExactlyAsync", "Where",
    };

    /// <summary>Returns true when a fluent assertion name chains onto a Should or Assert entry; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="name">The name the invocation writes.</param>
    /// <returns>True when the invocation is a fluent assertion call; otherwise false.</returns>
    private static bool IsFluentAssertionChain(InvocationExpressionSyntax invocation, string name)
    {
        if (!FluentAssertionNames.Contains(name)
            || invocation.Expression is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        return ChainHasAssertionEntry(member.Expression);
    }

    /// <summary>Returns true when the expression chain reaches a Should or Assert entry or an Assertions receiver; otherwise false.</summary>
    /// <param name="expression">The receiver expression under inspection.</param>
    /// <returns>True when the chain holds an assertion entry; otherwise false.</returns>
    private static bool ChainHasAssertionEntry(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax member => IsAssertionName(member.Name.Identifier.ValueText)
            || ChainHasAssertionEntry(member.Expression),
        InvocationExpressionSyntax invocation => ChainHasAssertionEntry(invocation.Expression),
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "Assert"
            || identifier.Identifier.ValueText.EndsWith("Assertions", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>Returns true when the name is an assertion name; otherwise false.</summary>
    /// <param name="name">The name to convert or match.</param>
    /// <returns>True when the name is an assertion name; otherwise false.</returns>
    private static bool IsAssertionName(string name) =>
        name.StartsWith("Assert", StringComparison.Ordinal)
        || name.StartsWith("Should", StringComparison.Ordinal);

    /// <summary>Returns true when the invocation sets up the world instead of running the proved act; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="target">The method the invocation calls, when the compilation resolves it.</param>
    /// <param name="name">The name the invocation writes.</param>
    /// <returns>True when the invocation sets up the world; otherwise false.</returns>
    private static bool IsWorldBuilderSetup(InvocationExpressionSyntax invocation, IMethodSymbol? target, string name)
    {
        if (name.Contains("Builder", StringComparison.Ordinal))
        {
            return true;
        }

        var containingType = target?.ContainingType?.Name;
        if (containingType is not null
            && (containingType.Contains("Builder", StringComparison.Ordinal)
                || containingType.StartsWith("GivenScope", StringComparison.Ordinal)))
        {
            return true;
        }

        var stripped = name.EndsWith("Async", StringComparison.Ordinal)
            ? name.Substring(0, name.Length - "Async".Length)
            : name;
        if (stripped is "BuildWorld" or "CreateWorld" or "SeedWorld" or "ArrangeWorld"
            || stripped.StartsWith("Seed", StringComparison.Ordinal))
        {
            return true;
        }

        var receiver = RootReceiverText(invocation.Expression);
        return receiver is not null
            && receiver.Contains("Builder", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns the written name of the performed call, with its simple receiver when it writes one.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="name">The name the invocation writes.</param>
    /// <returns>The performed name for the diagnostic message.</returns>
    private static string PerformedLabel(InvocationExpressionSyntax invocation, string name) =>
        invocation.Expression is MemberAccessExpressionSyntax
        {
            Expression: IdentifierNameSyntax receiver
        }
            ? receiver.Identifier.ValueText + "." + name
            : name;

    /// <summary>Returns the identifier that roots the receiver of an invocation expression, when it has one.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The root receiver identifier, or null when the receiver has none.</returns>
    private static string? RootReceiverText(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case MemberAccessExpressionSyntax member:
                    current = member.Expression;
                    break;
                case InvocationExpressionSyntax invocation:
                    current = invocation.Expression;
                    break;
                case ConditionalAccessExpressionSyntax conditional:
                    current = conditional.Expression;
                    break;
                case IdentifierNameSyntax identifier:
                    return identifier.Identifier.ValueText;
                default:
                    return null;
            }
        }
    }

    /// <summary>Returns the simple name an invocation expression writes, when it writes one.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The invoked simple name, or null when the expression writes none.</returns>
    private static SimpleNameSyntax? InvokedName(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax member => member.Name,
        MemberBindingExpressionSyntax binding => binding.Name,
        IdentifierNameSyntax identifier => identifier,
        GenericNameSyntax generic => generic,
        _ => null,
    };

    /// <summary>Returns the simple type name an object creation writes, when it writes one.</summary>
    /// <param name="creation">The object creation under inspection.</param>
    /// <returns>The created type name, or null when the creation writes none.</returns>
    private static string? CreatedTypeName(ObjectCreationExpressionSyntax creation) => creation.Type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Returns the phase a method name opens with, when the name states one; otherwise null.</summary>
    /// <param name="name">The method name under inspection.</param>
    /// <returns>The phase name, or null when the name opens with no phase.</returns>
    private static string? PhaseOfMethodName(string name)
    {
        foreach (var phase in new[] { "Given", "When", "Then" })
        {
            if (name == phase
                || (name.StartsWith(phase, StringComparison.Ordinal)
                    && name.Length > phase.Length
                    && (name[phase.Length] == '_' || char.IsUpper(name[phase.Length]))))
            {
                return phase;
            }
        }

        return null;
    }

    /// <summary>Returns true when the method is a test method; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="semanticModel">The semantic model of the method's tree.</param>
    /// <returns>True when the method is a test method; otherwise false.</returns>
    private static bool IsTestMethod(BaseMethodDeclarationSyntax method, SemanticModel semanticModel)
    {
        if (semanticModel.GetDeclaredSymbol(method) is not IMethodSymbol symbol)
        {
            return false;
        }

        foreach (var attribute in symbol.GetAttributes())
        {
            if (IsTestAttribute(attribute.AttributeClass))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the attribute is a test attribute; otherwise false.</summary>
    /// <param name="attribute">The attribute supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the attribute is a test attribute; otherwise false.</returns>
    private static bool IsTestAttribute(INamedTypeSymbol? attribute)
    {
        if (attribute is null)
        {
            return false;
        }

        var name = attribute.Name;
        const string suffix = "Attribute";
        if (name.EndsWith(suffix, StringComparison.Ordinal))
        {
            name = name.Substring(0, name.Length - suffix.Length);
        }

        return name is "Fact" or "Theory" or "Scenario" or "Test" or "TestCase" or "TestCaseSource" or "TestMethod" or "DataTestMethod";
    }

    /// <summary>Returns true when the node sits inside a phase region nested in the region under inspection; otherwise false.</summary>
    /// <param name="node">The node under inspection.</param>
    /// <param name="region">The region under inspection.</param>
    /// <param name="regions">Every phase region in the method.</param>
    /// <returns>True when a nested phase region holds the node; otherwise false.</returns>
    private static bool IsInsideNestedRegion(SyntaxNode node, SyntaxNode region, List<(SyntaxNode Region, string Phase)> regions)
    {
        for (var parent = node.Parent; parent is not null && parent != region; parent = parent.Parent)
        {
            foreach (var (candidate, _) in regions)
            {
                if (candidate == parent)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when another candidate call holds this candidate; otherwise false.</summary>
    /// <param name="candidate">The candidate under inspection.</param>
    /// <param name="candidates">Every candidate call in the region.</param>
    /// <returns>True when an outer candidate already reports the same call chain; otherwise false.</returns>
    private static bool IsInsideCandidate(
        (SyntaxNode Node, string Performed, Location Location) candidate,
        List<(SyntaxNode Node, string Performed, Location Location)> candidates)
    {
        foreach (var other in candidates)
        {
            if (other.Node != candidate.Node
                && other.Node.SpanStart <= candidate.Node.SpanStart
                && candidate.Node.Span.End <= other.Node.Span.End)
            {
                return true;
            }
        }

        return false;
    }
}

