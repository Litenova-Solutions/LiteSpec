using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1024: every exception in Domain/{Plural}/Exceptions/ inherits DomainException and ends in DomainException.</summary>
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
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        var compilation = context.Compilation;
        context.RegisterSymbolAction(c => Analyze(c, scope, map, compilation), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the named type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose source files place each type.</param>
    private static void Analyze(
        SymbolAnalysisContext context, FileScope scope, CodeMap map, Compilation compilation)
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

        var file = CodeMap.SourceFileOf(type, compilation);
        if (map.AggregateOf(file) is not string aggregate)
        {
            return;
        }

        if (file is null
            || file.Replace('\\', '/').IndexOf(aggregate + "/Exceptions/", StringComparison.Ordinal) < 0)
        {
            return;
        }

        if (!type.Name.EndsWith(ExceptionSuffix, StringComparison.Ordinal) || !HasDomainExceptionAncestor(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1024, type.Locations[0], type.Name));
        }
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
