using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2058: an endpoint receives the verified session and workspace through the shared binder, never by reading claims.</summary>
/// <follows>litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EndpointSessionReadAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2058);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.WebApi;

    /// <summary>
    ///     Registers the analysis actions for the endpoint session read analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeInvocation(c, scope), OperationKind.Invocation);
        context.RegisterOperationAction(c => AnalyzeProperty(c, scope), OperationKind.PropertyReference);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeInvocation(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (!invocation.TargetMethod.Name.StartsWith("TryGet", StringComparison.Ordinal)
            || !invocation.TargetMethod.ContainingType.Name.Equals("SessionRequest", StringComparison.Ordinal))
        {
            return;
        }

        if (InnermostType(context.ContainingSymbol) is not INamedTypeSymbol endpoint || !IsEndpoint(endpoint))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2058,
            MemberLocation(invocation),
            endpoint.Name,
            "SessionRequest." + invocation.TargetMethod.Name));
    }

    /// <summary>Analyzes the property.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeProperty(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var reference = (IPropertyReferenceOperation)context.Operation;
        if (!IsSessionRead(reference.Property))
        {
            return;
        }

        if (InnermostType(context.ContainingSymbol) is not INamedTypeSymbol endpoint || !IsEndpoint(endpoint))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2058,
            reference.Syntax is MemberAccessExpressionSyntax access ? access.Name.GetLocation() : reference.Syntax.GetLocation(),
            endpoint.Name,
            reference.Property.ContainingType.Name + "." + reference.Property.Name));
    }

    /// <summary>Returns true when the property reads the session principal or its claims; otherwise false.</summary>
    /// <param name="property">The property under inspection.</param>
    /// <returns>True for HttpContext.User and ClaimsPrincipal.Claims.</returns>
    private static bool IsSessionRead(IPropertySymbol property) =>
        (property.Name.Equals("User", StringComparison.Ordinal)
            && property.ContainingType.Name.Equals("HttpContext", StringComparison.Ordinal))
        || (property.Name.Equals("Claims", StringComparison.Ordinal)
            && property.ContainingType.Name.Equals("ClaimsPrincipal", StringComparison.Ordinal));

    /// <summary>Returns true when the type implements the endpoint contract; otherwise false.</summary>
    /// <param name="type">The type under inspection, or null when none contains the operation.</param>
    /// <returns>True when an interface is named IEndpoint.</returns>
    private static bool ImplementsEndpoint(INamedTypeSymbol? type)
    {
        if (type is null || type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IEndpoint")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a stray static endpoint class; otherwise false.</summary>
    /// <param name="type">The type under inspection, or null when the method declares none.</param>
    /// <returns>True when the type is static and its name ends in Endpoint.</returns>
    private static bool IsStaticEndpoint(INamedTypeSymbol? type) =>
        type is { TypeKind: TypeKind.Class, IsStatic: true }
        && type.Name.EndsWith("Endpoint", StringComparison.Ordinal);

    /// <summary>Returns true when the type implements the endpoint contract or is a stray static endpoint; otherwise false.</summary>
    /// <param name="type">The type under inspection, or null when the method declares none.</param>
    /// <returns>True for an IEndpoint implementation or a static Endpoint class.</returns>
    private static bool IsEndpoint(INamedTypeSymbol? type) =>
        ImplementsEndpoint(type) || IsStaticEndpoint(type);

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The type, or null when none applies.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol? symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location.</returns>
    private static Location MemberLocation(IInvocationOperation invocation)
    {
        if (invocation.Syntax is InvocationExpressionSyntax syntax)
        {
            if (syntax.Expression is MemberAccessExpressionSyntax access)
            {
                return access.Name.GetLocation();
            }

            if (syntax.Expression is MemberBindingExpressionSyntax binding)
            {
                return binding.Name.GetLocation();
            }

            return syntax.Expression.GetLocation();
        }

        return invocation.Syntax.GetLocation();
    }
}
