using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2055: a Platform file names no module type and hard-codes no declared module name in a table, constraint or map.</summary>
/// <follows>litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PlatformModuleReferenceAnalyzer : LayerAnalyzer
{
    /// <summary>The words marking a table, constraint or map context for a string literal.</summary>
    private static readonly string[] StoreContexts = ["Table", "Constraint", "Map"];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2055);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the platform module reference analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        var assemblyName = context.Compilation.AssemblyName ?? string.Empty;
        var modules = ModuleDisplayNames(context.Compilation, map);
        context.RegisterSyntaxNodeAction(
            c => AnalyzeName(c, scope, map, assemblyName), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        context.RegisterOperationAction(
            c => AnalyzeLiteral(c, scope, map, assemblyName, modules), OperationKind.Literal);
    }

    /// <summary>Analyzes the name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="assemblyName">The compilation assembly name.</param>
    private static void AnalyzeName(
        SyntaxNodeAnalysisContext context, FileScope scope, CodeMap map, string assemblyName)
    {
        var node = (SimpleNameSyntax)context.Node;
        if (!scope.AppliesTo(node.SyntaxTree) || !IsPlatformFile(node.SyntaxTree.FilePath, assemblyName, map))
        {
            return;
        }

        if (!References.TryResolve(context, node, type => ModuleOf(type, map, context.Compilation) is not null, out _, out var type)
            || type is null
            || ModuleOf(type, map, context.Compilation) is not string module)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2055,
            node.Identifier.GetLocation(),
            Path.GetFileName(node.SyntaxTree.FilePath),
            CodeMap.FolderName(module)));
    }

    /// <summary>Analyzes the literal.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <param name="modules">The display names of the declared modules.</param>
    private static void AnalyzeLiteral(
        OperationAnalysisContext context,
        FileScope scope,
        CodeMap map,
        string assemblyName,
        HashSet<string> modules)
    {
        if (context.Operation.Syntax is not LiteralExpressionSyntax literal
            || literal.Token.ValueText.Length == 0
            || !literal.Token.IsKind(SyntaxKind.StringLiteralToken)
            || !scope.AppliesTo(literal.SyntaxTree)
            || !IsPlatformFile(literal.SyntaxTree.FilePath, assemblyName, map))
        {
            return;
        }

        if (ModulePrefixOf(literal.Token.ValueText, modules) is not string module
            || !InStoreContext(literal))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2055,
            literal.GetLocation(),
            Path.GetFileName(literal.SyntaxTree.FilePath),
            module));
    }

    /// <summary>Returns the module holding the type, or null when no module does.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The module folder, or null when the type lives outside every module.</returns>
    private static string? ModuleOf(INamedTypeSymbol type, CodeMap map, Compilation compilation) =>
        CodeMap.SourceFileOf(type, compilation) is string file ? map.ModuleOf(file) : null;

    /// <summary>Returns true when the file is a Platform file outside every module; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it, or null when the document has none.</param>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <returns>True when the platform owns the file and no module holds it.</returns>
    private static bool IsPlatformFile(string? filePath, string assemblyName, CodeMap map) =>
        CodeMap.IsPlatformFile(filePath, assemblyName) && map.ModuleOf(filePath) is null;

    /// <summary>Returns the display names of the declared modules: the last segment of each module folder.</summary>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <returns>The module display names.</returns>
    private static HashSet<string> ModuleDisplayNames(Compilation compilation, CodeMap map)
    {
        var modules = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tree in compilation.SyntaxTrees)
        {
            if (map.ModuleOf(tree.FilePath) is string module)
            {
                modules.Add(CodeMap.FolderName(module));
            }
        }

        return modules;
    }

    /// <summary>Returns the module whose name prefixes the value with an underscore or a dot, or null when none does.</summary>
    /// <param name="value">The string literal value under inspection.</param>
    /// <param name="modules">The display names of the declared modules.</param>
    /// <returns>The module display name, or null when the value carries no module prefix.</returns>
    private static string? ModulePrefixOf(string value, HashSet<string> modules)
    {
        foreach (var module in modules)
        {
            if (value.StartsWith(module + "_", StringComparison.Ordinal)
                || value.StartsWith(module + ".", StringComparison.Ordinal))
            {
                return module;
            }
        }

        return null;
    }

    /// <summary>Returns true when the literal sits in a table, constraint or map context; otherwise false.</summary>
    /// <param name="literal">The string literal syntax under inspection.</param>
    /// <returns>True when an enclosing invocation, member, type or attribute names a table, constraint or map.</returns>
    private static bool InStoreContext(SyntaxNode literal)
    {
        for (var node = literal.Parent; node is not null; node = node.Parent)
        {
            switch (node)
            {
                case InvocationExpressionSyntax invocation when IsStoreName(InvokedName(invocation)):
                    return true;
                case MethodDeclarationSyntax method when IsStoreName(method.Identifier.ValueText):
                    return true;
                case TypeDeclarationSyntax type when IsStoreName(type.Identifier.ValueText):
                    return true;
                case AttributeSyntax attribute when IsStoreName(attribute.Name.ToString()):
                    return true;
            }
        }

        return false;
    }

    /// <summary>Returns the invoked method name, or empty when the expression names none.</summary>
    /// <param name="invocation">The invocation syntax under inspection.</param>
    /// <returns>The method name as text.</returns>
    private static string InvokedName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            IdentifierNameSyntax name => name.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            _ => string.Empty,
        };

    /// <summary>Returns true when the name marks a table, constraint or map; otherwise false.</summary>
    /// <param name="name">The name under inspection.</param>
    /// <returns>True when the name contains a store context word.</returns>
    private static bool IsStoreName(string name)
    {
        foreach (var context in StoreContexts)
        {
            if (name.Contains(context, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
