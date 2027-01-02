using System;
using System.Collections.Immutable;
using System.Threading;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1001: Domain references only an allowed base class library namespace, a same-module Domain or Kernel type, a generated LiteSpec mark, a Contracts value type or rule refusal, a module-wide generated refusal-code catalog, or a rulebook model type. Every other external namespace and every Application, Ports, Infrastructure or WebApi type is reported. A rulebook model file reads as Domain and follows the same rule with no exception.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainOuterLayerAnalyzer : LayerAnalyzer
{
    // The user-facing copy of this list lives in the Detection Limits section of docs/analyzers/README.md.
    // A namespace matches only when it equals one entry exactly: System.Text is allowed and
    // System.Text.Json is not. System.Diagnostics, System.Security.Cryptography, System.Threading
    // and System.Threading.Tasks stay in this list so their using directives pass, while written type
    // names are narrowed to pure BCL types: System.Diagnostics allows UnreachableException and
    // debugger display attributes only; System.Security.Cryptography allows deterministic hash types
    // only; System.Threading allows CancellationToken only; and System.Threading.Tasks allows Task,
    // Task of T, ValueTask and ValueTask of T only on a repository interface, as LS1019 allows.
    /// <summary>The allowed base class library namespaces, matched exactly.</summary>
    private static readonly string[] AllowedBclNamespaces =
    [
        "System",
        "System.Buffers",
        "System.Buffers.Text",
        "System.Collections",
        "System.Collections.Generic",
        "System.Collections.Immutable",
        "System.Collections.ObjectModel",
        "System.ComponentModel",
        "System.Diagnostics",
        "System.Diagnostics.CodeAnalysis",
        "System.Globalization",
        "System.Linq",
        "System.Numerics",
        "System.Runtime.CompilerServices",
        "System.Security.Cryptography",
        "System.Text",
        "System.Text.RegularExpressions",
        "System.Threading",
        "System.Threading.Tasks",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1001);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the domain outer layer analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope, map), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        context.RegisterSyntaxNodeAction(c => AnalyzeUsing(c, scope), SyntaxKind.UsingDirective);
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

        if (!References.TryResolve(context, node, type => IsOuter(type, map, context.Compilation, context.SemanticModel, node, context.CancellationToken), out var name, out var type)
            || type is null)
        {
            return;
        }

        if (IsForeignNamespace(type, context.Compilation, context.SemanticModel, node, context.CancellationToken, out var namespaceName))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1001, node.Identifier.GetLocation(), name, namespaceName));
            return;
        }

        var layer = map.ReferencedLayer(type, context.Compilation);
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1001, node.Identifier.GetLocation(), name, "the " + layer + " layer"));
    }

    /// <summary>Analyzes the using.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeUsing(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var directive = (UsingDirectiveSyntax)context.Node;
        if (directive.Name is null || !scope.AppliesTo(directive.SyntaxTree))
        {
            return;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(directive.Name, context.CancellationToken).Symbol;
        var containing = symbol switch
        {
            INamespaceSymbol namespaceSymbol => namespaceSymbol,
            INamedTypeSymbol namedType => namedType.ContainingNamespace,
            _ => null,
        };
        var namedTypeSymbol = symbol as INamedTypeSymbol;
        if (!IsForeignUsing(containing, namedTypeSymbol, context.Compilation, out var namespaceName))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1001, directive.Name.GetLocation(), directive.Name.ToString(), namespaceName));
    }

    /// <summary>Returns true when the type is an outer-layer concern for Domain; otherwise false. A rulebook model type reads as Domain, so Domain names it directly.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="semanticModel">The semantic model for the syntax tree under inspection.</param>
    /// <param name="node">The name syntax under inspection.</param>
    /// <param name="cancellationToken">The cancellation token for semantic queries.</param>
    /// <returns>True when the type is an outer-layer concern for Domain; otherwise false.</returns>
    // A value type in a module Contracts project or folder is a typed identifier or shared value the module
    // publishes, and an exception there is a rule refusal the module publishes; Domain may name both.
    // A port or an integration event there stays outer.
    // A module-wide generated refusal-code catalog in Application/Refusals holds only string refusal code
    // constants; a Domain exception names it to stamp the refusal code, so it stays allowed across the layer
    // boundary. A catalog-named type anywhere else, and every other Application type, stays outer.
    private static bool IsOuter(INamedTypeSymbol type, CodeMap map, Compilation compilation, SemanticModel semanticModel, SyntaxNode node, CancellationToken cancellationToken) =>
        !IsRefusalCodeCatalog(type, compilation)
        && (IsForeignNamespace(type, compilation, semanticModel, node, cancellationToken, out _)
        || (map.ReferencedLayer(type, compilation) is ArchitectureLayer.Application or ArchitectureLayer.Ports or ArchitectureLayer.Infrastructure or ArchitectureLayer.WebApi or ArchitectureLayer.ModuleApi or ArchitectureLayer.Mcp
            && !((type.IsValueType || IsException(type)) && CodeMap.IsContracts(CodeMap.SourceFileOf(type, compilation)))));

    /// <summary>Whether the type derives from <see cref="System.Exception" />.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when an exception type is among its base types; otherwise false.</returns>
    private static bool IsException(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == "System.Exception")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a module-wide generated refusal-code or permission constant catalog declared in Application/Refusals or Application/Security; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the type is a module-wide refusal-code or permission catalog; otherwise false.</returns>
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

    /// <summary>Returns true when the type namespace is outside the allowlist; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="semanticModel">The semantic model for the syntax tree under inspection.</param>
    /// <param name="node">The name syntax under inspection.</param>
    /// <param name="cancellationToken">The cancellation token for semantic queries.</param>
    /// <param name="namespaceName">The namespace name the check resolved.</param>
    /// <returns>True when the type namespace is outside the allowlist; otherwise false.</returns>
    private static bool IsForeignNamespace(INamedTypeSymbol type, Compilation compilation, SemanticModel semanticModel, SyntaxNode node, CancellationToken cancellationToken, out string namespaceName)
    {
        var containing = type.ContainingNamespace;
        if (containing is null || containing.IsGlobalNamespace)
        {
            namespaceName = string.Empty;
            return false;
        }

        if (IsSystemTypeNameAccess(type, semanticModel, node, cancellationToken))
        {
            namespaceName = string.Empty;
            return false;
        }

        namespaceName = containing.ToDisplayString();
        return IsDisallowedNarrowType(type, node)
            || (!IsAllowedNamespace(namespaceName)
                && !IsKernelAssembly(type.ContainingAssembly?.Name)
                && !IsProjectNamespace(type, namespaceName, compilation));
    }

    /// <summary>Returns true when the name reads <see cref="System.Type"/>'s inherited <c>Name</c> property on a <see cref="System.Type"/> receiver; otherwise false.</summary>
    /// <param name="type">The containing type of the resolved member.</param>
    /// <param name="semanticModel">The semantic model for the syntax tree under inspection.</param>
    /// <param name="node">The name syntax under inspection.</param>
    /// <param name="cancellationToken">The cancellation token for semantic queries.</param>
    /// <returns>True when the name reads <c>Name</c> on a <see cref="System.Type"/> value; otherwise false.</returns>
    private static bool IsSystemTypeNameAccess(INamedTypeSymbol type, SemanticModel semanticModel, SyntaxNode node, CancellationToken cancellationToken)
    {
        if (node is not IdentifierNameSyntax identifier
            || identifier.Identifier.ValueText != "Name"
            || node.Parent is not MemberAccessExpressionSyntax access
            || !ReferenceEquals(access.Name, node)
            || type.ToDisplayString() != "System.Reflection.MemberInfo")
        {
            return false;
        }

        return semanticModel.GetTypeInfo(access.Expression, cancellationToken).Type?.ToDisplayString() == "System.Type";
    }

    /// <summary>Returns true when the using namespace is outside the allowlist; otherwise false.</summary>
    /// <param name="containing">The containing supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="type">The type under inspection, or null when the using names a namespace.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="namespaceName">The namespace name the check resolved.</param>
    /// <returns>True when the using namespace is outside the allowlist; otherwise false.</returns>
    // A using of a same-product project layer namespace (Application, Ports, Contracts and the rest) is not
    // reported here: naming a type from that layer is reported at the type name instead.
    private static bool IsForeignUsing(INamespaceSymbol? containing, INamedTypeSymbol? type, Compilation compilation, out string namespaceName)
    {
        if (containing is null || containing.IsGlobalNamespace)
        {
            namespaceName = string.Empty;
            return false;
        }

        namespaceName = containing.ToDisplayString();
        var root = RootSegment(compilation.AssemblyName ?? string.Empty);
        if (root.Length > 0 && RootSegment(namespaceName) == root)
        {
            foreach (var segment in new[] { "Domain", "Application", "Ports", "Infrastructure", "WebApi", "ModuleApi", "Mcp", "Contracts" })
            {
                if (HasSegment(namespaceName, segment))
                {
                    return false;
                }
            }
        }

        if (type is not null && IsDisallowedNarrowTypeName(type))
        {
            return true;
        }

        return !IsAllowedNamespace(namespaceName)
            && !IsKernelAssembly(type?.ContainingAssembly?.Name)
            && !IsKernelNamespace(namespaceName, root)
            && !IsRulebookModelNamespace(containing, type, namespaceName, root);
    }

    /// <summary>Returns true when the namespace is an allowed base class library or LiteSpec namespace; otherwise false.</summary>
    /// <param name="namespaceName">The namespace name the check resolved.</param>
    /// <returns>True when the namespace is allowed; otherwise false.</returns>
    private static bool IsAllowedNamespace(string namespaceName)
    {
        foreach (var allowed in AllowedBclNamespaces)
        {
            if (namespaceName == allowed)
            {
                return true;
            }
        }

        return namespaceName == "LiteSpec"
            || namespaceName.StartsWith("LiteSpec.", StringComparison.Ordinal)
            || namespaceName == "LiteDomain";
    }

    /// <summary>Returns true when the namespace is a same-product Domain, Contracts or Kernel namespace, or a rulebook model namespace; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="namespaceName">The namespace name the check resolved.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the namespace is a project namespace; otherwise false.</returns>
    private static bool IsProjectNamespace(INamedTypeSymbol type, string namespaceName, Compilation compilation)
    {
        var root = RootSegment(compilation.AssemblyName ?? string.Empty);
        if (root.Length > 0
            && RootSegment(namespaceName) == root
            && (HasSegment(namespaceName, "Domain")
                || HasSegment(namespaceName, "Contracts")
                || IsKernelNamespace(namespaceName, root)))
        {
            return true;
        }

        var containing = type.ContainingNamespace;
        return containing is not null
            && !containing.IsGlobalNamespace
            && IsRulebookModelNamespace(containing, type, namespaceName, root);
    }

    /// <summary>Returns true when the namespace is the same-product Kernel namespace: the Kernel segment second under the product root; otherwise false.</summary>
    /// <param name="namespaceName">The namespace name the check resolved.</param>
    /// <param name="root">The first segment of the compilation assembly name.</param>
    /// <returns>True when the namespace is a same-product Kernel namespace; otherwise false.</returns>
    private static bool IsKernelNamespace(string namespaceName, string root)
    {
        if (root.Length == 0)
        {
            return false;
        }

        var parts = namespaceName.Split('.');
        return (parts.Length >= 2 && parts[0] == root && parts[1] == "Kernel")
            || (parts[0] == "Kernel" && root == "Kernel");
    }

    /// <summary>Returns true when the type belongs to a narrowed BCL namespace and Domain may not name it at this location; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="node">The name syntax under inspection.</param>
    /// <returns>True when the type is disallowed at this name; otherwise false.</returns>
    private static bool IsDisallowedNarrowType(INamedTypeSymbol type, SyntaxNode node)
    {
        if (IsDisallowedNarrowTypeName(type))
        {
            return true;
        }

        var namespaceName = type.ContainingNamespace?.ToDisplayString();
        return namespaceName == "System.Threading.Tasks"
            && (type.Name == "Task" || type.Name == "ValueTask")
            && !IsInsideRepositoryInterface(node);
    }

    /// <summary>Returns true when the type name alone is disallowed inside a narrowed BCL namespace; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type name is disallowed; otherwise false.</returns>
    private static bool IsDisallowedNarrowTypeName(INamedTypeSymbol type)
    {
        var namespaceName = type.ContainingNamespace?.ToDisplayString();
        if (namespaceName == "System.Diagnostics")
        {
            return type.Name is not (
                "UnreachableException" or
                "DebuggerDisplayAttribute" or "DebuggerBrowsableAttribute" or
                "DebuggerBrowsableState" or "DebuggerStepThroughAttribute");
        }

        if (namespaceName == "System.Threading")
        {
            return type.Name != "CancellationToken";
        }

        if (namespaceName == "System.Threading.Tasks")
        {
            return type.Name != "Task" && type.Name != "ValueTask";
        }

        if (namespaceName == "System.Security.Cryptography")
        {
            return type.Name is not (
                "SHA256" or "SHA384" or "SHA512" or
                "HMACSHA256" or "HMACSHA384" or "HMACSHA512" or
                "CryptographicOperations");
        }

        return false;
    }

    /// <summary>Returns true when the name stands inside a repository interface declaration; otherwise false.</summary>
    /// <param name="node">The name syntax under inspection.</param>
    /// <returns>True when the nearest enclosing type declaration is an interface whose name starts with I and ends with Repository; otherwise false.</returns>
    private static bool IsInsideRepositoryInterface(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is InterfaceDeclarationSyntax interfaceDeclaration)
            {
                var name = interfaceDeclaration.Identifier.ValueText;
                return name.StartsWith("I", StringComparison.Ordinal)
                    && name.EndsWith("Repository", StringComparison.Ordinal);
            }

            if (current is TypeDeclarationSyntax or EnumDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Returns true when the namespace is a rulebook model namespace; otherwise false.</summary>
    /// <param name="containing">The containing supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="type">The type under inspection, or null when the using names a namespace.</param>
    /// <param name="namespaceName">The namespace name the check resolved.</param>
    /// <param name="root">The first segment of the compilation assembly name.</param>
    /// <returns>True when the namespace is a rulebook model namespace; otherwise false.</returns>
    private static bool IsRulebookModelNamespace(INamespaceSymbol containing, INamedTypeSymbol? type, string namespaceName, string root)
    {
        var assemblyName = type?.ContainingAssembly?.Name ?? containing.ContainingAssembly?.Name;
        if (!string.IsNullOrEmpty(assemblyName)
            && root.Length > 0
            && RootSegment(assemblyName!) == root
            && Rulebooks.IsModelProject(assemblyName!)
            && (namespaceName == assemblyName
                || namespaceName.StartsWith(assemblyName + ".", StringComparison.Ordinal)))
        {
            return true;
        }

        foreach (var reference in containing.DeclaringSyntaxReferences)
        {
            var project = Rulebooks.ProjectOf(reference.SyntaxTree.FilePath);
            if (project is not null
                && Rulebooks.IsModelProject(project)
                && (project == namespaceName
                    || namespaceName.StartsWith(project + ".", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the assembly is the Kernel assembly or LiteDomain; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name, or null when the compilation does not provide it.</param>
    /// <returns>True when the assembly is the Kernel assembly or LiteDomain; otherwise false.</returns>
    private static bool IsKernelAssembly(string? assemblyName) =>
        !string.IsNullOrEmpty(assemblyName)
        && (assemblyName!.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
            || assemblyName.Equals("LiteDomain", StringComparison.Ordinal));

    /// <summary>Returns true when the namespace holds the segment; otherwise false.</summary>
    /// <param name="namespaceName">The namespace name the check resolved.</param>
    /// <param name="segment">The namespace segment to find.</param>
    /// <returns>True when the namespace holds the segment; otherwise false.</returns>
    private static bool HasSegment(string namespaceName, string segment)
    {
        foreach (var part in namespaceName.Split('.'))
        {
            if (part == segment)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the first segment of the dotted name, or the whole name when it holds no dot.</summary>
    /// <param name="name">The dotted name the check reads.</param>
    /// <returns>The first segment.</returns>
    private static string RootSegment(string name)
    {
        var dot = name.IndexOf('.');
        return dot > 0 ? name.Substring(0, dot) : name;
    }
}
