using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4002: bans mocking frameworks and hand-rolled fake repositories inside verification assemblies.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MockOrFakeInVerificationAnalyzer : LayerAnalyzer
{
    /// <summary>Banned mocking framework namespace prefixes.</summary>
    private static readonly string[] BannedMockNamespaces =
    [
        "Moq",
        "NSubstitute",
        "FakeItEasy",
        "JustMock",
        "Rhino.Mocks",
    ];

    /// <summary>Banned fake-collaborator prefixes on hand-rolled test doubles.</summary>
    private static readonly string[] BannedFakePrefixes =
    [
        "InMemory",
        "Fake",
        "Stub",
        "Mock",
    ];

    /// <summary>Architectural collaborator suffixes that must not be faked in verification assemblies.</summary>
    private static readonly string[] BannedFakeSuffixes =
    [
        "Repository",
        "Store",
        "Session",
        "Handler",
        "Gateway",
        "Client",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4002);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the Test layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>Registers syntax and symbol actions detecting mocking libraries and fake repositories.</summary>
    /// <param name="context">The compilation-start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => AnalyzeUsing(c, scope), SyntaxKind.UsingDirective);
        context.RegisterSymbolAction(c => AnalyzeNamedType(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Flags using directives importing banned mocking frameworks.</summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeUsing(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var usingDirective = (UsingDirectiveSyntax)context.Node;
        var name = usingDirective.Name?.ToString() ?? string.Empty;
        foreach (var banned in BannedMockNamespaces)
        {
            if (string.Equals(name, banned, StringComparison.Ordinal)
                || name.StartsWith(banned + ".", StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS4002,
                    usingDirective.GetLocation(),
                    name,
                    "mocking framework import"));
                return;
            }
        }
    }

    /// <summary>Flags hand-rolled fake/in-memory repositories and mock-framework field types.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeNamedType(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not INamedTypeSymbol type
            || type.TypeKind != TypeKind.Class
            || !scope.AppliesTo(type))
        {
            return;
        }

        if (IsFakeCollaboratorName(type.Name))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4002,
                type.Locations[0],
                type.Name,
                "hand-rolled fake or in-memory collaborator"));
            return;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (iface.Name.StartsWith("I", StringComparison.Ordinal)
                && iface.Name.EndsWith("Repository", StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS4002,
                    type.Locations[0],
                    type.Name,
                    $"fake implementation of '{iface.Name}'"));
                return;
            }
        }
    }

    /// <summary>Determines whether <paramref name="typeName" /> matches a banned fake collaborator naming pattern.</summary>
    /// <param name="typeName">The simple C# type name.</param>
    /// <returns>True when the type name starts with a fake prefix and ends with a collaborator suffix.</returns>
    private static bool IsFakeCollaboratorName(string typeName)
    {
        foreach (var prefix in BannedFakePrefixes)
        {
            if (!typeName.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var suffix in BannedFakeSuffixes)
            {
                if (typeName.EndsWith(suffix, StringComparison.Ordinal)
                    && typeName.Length > prefix.Length + suffix.Length - 1)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
