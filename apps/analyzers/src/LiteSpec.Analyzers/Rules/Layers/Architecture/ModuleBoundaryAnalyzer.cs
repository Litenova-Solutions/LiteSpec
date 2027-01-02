using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2020: in the one-modules-project deviation a module names another module's types only through its Contracts folder.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ModuleBoundaryAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2020);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the module boundary analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var map = CodeMap.For(context.Compilation, context.Options);
        if (!CanCrossModuleBoundary(context.Compilation, map))
        {
            return;
        }

        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var exemptReferences = new ConcurrentDictionary<MetadataReference, bool>();
        context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope, map, exemptReferences), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
    }

    /// <summary>Returns true when the compilation can legally or illegally name another module outside Contracts: multiple modules in one project, a foreign non-Contracts module reference, or a foreign module namespace declaration.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <param name="map">The architectural code map for the compilation.</param>
    /// <returns>True when cross-module boundary analysis is required; otherwise false.</returns>
    private static bool CanCrossModuleBoundary(Compilation compilation, CodeMap map)
    {
        if (map.HasMultipleModules)
        {
            return true;
        }

        var assemblyName = compilation.AssemblyName ?? string.Empty;
        var currentPrefix = AssemblyPrefix(assemblyName);
        var (_, currentKey, _) = SplitAssembly(assemblyName);

        foreach (var reference in compilation.ReferencedAssemblyNames)
        {
            var (otherPrefix, otherKey, otherIsContracts) = SplitAssembly(reference.Name);
            if (!otherIsContracts
                && otherPrefix.Equals(currentPrefix, StringComparison.Ordinal)
                && otherKey.Length > 0
                && !otherKey.Equals(currentKey, StringComparison.Ordinal)
                && !otherKey.Equals("Platform", StringComparison.Ordinal)
                && !otherKey.Equals("Kernel", StringComparison.Ordinal)
                && !otherKey.Equals("Shared", StringComparison.Ordinal))
            {
                return true;
            }
        }

        if (currentPrefix.Length > 0 && currentKey.Length > 0)
        {
            var expectedPrefix = currentPrefix + "." + currentKey;
            foreach (var tree in compilation.SyntaxTrees)
            {
                var root = tree.GetRoot();
                foreach (var ns in root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
                {
                    var name = ns.Name.ToString();
                    if (name.StartsWith(currentPrefix + ".", StringComparison.Ordinal)
                        && !name.Equals(expectedPrefix, StringComparison.Ordinal)
                        && !name.StartsWith(expectedPrefix + ".", StringComparison.Ordinal)
                        && !name.Contains(".Contracts", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Analyzes the name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="exemptReferences">Per-compilation cache of metadata reference exemption results.</param>
    private static void AnalyzeName(
        SyntaxNodeAnalysisContext context,
        FileScope scope,
        CodeMap map,
        ConcurrentDictionary<MetadataReference, bool> exemptReferences)
    {
        var node = (SimpleNameSyntax)context.Node;
        if (!scope.AppliesTo(node.SyntaxTree))
        {
            return;
        }

        if (map.ModuleOf(node.SyntaxTree.FilePath) is not string module)
        {
            return;
        }

        if (!References.TryResolve(context, node, type => OutsideContractsOf(type, module, map, context.Compilation, exemptReferences) is not null, out var name, out var type)
            || type is null
            || OutsideContractsOf(type, module, map, context.Compilation, exemptReferences) is not string other)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2020, node.Identifier.GetLocation(), name, CodeMap.FolderName(other)));
    }

    /// <summary>Returns the other module holding the type outside its Contracts folder, or null when none does.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="module">The module folder holding the file under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="exemptReferences">Per-compilation cache of metadata reference exemption results.</param>
    /// <returns>The other module folder, or null when the type is reached through Contracts.</returns>
    private static string? OutsideContractsOf(
        INamedTypeSymbol type,
        string module,
        CodeMap map,
        Compilation compilation,
        ConcurrentDictionary<MetadataReference, bool> exemptReferences)
    {
        if (CodeMap.SourceFileOf(type, compilation) is string file)
        {
            if (CodeMap.IsContracts(file))
            {
                return null;
            }

            if (!PathHasModulesSegment(file))
            {
                return null;
            }

            if (map.ModuleOf(file) is string other)
            {
                return other.Equals(module, StringComparison.Ordinal) ? null : other;
            }
        }

        // A type from a referenced module assembly, or from a module folder outside this
        // compilation's module map, is another module's type unless it arrives through that
        // module's Contracts assembly or namespace. In a one-project-per-module layout the
        // current module comes from the folder holding the file under inspection.
        return OutsideContractsModuleOf(type, module, compilation, exemptReferences);
    }

    /// <summary>Returns the other module named by a type assembly or namespace outside its Contracts, or null when none does.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="module">The module folder holding the file under inspection.</param>
    /// <param name="compilation">The compilation whose assembly names the current project.</param>
    /// <param name="exemptReferences">Per-compilation cache of metadata reference exemption results.</param>
    /// <returns>The other module name, or null when the type is no other module type outside Contracts.</returns>
    private static string? OutsideContractsModuleOf(
        INamedTypeSymbol type,
        string module,
        Compilation compilation,
        ConcurrentDictionary<MetadataReference, bool> exemptReferences)
    {
        var currentKey = CodeMap.FolderName(module);
        var currentPrefix = AssemblyPrefix(compilation.AssemblyName ?? string.Empty);
        var otherAssembly = type.ContainingAssembly?.Name ?? string.Empty;

        if (otherAssembly.Equals(compilation.AssemblyName ?? string.Empty, StringComparison.Ordinal))
        {
            return OtherModuleFromNamespace(type, currentKey, currentPrefix);
        }

        if (otherAssembly.EndsWith(".Kernel", StringComparison.Ordinal))
        {
            return null;
        }

        if (type.ContainingAssembly is not null
            && compilation.GetMetadataReference(type.ContainingAssembly) is { } metadataReference
            && exemptReferences.GetOrAdd(metadataReference, IsExemptMetadataReference))
        {
            return null;
        }

        var (otherPrefix, otherKey, otherIsContracts) = SplitAssembly(otherAssembly);
        if (otherIsContracts
            || !otherPrefix.Equals(currentPrefix, StringComparison.Ordinal)
            || otherKey.Length == 0
            || otherKey.Equals(currentKey, StringComparison.Ordinal)
            || otherKey.Equals("Platform", StringComparison.Ordinal)
            || otherKey.Equals("Kernel", StringComparison.Ordinal)
            || otherKey.Equals("Shared", StringComparison.Ordinal)
            || NamespaceHasContracts(type))
        {
            return null;
        }

        return otherKey;
    }

    /// <summary>Returns the other module a same-assembly type namespace names outside its Contracts, or null when none does.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="currentKey">The last segment of the current module folder.</param>
    /// <param name="currentPrefix">The assembly name without its last segment.</param>
    /// <returns>The other module namespace segment, or null when the namespace names no other module outside Contracts.</returns>
    private static string? OtherModuleFromNamespace(INamedTypeSymbol type, string currentKey, string currentPrefix)
    {
        if (NamespaceHasContracts(type))
        {
            return null;
        }

        var segments = NamespaceSegments(type);
        var prefixSegments = currentPrefix.Length == 0 ? 0 : currentPrefix.Split('.').Length;
        if (segments.Count <= prefixSegments)
        {
            return null;
        }

        if (prefixSegments > 0
            && !string.Join(".", segments.GetRange(0, prefixSegments)).Equals(currentPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var otherKey = segments[prefixSegments];
        if (otherKey.Equals(currentKey, StringComparison.Ordinal)
            || otherKey.Equals("Platform", StringComparison.Ordinal)
            || otherKey.Equals("Kernel", StringComparison.Ordinal)
            || otherKey.Equals("Shared", StringComparison.Ordinal))
        {
            return null;
        }

        return otherKey;
    }

    /// <summary>Returns true when a metadata reference belongs to a Rulebooks project or a non-Modules project.</summary>
    /// <param name="reference">The metadata reference for the referenced assembly, or null when unavailable.</param>
    /// <returns>True when the referenced assembly is exempt from module boundary checks; otherwise false.</returns>
    private static bool IsExemptMetadataReference(MetadataReference? reference)
    {
        if (reference is PortableExecutableReference pe)
        {
            if (LiteSpec.Analyzers.LayerMap.Rulebooks.ProjectOf(pe.FilePath) is not null)
            {
                return true;
            }

            return pe.FilePath is { Length: > 0 } locatedPath && !PathHasModulesSegment(locatedPath);
        }

        if (reference is CompilationReference compRef)
        {
            var hasSourcePath = false;
            var hasModulesSegment = false;
            foreach (var tree in compRef.Compilation.SyntaxTrees)
            {
                var path = tree.FilePath;
                if (string.IsNullOrEmpty(path) || PathHasObjSegment(path))
                {
                    continue;
                }

                if (LiteSpec.Analyzers.LayerMap.Rulebooks.ProjectOf(path) is not null)
                {
                    return true;
                }

                hasSourcePath = true;
                if (PathHasModulesSegment(path))
                {
                    hasModulesSegment = true;
                }
            }

            return hasSourcePath && !hasModulesSegment;
        }

        return false;
    }

    /// <summary>Returns true when any folder segment of a path is an obj folder; otherwise false.</summary>
    /// <param name="path">The file path under inspection.</param>
    /// <returns>True when the path sits under an obj folder; otherwise false.</returns>
    private static bool PathHasObjSegment(string path)
    {
        foreach (var segment in path.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("obj", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when any folder segment of a path is a Modules folder; otherwise false.</summary>
    /// <param name="path">The file path under inspection.</param>
    /// <returns>True when the path sits under a Modules folder; otherwise false.</returns>
    private static bool PathHasModulesSegment(string path)
    {
        foreach (var segment in path.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("Modules", StringComparison.Ordinal)
                || segment.EndsWith(".Modules", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when any segment of the type namespace is Contracts; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the namespace subtree contains a Contracts segment.</returns>
    private static bool NamespaceHasContracts(INamedTypeSymbol type)
    {
        for (INamespaceSymbol? current = type.ContainingNamespace; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            if (current.Name.Equals("Contracts", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the type namespace segments from the root namespace to the declaring namespace.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The namespace segments in root-first order.</returns>
    private static List<string> NamespaceSegments(INamedTypeSymbol type)
    {
        var segments = new List<string>();
        for (INamespaceSymbol? current = type.ContainingNamespace; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            segments.Add(current.Name);
        }

        segments.Reverse();
        return segments;
    }

    /// <summary>Returns the assembly name without its last segment, with a trailing Contracts segment removed first.</summary>
    /// <param name="assemblyName">The assembly name under inspection.</param>
    /// <returns>The prefix segments joined with dots, or empty for a single-segment name.</returns>
    private static string AssemblyPrefix(string assemblyName) => SplitAssembly(assemblyName).Prefix;

    /// <summary>Splits an assembly name into its prefix, module segment, and Contracts marker.</summary>
    /// <param name="assemblyName">The assembly name under inspection.</param>
    /// <returns>The prefix without the module segment, the module segment, and whether a trailing Contracts segment was removed.</returns>
    private static (string Prefix, string Key, bool IsContracts) SplitAssembly(string assemblyName)
    {
        const string suffix = ".Contracts";
        var contracts = assemblyName.Length > suffix.Length
            && assemblyName.EndsWith(suffix, StringComparison.Ordinal);
        var trimmed = contracts ? assemblyName.Substring(0, assemblyName.Length - suffix.Length) : assemblyName;
        var dot = trimmed.LastIndexOf('.');
        return dot < 0
            ? (string.Empty, trimmed, contracts)
            : (trimmed.Substring(0, dot), trimmed.Substring(dot + 1), contracts);
    }
}
