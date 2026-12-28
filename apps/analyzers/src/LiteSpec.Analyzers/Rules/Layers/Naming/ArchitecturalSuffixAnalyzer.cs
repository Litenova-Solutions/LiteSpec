using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2061: an architectural suffix lives in its fixed folder, so the file path names the role the type plays.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ArchitecturalSuffixAnalyzer : LayerAnalyzer
{
    /// <summary>The closed singular suffixes a driven port role may end with.</summary>
    private static readonly string[] PortRoles =
    [
        "Gateway", "Client", "Store", "Reader", "Writer", "Sender",
        "Parser", "Renderer", "Scanner", "Registry", "Provider",
    ];

    /// <summary>The closed port role suffixes as one comma-separated list for diagnostic messages.</summary>
    private static readonly string PortRoleList = string.Join(", ", PortRoles);

    /// <summary>The name endings that keep a Domain class from standing in for an aggregate root when no AggregateRoot base is in reach.</summary>
    private static readonly string[] NonRootNameEndings =
    [
        "Command", "Query", "Event", "Result", "Notification", "Repository",
        "Mediator", "Session", "Validator", "Parser", "DomainService",
        "Options", "ReadModel", "State", "Exception",
    ];

    /// <summary>The folder segments that hold data carriers rather than services.</summary>
    private static readonly string[] DataCarrierFolders =
    [
        "Inputs", "Outputs", "Requests", "Responses", "Events", "Models", "Values",
    ];

    /// <summary>The code kinds that carry data rather than service behavior.</summary>
    private static readonly CodeKind[] DataCarrierKinds =
    [
        CodeKind.DomainEvent, CodeKind.ContractEvent, CodeKind.InputPart, CodeKind.OutputPart,
        CodeKind.TransportPart, CodeKind.PortPart, CodeKind.ReadModelDocument,
        CodeKind.TypedIdentifier, CodeKind.AggregateState, CodeKind.RuleTableRow, CodeKind.ProcessPart,
        CodeKind.AggregatePart,
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2061);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the architectural suffix analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var hasAggregateBase = HasAggregateRootBase(context.Compilation);
        context.RegisterSymbolAction(c => Analyze(c, scope, hasAggregateBase), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one named type against the suffix and folder rules.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="hasAggregateBase">True when the compilation graph declares an AggregateRoot base type.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, bool hasAggregateBase)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null)
        {
            return;
        }

        if (type.Locations.Length == 0 || !type.Locations[0].IsInSource)
        {
            return;
        }

        if (FirstFilePathOf(type) is not string file)
        {
            return;
        }

        // The *Port suffix is banned outright: a driven port is named for its closed role.
        if (type.Name.EndsWith("Port", StringComparison.Ordinal))
        {
            Report(context, scope, type, "*Port", "Ports/<Capability><Role>/");
            return;
        }

        var segments = file.Split('/', '\\');
        if (IndexOfSegment(segments, "Ports") is int portsIndex)
        {
            AnalyzeInPorts(context, scope, type, segments, portsIndex, hasAggregateBase);
            return;
        }

        // The optional read-model reader interface belongs in ReadModels/{Plural}/, not in Ports/.
        if (IsReadModelReaderInReadModels(type, segments))
        {
            return;
        }

        // A role-suffixed port interface outside Ports/ belongs in Ports/{Stem}/ inside
        // module projects; Platform and Kernel projects hold shared infrastructure/kernel
        // contracts and do not have a module Ports/ layer folder.
        var inPlatformOrKernel = (type.ContainingAssembly?.Name is { Length: > 0 } asmName
                && (asmName.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase)
                    || asmName.EndsWith(".Kernel", StringComparison.OrdinalIgnoreCase)))
            || segments.Any(segment =>
                segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Kernel", StringComparison.OrdinalIgnoreCase));

        if (!inPlatformOrKernel
            && type.TypeKind == TypeKind.Interface
            && TryPortStem(type.Name, out var stem, out var role))
        {
            Report(context, scope, type, $"*{role}", $"Ports/{stem}/");
            return;
        }

        if (ExpectedFolderOf(type) is not (string suffix, string folder))
        {
            return;
        }

        if (!SitsInFolder(type, folder))
        {
            Report(context, scope, type, suffix, folder);
        }
    }

    /// <summary>Reports the type once when it breaks a Ports folder rule.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="segments">The file path segments of the declaring file.</param>
    /// <param name="portsIndex">The index of the Ports segment in the path.</param>
    /// <param name="hasAggregateBase">True when the compilation graph declares an AggregateRoot base type.</param>
    private static void AnalyzeInPorts(
        SymbolAnalysisContext context,
        FileScope scope,
        INamedTypeSymbol type,
        string[] segments,
        int portsIndex,
        bool hasAggregateBase)
    {
        var afterPorts = DirectorySegmentsAfter(segments, portsIndex);
        var inModels = HasSegment(afterPorts, "Models");
        var inExactPortModels = afterPorts.Length == 2
            && afterPorts[1].Equals("Models", StringComparison.Ordinal);
        var hasAggregateParameter = HasAggregateRootParameter(type, hasAggregateBase);

        if (type.TypeKind != TypeKind.Interface)
        {
            // Every concrete signature type, including Options and Exception types, lives in
            // Ports/{Port}/Models/; no concrete type sits beside the interface in Ports/{Port}/.
            if (inExactPortModels)
            {
                if (hasAggregateParameter)
                {
                    Report(context, scope, type, "AggregateRoot parameter (remove it)", "Ports/<Capability><Role>/Models/");
                }

                return;
            }

            if (type.Name.EndsWith("Adapter", StringComparison.Ordinal))
            {
                Report(context, scope, type, "*Adapter", "Infrastructure/<Port>/");
            }
            else
            {
                Report(context, scope, type, "concrete signature type", "Ports/<Capability><Role>/Models/");
            }

            return;
        }

        if (inModels)
        {
            var modelsStem = StemOf(type.Name) ?? "<Capability><Role>";
            Report(context, scope, type, RoleSuffixOf(type) ?? "I<Capability><Role>", $"Ports/{modelsStem}/");
            return;
        }

        if (!TryStripInterfacePrefix(type.Name, out var stem))
        {
            Report(context, scope, type, "I<Capability><Role>", $"Ports/{type.Name}/");
            return;
        }

        if (!TryClosedRole(stem, out var role))
        {
            Report(context, scope, type, "I<Capability><Role>", "Ports/<Capability><Role>/");
            return;
        }

        if (afterPorts.Length != 1 || !afterPorts[0].Equals(stem, StringComparison.Ordinal))
        {
            Report(context, scope, type, $"*{role}", $"Ports/{stem}/");
            return;
        }

        if (hasAggregateParameter)
        {
            Report(context, scope, type, "AggregateRoot parameter (remove it)", $"Ports/{stem}/");
        }
    }

    /// <summary>Reports LS2061 on the type name, stating the detected layer, the type name, and the exact allowed suffixes for that layer.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="suffix">The suffix the message names.</param>
    /// <param name="folder">The folder the message names as the required home.</param>
    private static void Report(
        SymbolAnalysisContext context,
        FileScope scope,
        INamedTypeSymbol type,
        string suffix,
        string folder)
    {
        var layer = LayerOf(scope, type);
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2061,
            type.Locations[0],
            type.Name,
            layer.ToString(),
            suffix,
            folder,
            AllowedSuffixesForLayer(layer)));
    }

    /// <summary>Returns the detected layer of the type's reported file.</summary>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The detected layer.</returns>
    private static ArchitectureLayer LayerOf(FileScope scope, INamedTypeSymbol type) =>
        type.Locations.Length > 0 && type.Locations[0].IsInSource
            ? scope.LayerOf(type.Locations[0].SourceTree)
            : scope.LayerOf(type);

    /// <summary>Returns the exact architectural suffixes whose required home sits in the layer.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>The allowed suffixes for the layer, or none when no suffix of this rule has its home there.</returns>
    private static string AllowedSuffixesForLayer(ArchitectureLayer layer) => layer switch
    {
        ArchitectureLayer.Application => "*EventHandler, *ProcessOrchestrator, *ProcessState",
        ArchitectureLayer.ModuleApi => "*OperationHandler",
        ArchitectureLayer.Ports => $"I<Capability><Role> with Role in {PortRoleList}",
        ArchitectureLayer.Infrastructure => "*Adapter, *Configuration, *ModelConfiguration, *StoreConfiguration",
        ArchitectureLayer.ReadModels => "*ReadModel, I<Model>ReadModelReader",
        _ => "none",
    };

    /// <summary>Returns the first declaring file path of the type, or null when it has none.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The declaring file path, or null when none names a file.</returns>
    private static string? FirstFilePathOf(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (!string.IsNullOrEmpty(reference.SyntaxTree.FilePath))
            {
                return reference.SyntaxTree.FilePath;
            }
        }

        return null;
    }

    /// <summary>Returns the directory segments after the Ports segment, without the file name.</summary>
    /// <param name="segments">The file path segments.</param>
    /// <param name="portsIndex">The index of the Ports segment in the path.</param>
    /// <returns>The directory segments after Ports.</returns>
    private static string[] DirectorySegmentsAfter(string[] segments, int portsIndex)
    {
        var count = Math.Max(0, segments.Length - 1 - (portsIndex + 1));
        var after = new string[count];
        Array.Copy(segments, portsIndex + 1, after, 0, count);
        return after;
    }

    /// <summary>Returns true when the type is the optional I{Model}ReadModelReader interface inside ReadModels; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="segments">The file path segments of the declaring file.</param>
    /// <returns>True when the interface is a read-model reader in a ReadModels folder outside Infrastructure; otherwise false.</returns>
    private static bool IsReadModelReaderInReadModels(INamedTypeSymbol type, string[] segments)
    {
        if (type.TypeKind != TypeKind.Interface
            || !TryStripInterfacePrefix(type.Name, out var stem)
            || stem.Length <= "ReadModelReader".Length
            || !stem.EndsWith("ReadModelReader", StringComparison.Ordinal))
        {
            return false;
        }

        return HasSegment(segments, "ReadModels") && !HasSegment(segments, "Infrastructure");
    }

    /// <summary>Returns the interface stem and its closed role when the name is I{Capability}{Role}; otherwise false.</summary>
    /// <param name="name">The interface name under inspection.</param>
    /// <param name="stem">The interface stem without the I prefix.</param>
    /// <param name="role">The closed role suffix the stem ends with.</param>
    /// <returns>True when the name carries a closed port role; otherwise false.</returns>
    private static bool TryPortStem(string name, out string stem, out string role)
    {
        stem = string.Empty;
        role = string.Empty;
        return TryStripInterfacePrefix(name, out stem) && TryClosedRole(stem, out role);
    }

    /// <summary>Returns true when the name is I{Stem} with an uppercase stem start; otherwise false.</summary>
    /// <param name="name">The interface name under inspection.</param>
    /// <param name="stem">The name without the I prefix.</param>
    /// <returns>True when the name carries the interface prefix; otherwise false.</returns>
    private static bool TryStripInterfacePrefix(string name, out string stem)
    {
        stem = string.Empty;
        if (name.Length < 2
            || name[0] != 'I'
            || !char.IsUpper(name[1]))
        {
            return false;
        }

        stem = name.Substring(1);
        return true;
    }

    /// <summary>Returns the interface stem without the I prefix, or null when the name has none.</summary>
    /// <param name="name">The interface name under inspection.</param>
    /// <returns>The stem, or null when the name carries no interface prefix.</returns>
    private static string? StemOf(string name) =>
        TryStripInterfacePrefix(name, out var stem) ? stem : null;

    /// <summary>Returns the closed role suffix the stem ends with, when a capability precedes it.</summary>
    /// <param name="type">The interface under inspection.</param>
    /// <returns>The closed role suffix, or null when the stem ends with none.</returns>
    private static string? RoleSuffixOf(INamedTypeSymbol type)
    {
        if (!TryStripInterfacePrefix(type.Name, out var stem))
        {
            return null;
        }

        return TryClosedRole(stem, out var role) ? $"*{role}" : null;
    }

    /// <summary>Returns true when the stem ends with a closed port role after a capability; otherwise false.</summary>
    /// <param name="stem">The interface stem under inspection.</param>
    /// <param name="role">The closed role suffix the stem ends with.</param>
    /// <returns>True when the stem ends with a closed role; otherwise false.</returns>
    private static bool TryClosedRole(string stem, out string role)
    {
        foreach (var candidate in PortRoles)
        {
            if (stem.Length > candidate.Length
                && stem.EndsWith(candidate, StringComparison.Ordinal))
            {
                role = candidate;
                return true;
            }
        }

        role = string.Empty;
        return false;
    }

    /// <summary>Returns true when any method or constructor of the type takes an aggregate root parameter; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="hasAggregateBase">True when the compilation graph declares an AggregateRoot base type.</param>
    /// <returns>True when a parameter carries an aggregate root; otherwise false.</returns>
    private static bool HasAggregateRootParameter(INamedTypeSymbol type, bool hasAggregateBase)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol method)
            {
                foreach (var parameter in method.Parameters)
                {
                    if (ContainsAggregateRoot(parameter.Type, hasAggregateBase))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the parameter type is or carries an aggregate root; otherwise false.</summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <param name="hasAggregateBase">True when the compilation graph declares an AggregateRoot base type.</param>
    /// <returns>True when the type carries an aggregate root; otherwise false.</returns>
    private static bool ContainsAggregateRoot(ITypeSymbol type, bool hasAggregateBase)
    {
        if (type is IArrayTypeSymbol array)
        {
            return ContainsAggregateRoot(array.ElementType, hasAggregateBase);
        }

        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        if (Aggregates.IsRoot(named))
        {
            return true;
        }

        var definition = named.OriginalDefinition;
        if (definition.Name.Equals("AggregateRoot", StringComparison.Ordinal) && definition.Arity == 1)
        {
            return true;
        }

        if (!hasAggregateBase && IsDomainAggregateStandIn(named))
        {
            return true;
        }

        foreach (var argument in named.TypeArguments)
        {
            if (ContainsAggregateRoot(argument, hasAggregateBase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a data carrier by its folder or its code kind; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a declaring file sits in a data carrier folder or the kind reader reads a data kind; otherwise false.</returns>
    private static bool IsDataCarrier(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath ?? string.Empty).Split('/', '\\');
            foreach (var segment in segments)
            {
                if (DataCarrierFolders.Contains(segment, StringComparer.Ordinal))
                {
                    return true;
                }
            }
        }

        var kind = KindReader.KindOf(type, KindContext.Empty, type.ContainingAssembly?.Name);
        return kind is { } found && DataCarrierKinds.Contains(found);
    }

    /// <summary>Returns true when the type stands in for an aggregate root in a compilation without an AggregateRoot base; otherwise false.</summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <returns>True when a non-system Domain class or struct filed under a Domain folder carries no non-root ending and is no data carrier; otherwise false.</returns>
    private static bool IsDomainAggregateStandIn(INamedTypeSymbol type)
    {
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || type.IsStatic
            || IsDataCarrier(type)
            || type.ContainingNamespace.ToDisplayString().StartsWith("System", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var ending in NonRootNameEndings)
        {
            if (type.Name.EndsWith(ending, StringComparison.Ordinal))
            {
                return false;
            }
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath ?? string.Empty).Split('/', '\\');
            for (var index = 0; index + 2 < segments.Length; index++)
            {
                if (segments[index].Equals("Domain", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the compilation or any referenced assembly declares an AggregateRoot base type; otherwise false.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <returns>True when a real AggregateRoot base exists in the compilation graph.</returns>
    private static bool HasAggregateRootBase(Compilation compilation)
    {
        foreach (var symbol in compilation.GetSymbolsWithName("AggregateRoot", SymbolFilter.Type))
        {
            if (symbol is INamedTypeSymbol { Arity: 1 })
            {
                return true;
            }
        }

        foreach (var reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly
                && ContainsAggregateRootBase(assembly.GlobalNamespace))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the namespace subtree contains a generic AggregateRoot type with one type parameter; otherwise false.</summary>
    /// <param name="space">The namespace to inspect.</param>
    /// <returns>True when AggregateRoot with one type parameter is declared under the namespace.</returns>
    private static bool ContainsAggregateRootBase(INamespaceSymbol space)
    {
        foreach (var type in space.GetTypeMembers("AggregateRoot"))
        {
            if (type.Arity == 1)
            {
                return true;
            }
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            if (ContainsAggregateRootBase(child))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the architectural suffix the type carries and the folder it belongs in, or null when the type carries none.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The suffix and folder, or null when no architectural suffix applies.</returns>
    private static (string Suffix, string Folder)? ExpectedFolderOf(INamedTypeSymbol type)
    {
        var name = type.Name;
        var isClass = type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Struct;

        if (!isClass)
        {
            return null;
        }

        if (name.EndsWith("ProcessOrchestrator", StringComparison.Ordinal))
        {
            return ("*ProcessOrchestrator", "Application/Processes/<Process>/");
        }

        if (name.EndsWith("ProcessState", StringComparison.Ordinal))
        {
            return ("*ProcessState", "Application/Processes/<Process>/");
        }

        if (name.EndsWith("ModelConfiguration", StringComparison.Ordinal)
            || name.EndsWith("StoreConfiguration", StringComparison.Ordinal))
        {
            return ("*ModelConfiguration or *StoreConfiguration", "Infrastructure/Persistence/");
        }

        if (name.EndsWith("Configuration", StringComparison.Ordinal)
            && name.Length > "Configuration".Length
            && !Aggregates.IsRoot(type))
        {
            return ("*Configuration", "Infrastructure/Persistence/");
        }

        if (name.EndsWith("OperationHandler", StringComparison.Ordinal))
        {
            return ("*OperationHandler", "ModuleApi/<Aggregates>/<UseCase>/");
        }

        if (name.EndsWith("EventHandler", StringComparison.Ordinal))
        {
            return ("*EventHandler", "Application/Reactions/On<Event>/");
        }

        if (name.EndsWith("ReadModel", StringComparison.Ordinal))
        {
            return ("*ReadModel", "ReadModels/<Plural>/");
        }

        if (name.EndsWith("Adapter", StringComparison.Ordinal))
        {
            return ("*Adapter", "Infrastructure/<Port>/");
        }

        return null;
    }

    /// <summary>Returns true when the type's first source file sits in the expected folder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="folder">The expected folder marker the suffix maps to.</param>
    /// <returns>True when the file path holds the suffix home.</returns>
    private static bool SitsInFolder(INamedTypeSymbol type, string folder)
    {
        string? file = null;
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (!string.IsNullOrEmpty(reference.SyntaxTree.FilePath))
            {
                file = reference.SyntaxTree.FilePath;
                break;
            }
        }

        if (string.IsNullOrEmpty(file))
        {
            return true;
        }

        var segments = file!.Split('/', '\\');

        return folder switch
        {
            "Infrastructure/<Port>/" => IsAdapterFolder(segments),
            "ReadModels/<Plural>/" => HasSegment(segments, "ReadModels") && !HasSegment(segments, "Infrastructure"),
            "Application/Reactions/On<Event>/" => HasSegment(segments, "Reactions"),
            "ModuleApi/<Aggregates>/<UseCase>/" => HasSegment(segments, "ModuleApi"),
            "Application/Processes/<Process>/" => HasSegment(segments, "Processes"),
            "Infrastructure/Persistence/" => HasSegment(segments, "Infrastructure") && HasSegment(segments, "Persistence"),
            _ => true,
        };
    }

    /// <summary>Returns true when the path holds an Infrastructure adapter folder: below Infrastructure but outside Persistence, Messaging and Pipeline; otherwise false.</summary>
    /// <param name="segments">The file path segments.</param>
    /// <returns>True when an adapter folder holds the file.</returns>
    private static bool IsAdapterFolder(string[] segments)
    {
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index].Equals("Infrastructure", StringComparison.Ordinal))
            {
                return !segments[index + 1].Equals("Persistence", StringComparison.Ordinal)
                    && !segments[index + 1].Equals("Messaging", StringComparison.Ordinal)
                    && !segments[index + 1].Equals("Pipeline", StringComparison.Ordinal);
            }
        }

        return false;
    }

    /// <summary>Returns the index of the first path segment equal to the folder, or null when absent.</summary>
    /// <param name="segments">The file path segments.</param>
    /// <param name="folder">The folder segment to find.</param>
    /// <returns>The segment index, or null when the segment is absent.</returns>
    private static int? IndexOfSegment(string[] segments, string folder)
    {
        for (var index = 0; index < segments.Length; index++)
        {
            if (segments[index].Equals(folder, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>Returns true when the path holds the folder segment; otherwise false.</summary>
    /// <param name="segments">The file path segments.</param>
    /// <param name="folder">The folder segment to find.</param>
    /// <returns>True when the segment is present.</returns>
    private static bool HasSegment(string[] segments, string folder)
    {
        foreach (var segment in segments)
        {
            if (segment.Equals(folder, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
