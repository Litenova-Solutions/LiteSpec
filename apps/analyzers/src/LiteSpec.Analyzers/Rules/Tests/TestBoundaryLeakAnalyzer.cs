using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4004: a test constructs, resolves, or substitutes a handler, repository, mediator, outbox, DbContext, document session, or own-module port directly outside the test harness.</summary>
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
        if (creation.Type == null)
        {
            return;
        }

        if (creation.Type is INamedTypeSymbol namedCreation
            && namedCreation.Name == "Mock"
            && namedCreation.TypeArguments.Length > 0)
        {
            foreach (var typeArgument in namedCreation.TypeArguments)
            {
                if (IsBoundaryType(typeArgument))
                {
                    var mockLocation = creation.Syntax is ObjectCreationExpressionSyntax mockSyntax
                        && mockSyntax.Type is GenericNameSyntax generic
                        && generic.TypeArgumentList.Arguments.Count > 0
                            ? generic.TypeArgumentList.Arguments[0].GetLocation()
                            : creation.Syntax.GetLocation();
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS4004, mockLocation, TestName(context.ContainingSymbol), typeArgument.Name));
                }
            }

            return;
        }

        if (!IsBoundaryType(creation.Type))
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
        if (IsSubstituteCall(invocation) || IsMockOfCall(invocation))
        {
            ReportSubstituteTypeArguments(context, invocation);
            return;
        }

        if (!IsResolutionMethod(invocation.TargetMethod.Name)
            || !TryGetResolvedType(invocation, out var typeName, out var location))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS4004, location, TestName(context.ContainingSymbol), typeName));
    }

    /// <summary>Returns true when the invocation calls Substitute.For or Substitute.ForPartsOf; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the invocation substitutes a type through NSubstitute; otherwise false.</returns>
    private static bool IsSubstituteCall(IInvocationOperation invocation)
    {
        var target = invocation.TargetMethod;
        if (target.ContainingType?.Name == "Substitute"
            && target.Name is "For" or "ForPartsOf")
        {
            return true;
        }

        return IsSubstituteSyntax(invocation);
    }

    /// <summary>Returns true when the invocation syntax calls For or ForPartsOf on a receiver named Substitute; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the syntax names a Substitute creation call; otherwise false.</returns>
    private static bool IsSubstituteSyntax(IInvocationOperation invocation)
    {
        if (invocation.Syntax is not InvocationExpressionSyntax call
            || call.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        if (access.Name.Identifier.ValueText is not ("For" or "ForPartsOf"))
        {
            return false;
        }

        return access.Expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "Substitute",
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == "Substitute",
            _ => false,
        };
    }

    /// <summary>Reports LS4004 for every substituted type argument or typeof operand that names a handler, repository, DbContext, or document session.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="invocation">The Substitute invocation under inspection.</param>
    private static void ReportSubstituteTypeArguments(OperationAnalysisContext context, IInvocationOperation invocation)
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);

        void Report(string typeName, Location location)
        {
            var key = $"{location.SourceTree?.FilePath}:{location.SourceSpan.Start}:{location.SourceSpan.Length}";
            if (reported.Add(key))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS4004, location, TestName(context.ContainingSymbol), typeName));
            }
        }

        var method = invocation.TargetMethod;
        for (var index = 0; index < method.TypeArguments.Length; index++)
        {
            var typeArgument = method.TypeArguments[index];
            if (IsBoundaryType(typeArgument))
            {
                Report(typeArgument.Name, GenericTypeArgumentLocation(invocation, index) ?? invocation.Syntax.GetLocation());
            }
        }

        var pending = new Stack<IOperation>();
        pending.Push(invocation);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is ITypeOfOperation typeOf
                && typeOf.TypeOperand is { } resolved
                && IsBoundaryType(resolved))
            {
                var location = typeOf.Syntax is TypeOfExpressionSyntax typeOfSyntax
                    ? typeOfSyntax.Type.GetLocation()
                    : typeOf.Syntax.GetLocation();
                Report(resolved.Name, location);
            }

            foreach (var child in current.ChildOperations)
            {
                pending.Push(child);
            }
        }

        if (reported.Count > 0
            || invocation.Syntax is not InvocationExpressionSyntax call
            || call.Expression is not MemberAccessExpressionSyntax { Name: GenericNameSyntax generic })
        {
            return;
        }

        for (var index = 0; index < generic.TypeArgumentList.Arguments.Count; index++)
        {
            var argument = generic.TypeArgumentList.Arguments[index];
            if (SimpleTypeName(argument) is { } name && IsBoundaryTypeName(name))
            {
                Report(name, argument.GetLocation());
            }
        }
    }

    /// <summary>Returns the simple name a type syntax writes, or null when it writes none.</summary>
    /// <param name="type">The type syntax under inspection.</param>
    /// <returns>The simple type name, or null.</returns>
    private static string? SimpleTypeName(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleTypeName(qualified.Right),
        NullableTypeSyntax nullable => SimpleTypeName(nullable.ElementType),
        _ => null,
    };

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
        if (method.TypeArguments.Length == 1 && IsBoundaryType(method.TypeArguments[0]))
        {
            typeName = method.TypeArguments[0].Name;
            location = GenericTypeArgumentLocation(invocation) ?? location;
            return true;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Value is ITypeOfOperation typeOf && typeOf.TypeOperand is { } resolved
                && IsBoundaryType(resolved))
            {
                typeName = resolved.Name;
                location = TypeOfLocation(argument) ?? location;
                return true;
            }
        }

        if (invocation.Type is { } returnType && IsBoundaryType(returnType))
        {
            typeName = returnType.Name;
            location = MemberLocation(invocation);
            return true;
        }

        return false;
    }

    /// <summary>Returns true when the invocation calls Mock.Of; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the invocation mocks a type through Mock.Of; otherwise false.</returns>
    private static bool IsMockOfCall(IInvocationOperation invocation) =>
        invocation.TargetMethod.ContainingType?.Name == "Mock"
        && invocation.TargetMethod.Name == "Of";

    /// <summary>Returns true when the type is a handler, repository, mediator, outbox, persistence context, or own-module port this rule bans; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a boundary type; otherwise false.</returns>
    private static bool IsBoundaryType(ITypeSymbol type) =>
        IsBoundaryTypeName(type.Name) || IsOwnModulePort(type);

    /// <summary>Returns true when the name ends in Handler, Repository, DbContext, or DocumentSession, names a mediator or an outbox contract; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True when the name is a boundary type name; otherwise false.</returns>
    private static bool IsBoundaryTypeName(string name) =>
        name.EndsWith("Handler", StringComparison.Ordinal)
        || name.EndsWith("Repository", StringComparison.Ordinal)
        || name.EndsWith("DbContext", StringComparison.Ordinal)
        || name.EndsWith("DocumentSession", StringComparison.Ordinal)
        || name is "IMediator" or "ICommandMediator" or "IQueryMediator"
        || name.StartsWith("IOutbox", StringComparison.Ordinal);

    /// <summary>
    ///     Returns true when the type is an interface declared under a Ports folder or namespace
    ///     outside an Adapters home: an own-module port a scenario drives through the public
    ///     boundary instead of substituting. A port under Adapters serves an external system,
    ///     so substituting it stays allowed.
    /// </summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is an own-module port interface; otherwise false.</returns>
    private static bool IsOwnModulePort(ITypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Interface)
        {
            return false;
        }

        var namespaceSegments = new List<string>();
        for (var current = type.ContainingNamespace; current is { IsGlobalNamespace: false }; current = current.ContainingNamespace)
        {
            namespaceSegments.Add(current.Name);
        }

        if (namespaceSegments.Contains("Ports", StringComparer.Ordinal)
            && !namespaceSegments.Contains("Adapters", StringComparer.Ordinal))
        {
            return true;
        }

        foreach (var syntaxReference in type.DeclaringSyntaxReferences)
        {
            var segments = (syntaxReference.SyntaxTree.FilePath ?? string.Empty).Replace('\\', '/').Split('/');
            var hasPorts = false;
            var hasAdapters = false;
            foreach (var segment in segments)
            {
                hasPorts |= segment.Equals("Ports", StringComparison.Ordinal);
                hasAdapters |= segment.Equals("Adapters", StringComparison.Ordinal);
            }

            if (hasPorts && !hasAdapters)
            {
                return true;
            }
        }

        return false;
    }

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

    /// <summary>Returns the location of the generic type argument at the index, or null when the call names none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="index">The type argument index to locate.</param>
    /// <returns>The location, or null when none applies.</returns>
    private static Location? GenericTypeArgumentLocation(IInvocationOperation invocation, int index = 0)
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

        return generic != null && generic.TypeArgumentList.Arguments.Count > index
            ? generic.TypeArgumentList.Arguments[index].GetLocation()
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
