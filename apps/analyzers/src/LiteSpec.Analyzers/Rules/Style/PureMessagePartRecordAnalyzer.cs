using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Style;

/// <summary>LS3009: a type in an Application Inputs or Outputs folder stays a pure data type, with no non-trivial method and no injected service.</summary>
/// <follows>litespec/packs/dotnet/naming#keep-implementation-style-consistent</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PureMessagePartRecordAnalyzer : LayerAnalyzer
{
    /// <summary>Constructor parameter type name endings that mark an injected service.</summary>
    private static readonly ImmutableArray<string> ServiceTypeEndings = ImmutableArray.Create("Repository", "Mediator", "Session", "Context", "Port", "Service");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS3009);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the pure message part record analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one type declared in an Inputs or Outputs folder.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared || !IsMessagePart(type) || IsGenerated(type))
        {
            return;
        }

        foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
        {
            if (method.MethodKind == MethodKind.Ordinary
                && !method.IsImplicitlyDeclared
                && !IsCrossModuleDispatchFactory(method, type)
                && IsNonTrivial(method))
            {
                var location = NameLocationOf(method) ?? type.Locations[0];
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS3009, location, type.Name,
                    "declares non-trivial method '" + method.Name + "'; Inputs and Outputs stay pure data types"));
            }
        }

        foreach (var constructor in type.InstanceConstructors)
        {
            if (constructor.IsImplicitlyDeclared)
            {
                continue;
            }

            foreach (var parameter in constructor.Parameters)
            {
                var taken = Unwrap(parameter.Type) as INamedTypeSymbol;
                if (taken is not null && IsServiceType(taken) && ParameterTypeLocation(parameter) is Location location)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS3009, location, type.Name,
                        "injects service '" + taken.Name + "'; Inputs and Outputs stay pure data types"));
                }
            }
        }
    }

    /// <summary>Returns true when the type is a pure data class or record: a top-level class that KindReader recognizes as an input or output part; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a top-level class or record that KindReader classifies as an input or output part.</returns>
    private static bool IsMessagePart(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var kind = KindReader.KindOf(type, KindContext.Empty, containingProject: null, containingLayer: "Application");
        return kind == CodeKind.InputPart || kind == CodeKind.OutputPart;
    }

    /// <summary>Returns true when the type is generated: its file ends in .generated.cs or it carries a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when any declaring file is a generated file or any declaring syntax carries GeneratedCode.</returns>
    private static bool IsGenerated(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty;
            if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (reference.GetSyntax() is TypeDeclarationSyntax declaration
                && declaration.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => LastIdentifier(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the method is a cross-module command dispatch factory returning the command and its mediation settings; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="owner">The declaring command type.</param>
    /// <returns>True when the static method returns a tuple of the command and CommandMediationSettings without loops.</returns>
    private static bool IsCrossModuleDispatchFactory(IMethodSymbol method, INamedTypeSymbol owner) =>
        method.IsStatic
        && !method.IsAsync
        && method.ReturnType is INamedTypeSymbol { IsTupleType: true } tuple
        && tuple.TupleElements.Length == 2
        && SymbolEqualityComparer.Default.Equals(tuple.TupleElements[0].Type, owner)
        && tuple.TupleElements[1].Type.Name.Equals("CommandMediationSettings", StringComparison.Ordinal)
        && !HasLoop(method);

    /// <summary>Returns true when any declaration of the method contains a loop; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when a loop sits inside the method.</returns>
    private static bool HasLoop(IMethodSymbol method) =>
        method.DeclaringSyntaxReferences.Any(reference =>
            reference.GetSyntax() is MethodDeclarationSyntax declaration
            && declaration.DescendantNodes().Any(node => node is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax));

    /// <summary>Returns true when the method is non-trivial: async, more than one statement, a loop, or a throw; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method carries behavior a pure data type must not hold.</returns>
    private static bool IsNonTrivial(IMethodSymbol method)
    {
        if (method.IsAsync)
        {
            return true;
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not MethodDeclarationSyntax declaration)
            {
                continue;
            }

            var statements = declaration.Body?.Statements.SelectMany(statement => statement.DescendantNodesAndSelf()).OfType<StatementSyntax>().Count() ?? 0;
            if (statements > 1)
            {
                return true;
            }

            if (declaration.DescendantNodes().Any(node => node is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax or ThrowStatementSyntax or ThrowExpressionSyntax))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type name marks a service a message part must not inject; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is an interface ending in a service ending, or a read context or document session.</returns>
    private static bool IsServiceType(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Interface
        && (type.Name is "IReadDbContext" or "IDocumentSession"
            || ServiceTypeEndings.Any(ending => type.Name.EndsWith(ending, StringComparison.Ordinal)));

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

    /// <summary>Returns the location of a constructor parameter's declared type, or null when it has none.</summary>
    /// <param name="parameter">The parameter under inspection.</param>
    /// <returns>The parameter type location, or null.</returns>
    private static Location? ParameterTypeLocation(IParameterSymbol parameter)
    {
        foreach (var reference in parameter.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is ParameterSyntax declaration && declaration.Type is not null)
            {
                return declaration.Type.GetLocation();
            }
        }

        return null;
    }

    /// <summary>Returns the last identifier of a written name.</summary>
    /// <param name="name">The written name under inspection.</param>
    /// <returns>The last identifier text.</returns>
    private static string LastIdentifier(NameSyntax name) => name switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
        SimpleNameSyntax simple => simple.Identifier.Text,
        _ => name.ToString(),
    };
}
