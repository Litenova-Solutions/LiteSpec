using System;
using System.Collections.Immutable;
using System.Threading;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2072: flags raw construction of another module's command outside its owning module, generated dispatch factories, and test projects.</summary>
/// <follows>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RawCrossModuleCommandAnalyzer : LayerAnalyzer
{
    /// <summary>Namespace and folder layer segments that follow a module segment.</summary>
    private static readonly string[] LayerSegments =
    [
        "Contracts",
        "Application",
        "Domain",
        "Ports",
        "Infrastructure",
        "WebApi",
        "Mcp",
        "ReadModels",
    ];

    /// <summary>Assembly suffixes that identify a shared host or non-module assembly.</summary>
    private static readonly string[] SharedAssemblySuffixes =
    [
        "Modules",
        "Kernel",
        "Platform",
        "WebApi",
        "Api",
        "Worker",
        "Mcp",
        "Tests",
        "Test",
    ];

    /// <summary>Layer suffixes stripped from a module assembly name when deriving the module name.</summary>
    private static readonly string[] AssemblyLayerSuffixes =
    [
        ".Contracts",
        ".Application",
        ".Domain",
        ".Ports",
        ".Infrastructure",
        ".WebApi",
        ".Mcp",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2072);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis action for raw cross-module command construction with the compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterOperationAction(c => AnalyzeCreation(c, scope, map), OperationKind.ObjectCreation);
    }

    /// <summary>Analyzes one object creation operation and reports LS2072 when a non-owning production file raw-constructs another module's command.</summary>
    /// <param name="context">The operation analysis context supplied by the analyzer host.</param>
    /// <param name="scope">The per-file layer scope gate.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void AnalyzeCreation(OperationAnalysisContext context, FileScope scope, CodeMap map)
    {
        var syntax = context.Operation.Syntax;
        if (syntax is null)
        {
            return;
        }

        var tree = syntax.SyntaxTree;
        if (!scope.AppliesTo(tree)
            || CodeMap.IsTestFile(tree.FilePath, scope.AssemblyName)
            || IsGeneratedFile(tree, context.CancellationToken)
            || IsGeneratedSymbol(context.ContainingSymbol))
        {
            return;
        }

        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Type is not INamedTypeSymbol created
            || !IsCommandType(created, context.Compilation)
            || !TryGetCommandModule(created, map, context.Compilation, out var commandModule))
        {
            return;
        }

        var callerModule = CallerModuleOf(tree, context.ContainingSymbol, map, scope.AssemblyName);
        if (callerModule is not null && callerModule.Equals(commandModule, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var callerName = ContainingDisplayName(context.ContainingSymbol);
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2072,
            CreationLocation(creation),
            callerName,
            created.Name,
            commandModule,
            ExpectedDispatchFactoryName(created),
            ContractsProjectNameOf(created, commandModule, context.Compilation)));
    }

    /// <summary>Returns true when the constructed type is a module command: implements LiteBus ICommand/ICommand&lt;T&gt;, or is in a module Contracts or Application layer and ends with Command or implements a non-UI ICommand contract; otherwise false.</summary>
    /// <param name="type">The constructed type symbol.</param>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>True when the type represents a module command.</returns>
    private static bool IsCommandType(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.IsAbstract || (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct))
        {
            return false;
        }

        if (ImplementsLiteBusCommandInterface(type))
        {
            return true;
        }

        if (!IsInContractsOrApplication(type, compilation))
        {
            return false;
        }

        return type.Name.EndsWith("Command", StringComparison.Ordinal)
            || ImplementsNonUiCommandInterface(type);
    }

    /// <summary>Returns true when the type is declared in a module Contracts or Application path, namespace, or Contracts assembly; otherwise false.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>True when the type belongs to Contracts or Application.</returns>
    private static bool IsInContractsOrApplication(INamedTypeSymbol type, Compilation compilation)
    {
        if (CodeMap.SourceFileOf(type, compilation) is string sourceFile)
        {
            return CodeMap.IsContracts(sourceFile) || HasPathSegment(sourceFile, "Application");
        }

        var assemblyName = type.ContainingAssembly?.Name ?? string.Empty;
        if (CodeMap.IsContractsAssembly(assemblyName))
        {
            return true;
        }

        var ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return HasDotSegment(ns, "Contracts") || HasDotSegment(ns, "Application");
    }

    /// <summary>Returns true when the type implements LiteBus.Commands.Abstractions.ICommand or ICommand&lt;T&gt;; otherwise false.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type implements a LiteBus command interface.</returns>
    private static bool ImplementsLiteBusCommandInterface(INamedTypeSymbol type)
    {
        foreach (var face in type.AllInterfaces)
        {
            if (!face.Name.Equals("ICommand", StringComparison.Ordinal))
            {
                continue;
            }

            var ns = face.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (ns.Equals("LiteBus.Commands.Abstractions", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements a non-UI ICommand or ICommand&lt;T&gt; contract; otherwise false.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type implements a non-UI ICommand interface.</returns>
    private static bool ImplementsNonUiCommandInterface(INamedTypeSymbol type)
    {
        foreach (var face in type.AllInterfaces)
        {
            if (!face.Name.Equals("ICommand", StringComparison.Ordinal))
            {
                continue;
            }

            var ns = face.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (!ns.Equals("System.Windows.Input", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves the owning module name of a constructed command type, returning false for framework, Kernel, or Platform types.</summary>
    /// <param name="commandType">The constructed command type symbol.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <param name="moduleName">The resolved owning module name when this method returns true.</param>
    /// <returns>True when an owning module could be resolved; otherwise false.</returns>
    private static bool TryGetCommandModule(
        INamedTypeSymbol commandType,
        CodeMap map,
        Compilation compilation,
        out string moduleName)
    {
        moduleName = string.Empty;
        var assemblyName = commandType.ContainingAssembly?.Name ?? string.Empty;
        if (IsExcludedAssembly(assemblyName))
        {
            return false;
        }

        if (CodeMap.SourceFileOf(commandType, compilation) is string sourceFile)
        {
            if (CodeMap.IsPlatformFile(sourceFile, compilation.AssemblyName ?? string.Empty))
            {
                return false;
            }

            if (map.ModuleOf(sourceFile) is string mapModule)
            {
                moduleName = NormalizeModuleName(CodeMap.FolderName(mapModule));
                return moduleName.Length > 0;
            }

            if (ModuleFromPath(sourceFile) is string pathModule)
            {
                moduleName = pathModule;
                return true;
            }
        }

        if (ModuleFromNamespace(commandType.ContainingNamespace, assemblyName) is string nsModule)
        {
            moduleName = nsModule;
            return true;
        }

        if (ModuleFromAssemblyName(assemblyName) is string asmModule)
        {
            moduleName = asmModule;
            return true;
        }

        return false;
    }

    /// <summary>Returns the generated dispatch factory type name expected for one command type: the command name with the Dispatch suffix.</summary>
    /// <param name="created">The constructed command type symbol.</param>
    /// <returns>The expected factory type name, such as LendBookCommandDispatch for LendBookCommand.</returns>
    private static string ExpectedDispatchFactoryName(INamedTypeSymbol created) =>
        created.Name + "Dispatch";

    /// <summary>Resolves the target Contracts project or assembly name holding the generated dispatch factory for one command type.</summary>
    /// <param name="created">The constructed command type symbol.</param>
    /// <param name="commandModule">The resolved owning module name of the command.</param>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>The Contracts project or assembly name of the owning module.</returns>
    private static string ContractsProjectNameOf(
        INamedTypeSymbol created,
        string commandModule,
        Compilation compilation)
    {
        var assemblyName = created.ContainingAssembly?.Name ?? string.Empty;
        if (CodeMap.IsContractsAssembly(assemblyName))
        {
            return assemblyName;
        }

        if (CodeMap.SourceFileOf(created, compilation) is string sourceFile)
        {
            foreach (var segment in sourceFile.Split('/', '\\'))
            {
                if (CodeMap.IsContractsProjectName(segment))
                {
                    return segment;
                }
            }
        }

        var segments = (created.ContainingNamespace?.ToDisplayString() ?? string.Empty).Split('.');
        for (var index = 1; index < segments.Length; index++)
        {
            if (segments[index].Equals("Contracts", StringComparison.Ordinal))
            {
                return string.Join(".", segments, 0, index + 1);
            }
        }

        for (var index = 1; index < segments.Length; index++)
        {
            if (segments[index].Equals("Application", StringComparison.Ordinal))
            {
                return string.Join(".", segments, 0, index) + ".Contracts";
            }
        }

        if (assemblyName.Length > 0)
        {
            var trimmed = assemblyName;
            foreach (var suffix in AssemblyLayerSuffixes)
            {
                if (trimmed.Length > suffix.Length && trimmed.EndsWith(suffix, StringComparison.Ordinal))
                {
                    trimmed = trimmed.Substring(0, trimmed.Length - suffix.Length);
                    break;
                }
            }

            if (trimmed.IndexOf('.') >= 0)
            {
                return trimmed + ".Contracts";
            }
        }

        return commandModule + ".Contracts";
    }

    /// <summary>Resolves the module name of the constructing call site, or null when the call site belongs to no module.</summary>
    /// <param name="tree">The syntax tree holding the object creation.</param>
    /// <param name="containingSymbol">The enclosing symbol containing the object creation.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>The module name of the caller, or null when outside every module.</returns>
    private static string? CallerModuleOf(
        SyntaxTree tree,
        ISymbol containingSymbol,
        CodeMap map,
        string assemblyName)
    {
        if (CodeMap.IsPlatformFile(tree.FilePath, assemblyName))
        {
            return null;
        }

        if (map.ModuleOf(tree.FilePath) is string mapModule)
        {
            return NormalizeModuleName(CodeMap.FolderName(mapModule));
        }

        if (ModuleFromPath(tree.FilePath) is string pathModule)
        {
            return pathModule;
        }

        if (InnermostType(containingSymbol)?.ContainingNamespace is INamespaceSymbol ns
            && ModuleFromNamespace(ns, assemblyName) is string nsModule)
        {
            return nsModule;
        }

        return ModuleFromAssemblyName(assemblyName);
    }

    /// <summary>Returns true when the assembly belongs to the BCL, Microsoft, LiteBus, LiteSpec, Kernel, or Platform; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name to inspect.</param>
    /// <returns>True when excluded from module command ownership.</returns>
    private static bool IsExcludedAssembly(string assemblyName)
    {
        if (string.IsNullOrEmpty(assemblyName))
        {
            return false;
        }

        return assemblyName.Equals("System", StringComparison.Ordinal)
            || assemblyName.Equals("mscorlib", StringComparison.Ordinal)
            || assemblyName.Equals("netstandard", StringComparison.Ordinal)
            || assemblyName.StartsWith("System.", StringComparison.Ordinal)
            || assemblyName.StartsWith("Microsoft.", StringComparison.Ordinal)
            || assemblyName.StartsWith("LiteBus.", StringComparison.Ordinal)
            || assemblyName.StartsWith("LiteSpec.", StringComparison.Ordinal)
            || IsSharedSegment(assemblyName, "Kernel")
            || IsSharedSegment(assemblyName, "Platform");
    }

    /// <summary>Extracts a module name from a source file path when CodeMap does not resolve one directly.</summary>
    /// <param name="filePath">The file path to inspect.</param>
    /// <returns>The module name, or null when the path names none.</returns>
    private static string? ModuleFromPath(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return null;
        }

        var segments = filePath!.Replace('\\', '/').Split('/');
        for (var index = 0; index < segments.Length; index++)
        {
            if (CodeMap.IsContractsProjectName(segments[index]))
            {
                var owner = segments[index].Substring(0, segments[index].Length - ".Contracts".Length);
                return NormalizeModuleName(owner);
            }
        }

        for (var index = 1; index < segments.Length - 1; index++)
        {
            if (!IsLayerSegment(segments[index]))
            {
                continue;
            }

            var candidate = segments[index - 1];
            if (candidate.Length == 0
                || candidate.Equals("src", StringComparison.OrdinalIgnoreCase)
                || IsNonModuleSegment(candidate))
            {
                continue;
            }

            var normalized = NormalizeModuleName(candidate);
            if (normalized.Length > 0 && !IsNonModuleSegment(normalized))
            {
                return normalized;
            }
        }

        return null;
    }

    /// <summary>Extracts a module name from a namespace and its declaring assembly name.</summary>
    /// <param name="ns">The namespace symbol to inspect.</param>
    /// <param name="assemblyName">The declaring assembly name, used when a single-module assembly omits its module from the namespace.</param>
    /// <returns>The module name, or null when the namespace names none.</returns>
    private static string? ModuleFromNamespace(INamespaceSymbol? ns, string assemblyName)
    {
        if (ns is null || ns.IsGlobalNamespace)
        {
            return null;
        }

        var segments = ns.ToDisplayString().Split('.');
        for (var index = 1; index < segments.Length; index++)
        {
            if (!IsLayerSegment(segments[index]))
            {
                continue;
            }

            var candidate = segments[index - 1];
            if (IsNonModuleSegment(candidate))
            {
                return null;
            }

            if (index == 1 && assemblyName.StartsWith(candidate + ".", StringComparison.Ordinal))
            {
                if (ModuleFromAssemblyName(assemblyName) is string fromAssembly)
                {
                    return fromAssembly;
                }
            }

            return candidate;
        }

        return null;
    }

    /// <summary>Extracts a module name from a module or Contracts assembly name, or null for shared host/platform assemblies.</summary>
    /// <param name="assemblyName">The assembly name to inspect.</param>
    /// <returns>The module name, or null when the assembly is not a module assembly.</returns>
    private static string? ModuleFromAssemblyName(string assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName))
        {
            return null;
        }

        var trimmed = assemblyName.Trim();
        foreach (var suffix in AssemblyLayerSuffixes)
        {
            if (trimmed.Length > suffix.Length && trimmed.EndsWith(suffix, StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - suffix.Length);
                break;
            }
        }

        foreach (var shared in SharedAssemblySuffixes)
        {
            if (IsSharedSegment(trimmed, shared))
            {
                return null;
            }
        }

        var normalized = NormalizeModuleName(trimmed);
        return normalized.Length > 0 && !IsNonModuleSegment(normalized) ? normalized : null;
    }

    /// <summary>Normalizes a dotted module name such as Library.Books to its module segment Books.</summary>
    /// <param name="rawModule">The raw module folder or assembly prefix.</param>
    /// <returns>The normalized module name.</returns>
    private static string NormalizeModuleName(string rawModule)
    {
        var dot = rawModule.LastIndexOf('.');
        return dot >= 0 && dot + 1 < rawModule.Length
            ? rawModule.Substring(dot + 1)
            : rawModule;
    }

    /// <summary>Returns true when the segment names a product layer; otherwise false.</summary>
    /// <param name="segment">The path or namespace segment.</param>
    /// <returns>True when the segment is a known layer name.</returns>
    private static bool IsLayerSegment(string segment)
    {
        foreach (var layer in LayerSegments)
        {
            if (segment.Equals(layer, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the segment names a non-module shared area; otherwise false.</summary>
    /// <param name="segment">The path or namespace segment.</param>
    /// <returns>True when the segment names a shared area such as Platform, Kernel, Modules, or Composition.</returns>
    private static bool IsNonModuleSegment(string segment)
    {
        if (segment.Equals("Composition", StringComparison.Ordinal)
            || segment.Equals("Shared", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var shared in SharedAssemblySuffixes)
        {
            if (IsSharedSegment(segment, shared))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the name equals or ends with a dot followed by the given suffix; otherwise false.</summary>
    /// <param name="name">The dotted name to test.</param>
    /// <param name="suffix">The trailing segment to match.</param>
    /// <returns>True when matched.</returns>
    private static bool IsSharedSegment(string name, string suffix) =>
        name.Equals(suffix, StringComparison.Ordinal)
        || name.EndsWith("." + suffix, StringComparison.Ordinal);

    /// <summary>Returns true when the file path contains the exact folder segment; otherwise false.</summary>
    /// <param name="filePath">The file path to inspect.</param>
    /// <param name="segment">The folder segment name.</param>
    /// <returns>True when present.</returns>
    private static bool HasPathSegment(string filePath, string segment)
    {
        foreach (var part in filePath.Split('/', '\\'))
        {
            if (part.Equals(segment, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the dotted namespace contains the exact segment; otherwise false.</summary>
    /// <param name="dotted">The dotted namespace string.</param>
    /// <param name="segment">The segment name.</param>
    /// <returns>True when present.</returns>
    private static bool HasDotSegment(string dotted, string segment)
    {
        foreach (var part in dotted.Split('.'))
        {
            if (part.Equals(segment, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the syntax tree is a generated file by extension, build folder, or auto-generated header; otherwise false.</summary>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <param name="cancellationToken">The cancellation token for reading the tree text.</param>
    /// <returns>True when generated; otherwise false.</returns>
    private static bool IsGeneratedFile(SyntaxTree tree, CancellationToken cancellationToken)
    {
        var path = tree.FilePath ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var normalized = path.Replace('\\', '/');
        if (normalized.IndexOf("/obj/", StringComparison.OrdinalIgnoreCase) >= 0
            || normalized.IndexOf("/bin/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        if (!tree.TryGetText(out var text))
        {
            return false;
        }

        var limit = Math.Min(5, text.Lines.Count);
        for (var index = 0; index < limit; index++)
        {
            var line = text.Lines[index].ToString().TrimStart();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("//", StringComparison.Ordinal)
                && line.IndexOf("<auto-generated", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (!line.StartsWith("//", StringComparison.Ordinal))
            {
                break;
            }
        }

        return false;
    }

    /// <summary>Returns true when the containing symbol, an enclosing method, or an enclosing type is marked as generated code; otherwise false.</summary>
    /// <param name="symbol">The containing symbol under inspection.</param>
    /// <returns>True when marked with GeneratedCodeAttribute or CompilerGeneratedAttribute.</returns>
    private static bool IsGeneratedSymbol(ISymbol? symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            foreach (var attribute in current.GetAttributes())
            {
                var name = attribute.AttributeClass?.Name;
                if (name is "GeneratedCodeAttribute" or "CompilerGeneratedAttribute")
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the innermost named type containing the symbol, or null when none does.</summary>
    /// <param name="symbol">The symbol under inspection.</param>
    /// <returns>The innermost containing named type, or null.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol? symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the display name of the containing type or member for diagnostic messages.</summary>
    /// <param name="symbol">The containing symbol.</param>
    /// <returns>The type or symbol name.</returns>
    private static string ContainingDisplayName(ISymbol? symbol) =>
        InnermostType(symbol)?.Name ?? symbol?.Name ?? "caller";

    /// <summary>Returns the source location covering the constructed type name or implicit creation expression.</summary>
    /// <param name="creation">The object creation operation.</param>
    /// <returns>The location for the diagnostic.</returns>
    private static Location CreationLocation(IObjectCreationOperation creation) =>
        creation.Syntax is ObjectCreationExpressionSyntax syntax && !syntax.Type.IsMissing
            ? syntax.Type.GetLocation()
            : creation.Syntax.GetLocation();
}
