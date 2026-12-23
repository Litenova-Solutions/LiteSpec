using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.ModelBridge;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2091: a consumer-side I*Reader port or Ports model type duplicates an owner-side contract reader declared in the model bridge.</summary>
/// <follows>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DuplicateCrossModuleReaderAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2091);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Ports;

    /// <summary>
    ///     Registers the analysis actions for the duplicate cross-module reader analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var model = LiteSpecModelIndex.Load(context.Options.AdditionalFiles, context.CancellationToken);
        var collisions = CollisionNamesOf(model);
        context.RegisterSymbolAction(c => Analyze(c, scope, model, collisions), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one type declared in a Ports folder against the owner-side contract readers.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="model">The model bridge index, loaded once at compilation start.</param>
    /// <param name="collisions">The generated contract reader and read-model names keyed by colliding simple name.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, LiteSpecModelIndex model, Dictionary<string, string> collisions)
    {
        if (!model.IsPresent || !scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind == TypeKind.Error || IsContractsAssembly(context.Compilation.AssemblyName))
        {
            return;
        }

        var declaration = FirstHandWrittenDeclaration(type);
        if (declaration is null)
        {
            return;
        }

        if (type.TypeKind == TypeKind.Interface
            && IsReaderInterfaceName(type.Name)
            && model.CrossModuleReadersByInterface.TryGetValue(type.Name, out var owner))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2091, declaration.Identifier.GetLocation(), type.Name, owner.InterfaceType));
            return;
        }

        if (collisions.TryGetValue(type.Name, out var contractName))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2091, declaration.Identifier.GetLocation(), type.Name, contractName));
        }
    }

    /// <summary>Builds the colliding simple names of every owner-side contract reader: its interface, its implementation, and its read model.</summary>
    /// <param name="model">The model bridge index.</param>
    /// <returns>The map from a colliding simple name to the contract interface name it duplicates.</returns>
    private static Dictionary<string, string> CollisionNamesOf(LiteSpecModelIndex model)
    {
        var collisions = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var reader in model.CrossModuleReaders)
        {
            AddCollision(collisions, reader.InterfaceType, reader.InterfaceType);
            AddCollision(collisions, reader.ImplementationType, reader.InterfaceType);
            AddCollision(collisions, ReadModelNameOf(reader.InterfaceType), reader.InterfaceType);
        }

        return collisions;
    }

    /// <summary>Adds one colliding name when it is present and not already claimed by an earlier reader.</summary>
    /// <param name="collisions">The map under construction.</param>
    /// <param name="name">The simple name that would collide.</param>
    /// <param name="contractName">The contract interface name the collision duplicates.</param>
    private static void AddCollision(Dictionary<string, string> collisions, string name, string contractName)
    {
        if (name.Length > 0 && !collisions.ContainsKey(name))
        {
            collisions.Add(name, contractName);
        }
    }

    /// <summary>Reads the read-model simple name behind a reader interface name such as ILoanReader.</summary>
    /// <param name="interfaceType">The contract reader interface simple name.</param>
    /// <returns>The read-model simple name, or the interface name when it carries no reader shape.</returns>
    private static string ReadModelNameOf(string interfaceType)
    {
        var name = interfaceType;
        if (name.Length > 1 && name.StartsWith("I", StringComparison.Ordinal))
        {
            name = name.Substring(1);
        }

        const string readerSuffix = "Reader";
        if (name.Length > readerSuffix.Length && name.EndsWith(readerSuffix, StringComparison.Ordinal))
        {
            name = name.Substring(0, name.Length - readerSuffix.Length);
        }

        return name;
    }

    /// <summary>Returns true when the name reads as a reader interface: I, a capability stem, then Reader; otherwise false.</summary>
    /// <param name="name">The simple type name under inspection.</param>
    /// <returns>True for names such as ILoanReader.</returns>
    private static bool IsReaderInterfaceName(string name) =>
        name.Length > 7
        && name.StartsWith("I", StringComparison.Ordinal)
        && name.EndsWith("Reader", StringComparison.Ordinal);

    /// <summary>Returns true when the assembly is a contracts project; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name under inspection.</param>
    /// <returns>True when the assembly name ends in .Contracts.</returns>
    private static bool IsContractsAssembly(string? assemblyName) =>
        assemblyName is { Length: > 0 } && assemblyName.EndsWith(".Contracts", StringComparison.Ordinal);

    /// <summary>Returns the first hand-written declaration of the type, skipping generated files.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The first declaration outside a generated file, or null when every declaration is generated.</returns>
    private static TypeDeclarationSyntax? FirstHandWrittenDeclaration(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax())
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(declaration => !IsGeneratedFile(declaration.SyntaxTree.FilePath));

    /// <summary>Returns true when the file path names a generated source file; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the path ends in .generated.cs.</returns>
    private static bool IsGeneratedFile(string? filePath) =>
        filePath is { Length: > 0 } && filePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);
}
