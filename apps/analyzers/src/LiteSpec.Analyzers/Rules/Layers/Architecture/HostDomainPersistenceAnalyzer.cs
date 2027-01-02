using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2106: forbids persistence maps and domain entities inside Host composition projects.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HostDomainPersistenceAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2106);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => true;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        var assemblyIsHost = IsHostAssembly(assemblyName);

        context.RegisterSymbolAction(c =>
        {
            var type = (INamedTypeSymbol)c.Symbol;
            if (type.TypeKind != TypeKind.Class || type.IsImplicitlyDeclared)
            {
                return;
            }

            if (!IsHostSourceType(type, assemblyIsHost))
            {
                return;
            }

            var forbidden = FindForbiddenContract(type);
            if (forbidden is null)
            {
                return;
            }

            var location = type.Locations.FirstOrDefault(l => l.IsInSource);
            if (location is not null)
            {
                c.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2106,
                    location,
                    type.Name,
                    forbidden));
            }
        }, SymbolKind.NamedType);
    }

    /// <summary>Returns true when the assembly name represents a Host composition project.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>True for *.WebApi, *.Api, *.Host, or *.Worker assemblies.</returns>
    private static bool IsHostAssembly(string assemblyName) =>
        assemblyName.EndsWith(".WebApi", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Api", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Host", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Worker", StringComparison.Ordinal);

    /// <summary>Returns true when the type sits inside a Host project and outside Modules/.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="assemblyIsHost">Whether the compilation assembly name is a Host project.</param>
    /// <returns>True when the type belongs to a Host project.</returns>
    private static bool IsHostSourceType(INamedTypeSymbol type, bool assemblyIsHost)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = (reference.SyntaxTree.FilePath ?? string.Empty).Replace('\\', '/');
            if (path.Contains("/Modules/", StringComparison.OrdinalIgnoreCase)
                || path.Contains("/Kernel/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (assemblyIsHost || path.Contains("/Hosts/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the forbidden persistence map or entity contract implemented by the type, or null.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>The forbidden contract name, or null when clean.</returns>
    private static string? FindForbiddenContract(INamedTypeSymbol type)
    {
        if (Aggregates.IsRoot(type))
        {
            return "AggregateRoot<T>";
        }

        if (Aggregates.IsEntity(type))
        {
            return "Entity<T>";
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (iface.Name.Equals("IDocumentMap", StringComparison.Ordinal) && iface.Arity == 1)
            {
                return "IDocumentMap<T>";
            }

            if (iface.Name.Equals("ITableMap", StringComparison.Ordinal) && iface.Arity == 1)
            {
                return "ITableMap<T>";
            }

            if (iface.Name.Equals("IAggregateRoot", StringComparison.Ordinal))
            {
                return "IAggregateRoot";
            }

            if (iface.Name.Equals("IEntity", StringComparison.Ordinal))
            {
                return "IEntity";
            }
        }

        return null;
    }
}
