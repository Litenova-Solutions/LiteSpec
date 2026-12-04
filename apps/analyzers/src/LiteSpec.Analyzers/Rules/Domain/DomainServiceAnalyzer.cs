using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1023: every Domain service class in Domain/Services/ ends in DomainService, and no type outside Domain/Services/ ends in DomainService.</summary>
/// <follows>litespec/workspace/naming#use-architectural-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainServiceAnalyzer : LayerAnalyzer
{
    /// <summary>The folder holding every Domain service of a module.</summary>
    private const string ServicesFolder = "/Domain/Services/";

    /// <summary>The folder holding the input and output records of one Domain service.</summary>
    private const string ModelsFolder = "/Models/";

    /// <summary>The suffix every Domain service class carries.</summary>
    private const string ServiceSuffix = "DomainService";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1023);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the domain service analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var compilation = context.Compilation;
        context.RegisterSymbolAction(c => Analyze(c, scope, compilation), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the named type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="compilation">The compilation whose source files place each type.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, Compilation compilation)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null || type.IsImplicitlyDeclared)
        {
            return;
        }

        if (!scope.AppliesTo(type))
        {
            return;
        }

        var file = CodeMap.SourceFileOf(type, compilation);
        if (file is null || file.Length == 0)
        {
            return;
        }

        var unified = file.Replace('\\', '/');
        if (unified.IndexOf(ServicesFolder, StringComparison.Ordinal) >= 0)
        {
            AnalyzeServiceFile(context, type, unified);
        }
        else if (type.Name.EndsWith(ServiceSuffix, StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1023, type.Locations[0], type.Name, "ends in 'DomainService' and must live in 'Domain/Services/'"));
        }
    }

    /// <summary>Analyzes a type declared in a module Domain Services folder.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="file">The declaring file path with forward slashes.</param>
    private static void AnalyzeServiceFile(SymbolAnalysisContext context, INamedTypeSymbol type, string file)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return;
        }

        // Service-only input and output records live in a Models folder below the service
        // and keep their own names.
        var rest = file.Substring(file.IndexOf(ServicesFolder, StringComparison.Ordinal) + ServicesFolder.Length);
        if (rest.StartsWith("Models/", StringComparison.Ordinal)
            || rest.IndexOf(ModelsFolder, StringComparison.Ordinal) >= 0)
        {
            return;
        }

        if (!type.Name.EndsWith(ServiceSuffix, StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1023, type.Locations[0], type.Name, "is a Domain service class and must end in 'DomainService'"));
        }
    }
}
