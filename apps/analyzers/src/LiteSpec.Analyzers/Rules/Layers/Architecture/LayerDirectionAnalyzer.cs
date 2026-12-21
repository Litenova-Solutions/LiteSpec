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

/// <summary>LS2018: an Application, Ports, ReadModels, WebApi or Mcp file names no type outside its layer, and a Domain file names no ReadModels type. A WebApi file names no Rulebooks type and no Application result type, and a Ports file names no ReadModels type, read database context, database context or Entity Framework Core type. A use-case endpoint calls no TypedResults.Problem. A transport Mcp file reads as WebApi. A Ports file may name a module-wide generated refusal-code catalog in Application/Refusals.</summary>
/// <follows>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LayerDirectionAnalyzer : LayerAnalyzer
{
    /// <summary>The simple names of the mediators a ReadModels file never holds.</summary>
    private static readonly ImmutableHashSet<string> MediatorNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ICommandMediator",
        "IQueryMediator",
        "IEventMediator");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2018);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain || layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Ports || layer == ArchitectureLayer.ReadModels || layer == ArchitectureLayer.WebApi || layer == ArchitectureLayer.Mcp;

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
        context.RegisterSyntaxNodeAction(c => AnalyzeProblemCall(c, scope), SyntaxKind.InvocationExpression);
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
        var directSymbol = context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol;
        var isTypeReference = directSymbol is ITypeSymbol;
        if (!References.TryResolve(context, node, type => ViolationOf(type, source, sourceModule, map, context.Compilation, isTypeReference) is not null, out var name, out var type)
            || type is null
            || ViolationOf(type, source, sourceModule, map, context.Compilation, isTypeReference) is not string reason)
        {
            return;
        }

        if ((source == ArchitectureLayer.Application || source == ArchitectureLayer.WebApi || source == ArchitectureLayer.Mcp)
            && map.ReferencedLayer(type, context.Compilation) == ArchitectureLayer.Infrastructure
            && IsAggregateDocument(type, context.Compilation))
        {
            reason += ". Query the aggregate type through IQuerySession or DbContext instead of naming the Infrastructure document type.";
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2018, node.Identifier.GetLocation(), source, name, reason));
    }

    /// <summary>Reports a TypedResults.Problem call inside a use-case endpoint.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeProblemCall(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (!scope.AppliesTo(invocation.SyntaxTree))
        {
            return;
        }

        var source = scope.LayerOf(invocation.SyntaxTree);

        if (source != ArchitectureLayer.WebApi && source != ArchitectureLayer.Mcp)
        {
            return;
        }

        // A static using of TypedResults imports Problem itself, so the call may be a plain
        // Problem(...) with no receiver; the resolved method still names its containing type.
        string? writtenReceiver = null;
        string callName;
        Location nameLocation;
        if (invocation.Expression is MemberAccessExpressionSyntax member)
        {
            callName = member.Name.Identifier.ValueText;
            nameLocation = member.Name.GetLocation();
            var written = member.Expression.ToString().Trim();
            var dot = written.LastIndexOf('.');
            writtenReceiver = dot >= 0 ? written.Substring(dot + 1) : written;
        }
        else if (invocation.Expression is IdentifierNameSyntax plain)
        {
            callName = plain.Identifier.ValueText;
            nameLocation = plain.Identifier.GetLocation();
        }
        else
        {
            return;
        }

        if (callName != "Problem")
        {
            return;
        }

        var resolved = context.SemanticModel.GetSymbolInfo(invocation.Expression, context.CancellationToken).Symbol is IMethodSymbol method
            && method.Name == "Problem"
            && method.ContainingType?.Name == "TypedResults";

        if (!string.Equals(writtenReceiver, "TypedResults", StringComparison.Ordinal) && !resolved)
        {
            return;
        }

        var enclosing = invocation.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();

        if (enclosing is null || !enclosing.Identifier.ValueText.EndsWith("Endpoint", StringComparison.Ordinal))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2018,
            nameLocation,
            source,
            "TypedResults.Problem",
            "which builds a problem result inside a use-case endpoint"));
    }

    /// <summary>Returns why the layer may not name the type, or null when it may.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="source">The architecture layer the file belongs to.</param>
    /// <param name="sourceModule">The module folder holding the file, or null when no module does.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="isTypeReference">True when the syntax node names a type directly rather than a member accessed on an inferred result value.</param>
    /// <returns>The reason clause, or null when the layer may name the type.</returns>
    private static string? ViolationOf(INamedTypeSymbol type, ArchitectureLayer source, string? sourceModule, CodeMap map, Compilation compilation, bool isTypeReference)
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
            if (IsPlatform(type))
            {
                return null;
            }

            // Application calls the module ports, so a Ports type stays allowed beside Domain and Application types.
            var layer = map.ReferencedLayer(type, compilation);
            if (layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.WebApi || layer == ArchitectureLayer.Mcp)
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
            if (portLayer == ArchitectureLayer.Application || portLayer == ArchitectureLayer.Infrastructure || portLayer == ArchitectureLayer.ReadModels || portLayer == ArchitectureLayer.WebApi || portLayer == ArchitectureLayer.Mcp)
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

        // The remaining sources are the transport layers, WebApi and Mcp, which follow the same direction rules.
        if (IsPlatform(type))
        {
            // WebApi and Mcp compile against the platform: the endpoint contract, the session principal and the mediation settings.
            return null;
        }

        if (type.Name.EndsWith("Repository", StringComparison.Ordinal))
        {
            return "which is a repository";
        }

        if (CodeMap.SourceFileOf(type, compilation) is string file && IsRulebooksFile(file))
        {
            return "which lives in the Rulebooks layer";
        }

        if (isTypeReference
            && (type.Name.EndsWith("CommandResult", StringComparison.Ordinal)
                || type.Name.EndsWith("QueryResult", StringComparison.Ordinal))
            && map.ReferencedLayer(type, compilation) == ArchitectureLayer.Application)
        {
            return "which is an Application result type; return the transport response type on the wire instead";
        }

        var target = map.ReferencedLayer(type, compilation);
        if (target == ArchitectureLayer.ReadModels)
        {
            return "which lives in the ReadModels layer";
        }

        if (target == ArchitectureLayer.Infrastructure || target == ArchitectureLayer.Ports)
        {
            return "which lives in the " + target + " layer";
        }

        if (target == ArchitectureLayer.Domain && !IsIdentifier(type) && !IsKernel(type, map, compilation))
        {
            return "which is a Domain type outside typed identifiers and shared-kernel values";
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

    /// <summary>Returns true when the type is a typed identifier; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a typed identifier; otherwise false.</returns>
    private static bool IsIdentifier(INamedTypeSymbol type) =>
        type.Name.EndsWith("Id", StringComparison.Ordinal);

    /// <summary>Returns true when the type lives in the Kernel; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the type lives in the Kernel.</returns>
    private static bool IsKernel(INamedTypeSymbol type, CodeMap map, Compilation compilation) =>
        (CodeMap.SourceFileOf(type, compilation) is string file && map.ModuleOf(file) is null)
        || IsKernelAssembly(type.ContainingAssembly?.Name);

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

    /// <summary>Returns true when the assembly is the business kernel; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name, or null when the compilation does not provide it.</param>
    /// <returns>True when the assembly is the kernel.</returns>
    private static bool IsKernelAssembly(string? assemblyName) =>
        !string.IsNullOrEmpty(assemblyName)
        && (assemblyName!.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
            || assemblyName.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal));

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

    /// <summary>Returns true when the file declares a rulebook model or variant set; otherwise false.</summary>
    /// <param name="file">The source file path as the host reports it.</param>
    /// <returns>True when a Rulebooks model or set project holds the file.</returns>
    private static bool IsRulebooksFile(string file) =>
        global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsModelFile(file)
        || global::LiteSpec.Analyzers.LayerMap.Rulebooks.IsSetFile(file);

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
