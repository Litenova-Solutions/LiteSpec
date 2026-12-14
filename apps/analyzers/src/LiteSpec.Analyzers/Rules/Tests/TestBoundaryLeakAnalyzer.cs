using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4004: a test constructs or resolves a handler or repository directly outside the test harness.</summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestBoundaryLeakAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4004);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the test boundary leak analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeCreation(c, scope), OperationKind.ObjectCreation);
        context.RegisterOperationAction(c => AnalyzeResolution(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes the object creation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeCreation(OperationAnalysisContext context, FileScope scope)
    {
        var tree = context.Operation.Syntax?.SyntaxTree;
        if (!scope.AppliesTo(tree) || IsExempt(context.ContainingSymbol, tree?.FilePath))
        {
            return;
        }

        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Type == null || !IsHandlerOrRepositoryName(creation.Type.Name))
        {
            return;
        }

        var location = creation.Syntax is ObjectCreationExpressionSyntax syntax && syntax.Type != null
            ? syntax.Type.GetLocation()
            : creation.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS4004, location, TestName(context.ContainingSymbol), creation.Type.Name));
    }

    /// <summary>Analyzes the resolution invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeResolution(OperationAnalysisContext context, FileScope scope)
    {
        var tree = context.Operation.Syntax?.SyntaxTree;
        if (!scope.AppliesTo(tree) || IsExempt(context.ContainingSymbol, tree?.FilePath))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (!IsResolutionMethod(invocation.TargetMethod.Name)
            || !TryGetResolvedType(invocation, out var typeName, out var location))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS4004, location, TestName(context.ContainingSymbol), typeName));
    }

    /// <summary>Returns true when the name is a dependency resolution method; otherwise false.</summary>
    /// <param name="name">The method name under inspection.</param>
    /// <returns>True when the name is GetService or GetRequiredService; otherwise false.</returns>
    private static bool IsResolutionMethod(string name) =>
        name.Equals("GetService", StringComparison.Ordinal)
        || name.Equals("GetRequiredService", StringComparison.Ordinal);

    /// <summary>Attempts to get the resolved type and returns true when it succeeds; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="typeName">The name of the type the invocation resolves.</param>
    /// <param name="location">The location that names the resolved type.</param>
    /// <returns>True when the attempt succeeds; otherwise false.</returns>
    private static bool TryGetResolvedType(IInvocationOperation invocation, out string typeName, out Location location)
    {
        typeName = string.Empty;
        location = invocation.Syntax.GetLocation();
        var method = invocation.TargetMethod;
        if (method.TypeArguments.Length == 1 && IsHandlerOrRepositoryName(method.TypeArguments[0].Name))
        {
            typeName = method.TypeArguments[0].Name;
            location = GenericTypeArgumentLocation(invocation) ?? location;
            return true;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Value is ITypeOfOperation typeOf && typeOf.TypeOperand is { } resolved
                && IsHandlerOrRepositoryName(resolved.Name))
            {
                typeName = resolved.Name;
                location = TypeOfLocation(argument) ?? location;
                return true;
            }
        }

        if (invocation.Type is { } returnType && IsHandlerOrRepositoryName(returnType.Name))
        {
            typeName = returnType.Name;
            location = MemberLocation(invocation);
            return true;
        }

        return false;
    }

    /// <summary>Returns true when the name ends in Handler or Repository; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True when the name is a handler or repository name; otherwise false.</returns>
    private static bool IsHandlerOrRepositoryName(string name) =>
        name.EndsWith("Handler", StringComparison.Ordinal)
        || name.EndsWith("Repository", StringComparison.Ordinal);

    /// <summary>Returns true when the symbol sits in Support or in a harness type; otherwise false.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <param name="path">The file path of the element under inspection, or null when it has none.</param>
    /// <returns>True when the harness exemption holds; otherwise false.</returns>
    private static bool IsExempt(ISymbol? symbol, string? path)
    {
        if (path != null)
        {
            foreach (var segment in path.Replace('\\', '/').Split('/'))
            {
                if (segment.Equals("Support", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        var type = symbol == null ? null : InnermostType(symbol);
        if (type == null)
        {
            return false;
        }

        if (IsHarnessTypeName(type.Name))
        {
            return true;
        }

        var namespaceName = type.ContainingNamespace?.ToDisplayString();
        if (namespaceName == null)
        {
            return false;
        }

        foreach (var segment in namespaceName.Split('.'))
        {
            if (segment.Equals("Support", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the name belongs to a harness type; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True when the name ends in a harness suffix; otherwise false.</returns>
    private static bool IsHarnessTypeName(string name) =>
        name.EndsWith("Fixture", StringComparison.Ordinal)
        || name.EndsWith("Harness", StringComparison.Ordinal)
        || name.EndsWith("WorldBuilder", StringComparison.Ordinal)
        || name.EndsWith("Factory", StringComparison.Ordinal)
        || name.EndsWith("PlumbingTests", StringComparison.Ordinal)
        || name.EndsWith("ParityTests", StringComparison.Ordinal)
        || name.EndsWith("ConcurrencyTests", StringComparison.Ordinal)
        || name.EndsWith("AuditAppendOnlyTriggerTests", StringComparison.Ordinal);

    /// <summary>Returns the name of the method or type that contains the operation.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The containing name, or an empty string when none applies.</returns>
    private static string TestName(ISymbol? symbol)
    {
        string? typeName = null;
        for (var current = symbol; current != null; current = current.ContainingSymbol)
        {
            if (current is IMethodSymbol method)
            {
                return method.Name;
            }

            if (current is INamedTypeSymbol type && typeName == null)
            {
                typeName = type.Name;
            }
        }

        return typeName ?? string.Empty;
    }

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The type, or null when none applies.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the location of the generic type argument, or null when the call names none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The location, or null when none applies.</returns>
    private static Location? GenericTypeArgumentLocation(IInvocationOperation invocation)
    {
        if (invocation.Syntax is not InvocationExpressionSyntax call)
        {
            return null;
        }

        GenericNameSyntax? generic = null;
        if (call.Expression is GenericNameSyntax direct)
        {
            generic = direct;
        }
        else if (call.Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax member })
        {
            generic = member;
        }
        else if (call.Expression is MemberBindingExpressionSyntax { Name: GenericNameSyntax binding })
        {
            generic = binding;
        }

        return generic != null && generic.TypeArgumentList.Arguments.Count == 1
            ? generic.TypeArgumentList.Arguments[0].GetLocation()
            : null;
    }

    /// <summary>Returns the location of the type a typeof argument names, or null when the argument names none.</summary>
    /// <param name="argument">The argument under inspection.</param>
    /// <returns>The location, or null when none applies.</returns>
    private static Location? TypeOfLocation(IArgumentOperation argument) =>
        argument.Syntax is ArgumentSyntax { Expression: TypeOfExpressionSyntax typeOf }
            ? typeOf.Type.GetLocation()
            : null;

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
