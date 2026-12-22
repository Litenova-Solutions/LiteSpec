using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4008: a test method is declared inside a Support folder.</summary>
/// <follows>litespec/packs/dotnet/testing#keep-support-folders-free-of-tests</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestInSupportFolderAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4008);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the test in support folder analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
    }

    /// <summary>Analyzes the method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not IMethodSymbol method
            || method.Locations.Length == 0
            || !scope.AppliesTo(method)
            || !IsTestMethod(method))
        {
            return;
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (IsSupportPath(reference.SyntaxTree.FilePath))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS4008, method.Locations[0], method.Name));
                return;
            }
        }
    }

    /// <summary>Returns true when the method is test method; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method is test method; otherwise false.</returns>
    private static bool IsTestMethod(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (IsTestAttribute(attribute.AttributeClass))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the attribute is test attribute; otherwise false.</summary>
    /// <param name="attribute">The attribute supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the attribute is test attribute; otherwise false.</returns>
    private static bool IsTestAttribute(INamedTypeSymbol? attribute)
    {
        if (attribute is null)
        {
            return false;
        }

        var name = attribute.Name;
        const string suffix = "Attribute";
        if (name.EndsWith(suffix, StringComparison.Ordinal))
        {
            name = name.Substring(0, name.Length - suffix.Length);
        }

        return name is "Fact" or "Theory" or "Scenario" or "Test" or "TestCase" or "TestCaseSource" or "TestMethod" or "DataTestMethod";
    }

    /// <summary>Returns true when a path segment is a Support folder; otherwise false.</summary>
    /// <param name="filePath">The file path to inspect, or null when the tree has none.</param>
    /// <returns>True when a path segment is a Support folder; otherwise false.</returns>
    private static bool IsSupportPath(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        foreach (var segment in filePath!.Replace('\\', '/').Split('/'))
        {
            if (string.Equals(segment, "Support", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
