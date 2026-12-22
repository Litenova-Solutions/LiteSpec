using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1024: every exception in Domain inherits DomainException and ends in DomainException. LS1024 owns the suffix everywhere in Domain.</summary>
/// <follows>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainExceptionSuffixAnalyzer : LayerAnalyzer
{
    /// <summary>The suffix every aggregate exception carries.</summary>
    private const string ExceptionSuffix = "DomainException";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1024);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the domain exception suffix analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var exceptionType = context.Compilation.GetTypeByMetadataName("System.Exception");
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope, exceptionType), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the named type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="exceptionType">The System.Exception type, or null when the compilation does not provide it.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, INamedTypeSymbol? exceptionType)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null || type.IsImplicitlyDeclared || type.TypeKind != TypeKind.Class)
        {
            return;
        }

        if (type.Name.Equals(ExceptionSuffix, StringComparison.Ordinal))
        {
            return;
        }

        if (!scope.AppliesTo(type))
        {
            return;
        }

        if (!IsExceptionType(type, exceptionType))
        {
            return;
        }

        if (!type.Name.EndsWith(ExceptionSuffix, StringComparison.Ordinal) || !HasDomainExceptionAncestor(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1024, type.Locations[0], type.Name));
        }
    }

    /// <summary>Returns true when the type derives from System.Exception; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="exceptionType">The System.Exception type, or null when the compilation does not provide it.</param>
    /// <returns>True when the DomainException suffix rule judges the type; otherwise false.</returns>
    private static bool IsExceptionType(INamedTypeSymbol type, INamedTypeSymbol? exceptionType)
    {
        if (exceptionType is not null)
        {
            return DerivesFromSystemException(type, exceptionType);
        }

        return HasDomainExceptionAncestor(type) || type.Name.EndsWith("Exception", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the type derives from System.Exception through its base chain; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="exceptionType">The System.Exception type.</param>
    /// <returns>True when System.Exception sits in the base chain.</returns>
    private static bool DerivesFromSystemException(INamedTypeSymbol type, INamedTypeSymbol exceptionType)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, exceptionType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type derives from a Domain exception; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type derives from a Domain exception.</returns>
    private static bool HasDomainExceptionAncestor(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name == "DomainException")
            {
                return true;
            }
        }

        return false;
    }
}
