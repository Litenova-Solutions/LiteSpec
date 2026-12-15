using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1026: the shared Kernel contracts AggregateRoot, Entity, IDomainEvent, DomainException and Money are declared once in the Kernel assembly and referenced by modules.</summary>
/// <follows>litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class KernelContractOwnershipAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1026);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to production layers; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the kernel contract ownership analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        context.RegisterSymbolAction(symbol => Analyze(symbol, scope, assemblyName), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one named type declared in production code.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="assemblyName">The assembly name that names the module or modules project.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, string assemblyName)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;

        if (type.DeclaringSyntaxReferences.Length == 0
            || type.ContainingType is not null
            || !IsKernelContract(type)
            || IsKernelAssembly(assemblyName)
            || IsInKernelFolder(type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1026, type.Locations[0], type.Name));
    }

    /// <summary>Returns true when the type is one of the shared Kernel contracts; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is AggregateRoot or Entity with one type parameter, IDomainEvent, DomainException, or Money; otherwise false.</returns>
    private static bool IsKernelContract(INamedTypeSymbol type) => type.Name switch
    {
        "AggregateRoot" => type.Arity == 1 && type.TypeKind == TypeKind.Class,
        "Entity" => type.Arity == 1 && type.TypeKind == TypeKind.Class,
        "IDomainEvent" => type.Arity == 0 && type.TypeKind == TypeKind.Interface,
        "DomainException" => type.Arity == 0 && type.TypeKind == TypeKind.Class,
        "Money" => type.Arity == 0 && (type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Struct),
        _ => false,
    };

    /// <summary>Returns true when a segment of the assembly name is Kernel; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name that names the module or modules project.</param>
    /// <returns>True when the compilation is the Kernel assembly; otherwise false.</returns>
    private static bool IsKernelAssembly(string assemblyName)
    {
        foreach (var segment in assemblyName.Split('.'))
        {
            if (segment.Equals("Kernel", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a folder segment of the declaring file names the Kernel project; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a path segment is Kernel or ends with .Kernel; otherwise false.</returns>
    private static bool IsInKernelFolder(INamedTypeSymbol type)
    {
        var path = type.Locations[0].SourceTree?.FilePath;

        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        foreach (var segment in path!.Split('/', '\\'))
        {
            if (segment.Equals("Kernel", StringComparison.Ordinal)
                || segment.EndsWith(".Kernel", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
