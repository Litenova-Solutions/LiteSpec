using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2066: every stored aggregate persistence map preserves optimistic concurrency. LitePersist IDocumentMap&lt;T&gt; and ITableMap&lt;T&gt; enable optimistic concurrency by default unless disabled; legacy *Configuration types must call UseOptimisticConcurrency(true), IsConcurrencyToken, IsRowVersion, or MapHybridAggregate.</summary>
/// <follows>litespec/core/backend-persistence#version-every-stored-aggregate</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OptimisticConcurrencyAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2066);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Infrastructure;

    /// <summary>
    ///     Registers the analysis actions for the optimistic concurrency analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var compilation = context.Compilation;
        context.RegisterSymbolAction(c => Analyze(c, scope, compilation), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the type declaration.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="compilation">The compilation whose semantic models resolve the configuration bodies.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, Compilation compilation)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.ContainingType is not null)
        {
            return;
        }

        if (IsLitePersistAggregateMap(type, out var mappedAggregate))
        {
            if (DisablesLitePersistConcurrency(type, context.CancellationToken))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2066, type.Locations[0], type.Name, mappedAggregate));
            }

            return;
        }

        if (!IsStoredAggregateConfiguration(type))
        {
            return;
        }

        if (type.Locations.Length == 0 || !type.Locations[0].IsInSource)
        {
            return;
        }

        if (!ConfiguresOptimisticConcurrency(type, compilation, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2066, type.Locations[0], type.Name, AggregateNameOf(type)));
        }
    }

    /// <summary>Returns true when the type implements LitePersist IDocumentMap&lt;T&gt; or ITableMap&lt;T&gt; for an aggregate; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="aggregateName">The mapped aggregate type name when matched.</param>
    /// <returns>True when the type is a LitePersist aggregate map; otherwise false.</returns>
    private static bool IsLitePersistAggregateMap(INamedTypeSymbol type, out string aggregateName)
    {
        aggregateName = type.Name;
        foreach (var contract in type.AllInterfaces)
        {
            if ((contract.Name.Equals("IDocumentMap", StringComparison.Ordinal)
                    || contract.Name.Equals("ITableMap", StringComparison.Ordinal))
                && contract.TypeArguments.Length == 1
                && !IsNonAggregateEntity(contract.TypeArguments[0]))
            {
                aggregateName = contract.TypeArguments[0].Name;
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a LitePersist map explicitly disables optimistic concurrency; otherwise false.</summary>
    /// <param name="type">The map type under inspection.</param>
    /// <param name="cancellationToken">The analysis cancellation token.</param>
    /// <returns>True when concurrency is explicitly disabled; otherwise false.</returns>
    private static bool DisablesLitePersistConcurrency(INamedTypeSymbol type, System.Threading.CancellationToken cancellationToken)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = MemberNameOf(invocation);
                if (name.Equals("WithoutConcurrency", StringComparison.Ordinal)
                    || name.Equals("DisableOptimisticConcurrency", StringComparison.Ordinal))
                {
                    return true;
                }

                if (name.Equals("UseOptimisticConcurrency", StringComparison.Ordinal)
                    && invocation.ArgumentList.Arguments.Count > 0
                    && invocation.ArgumentList.Arguments[0].Expression.IsKind(SyntaxKind.FalseLiteralExpression))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a stored aggregate configuration: its name ends in Configuration, or it implements IEntityTypeConfiguration for a non-read-model Domain entity, excluding module-level store/model registrars and read model mappings; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type configures stored aggregate persistence.</returns>
    private static bool IsStoredAggregateConfiguration(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("ReadModelConfiguration", StringComparison.Ordinal)
            || IsReadModelMappingFile(type))
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IEntityTypeConfiguration", StringComparison.Ordinal))
            {
                if (contract.TypeArguments.Length == 1 && IsNonAggregateEntity(contract.TypeArguments[0]))
                {
                    return false;
                }

                return true;
            }
        }

        if (type.Name.EndsWith("Configuration", StringComparison.Ordinal) && type.Name.Length > "Configuration".Length)
        {
            // Module-level store/model registrars directly under Infrastructure/Persistence/ delegate
            // to per-aggregate configurations rather than configuring a single stored aggregate.
            if ((type.Name.EndsWith("StoreConfiguration", StringComparison.Ordinal)
                    || type.Name.EndsWith("ModelConfiguration", StringComparison.Ordinal))
                && IsDirectlyUnderPersistenceRoot(type))
            {
                return false;
            }

            return true;
        }

        return false;
    }

    /// <summary>Returns true when any declaring file of the type sits inside ReadModelMappings or ReadModels; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the file configures read models rather than stored aggregates.</returns>
    private static bool IsReadModelMappingFile(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty;
            if (path.Contains("/ReadModelMappings/", StringComparison.Ordinal)
                || path.Contains("/ReadModels/", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when any declaring file of the type sits directly inside Infrastructure/Persistence/ rather than an aggregate subfolder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the file sits directly in the module persistence root.</returns>
    private static bool IsDirectlyUnderPersistenceRoot(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty;
            var segments = path.Split('/');
            if (segments.Length >= 2 && segments[segments.Length - 2].Equals("Persistence", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when an EF Core entity type is a read model or technical infrastructure row rather than a Domain aggregate; otherwise false.</summary>
    /// <param name="entityType">The configured entity type argument.</param>
    /// <returns>True when the entity is not a stored aggregate.</returns>
    private static bool IsNonAggregateEntity(ITypeSymbol entityType)
    {
        if (entityType.Name.EndsWith("ReadModel", StringComparison.Ordinal)
            || entityType.Name.EndsWith("Record", StringComparison.Ordinal)
            || entityType.Name.EndsWith("Row", StringComparison.Ordinal)
            || entityType.Name.EndsWith("Projection", StringComparison.Ordinal))
        {
            return true;
        }

        var ns = entityType.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        foreach (var segment in ns.Split('.'))
        {
            if (segment.Equals("ReadModels", StringComparison.Ordinal)
                || segment.Equals("Infrastructure", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the aggregate a configuration names: the entity type argument when it implements IEntityTypeConfiguration, otherwise its class name without the configuration suffix.</summary>
    /// <param name="type">The configuration type under inspection.</param>
    /// <returns>The aggregate name the configuration stores.</returns>
    private static string AggregateNameOf(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IEntityTypeConfiguration", StringComparison.Ordinal) && contract.TypeArguments.Length == 1)
            {
                return contract.TypeArguments[0].Name;
            }
        }

        foreach (var suffix in new[] { "StoreConfiguration", "ModelConfiguration", "Configuration" })
        {
            if (type.Name.EndsWith(suffix, StringComparison.Ordinal) && type.Name.Length > suffix.Length)
            {
                return type.Name.Substring(0, type.Name.Length - suffix.Length);
            }
        }

        return type.Name;
    }

    /// <summary>Returns true when any declaration of the type calls UseOptimisticConcurrency with true or no argument, IsConcurrencyToken, IsRowVersion, or MapHybridAggregate; otherwise false.</summary>
    /// <param name="type">The configuration type under inspection.</param>
    /// <param name="compilation">The compilation whose semantic models resolve the configuration bodies.</param>
    /// <param name="cancellationToken">The cancellation token the analysis honors.</param>
    /// <returns>True when the configuration enables optimistic concurrency.</returns>
    private static bool ConfiguresOptimisticConcurrency(INamedTypeSymbol type, Compilation compilation, System.Threading.CancellationToken cancellationToken)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            SemanticModel? model = null;
            if (compilation.SyntaxTrees.Contains(declaration.SyntaxTree))
            {
#pragma warning disable RS1030 // The declaration tree belongs to this compilation.
                model = compilation.GetSemanticModel(declaration.SyntaxTree);
#pragma warning restore RS1030
            }

            foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (IsConcurrencyCall(invocation, model))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the invocation enables optimistic concurrency; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="model">The semantic model of the invocation tree, or null when none reads there.</param>
    /// <returns>True for UseOptimisticConcurrency with no argument or the literal true, IsConcurrencyToken and IsRowVersion on a resolved Marten or EF Core type, and MapHybridAggregate on the hybrid aggregate mapping helper, which lives in the product Platform namespace; an unresolved call counts by name alone.</returns>
    private static bool IsConcurrencyCall(InvocationExpressionSyntax invocation, SemanticModel? model)
    {
        var resolved = model?.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        var name = MemberNameOf(invocation);
        if (name.Equals("MapHybridAggregate", StringComparison.Ordinal))
        {
            return resolved is null
                || IsHybridMappingType(resolved.ContainingType)
                || IsMartenOrEfCoreType(resolved.ContainingType);
        }

        if (resolved is not null && !IsMartenOrEfCoreType(resolved.ContainingType))
        {
            return false;
        }
        if (name.Equals("IsConcurrencyToken", StringComparison.Ordinal)
            || name.Equals("IsRowVersion", StringComparison.Ordinal))
        {
            return true;
        }

        if (!name.Equals("UseOptimisticConcurrency", StringComparison.Ordinal))
        {
            return false;
        }

        if (invocation.ArgumentList.Arguments.Count == 0)
        {
            return true;
        }

        var first = invocation.ArgumentList.Arguments[0].Expression;
        return first.IsKind(SyntaxKind.TrueLiteralExpression);
    }

    /// <summary>Returns true when the type is the hybrid aggregate mapping helper type; otherwise false.</summary>
    /// <param name="type">The containing type under inspection, or null when the call has none.</param>
    /// <returns>True when the type name names a hybrid aggregate mapping helper.</returns>
    private static bool IsHybridMappingType(ITypeSymbol? type) =>
        type is not null && type.Name.IndexOf("HybridAggregate", StringComparison.Ordinal) >= 0;

    /// <summary>Returns true when the type belongs to Marten or to Entity Framework Core; otherwise false.</summary>
    /// <param name="type">The containing type under inspection, or null when the call has none.</param>
    /// <returns>True when a namespace segment is Marten at the root or EntityFrameworkCore anywhere.</returns>
    private static bool IsMartenOrEfCoreType(ITypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        for (INamespaceSymbol? current = type.ContainingNamespace; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            if (current.Name.Equals("EntityFrameworkCore", StringComparison.Ordinal))
            {
                return true;
            }

            if (current.Name.Equals("Marten", StringComparison.Ordinal) && current.ContainingNamespace.IsGlobalNamespace)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the simple name of the invoked member, or an empty string when the invocation has none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The invoked member name.</returns>
    private static string MemberNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };
}
