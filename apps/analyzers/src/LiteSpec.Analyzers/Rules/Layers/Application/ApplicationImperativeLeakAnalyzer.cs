using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2076: Application code resolves no service by hand, parses no hard-coded identity, reads no random generator or system time zone, writes no permission literal outside a permissions class, and throws no InvalidOperationException from a handler or mapping.</summary>
/// <follows>litespec/core/backend-application#build-collaborators-through-the-container</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ApplicationImperativeLeakAnalyzer : LayerAnalyzer
{
    /// <summary>Folder segments whose Application files the rule never reads.</summary>
    private static readonly ImmutableArray<string> ExcludedSegments = ImmutableArray.Create("Startup", "Infrastructure");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2076);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the application imperative leak analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSemanticModelAction(c => Analyze(c, scope));
    }

    /// <summary>Analyzes every type declaration of one Application tree.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SemanticModelAnalysisContext context, FileScope scope)
    {
        var tree = context.SemanticModel.SyntaxTree;
        var path = tree.FilePath?.Replace('\\', '/') ?? string.Empty;
        if (!scope.AppliesTo(tree)
            || path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.Split('/').Any(segment => ExcludedSegments.Contains(segment)))
        {
            return;
        }

        var root = tree.GetRoot(context.CancellationToken);
        var model = context.SemanticModel;
        foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            AnalyzeInvocations(context, model, type);
            AnalyzeRandomGenerators(context, model, type);
            AnalyzePermissionLiterals(context, type);
            AnalyzeInvalidOperationThrows(context, type);
        }
    }

    /// <summary>Reports service-provider resolutions, literal Guid parses, and system time zone reads in one type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="model">The semantic model of the tree.</param>
    /// <param name="type">The type declaration under inspection.</param>
    private static void AnalyzeInvocations(SemanticModelAnalysisContext context, SemanticModel model, TypeDeclarationSyntax type)
    {
        foreach (var invocation in type.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var method = model.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            if (method is null)
            {
                continue;
            }

            if (IsServiceResolution(method, invocation))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2076, InvocationNameLocation(invocation), type.Identifier.Text,
                    "resolves '" + method.Name + "' through a service provider; inject the collaborator through the constructor"));
            }
            else if (IsLiteralGuidParse(method, invocation))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2076, LiteralArgumentLocation(invocation), type.Identifier.Text,
                    "parses the hard-coded identity literal '" + LiteralArgumentText(invocation) + "'; read identities from the message or records"));
            }
            else if (method.Name.Equals("FindSystemTimeZoneById", StringComparison.Ordinal)
                && method.ContainingType?.Name.Equals("TimeZoneInfo", StringComparison.Ordinal) == true)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2076, InvocationNameLocation(invocation), type.Identifier.Text,
                    "reads a system time zone by id; inject the configured time zone instead"));
            }
        }
    }

    /// <summary>Reports every RandomNumberGenerator reference in one type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="model">The semantic model of the tree.</param>
    /// <param name="type">The type declaration under inspection.</param>
    private static void AnalyzeRandomGenerators(SemanticModelAnalysisContext context, SemanticModel model, TypeDeclarationSyntax type)
    {
        foreach (var identifier in type.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!identifier.Identifier.Text.Equals("RandomNumberGenerator", StringComparison.Ordinal))
            {
                continue;
            }

            if (model.GetSymbolInfo(identifier).Symbol is not INamedTypeSymbol && IsMemberName(identifier))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2076, identifier.GetLocation(), type.Identifier.Text,
                "uses RandomNumberGenerator directly; inject the randomness source instead"));
        }
    }

    /// <summary>Reports permission literals written outside a permissions class in one type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type declaration under inspection.</param>
    private static void AnalyzePermissionLiterals(SemanticModelAnalysisContext context, TypeDeclarationSyntax type)
    {
        if (type.Identifier.Text.EndsWith("Permissions", StringComparison.Ordinal))
        {
            return;
        }

        foreach (var literal in type.DescendantNodes().OfType<LiteralExpressionSyntax>())
        {
            if (literal.Token.Value is string value && value.StartsWith("permission/", StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2076, literal.GetLocation(), type.Identifier.Text,
                    "writes the permission literal '" + value + "'; declare the permission beside the message"));
            }
        }
    }

    /// <summary>Reports InvalidOperationException throws inside handlers and mappings of one type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type declaration under inspection.</param>
    private static void AnalyzeInvalidOperationThrows(SemanticModelAnalysisContext context, TypeDeclarationSyntax type)
    {
        if (!IsHandlerOrMappings(type.Identifier.Text))
        {
            return;
        }

        foreach (var creation in type.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            if (!LastIdentifier(creation.Type).Equals("InvalidOperationException", StringComparison.Ordinal))
            {
                continue;
            }

            var thrown = creation.Ancestors().Any(ancestor => ancestor is ThrowStatementSyntax or ThrowExpressionSyntax);
            if (thrown)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2076, creation.Type.GetLocation(), type.Identifier.Text,
                    "throws InvalidOperationException; refuse the business violation with its Domain exception"));
            }
        }
    }

    /// <summary>Returns true when the invocation resolves a service through a service provider; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <param name="invocation">The invocation syntax.</param>
    /// <returns>True for a GetService or GetRequiredService call on a service provider.</returns>
    private static bool IsServiceResolution(IMethodSymbol method, InvocationExpressionSyntax invocation)
    {
        if (method.Name is not ("GetService" or "GetRequiredService"))
        {
            return false;
        }

        var containing = method.ContainingType?.Name ?? string.Empty;
        if (containing is "IServiceProvider" or "ServiceProvider")
        {
            return true;
        }

        return invocation.Expression is MemberAccessExpressionSyntax access
            && access.Expression.ToString().IndexOf("serviceprovider", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>Returns true when the invocation parses a Guid from a string literal; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <param name="invocation">The invocation syntax.</param>
    /// <returns>True for Guid.Parse with one literal argument.</returns>
    private static bool IsLiteralGuidParse(IMethodSymbol method, InvocationExpressionSyntax invocation) =>
        method.Name.Equals("Parse", StringComparison.Ordinal)
        && method.ContainingType?.Name.Equals("Guid", StringComparison.Ordinal) == true
        && method.ContainingType.ContainingNamespace?.ToDisplayString() == "System"
        && invocation.ArgumentList.Arguments.Count == 1
        && invocation.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax;

    /// <summary>Returns true when the type name ends in a handler or Mappings role; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True for CommandHandler, QueryHandler, EventHandler, and Mappings names.</returns>
    private static bool IsHandlerOrMappings(string name) =>
        name.EndsWith("CommandHandler", StringComparison.Ordinal)
        || name.EndsWith("QueryHandler", StringComparison.Ordinal)
        || name.EndsWith("EventHandler", StringComparison.Ordinal)
        || name.EndsWith("Mappings", StringComparison.Ordinal);

    /// <summary>Returns true when the identifier is the name of a member access, where it names a member rather than a type; otherwise false.</summary>
    /// <param name="identifier">The identifier under inspection.</param>
    /// <returns>True when the parent member access names its member by this identifier.</returns>
    private static bool IsMemberName(IdentifierNameSyntax identifier) =>
        identifier.Parent is MemberAccessExpressionSyntax access && access.Name == identifier;

    /// <summary>Returns the location of the called member name of an invocation.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The called member name location, or the invocation location.</returns>
    private static Location InvocationNameLocation(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.GetLocation(),
        MemberBindingExpressionSyntax binding => binding.Name.GetLocation(),
        _ => invocation.Expression.GetLocation(),
    };

    /// <summary>Returns the location of the first argument literal of an invocation, or the invocation when it has none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The first argument location, or the invocation location.</returns>
    private static Location LiteralArgumentLocation(InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.Count > 0
            ? invocation.ArgumentList.Arguments[0].Expression.GetLocation()
            : invocation.GetLocation();

    /// <summary>Returns the text of the first argument of an invocation.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The first argument text, or an empty string.</returns>
    private static string LiteralArgumentText(InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.Count > 0 ? invocation.ArgumentList.Arguments[0].Expression.ToString() : string.Empty;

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
}
