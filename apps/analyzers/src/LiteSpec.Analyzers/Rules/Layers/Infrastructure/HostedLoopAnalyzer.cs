using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2093: a module project never declares a hand-written BackgroundService or IHostedService hosted loop; recurring work runs through a job instead.</summary>
/// <follows>litespec/core/backend-application#issue-per-record-work-from-a-job</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HostedLoopAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2093);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer is not (ArchitectureLayer.None
            or ArchitectureLayer.Test
            or ArchitectureLayer.Unknown
            or ArchitectureLayer.WebApi
            or ArchitectureLayer.Worker);

    /// <summary>
    ///     Registers the analysis actions for the hosted loop analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one type for a hosted background loop shape inside a module project.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !scope.AppliesTo(type) || IsHostProject(context.Compilation.AssemblyName))
        {
            return;
        }

        var declaration = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax())
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(candidate => !IsGeneratedFile(candidate.SyntaxTree.FilePath) && IsModuleFile(candidate.SyntaxTree.FilePath));
        if (declaration is null || !IsHostedLoop(type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2093, declaration.Identifier.GetLocation(), type.Name));
    }

    /// <summary>Returns true when the type derives from BackgroundService or implements IHostedService in the hosting contracts; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a hosted background loop shape.</returns>
    private static bool IsHostedLoop(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("BackgroundService", StringComparison.Ordinal) && InHostingContracts(current))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(contract =>
            contract.Name.Equals("IHostedService", StringComparison.Ordinal) && InHostingContracts(contract));
    }

    /// <summary>Returns true when the symbol sits in the hosting contracts namespace, or stays unresolved there; otherwise false.</summary>
    /// <param name="symbol">The symbol under inspection.</param>
    /// <returns>True when the namespace is Microsoft.Extensions.Hosting or empty.</returns>
    private static bool InHostingContracts(ISymbol symbol)
    {
        var space = symbol.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return space.Length == 0
            || space.Equals("Microsoft.Extensions.Hosting", StringComparison.Ordinal)
            || space.StartsWith("Microsoft.Extensions.Hosting.", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the assembly names a host or platform project; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name under inspection.</param>
    /// <returns>True for *.WebApi, *.Worker, and *.Platform assemblies.</returns>
    private static bool IsHostProject(string? assemblyName) =>
        assemblyName is { Length: > 0 }
        && (assemblyName.EndsWith(".WebApi", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Worker", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Platform", StringComparison.Ordinal));

    /// <summary>Returns true when the file sits in a module project: under no Hosts, Platform, or test folder; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the file belongs to a module project.</returns>
    private static bool IsModuleFile(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        foreach (var segment in filePath!.Split('/', '\\'))
        {
            if (segment.Equals("Hosts", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Platform", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Tests", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Test", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.Ordinal)
                || segment.EndsWith(".WebApi", StringComparison.Ordinal)
                || segment.EndsWith(".Worker", StringComparison.Ordinal)
                || segment.EndsWith(".Tests", StringComparison.Ordinal)
                || segment.EndsWith(".Test", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the file path names a generated source file; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the path ends in .generated.cs.</returns>
    private static bool IsGeneratedFile(string? filePath) =>
        filePath is { Length: > 0 } && filePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);
}
