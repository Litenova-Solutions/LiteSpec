using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2029: a handler, reaction or job names another module's public query or query result, only a reaction or a job names its public command or command result, and a Platform file names no module identifier. LS2030: a Contracts project declares no interface.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ModuleContractsAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2029, Descriptors.LS2030);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the module contracts analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var map = CodeMap.For(context.Compilation, context.Options);
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        var isPlatform = CodeMap.IsPlatformFile(string.Empty, assemblyName)
            || context.Compilation.SyntaxTrees.Any(tree => CodeMap.IsPlatformFile(tree.FilePath, assemblyName));
        if (isPlatform || map.HasMultipleModules || HasForeignContractsReference(context.Compilation))
        {
            context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope, map, assemblyName), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        }

        context.RegisterSymbolAction(c => AnalyzeType(c, scope, assemblyName), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="assemblyName">The compilation assembly name.</param>
    private static void AnalyzeName(SyntaxNodeAnalysisContext context, FileScope scope, CodeMap map, string assemblyName)
    {
        var node = (SimpleNameSyntax)context.Node;
        if (!scope.AppliesTo(node.SyntaxTree))
        {
            return;
        }

        if (CodeMap.IsPlatformFile(node.SyntaxTree.FilePath, assemblyName))
        {
            AnalyzePlatformName(context, node, map);
            return;
        }

        if (IsProcessOrchestration(node, context))
        {
            return;
        }

        if (map.ModuleOf(node.SyntaxTree.FilePath) is not string module)
        {
            return;
        }

        if (!References.TryResolve(context, node, type => TryForeignContractProvider(type, module, map, context.Compilation, out _), out var name, out var type)
            || type is null
            || !TryForeignContractProvider(type, module, map, context.Compilation, out var provider)
            || MayName(type, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2029,
            node.Identifier.GetLocation(),
            Where(scope, node, module),
            name,
            ReasonFor(type, provider)));
    }

    /// <summary>Returns true when the type containing the name may name the referenced contract type: a handler, reaction or job names a public query or query result, and only a reaction or a job names a public command or command result; otherwise false.</summary>
    /// <param name="type">The referenced contract type.</param>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <returns>True when the holder's role may name the referenced type; otherwise false.</returns>
    private static bool MayName(INamedTypeSymbol type, SyntaxNodeAnalysisContext context)
    {
        if (ContainingType(context) is not INamedTypeSymbol holder)
        {
            return false;
        }

        if (IsCommandSide(type))
        {
            return IsReactionOrJob(holder);
        }

        if (!type.Name.EndsWith("Query", StringComparison.Ordinal)
            && !type.Name.EndsWith("Operation", StringComparison.Ordinal)
            && IsContextOrMappings(holder))
        {
            return true;
        }

        return IsHandler(holder) || IsReactionOrJob(holder);
    }

    /// <summary>Returns why the holder may not name the referenced contract type.</summary>
    /// <param name="type">The referenced contract type.</param>
    /// <param name="provider">The display name of the provider module.</param>
    /// <returns>The reason clause naming the provider module and the roles that may name the type.</returns>
    private static string ReasonFor(INamedTypeSymbol type, string provider)
    {
        if (IsOperationContract(type.Name))
        {
            if (IsCommandSide(type))
            {
                return "which is a write operation or result of module '" + provider + "'; only a reaction, a job, or a process orchestrator may name it";
            }

            return "which is a read-only operation or result of module '" + provider + "'; only a handler, a reaction, a job, or a process orchestrator may name it";
        }

        if (IsCommandSide(type))
        {
            return "which is a public command or command result of module '" + provider + "'; only a reaction or a job may name it";
        }

        return "which is a public query or query result of module '" + provider + "'; only a handler, a reaction, or a job may name it";
    }

    /// <summary>Returns true when the contract type is a write-side contract: a public command, a command result, or a non-read-only module operation or result; otherwise false.</summary>
    /// <param name="type">The referenced contract type.</param>
    /// <returns>True when the contract carries write side effects; otherwise false.</returns>
    private static bool IsCommandSide(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("Operation", StringComparison.Ordinal))
        {
            return !ImplementsReadOnlyMessage(type);
        }

        var resultIndex = type.Name.IndexOf("OperationResult", StringComparison.Ordinal);
        if (resultIndex > 0)
        {
            var operationName = type.Name.Substring(0, resultIndex) + "Operation";
            if (FindSiblingOperation(type, operationName) is INamedTypeSymbol operation)
            {
                return !ImplementsReadOnlyMessage(operation);
            }

            return true;
        }

        return type.Name.Contains("Command", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the type name belongs to a module boundary operation contract; otherwise false.</summary>
    /// <param name="typeName">The simple name of the referenced contract type.</param>
    /// <returns>True when the type is an Operation or OperationResult; otherwise false.</returns>
    private static bool IsOperationContract(string typeName) =>
        typeName.EndsWith("Operation", StringComparison.Ordinal)
        || typeName.Contains("OperationResult", StringComparison.Ordinal);

    /// <summary>Returns true when the type implements LiteBus <c>IReadOnlyMessage</c>; otherwise false.</summary>
    /// <param name="type">The contract type under inspection.</param>
    /// <returns>True when the contract is explicitly marked read-only; otherwise false.</returns>
    private static bool ImplementsReadOnlyMessage(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IReadOnlyMessage", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds the sibling <c>*Operation</c> type for an <c>*OperationResult</c> in its namespace or parent/Inputs namespace.</summary>
    /// <param name="resultType">The result contract type.</param>
    /// <param name="operationName">The matching operation type name.</param>
    /// <returns>The sibling operation symbol, or null when not declared nearby.</returns>
    private static INamedTypeSymbol? FindSiblingOperation(INamedTypeSymbol resultType, string operationName)
    {
        var ns = resultType.ContainingNamespace;
        if (ns is null || ns.IsGlobalNamespace)
        {
            return null;
        }

        foreach (var candidate in ns.GetTypeMembers(operationName))
        {
            return candidate;
        }

        var parent = ns.ContainingNamespace;
        if (parent is not null && !parent.IsGlobalNamespace)
        {
            foreach (var candidate in parent.GetTypeMembers(operationName))
            {
                return candidate;
            }

            foreach (var child in parent.GetNamespaceMembers())
            {
                if (child.Name.Equals("Inputs", StringComparison.Ordinal))
                {
                    foreach (var candidate in child.GetTypeMembers(operationName))
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Returns the type containing the name, or null when no type contains it.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <returns>The containing type, or null.</returns>
    private static INamedTypeSymbol? ContainingType(SyntaxNodeAnalysisContext context)
    {
        for (var symbol = context.ContainingSymbol; symbol is not null; symbol = symbol.ContainingSymbol)
        {
            if (symbol is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns true when the type is a command or query handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a command or query handler; otherwise false.</returns>
    private static bool IsHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("QueryHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("OperationHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "ICommandHandler" or "IQueryHandler" or "IAsyncMessageHandler" or "IStreamMessageHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a pure mappings helper; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type maps public query results; otherwise false.</returns>
    private static bool IsContextOrMappings(INamedTypeSymbol type) =>
        type.Name.EndsWith("Mappings", StringComparison.Ordinal);

    /// <summary>Returns true when the type is a reaction or a job: a type named *Job or *Worker, a type deriving from BackgroundService, or a type implementing IEventHandler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a reaction or a job; otherwise false.</returns>
    private static bool IsReactionOrJob(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("Job", StringComparison.Ordinal)
            || type.Name.EndsWith("Worker", StringComparison.Ordinal)
            || type.Name.EndsWith("ProcessOrchestrator", StringComparison.Ordinal))
        {
            return true;
        }

        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (current.Name == "BackgroundService")
            {
                return true;
            }
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IEventHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Analyzes the name in a Platform file.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="node">The name syntax under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void AnalyzePlatformName(SyntaxNodeAnalysisContext context, SimpleNameSyntax node, CodeMap map)
    {
        if (!References.TryResolve(context, node, type => IsModuleIdentifier(type, map, context.Compilation), out var name, out _))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2029,
            node.Identifier.GetLocation(),
            "Platform",
            name,
            "which is a module identifier; the Platform names no business identifier"));
    }

    /// <summary>Analyzes the type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="assemblyName">The compilation assembly name.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope, string assemblyName)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Interface)
        {
            return;
        }

        if (CodeMap.SourceFileOf(type, context.Compilation) is not string file)
        {
            return;
        }

        if (!CodeMap.IsContracts(file) && !CodeMap.IsContractsAssembly(assemblyName))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2030, type.Locations[0], type.Name));
    }

    /// <summary>Returns where the diagnostic sits: the file's layer, or its module when no layer folder holds the file.</summary>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="node">The name syntax under inspection.</param>
    /// <param name="module">The module folder holding the file under inspection.</param>
    /// <returns>The layer name, or the module name when the file takes no layer.</returns>
    private static string Where(FileScope scope, SimpleNameSyntax node, string module)
    {
        var layer = scope.LayerOf(node.SyntaxTree);
        return layer == ArchitectureLayer.None ? "Module '" + CodeMap.FolderName(module) + "'" : layer.ToString();
    }

    /// <summary>Returns true when the compilation references another module's sibling Contracts assembly; otherwise false.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <returns>True when at least one referenced Contracts assembly belongs to another module.</returns>
    private static bool HasForeignContractsReference(Compilation compilation)
    {
        var currentShort = ShortModuleName(compilation.AssemblyName ?? string.Empty);
        foreach (var reference in compilation.ReferencedAssemblyNames)
        {
            if (CodeMap.IsContractsAssembly(reference.Name)
                && !ModuleNameOfContractsAssembly(reference.Name).Equals(currentShort, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves the provider module name when <paramref name="type" /> is a public operation, command, or query contract belonging to another module (either in source or in a referenced Contracts assembly).</summary>
    /// <param name="type">The referenced type under inspection.</param>
    /// <param name="currentModule">The module folder holding the referencing file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="provider">The provider module display name when the type is a foreign contract message.</param>
    /// <returns>True when <paramref name="type" /> is a foreign module's public message contract; otherwise false.</returns>
    private static bool TryForeignContractProvider(
        INamedTypeSymbol type,
        string currentModule,
        CodeMap map,
        Compilation compilation,
        out string provider)
    {
        if (CodeMap.SourceFileOf(type, compilation) is string file)
        {
            if (Contracts.IsPublicQueryOrCommand(file, type.Name)
                && map.ModuleOf(file) is string other
                && !other.Equals(currentModule, StringComparison.Ordinal))
            {
                provider = CodeMap.FolderName(other);
                return true;
            }

            provider = string.Empty;
            return false;
        }

        var assembly = type.ContainingAssembly?.Name;
        if (string.IsNullOrEmpty(assembly) || !CodeMap.IsContractsAssembly(assembly!))
        {
            provider = string.Empty;
            return false;
        }

        if (type.TypeKind == TypeKind.Interface || !IsPublicContractMessageName(type.Name))
        {
            provider = string.Empty;
            return false;
        }

        var owner = ModuleNameOfContractsAssembly(assembly!);
        var currentShort = ShortModuleName(CodeMap.FolderName(currentModule));
        if (owner.Length == 0 || owner.Equals(currentShort, StringComparison.Ordinal))
        {
            provider = string.Empty;
            return false;
        }

        provider = owner;
        return true;
    }

    /// <summary>Returns true when a type name in a referenced Contracts assembly names a public operation, command, query, or result contract; otherwise false.</summary>
    /// <param name="typeName">The simple type name.</param>
    /// <returns>True for public operation, command, query, or result types.</returns>
    private static bool IsPublicContractMessageName(string typeName) =>
        typeName.EndsWith("Operation", StringComparison.Ordinal)
        || typeName.Contains("OperationResult", StringComparison.Ordinal)
        || typeName.EndsWith("Command", StringComparison.Ordinal)
        || typeName.Contains("CommandResult", StringComparison.Ordinal)
        || typeName.EndsWith("Query", StringComparison.Ordinal)
        || typeName.Contains("QueryResult", StringComparison.Ordinal);

    /// <summary>Extracts the short module name from a sibling Contracts assembly name such as <c>Storefront.Billing.Contracts</c>.</summary>
    /// <param name="assemblyName">The Contracts assembly name.</param>
    /// <returns>The owner module segment.</returns>
    private static string ModuleNameOfContractsAssembly(string assemblyName)
    {
        const string suffix = ".Contracts";
        var trimmed = assemblyName.EndsWith(suffix, StringComparison.Ordinal)
            ? assemblyName.Substring(0, assemblyName.Length - suffix.Length)
            : assemblyName;
        return ShortModuleName(trimmed);
    }

    /// <summary>Extracts the trailing module segment after the last dot, or returns the full name when no dot is present.</summary>
    /// <param name="name">The assembly or folder name.</param>
    /// <returns>The short module name.</returns>
    private static string ShortModuleName(string name)
    {
        const string suffix = ".Contracts";
        var trimmed = name.EndsWith(suffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - suffix.Length)
            : name;
        var dot = trimmed.LastIndexOf('.');
        return dot >= 0 && dot + 1 < trimmed.Length ? trimmed.Substring(dot + 1) : trimmed;
    }

    /// <summary>Returns true when the name sits in a process orchestration: a file under Application Processes, or a type named *ProcessOrchestrator coordinating declared process steps across use cases; otherwise false.</summary>
    /// <param name="node">The name syntax under inspection.</param>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <returns>True when the name belongs to a process orchestrator; otherwise false.</returns>
    private static bool IsProcessOrchestration(SimpleNameSyntax node, SyntaxNodeAnalysisContext context)
    {
        var seenApplication = false;
        foreach (var segment in node.SyntaxTree.FilePath.Split('/', '\\'))
        {
            if (segment.Equals("Application", StringComparison.Ordinal))
            {
                seenApplication = true;
            }
            else if (seenApplication && segment.Equals("Processes", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return ContainingType(context) is INamedTypeSymbol holder
            && holder.Name.EndsWith("ProcessOrchestrator", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the type is a module identifier: a type ending in Id declared in a module; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when a module file declares the identifier.</returns>
    private static bool IsModuleIdentifier(INamedTypeSymbol type, CodeMap map, Compilation compilation) =>
        type.Name.EndsWith("Id", StringComparison.Ordinal)
        && CodeMap.SourceFileOf(type, compilation) is string file
        && map.ModuleOf(file) is not null;
}
