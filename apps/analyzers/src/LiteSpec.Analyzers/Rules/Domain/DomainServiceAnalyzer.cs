using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1023: forbids the Domain/Services/ folder and the *DomainService type suffix across all non-test production layers.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainServiceAnalyzer : LayerAnalyzer
{
    /// <summary>The banned Domain services folder path segment.</summary>
    private const string ServicesFolder = "/Domain/Services/";

    /// <summary>The banned DomainService type name suffix.</summary>
    private const string ServiceSuffix = "DomainService";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1023);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True for every non-test, non-none layer.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>Registers the named-type analysis action.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var compilation = context.Compilation;
        context.RegisterSymbolAction(c => Analyze(c, scope, compilation), SymbolKind.NamedType);
    }

    /// <summary>Reports LS1023 for any type declared under Domain/Services/ or ending in DomainService.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    /// <param name="compilation">The compilation whose source files place each type.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, Compilation compilation)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null || type.IsImplicitlyDeclared || !scope.AppliesTo(type))
        {
            return;
        }

        var file = CodeMap.SourceFileOf(type, compilation);
        if (string.IsNullOrEmpty(file))
        {
            return;
        }

        var unified = file!.Replace('\\', '/');
        var inServicesFolder = unified.IndexOf(ServicesFolder, StringComparison.Ordinal) >= 0;
        var hasBannedSuffix = type.Name.EndsWith(ServiceSuffix, StringComparison.Ordinal);

        if (!inServicesFolder && !hasBannedSuffix)
        {
            return;
        }

        var reason = inServicesFolder && hasBannedSuffix
            ? "sits in banned folder 'Domain/Services/' and uses banned suffix 'DomainService'; move behavior onto the owning aggregate root or a stateless *Policy, *Calculator, *Factory, *Resolver, or *Evaluator inside Domain/<PluralOfAggregateRoot>/ or Domain/<Concept>/"
            : inServicesFolder
                ? "sits in banned folder 'Domain/Services/'; move behavior onto the owning aggregate root or a stateless *Policy, *Calculator, *Factory, *Resolver, or *Evaluator inside Domain/<PluralOfAggregateRoot>/ or Domain/<Concept>/"
                : "uses banned suffix 'DomainService'; move behavior onto the owning aggregate root or rename to a stateless *Policy, *Calculator, *Factory, *Resolver, or *Evaluator inside Domain/<PluralOfAggregateRoot>/ or Domain/<Concept>/";

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS1023,
            type.Locations[0],
            type.Name,
            reason));
    }
}
