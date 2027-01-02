using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>
///     LS4005: rejects ad-hoc Testcontainers builders inside verification classes so database containers
///     are provisioned once through shared <c>PostgresTemplate&lt;TState&gt;</c> fixtures.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AdHocContainerInVerificationAnalyzer : LayerAnalyzer
{
    /// <summary>Ad-hoc Testcontainers builder type names disallowed outside shared fixture templates.</summary>
    private static readonly string[] BannedContainerBuilderNames =
    [
        "PostgreSqlBuilder",
        "ContainerBuilder",
        "MsSqlBuilder",
        "RedisBuilder",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4005);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the Test layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>Registers an operation action flagging ad-hoc container builders outside fixture classes.</summary>
    /// <param name="context">The compilation-start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeCreation(c, scope), OperationKind.ObjectCreation);
    }

    /// <summary>Flags construction of Testcontainers builders outside <c>PostgresTemplate</c> or <c>ITestFixture</c> types.</summary>
    /// <param name="context">The operation analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeCreation(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.ContainingSymbol)
            || context.Operation is not IObjectCreationOperation creation
            || creation.Type is not INamedTypeSymbol createdType)
        {
            return;
        }

        var isBanned = false;
        foreach (var banned in BannedContainerBuilderNames)
        {
            if (string.Equals(createdType.Name, banned, StringComparison.Ordinal))
            {
                isBanned = true;
                break;
            }
        }

        if (!isBanned)
        {
            return;
        }

        if (IsInsideFixtureTemplate(context.ContainingSymbol.ContainingType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS4005,
            creation.Syntax.GetLocation(),
            context.ContainingSymbol.Name,
            createdType.Name));
    }

    /// <summary>Determines whether <paramref name="containingType" /> inherits <c>PostgresTemplate</c> or implements <c>ITestFixture</c>.</summary>
    /// <param name="containingType">The type enclosing the creation expression.</param>
    /// <returns>True when the type is a sanctioned fixture template.</returns>
    private static bool IsInsideFixtureTemplate(INamedTypeSymbol? containingType)
    {
        for (var current = containingType; current is not null; current = current.BaseType)
        {
            if (current.Name == "PostgresTemplate")
            {
                return true;
            }
        }

        if (containingType is not null)
        {
            foreach (var iface in containingType.AllInterfaces)
            {
                if (iface.Name == "ITestFixture")
                {
                    return true;
                }
            }
        }

        return false;
    }
}
