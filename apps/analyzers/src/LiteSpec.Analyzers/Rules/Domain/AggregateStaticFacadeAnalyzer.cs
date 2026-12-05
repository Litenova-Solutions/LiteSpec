using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1021: an aggregate root declares no public static pass-through that returns or throws a Domain exception or delegates to a Domain service.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateStaticFacadeAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1021);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the aggregate static facade analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;
        var scope = FileScope.For(compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeSignature(c, scope), SymbolKind.Method);
        context.RegisterOperationAction(c => AnalyzeBody(c, scope, compilation), OperationKind.MethodBody);
    }

    /// <summary>Analyzes the method signature for a returned Domain exception.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeSignature(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not IMethodSymbol method || !IsFacadeCandidate(method, scope))
        {
            return;
        }

        var root = method.ContainingType;
        var returns = Unwrap(method.ReturnType);
        if (IsFactoryOf(returns, root))
        {
            return;
        }

        if (returns is INamedTypeSymbol returnedException
            && HasDomainExceptionAncestor(returnedException)
            && NameLocationOf(method) is Location location)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1021, location, root.Name, method.Name, "returns the Domain exception '" + returnedException.Name + "'"));
        }
    }

    /// <summary>Analyzes the method body, block or expression, for a thrown Domain exception or a used Domain service; the method body operation is the root, so each method is read once.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    private static void AnalyzeBody(OperationAnalysisContext context, FileScope scope, Compilation compilation)
    {
        if (context.ContainingSymbol is not IMethodSymbol method || !IsFacadeCandidate(method, scope))
        {
            return;
        }

        var root = method.ContainingType;
        if (IsFactoryOf(Unwrap(method.ReturnType), root))
        {
            return;
        }

        if (NameLocationOf(method) is not Location location)
        {
            return;
        }

        if (method.ReturnsVoid && ThrownDomainException(context.Operation) is INamedTypeSymbol thrown)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1021, location, root.Name, method.Name, "returns no value and throws the Domain exception '" + thrown.Name + "'"));
            return;
        }

        if (UsedDomainService(context.Operation, compilation) is INamedTypeSymbol service)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1021, location, root.Name, method.Name, "creates or calls the Domain service '" + service.Name + "'"));
        }
    }

    /// <summary>Returns true when the method is a public static root member the rule reads; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <returns>True when the method is an ordinary public static method of an aggregate root in scope.</returns>
    private static bool IsFacadeCandidate(IMethodSymbol method, FileScope scope)
    {
        if (method.MethodKind != MethodKind.Ordinary
            || method.IsImplicitlyDeclared
            || !method.IsStatic
            || method.DeclaredAccessibility != Accessibility.Public)
        {
            return false;
        }

        if (method.ContainingType is not INamedTypeSymbol root || !Aggregates.IsRoot(root))
        {
            return false;
        }

        return scope.AppliesTo(method);
    }

    /// <summary>Returns true when the returned type is the aggregate root itself, which factories may return; otherwise false.</summary>
    /// <param name="returns">The unwrapped return type under inspection.</param>
    /// <param name="root">The aggregate root under inspection.</param>
    /// <returns>True when the method is a factory returning the root.</returns>
    private static bool IsFactoryOf(ITypeSymbol returns, INamedTypeSymbol root) =>
        returns is INamedTypeSymbol returned
        && SymbolEqualityComparer.Default.Equals(returned.OriginalDefinition, root.OriginalDefinition);

    /// <summary>Returns the thrown Domain exception, or null when the body throws none.</summary>
    /// <param name="body">The method body operation under inspection.</param>
    /// <returns>The thrown Domain exception, or null.</returns>
    private static INamedTypeSymbol? ThrownDomainException(IOperation body)
    {
        foreach (var operation in body.DescendantsAndSelf())
        {
            if (operation is IThrowOperation { Exception: not null } thrown
                && (thrown.Exception is IConversionOperation { IsImplicit: true } conversion ? conversion.Operand : thrown.Exception).Type is INamedTypeSymbol thrownType
                && HasDomainExceptionAncestor(thrownType))
            {
                return thrownType;
            }
        }

        return null;
    }

    /// <summary>Returns the Domain service the body creates or calls, or null when it uses none.</summary>
    /// <param name="body">The method body operation under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The used Domain service, or null.</returns>
    private static INamedTypeSymbol? UsedDomainService(IOperation body, Compilation compilation)
    {
        foreach (var operation in body.DescendantsAndSelf())
        {
            INamedTypeSymbol? used = operation switch
            {
                IObjectCreationOperation creation => creation.Type as INamedTypeSymbol,
                IInvocationOperation invocation => invocation.TargetMethod.ContainingType,
                _ => null,
            };

            if (used is not null && DeclaredInServices(used, compilation))
            {
                return used;
            }
        }

        return null;
    }

    /// <summary>Returns true when the type derives from a Domain exception; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a Domain exception.</returns>
    private static bool HasDomainExceptionAncestor(ITypeSymbol type)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            if (current.Name == "DomainException")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is declared under a module Domain Services folder; otherwise false.</summary>
    /// <param name="used">The type under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when a declaring file sits in Domain/Services/.</returns>
    private static bool DeclaredInServices(ISymbol used, Compilation compilation)
    {
        if (CodeMap.SourceFileOf(used, compilation) is not string file)
        {
            return false;
        }

        return file.Replace('\\', '/').IndexOf("/Domain/Services/", StringComparison.Ordinal) >= 0;
    }

    /// <summary>Returns the type with a nullable wrapper removed.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The type without its nullable wrapper.</returns>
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

    /// <summary>Returns the name location of a method declaration, or null when it has none.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The name location, or null when the declaration names none.</returns>
    private static Location? NameLocationOf(IMethodSymbol method)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MethodDeclarationSyntax declaration)
            {
                return declaration.Identifier.GetLocation();
            }
        }

        return null;
    }
}
