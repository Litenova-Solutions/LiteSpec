using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2103: module code uses no retired technical bucket folders (Domain ValueObjects/Values/Entities, Application/Settings, or Infrastructure/Persistence/Maps or Repositories).</summary>
/// <follows>litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RetiredBucketFolderAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2103);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True for Domain, Application, and Infrastructure layers; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain
        || layer == ArchitectureLayer.Application
        || layer == ArchitectureLayer.Infrastructure;

    /// <summary>Registers the analysis actions for the retired bucket folder rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        if (IsKernelOrPlatform(assemblyName))
        {
            return;
        }

        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one top-level type for placement inside a retired technical bucket folder.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null || type.IsImplicitlyDeclared || type.Locations.Length == 0)
        {
            return;
        }

        foreach (var location in type.Locations)
        {
            if (!location.IsInSource || location.SourceTree is null)
            {
                continue;
            }

            var path = location.SourceTree.FilePath;
            if (string.IsNullOrEmpty(path) || path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (FindRetiredBucket(path) is (string bucket, string replacement))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2103, location, type.Name, bucket, replacement));
                return;
            }
        }
    }

    /// <summary>Returns the retired bucket folder and its v1 replacement when a file sits inside one; otherwise null.</summary>
    /// <param name="filePath">The declaring file path.</param>
    /// <returns>The retired folder path and recommended replacement, or null when clean.</returns>
    private static (string Bucket, string Replacement)? FindRetiredBucket(string filePath)
    {
        var segments = filePath.Replace('\\', '/').Split('/');
        var dirCount = Math.Max(0, segments.Length - 1);

        for (var index = 0; index < dirCount; index++)
        {
            if (segments[index].Equals("Domain", StringComparison.Ordinal))
            {
                for (var child = index + 1; child < dirCount; child++)
                {
                    if (segments[child] is "ValueObjects" or "Values" or "Entities")
                    {
                        return (
                            "Domain/.../" + segments[child] + "/",
                            "place single-file values beside the root (or module Domain/) and group multi-file concepts into Domain/{Aggregate}/{Concept}/ or Domain/{Concept}/");
                    }
                }
            }
            else if (segments[index].Equals("Application", StringComparison.Ordinal)
                && index + 1 < dirCount
                && segments[index + 1].Equals("Settings", StringComparison.Ordinal))
            {
                return (
                    "Application/Settings/",
                    "move operational configuration classes into module-root Options/ with SectionName and ValidateOnStart");
            }
            else if (segments[index].Equals("Infrastructure", StringComparison.Ordinal)
                && index + 2 < dirCount
                && segments[index + 1].Equals("Persistence", StringComparison.Ordinal)
                && segments[index + 2] is "Maps" or "Repositories")
            {
                return (
                    "Infrastructure/Persistence/" + segments[index + 2] + "/",
                    "co-locate each aggregate's DocumentMap/TableMap and Repository inside Infrastructure/Persistence/{Aggregate}/");
            }
        }

        return null;
    }

    /// <summary>Returns true when the assembly is Kernel or Platform; otherwise false.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>True for Kernel or Platform assemblies; otherwise false.</returns>
    private static bool IsKernelOrPlatform(string assemblyName) =>
        assemblyName.Equals("Kernel", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
        || assemblyName.Equals("Platform", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Platform", StringComparison.Ordinal);
}
