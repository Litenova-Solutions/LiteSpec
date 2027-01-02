using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2111: forbids Domain, Kernel, Rulebooks, ValueObject, closed-code, and TypedId types on WebApi wire models, Application carriers, and Contracts messages.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CarrierDomainLeakAnalyzer : LayerAnalyzer
{
    /// <summary>LiteBus message interfaces that identify an Application or Contracts carrier.</summary>
    private static readonly ImmutableHashSet<string> MessageInterfaces = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ICommand",
        "IQuery",
        "IStreamQuery",
        "IMessage",
        "IReadOnlyMessage",
        "IProducesResult",
        "IStreamProducesResult",
        "IEvent");

    /// <summary>Non-carrier WebApi/Host infrastructure interfaces exempted from carrier inspection.</summary>
    private static readonly ImmutableHashSet<string> ExemptBoundaryInterfaces = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "IEndpoint",
        "IFaultRefusalClassifier",
        "IOpenApiSchemaTransformer",
        "IExceptionHandler",
        "IEndpointFilter");

    /// <summary>Suffixes identifying non-carrier behavioral types inside Application.</summary>
    private static readonly string[] NonCarrierApplicationSuffixes =
    [
        "Handler",
        "Validator",
        "Orchestrator",
        "Projection",
        "Reaction",
        "Job",
        "Worker",
        "Policy",
        "Calculator",
        "Builder",
        "Evaluator",
        "Aggregator",
        "Mapper",
        "Mappings",
        "Adapter",
        "Client",
        "Service",
        "Seeder",
        "Catalog",
        "Extensions",
        "Permissions",
        "RefusalCodes",
        "Options",
    ];

    /// <summary>Suffixes identifying HTTP wire DTOs inside Host projects.</summary>
    private static readonly string[] HostWireSuffixes =
    [
        "Request",
        "Response",
        "Dto",
        "View",
        "Item",
        "Row",
        "Line",
        "Payload",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2111);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application
        || layer == ArchitectureLayer.WebApi
        || layer == ArchitectureLayer.Mcp
        || layer == ArchitectureLayer.None;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        var isHostAssembly = IsHostAssembly(assemblyName);

        context.RegisterSymbolAction(c => AnalyzeType(c, scope, map, isHostAssembly), SymbolKind.NamedType);
    }

    /// <summary>Inspects one named type when it acts as a WebApi wire model, Application carrier, or Contracts message.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The file scope filter for this analyzer.</param>
    /// <param name="map">The architectural code map.</param>
    /// <param name="isHostAssembly">True when the compilation builds a Host composition assembly.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope, CodeMap map, bool isHostAssembly)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsStatic || type.IsImplicitlyDeclared || type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return;
        }

        if (CodeMap.SourceFileOf(type, context.Compilation) is not string file)
        {
            return;
        }

        var layer = map.LayerOf(file);
        if (!IsCarrierType(type, layer, file, isHostAssembly))
        {
            return;
        }

        foreach (var member in type.GetMembers())
        {
            if (member is not IPropertySymbol property
                || property.IsStatic
                || property.IsImplicitlyDeclared
                || property.DeclaredAccessibility != Accessibility.Public)
            {
                continue;
            }

            InspectPropertyType(context, type, property, map);
        }
    }

    /// <summary>Checks every named type referenced by a carrier property's type expression.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="carrier">The carrier type declaring the property.</param>
    /// <param name="property">The public property under inspection.</param>
    /// <param name="map">The architectural code map.</param>
    private static void InspectPropertyType(
        SymbolAnalysisContext context,
        INamedTypeSymbol carrier,
        IPropertySymbol property,
        CodeMap map)
    {
        var leafTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        CollectLeafTypes(property.Type, leafTypes);

        foreach (var candidate in leafTypes)
        {
            if (ForbiddenReason(candidate, map, context.Compilation) is not string reason)
            {
                continue;
            }

            var location = property.Locations.FirstOrDefault(l => l.IsInSource) ?? carrier.Locations[0];
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2111,
                location,
                carrier.Name,
                property.Name,
                candidate.Name,
                reason));
        }
    }

    /// <summary>Collects all named types within a type expression, unwrapping arrays, pointers, tuples, and generic arguments.</summary>
    /// <param name="type">The property type to inspect.</param>
    /// <param name="into">Target set collecting unwrapped named types.</param>
    private static void CollectLeafTypes(ITypeSymbol? type, HashSet<INamedTypeSymbol> into)
    {
        switch (type)
        {
            case null:
            case ITypeParameterSymbol:
                return;
            case IArrayTypeSymbol array:
                CollectLeafTypes(array.ElementType, into);
                return;
            case IPointerTypeSymbol pointer:
                CollectLeafTypes(pointer.PointedAtType, into);
                return;
            case INamedTypeSymbol named:
                if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
                    || IsBclCollectionOrTuple(named))
                {
                    foreach (var argument in named.TypeArguments)
                    {
                        CollectLeafTypes(argument, into);
                    }

                    return;
                }

                into.Add(named.OriginalDefinition);
                foreach (var argument in named.TypeArguments)
                {
                    CollectLeafTypes(argument, into);
                }

                return;
            default:
                return;
        }
    }

    /// <summary>Returns why <paramref name="type" /> may not appear on a carrier property, or null when allowed.</summary>
    /// <param name="type">The candidate property type.</param>
    /// <param name="map">The architectural code map.</param>
    /// <param name="compilation">The current compilation.</param>
    /// <returns>The human-readable reason clause, or null when clean.</returns>
    private static string? ForbiddenReason(INamedTypeSymbol type, CodeMap map, Compilation compilation)
    {
        if (IsSystemOrBcl(type))
        {
            return null;
        }

        if (Aggregates.IsRoot(type))
        {
            return "which is an aggregate root";
        }

        if (Aggregates.IsEntity(type))
        {
            return "which is a Domain entity";
        }

        if (ImplementsInterface(type, "IDomainState"))
        {
            return "which is a Domain state";
        }

        if (ImplementsInterface(type, "IDomainEvent"))
        {
            return "which is a Domain event";
        }

        if (ImplementsAnyInterface(type, "ITypedId", "IEntityId", "IPersistedEntityId"))
        {
            return "which is a strongly-typed Domain identifier (use Guid on carriers and wire DTOs)";
        }

        if (ImplementsAnyInterface(type, "IValueObject", "IClosedCode", "IClosedCodeFactory", "IClosedCodeValue"))
        {
            return "which is a Domain value object or closed code";
        }

        if (global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsRulebookType(type, compilation))
        {
            return "which lives in the Rulebooks layer";
        }

        if (map.ReferencedLayer(type, compilation) == ArchitectureLayer.Domain)
        {
            return "which lives in the Domain layer";
        }

        if (IsKernelAssembly(type.ContainingAssembly?.Name))
        {
            return "which lives in the Kernel or LiteDomain layer";
        }

        return null;
    }

    /// <summary>Returns true when <paramref name="type" /> is a carrier or HTTP wire DTO subject to LS2111.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <param name="layer">The architectural layer of its declaring file.</param>
    /// <param name="file">The source file path.</param>
    /// <param name="isHostAssembly">True when the compilation builds a Host composition assembly.</param>
    /// <returns>True when the type's properties must stay free of Domain, Kernel, Rulebooks, ValueObject, and TypedId types.</returns>
    private static bool IsCarrierType(INamedTypeSymbol type, ArchitectureLayer layer, string file, bool isHostAssembly)
    {
        if (IsDomainException(type)
            || ImplementsAnyInterface(type, "ITypedId", "IEntityId", "IPersistedEntityId", "IValueObject", "IClosedCode", "IClosedCodeValue", "IDomainEvent", "IDomainState", "IAggregateRoot", "IEntity"))
        {
            return false;
        }

        if (layer == ArchitectureLayer.WebApi || layer == ArchitectureLayer.Mcp)
        {
            return !IsBoundaryInfrastructureType(type);
        }

        if (layer == ArchitectureLayer.None)
        {
            if (!isHostAssembly && !file.Replace('\\', '/').Contains("/Hosts/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (IsBoundaryInfrastructureType(type))
            {
                return false;
            }

            return EndsWithAny(type.Name, HostWireSuffixes);
        }

        // Application layer (including sibling *.Contracts projects).
        if (ImplementsAnyMessageInterface(type))
        {
            return true;
        }

        if (EndsWithAny(type.Name, NonCarrierApplicationSuffixes)
            || ImplementsBehaviorInterface(type))
        {
            return false;
        }

        if (CodeMap.IsContracts(file) || CodeMap.IsContractsAssembly(type.ContainingAssembly?.Name ?? string.Empty))
        {
            return true;
        }

        return IsApplicationCarrierName(type.Name);
    }

    /// <summary>Returns true when the type is an endpoint, classifier, schema transformer, or other WebApi plumbing class rather than a wire DTO.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type is transport plumbing rather than a data carrier.</returns>
    private static bool IsBoundaryInfrastructureType(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("Endpoint", StringComparison.Ordinal)
            || type.Name.EndsWith("Endpoints", StringComparison.Ordinal)
            || type.Name.EndsWith("Extensions", StringComparison.Ordinal)
            || type.Name.EndsWith("Classifier", StringComparison.Ordinal)
            || type.Name.EndsWith("Transformer", StringComparison.Ordinal)
            || type.Name.EndsWith("Provider", StringComparison.Ordinal)
            || type.Name.EndsWith("Middleware", StringComparison.Ordinal)
            || type.Name.EndsWith("Config", StringComparison.Ordinal)
            || type.Name.EndsWith("Seeder", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (ExemptBoundaryInterfaces.Contains(iface.Name)
                || iface.Name.EndsWith("Endpoint", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements a LiteBus message contract interface.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type is a command, query, operation, message, or event carrier.</returns>
    private static bool ImplementsAnyMessageInterface(INamedTypeSymbol type)
    {
        foreach (var iface in type.AllInterfaces)
        {
            if (MessageInterfaces.Contains(iface.Name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements a handler, validator, background service, or mediator behavior interface.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type is a behavioral component rather than a data carrier.</returns>
    private static bool ImplementsBehaviorInterface(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("BackgroundService", StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (iface.Name.EndsWith("Handler", StringComparison.Ordinal)
                || iface.Name.EndsWith("Validator", StringComparison.Ordinal)
                || iface.Name.Equals("IHostedService", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a type name inside Application follows carrier/result/item DTO naming.</summary>
    /// <param name="name">The simple type name.</param>
    /// <returns>True when the name represents a command, query, operation, result, or nested carrier payload.</returns>
    private static bool IsApplicationCarrierName(string name) =>
        name.Contains("CommandResult", StringComparison.Ordinal)
        || name.Contains("QueryResult", StringComparison.Ordinal)
        || name.Contains("OperationResult", StringComparison.Ordinal)
        || name.Contains("CommandItem", StringComparison.Ordinal)
        || name.Contains("CommandLine", StringComparison.Ordinal)
        || name.Contains("QueryItem", StringComparison.Ordinal)
        || name.Contains("QueryLine", StringComparison.Ordinal)
        || name.EndsWith("Command", StringComparison.Ordinal)
        || name.EndsWith("Query", StringComparison.Ordinal)
        || name.EndsWith("Operation", StringComparison.Ordinal)
        || name.EndsWith("IntegrationEvent", StringComparison.Ordinal)
        || name.EndsWith("ModuleEvent", StringComparison.Ordinal)
        || name.EndsWith("Dto", StringComparison.Ordinal)
        || name.EndsWith("Input", StringComparison.Ordinal)
        || name.EndsWith("Output", StringComparison.Ordinal)
        || name.EndsWith("Data", StringComparison.Ordinal)
        || name.EndsWith("Row", StringComparison.Ordinal)
        || name.EndsWith("Line", StringComparison.Ordinal)
        || name.EndsWith("Item", StringComparison.Ordinal)
        || name.EndsWith("Summary", StringComparison.Ordinal);

    /// <summary>Returns true when <paramref name="type" /> is a BCL collection or ValueTuple wrapper whose type arguments should be unwrapped.</summary>
    /// <param name="type">The named type under inspection.</param>
    /// <returns>True when the type is a generic System collection or tuple wrapper.</returns>
    private static bool IsBclCollectionOrTuple(INamedTypeSymbol type)
    {
        if (!type.IsGenericType)
        {
            return false;
        }

        var ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return ns.Equals("System", StringComparison.Ordinal)
            || ns.StartsWith("System.Collections", StringComparison.Ordinal);
    }

    /// <summary>Returns true when <paramref name="type" /> belongs to System or Microsoft BCL namespaces.</summary>
    /// <param name="type">The named type under inspection.</param>
    /// <returns>True when the type is a BCL primitive or standard library type.</returns>
    private static bool IsSystemOrBcl(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return ns.Equals("System", StringComparison.Ordinal)
            || ns.StartsWith("System.", StringComparison.Ordinal)
            || ns.StartsWith("Microsoft.AspNetCore.Http", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the assembly name belongs to a Host composition project.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>True for *.WebApi, *.Api, *.Host, or *.Worker assemblies.</returns>
    private static bool IsHostAssembly(string assemblyName) =>
        assemblyName.EndsWith(".WebApi", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Api", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Host", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Worker", StringComparison.Ordinal);

    /// <summary>Returns true when the assembly is the business kernel or LiteDomain.</summary>
    /// <param name="assemblyName">The assembly name, or null.</param>
    /// <returns>True when the assembly is Kernel or LiteDomain.</returns>
    private static bool IsKernelAssembly(string? assemblyName) =>
        !string.IsNullOrEmpty(assemblyName)
        && (assemblyName!.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
            || assemblyName.Equals("LiteDomain", StringComparison.Ordinal)
            || assemblyName.Equals("LiteDomain.LitePersist", StringComparison.Ordinal));

    /// <summary>Returns true when the type is or derives from <c>DomainException</c>.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type is a domain exception.</returns>
    private static bool IsDomainException(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("DomainException", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is or implements the named interface.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <param name="interfaceName">The simple interface name.</param>
    /// <returns>True when the type matches or implements the interface.</returns>
    private static bool ImplementsInterface(INamedTypeSymbol type, string interfaceName)
    {
        if (type.Name.Equals(interfaceName, StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (iface.Name.Equals(interfaceName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is or implements any of the named interfaces.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <param name="names">Candidate simple interface names.</param>
    /// <returns>True when any interface matches.</returns>
    private static bool ImplementsAnyInterface(INamedTypeSymbol type, params string[] names)
    {
        foreach (var name in names)
        {
            if (ImplementsInterface(type, name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when <paramref name="name" /> ends with any suffix in <paramref name="suffixes" />.</summary>
    /// <param name="name">The type name.</param>
    /// <param name="suffixes">Candidate suffixes.</param>
    /// <returns>True when any suffix matches.</returns>
    private static bool EndsWithAny(string name, string[] suffixes)
    {
        foreach (var suffix in suffixes)
        {
            if (name.EndsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
