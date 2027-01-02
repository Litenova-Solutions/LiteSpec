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

/// <summary>LS2018: an Application, Ports, ReadModels, WebApi, ModuleApi, or Mcp file names no type outside its layer, and a Domain file names no ReadModels type. A WebApi, ModuleApi, or Mcp file names no Rulebooks, Domain, Kernel, ITypedId, IValueObject, closed-code, or Application result type (only an IFaultRefusalClassifier in WebApi may reference DomainException). A Ports file names no ReadModels type, read database context, database context, or Entity Framework Core type, and may name a module-wide generated refusal-code catalog in Application/Refusals.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LayerDirectionAnalyzer : LayerAnalyzer
{
    /// <summary>The simple names of the mediators a ReadModels file never holds.</summary>
    private static readonly ImmutableHashSet<string> MediatorNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ICommandMediator",
        "ICommandBatchMediator",
        "IQueryMediator",
        "IMessageMediator",
        "IEventMediator");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2018);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain || layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Ports || layer == ArchitectureLayer.ReadModels || layer == ArchitectureLayer.WebApi || layer == ArchitectureLayer.ModuleApi || layer == ArchitectureLayer.Mcp;

    /// <summary>
    ///     Registers the analysis actions for the layer direction analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope, map), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
    }

    /// <summary>Analyzes the name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void AnalyzeName(SyntaxNodeAnalysisContext context, FileScope scope, CodeMap map)
    {
        var node = (SimpleNameSyntax)context.Node;
        if (!scope.AppliesTo(node.SyntaxTree))
        {
            return;
        }

        var source = scope.LayerOf(node.SyntaxTree);
        var sourceModule = map.ModuleOf(node.SyntaxTree.FilePath);
        if (References.IsSkippedSyntactically(node))
        {
            return;
        }

        var directSymbol = References.GetSymbol(context, node);
        var isTypeReference = directSymbol is ITypeSymbol;
        var isRefusalClassifier = IsContainingRefusalClassifier(context);
        if (!References.TryResolve(context, node, type => ViolationOf(type, source, sourceModule, map, context.Compilation, isTypeReference, isRefusalClassifier) is not null, out var name, out var type)
            || type is null
            || ViolationOf(type, source, sourceModule, map, context.Compilation, isTypeReference, isRefusalClassifier) is not string reason)
        {
            return;
        }

        if ((source == ArchitectureLayer.Application || source == ArchitectureLayer.WebApi || source == ArchitectureLayer.ModuleApi || source == ArchitectureLayer.Mcp)
            && map.ReferencedLayer(type, context.Compilation) == ArchitectureLayer.Infrastructure
            && IsAggregateDocument(type, context.Compilation))
        {
            reason += ". Query the aggregate type through IQuerySession or DbContext instead of naming the Infrastructure document type.";
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2018, node.Identifier.GetLocation(), source, name, reason));
    }

    /// <summary>Returns why the layer may not name the type, or null when it may.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="source">The architecture layer the file belongs to.</param>
    /// <param name="sourceModule">The module folder holding the file, or null when no module does.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="isTypeReference">True when the syntax node names a type directly rather than a member accessed on an inferred result value.</param>
    /// <param name="isRefusalClassifier">True when the syntax node sits inside a type implementing <c>IFaultRefusalClassifier</c>.</param>
    /// <returns>The reason clause, or null when the layer may name the type.</returns>
    private static string? ViolationOf(INamedTypeSymbol type, ArchitectureLayer source, string? sourceModule, CodeMap map, Compilation compilation, bool isTypeReference, bool isRefusalClassifier)
    {
        if (source == ArchitectureLayer.Domain)
        {
            if (map.ReferencedLayer(type, compilation) == ArchitectureLayer.ReadModels)
            {
                return "which lives in the ReadModels layer";
            }

            return null;
        }

        if (source == ArchitectureLayer.ReadModels)
        {
            return ReadModelsViolationOf(type, sourceModule, map, compilation);
        }

        if (source == ArchitectureLayer.Application)
        {
            if (IsPlatform(type) || IsModuleOptions(type, compilation))
            {
                return null;
            }

            // Application calls the module ports, so a Ports type stays allowed beside Domain and Application types.
            var layer = map.ReferencedLayer(type, compilation);
            if (layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.WebApi || layer == ArchitectureLayer.ModuleApi || layer == ArchitectureLayer.Mcp)
            {
                return "which lives in the " + layer + " layer";
            }

            if (type.Name.Equals("HttpContext", StringComparison.Ordinal))
            {
                return "which is an HttpContext";
            }

            if (IsAspNetCore(type.ContainingNamespace))
            {
                return "which is an ASP.NET Core type";
            }

            return null;
        }

        if (source == ArchitectureLayer.Ports)
        {
            if (IsPlatform(type) || IsRefusalCodeCatalog(type, compilation))
            {
                return null;
            }

            if (type.Name.Equals("IReadDbContext", StringComparison.Ordinal))
            {
                return "which is a read database context";
            }

            if (IsDbContext(type))
            {
                return "which is a database context";
            }

            if (IsEntityFrameworkCore(type.ContainingNamespace))
            {
                return "which is an Entity Framework Core type";
            }

            var portLayer = map.ReferencedLayer(type, compilation);
            if (portLayer == ArchitectureLayer.Application || portLayer == ArchitectureLayer.Infrastructure || portLayer == ArchitectureLayer.ReadModels || portLayer == ArchitectureLayer.WebApi || portLayer == ArchitectureLayer.ModuleApi || portLayer == ArchitectureLayer.Mcp)
            {
                return "which lives in the " + portLayer + " layer";
            }

            if (type.Name.Equals("HttpContext", StringComparison.Ordinal))
            {
                return "which is an HttpContext";
            }

            if (IsAspNetCore(type.ContainingNamespace))
            {
                return "which is an ASP.NET Core type";
            }

            return null;
        }

        // The remaining sources are the boundary adapter layers, WebApi, ModuleApi, and Mcp, which follow the same inward direction rules.
        if (IsPlatform(type) || IsModuleOptions(type, compilation))
        {
            // WebApi, ModuleApi, and Mcp compile against the platform and module-root Options contracts.
            return null;
        }

        if (source == ArchitectureLayer.ModuleApi)
        {
            if (type.Name.Equals("HttpContext", StringComparison.Ordinal))
            {
                return "which is an HttpContext";
            }

            if (IsAspNetCore(type.ContainingNamespace))
            {
                return "which is an ASP.NET Core type";
            }
        }

        if (type.Name.EndsWith("Repository", StringComparison.Ordinal))
        {
            return "which is a repository";
        }

        if (global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsRulebookType(type, compilation))
        {
            return "which lives in the Rulebooks layer";
        }

        if (isTypeReference
            && (type.Name.EndsWith("CommandResult", StringComparison.Ordinal)
                || type.Name.EndsWith("QueryResult", StringComparison.Ordinal))
            && map.ReferencedLayer(type, compilation) == ArchitectureLayer.Application)
        {
            return "which is an Application result type; return the boundary response or operation result type instead";
        }

        var target = map.ReferencedLayer(type, compilation);
        if (target == ArchitectureLayer.ReadModels)
        {
            return "which lives in the ReadModels layer";
        }

        if (source == ArchitectureLayer.ModuleApi && (target == ArchitectureLayer.WebApi || target == ArchitectureLayer.Mcp))
        {
            return "which lives in the " + target + " layer";
        }

        if ((source == ArchitectureLayer.WebApi || source == ArchitectureLayer.Mcp) && target == ArchitectureLayer.ModuleApi)
        {
            return "which lives in the ModuleApi layer";
        }

        if (target == ArchitectureLayer.Infrastructure || target == ArchitectureLayer.Ports)
        {
            return "which lives in the " + target + " layer";
        }

        if (isRefusalClassifier && IsDomainExceptionType(type))
        {
            return null;
        }

        if (ImplementsTypedId(type))
        {
            return "which is a typed Domain identifier; use Guid at WebApi, ModuleApi, and Mcp boundaries";
        }

        if (ImplementsValueObjectOrClosedCode(type))
        {
            return "which is a Domain value object or closed code; use CLR wire primitives at WebApi, ModuleApi, and Mcp boundaries";
        }

        if (target == ArchitectureLayer.Domain)
        {
            return "which lives in the Domain layer";
        }

        if (IsKernelAssembly(type.ContainingAssembly?.Name))
        {
            return "which lives in the Kernel or LiteDomain layer; keep WebApi, ModuleApi, and Mcp on CLR primitives";
        }

        return null;
    }

    /// <summary>Returns why a ReadModels file may not name the type, or null when it may. A ReadModels file names Kernel values, Contracts identifiers and consumed events, its own module's Domain events and closed-set values, and LiteBus projection abstractions.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="sourceModule">The module folder holding the file, or null when no module does.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The reason clause, or null when the ReadModels file may name the type.</returns>
    private static string? ReadModelsViolationOf(INamedTypeSymbol type, string? sourceModule, CodeMap map, Compilation compilation)
    {
        if (IsPlatform(type) || IsKernel(type, map, compilation) || IsProjectionAbstraction(type))
        {
            return null;
        }

        if (MediatorNames.Contains(type.Name))
        {
            return "which is a mediator";
        }

        if (type.Name.EndsWith("Repository", StringComparison.Ordinal))
        {
            return "which is a repository";
        }

        if (type.Name.Equals("IReadDbContext", StringComparison.Ordinal))
        {
            return "which is a read database context";
        }

        if (type.Name.Equals("HttpContext", StringComparison.Ordinal))
        {
            return "which is an HttpContext";
        }

        if (IsAspNetCore(type.ContainingNamespace))
        {
            return "which is an ASP.NET Core type";
        }

        var target = map.ReferencedLayer(type, compilation);
        switch (target)
        {
            case ArchitectureLayer.None:
                return null;
            case ArchitectureLayer.ReadModels:
            case ArchitectureLayer.Domain:
                return ReferenceOutsideModule(type, sourceModule, map, compilation, target);
            case ArchitectureLayer.Application:
                if (CodeMap.SourceFileOf(type, compilation) is string file && CodeMap.IsContracts(file))
                {
                    return null;
                }

                return "which lives in the Application layer";
            default:
                return "which lives in the " + target + " layer";
        }
    }

    /// <summary>Returns why a ReadModels file may not name a ReadModels or Domain type outside its own module, or null when the type belongs to the file's module.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="sourceModule">The module folder holding the file, or null when no module does.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="target">The architecture layer the type belongs to.</param>
    /// <returns>The reason clause, or null when the type belongs to the file's module.</returns>
    private static string? ReferenceOutsideModule(INamedTypeSymbol type, string? sourceModule, CodeMap map, Compilation compilation, ArchitectureLayer target)
    {
        var home = CodeMap.SourceFileOf(type, compilation) is string file ? map.ModuleOf(file) : null;
        if (string.Equals(home, sourceModule, StringComparison.Ordinal))
        {
            return null;
        }

        return "which lives in the " + target + " layer of another module";
    }

    /// <summary>Returns true when the type is a LiteBus projection abstraction; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the namespace starts with LiteBus.Projections.</returns>
    private static bool IsProjectionAbstraction(INamedTypeSymbol type)
    {
        var name = type.ContainingNamespace?.ToDisplayString();
        return !string.IsNullOrEmpty(name)
            && (name!.Equals("LiteBus.Projections", StringComparison.Ordinal)
                || name.StartsWith("LiteBus.Projections.", StringComparison.Ordinal));
    }

    /// <summary>Returns true when the type is a stored document of an aggregate: its name ends in Document and the compilation declares the aggregate root; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the type documents an aggregate the compilation declares.</returns>
    private static bool IsAggregateDocument(INamedTypeSymbol type, Compilation compilation)
    {
        const string suffix = "Document";
        if (!type.Name.EndsWith(suffix, StringComparison.Ordinal) || type.Name.Length == suffix.Length)
        {
            return false;
        }

        var aggregate = type.Name.Substring(0, type.Name.Length - suffix.Length);
        foreach (var symbol in compilation.GetSymbolsWithName(aggregate, SymbolFilter.Type))
        {
            if (symbol is INamedTypeSymbol candidate && Aggregates.IsRoot(candidate))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the enclosing type implements <c>IFaultRefusalClassifier</c>; otherwise false.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <returns>True when the containing type classifies faults into refusals.</returns>
    private static bool IsContainingRefusalClassifier(SyntaxNodeAnalysisContext context)
    {
        for (var current = context.ContainingSymbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                foreach (var iface in type.AllInterfaces)
                {
                    if (iface.Name.Equals("IFaultRefusalClassifier", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is <c>DomainException</c> or derives from it; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a domain exception base or subclass.</returns>
    private static bool IsDomainExceptionType(INamedTypeSymbol type)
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

    /// <summary>Returns true when the type implements <c>ITypedId</c>, <c>IEntityId</c>, or <c>IPersistedEntityId</c>; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a strongly-typed domain identifier.</returns>
    private static bool ImplementsTypedId(INamedTypeSymbol type)
    {
        if (type.Name is "ITypedId" or "IEntityId" or "IPersistedEntityId")
        {
            return true;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (iface.Name is "ITypedId" or "IEntityId" or "IPersistedEntityId")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements <c>IValueObject</c>, <c>IClosedCode</c>, or <c>IClosedCodeValue</c>; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a domain value object or closed code.</returns>
    private static bool ImplementsValueObjectOrClosedCode(INamedTypeSymbol type)
    {
        if (type.Name is "IValueObject" or "IClosedCode" or "IClosedCodeFactory" or "IClosedCodeValue")
        {
            return true;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (iface.Name is "IValueObject" or "IClosedCode" or "IClosedCodeFactory" or "IClosedCodeValue")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type lives in the Kernel; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the type lives in the Kernel.</returns>
    private static bool IsKernel(INamedTypeSymbol type, CodeMap map, Compilation compilation) =>
        (CodeMap.SourceFileOf(type, compilation) is string file && map.ModuleOf(file) is null)
        || IsKernelAssembly(type.ContainingAssembly?.Name);

    /// <summary>Returns true when the type is a module-root Options class under an Options/ folder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose source trees place the type.</param>
    /// <returns>True when the type is a module options contract under Options/; otherwise false.</returns>
    private static bool IsModuleOptions(INamedTypeSymbol type, Compilation compilation) =>
        type.Name.EndsWith("Options", StringComparison.Ordinal)
        && CodeMap.SourceFileOf(type, compilation) is string file
        && file.Replace('\\', '/').Contains("/Options/", StringComparison.Ordinal);

    /// <summary>Returns true when the type lives in the technical platform; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type lives in the platform.</returns>
    private static bool IsPlatform(INamedTypeSymbol type)
    {
        var assembly = type.ContainingAssembly?.Name;
        return !string.IsNullOrEmpty(assembly)
            && (assembly!.Equals("Platform", StringComparison.Ordinal)
                || assembly.EndsWith(".Platform", StringComparison.Ordinal));
    }

    /// <summary>Returns true when the type is a module-wide generated refusal-code catalog: a type whose name ends in RefusalCodes, declared in a matching RefusalCodes.cs or RefusalCodes.generated.cs file in an Application/Refusals folder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the type is a module-wide refusal-code catalog; otherwise false.</returns>
    private static bool IsRefusalCodeCatalog(INamedTypeSymbol type, Compilation compilation)
    {
        var isRefusals = type.Name.EndsWith("RefusalCodes", StringComparison.Ordinal);
        var isPermissions = type.Name.EndsWith("Permissions", StringComparison.Ordinal);
        if (!isRefusals && !isPermissions)
        {
            return false;
        }

        if (CodeMap.SourceFileOf(type, compilation) is not string file)
        {
            return false;
        }

        var segments = file.Replace('\\', '/').Split('/');
        var fileName = segments[segments.Length - 1];
        var expectedSubfolder = isRefusals ? "Refusals" : "Security";
        var matchesFile = isRefusals
            ? fileName.EndsWith("RefusalCodes.generated.cs", StringComparison.Ordinal) || fileName.EndsWith("RefusalCodes.cs", StringComparison.Ordinal)
            : fileName.EndsWith("Permissions.generated.cs", StringComparison.Ordinal) || fileName.EndsWith("Permissions.cs", StringComparison.Ordinal);
        if (!matchesFile)
        {
            return false;
        }

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index].Equals("Application", StringComparison.Ordinal)
                && segments[index + 1].Equals(expectedSubfolder, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the assembly is the business kernel or LiteDomain; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name, or null when the compilation does not provide it.</param>
    /// <returns>True when the assembly is the kernel or LiteDomain.</returns>
    private static bool IsKernelAssembly(string? assemblyName) =>
        !string.IsNullOrEmpty(assemblyName)
        && (assemblyName!.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
            || assemblyName.Equals("LiteDomain", StringComparison.Ordinal)
            || assemblyName.Equals("LiteDomain.LitePersist", StringComparison.Ordinal));

    /// <summary>Returns true when the type is a database context; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is named DbContext or derives from it.</returns>
    private static bool IsDbContext(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.Name.Equals("DbContext", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the namespace is an Entity Framework Core namespace; otherwise false.</summary>
    /// <param name="containing">The containing namespace, or null when the compilation does not provide it.</param>
    /// <returns>True when the namespace is Entity Framework Core.</returns>
    private static bool IsEntityFrameworkCore(INamespaceSymbol? containing)
    {
        if (containing is null || containing.IsGlobalNamespace)
        {
            return false;
        }

        const string prefix = "Microsoft.EntityFrameworkCore";
        var name = containing.ToDisplayString();
        return name.StartsWith(prefix, StringComparison.Ordinal)
            && (name.Length == prefix.Length || name[prefix.Length] == '.');
    }

    /// <summary>Returns true when the namespace is an ASP.NET Core namespace; otherwise false.</summary>
    /// <param name="containing">The containing namespace, or null when the compilation does not provide it.</param>
    /// <returns>True when the namespace is an ASP.NET Core namespace; otherwise false.</returns>
    private static bool IsAspNetCore(INamespaceSymbol? containing)
    {
        if (containing is null || containing.IsGlobalNamespace)
        {
            return false;
        }

        const string prefix = "Microsoft.AspNetCore";
        var name = containing.ToDisplayString();
        return name.StartsWith(prefix, StringComparison.Ordinal)
            && (name.Length == prefix.Length || name[prefix.Length] == '.');
    }
}
