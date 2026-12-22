using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2067: only the single Platform commit post-handler calls SaveChanges on the scoped session or DbContext; every other caller stages in memory.</summary>
/// <follows>litespec/core/backend-persistence#commit-each-command-pipeline-once</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SingleCommitPostHandlerAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2067);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the single commit post handler analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => Analyze(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!IsSaveChangesMethod(method.Name))
        {
            return;
        }

        var owner = InnermostType(context.ContainingSymbol);
        if (owner is null)
        {
            return;
        }

        if (IsPlatformCommitPostHandler(owner, context.Operation.Syntax?.SyntaxTree.FilePath ?? string.Empty))
        {
            return;
        }

        foreach (var contract in owner.AllInterfaces)
        {
            if (contract.Name == "IEnrichedProjection")
            {
                return;
            }
        }

        // A DbContext or UnitOfWork facade delegating its own SaveChanges/SaveChangesAsync
        // to the underlying store context is part of the persistence abstraction, not a stray commit caller.
        if (IsCommitTarget(owner)
            && context.ContainingSymbol is IMethodSymbol enclosingMethod
            && IsSaveChangesMethod(enclosingMethod.Name))
        {
            return;
        }

        // Handlers and repositories are LS2062's charge: one direct commit reports once there,
        // not again here. This rule keeps only the owners LS2062 does not cover.
        if (IsHandlerOrRepository(owner, context.Operation.Syntax?.SyntaxTree.FilePath ?? string.Empty))
        {
            return;
        }

        var receiverType = invocation.Instance?.Type ?? method.ContainingType;
        if (receiverType is null || !IsCommitTarget(receiverType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2067, MemberLocation(invocation), owner.Name, method.Name));
    }

    /// <summary>Returns true when the name is a save changes commit method; otherwise false.</summary>
    /// <param name="name">The method name under inspection.</param>
    /// <returns>True when the name is SaveChanges or SaveChangesAsync; otherwise false.</returns>
    private static bool IsSaveChangesMethod(string name) =>
        name.Equals("SaveChanges", StringComparison.Ordinal)
        || name.Equals("SaveChangesAsync", StringComparison.Ordinal);

    /// <summary>Returns true when the type is the Platform commit post-handler: its name ends in PostHandler and its file sits under a Platform folder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the type is the single commit post-handler.</returns>
    private static bool IsPlatformCommitPostHandler(INamedTypeSymbol type, string filePath)
    {
        if (!type.Name.EndsWith("PostHandler", StringComparison.Ordinal))
        {
            return false;
        }

        var segments = filePath.Replace('\\', '/').Split('/');
        foreach (var segment in segments)
        {
            if (segment.Equals("Platform", StringComparison.Ordinal)
                || segment.EndsWith(".Platform", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a session, context, or unit of work; otherwise false.</summary>
    /// <param name="type">The receiver type under inspection.</param>
    /// <returns>True when the type is IDocumentSession, a DbContext, or a unit-of-work type; otherwise false.</returns>
    private static bool IsCommitTarget(ITypeSymbol type)
    {
        if (IsCommitTargetName(type.Name))
        {
            return true;
        }

        for (INamedTypeSymbol? current = type.BaseType; current != null; current = current.BaseType)
        {
            if (IsCommitTargetName(current.Name))
            {
                return true;
            }
        }

        foreach (INamedTypeSymbol contract in type.AllInterfaces)
        {
            if (IsCommitTargetName(contract.Name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the name is a session, context, or unit-of-work name; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True when the name is IDocumentSession, ends in DbContext (IReadDbContext aside, as LS2011 reads it), or ends in UnitOfWork; otherwise false.</returns>
    private static bool IsCommitTargetName(string name) =>
        name == "IDocumentSession"
        || (name.EndsWith("DbContext", StringComparison.Ordinal)
            && !name.Equals("IReadDbContext", StringComparison.Ordinal))
        || name.EndsWith("UnitOfWork", StringComparison.Ordinal);

    /// <summary>Returns true when the type is a handler or a repository, the owners LS2062 already reports; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the type name ends in Handler or Repository, when it is a pipeline behavior or middleware, or when an implemented non-framework contract does; otherwise false.</returns>
    private static bool IsHandlerOrRepository(INamedTypeSymbol type, string filePath)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("Handler", StringComparison.Ordinal)
            || type.Name.EndsWith("Repository", StringComparison.Ordinal)
            || IsPipelineBehaviorOrMiddleware(type.Name, filePath))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (IsFrameworkContract(contract))
            {
                continue;
            }

            if (contract.Name.EndsWith("Handler", StringComparison.Ordinal)
                || contract.Name.EndsWith("Repository", StringComparison.Ordinal)
                || IsPipelineBehaviorOrMiddleware(contract.Name, filePath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the name is a pipeline behavior or middleware name inside a Pipeline folder; otherwise false.</summary>
    /// <param name="name">The type or contract name under inspection.</param>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when the name ends in Behavior or Middleware and the file sits under a Pipeline folder; otherwise false.</returns>
    private static bool IsPipelineBehaviorOrMiddleware(string name, string filePath)
    {
        if (!name.EndsWith("Behavior", StringComparison.Ordinal)
            && !name.EndsWith("Middleware", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var segment in filePath.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("Pipeline", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the contract belongs to a framework; otherwise false.</summary>
    /// <param name="contract">The implemented contract under inspection.</param>
    /// <returns>True when the contract namespace is System or Microsoft, or starts with either; otherwise false.</returns>
    private static bool IsFrameworkContract(INamedTypeSymbol contract)
    {
        var name = contract.ContainingNamespace?.ToDisplayString();
        return name != null
            && (name.Equals("System", StringComparison.Ordinal)
                || name.StartsWith("System.", StringComparison.Ordinal)
                || name.Equals("Microsoft", StringComparison.Ordinal)
                || name.StartsWith("Microsoft.", StringComparison.Ordinal));
    }

    /// <summary>Returns the innermost type holding the symbol, or null when no type does.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The holding type, or null when none applies.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location.</returns>
    private static Location MemberLocation(IInvocationOperation invocation)
    {
        if (invocation.Syntax is InvocationExpressionSyntax syntax)
        {
            if (syntax.Expression is MemberAccessExpressionSyntax access)
            {
                return access.Name.GetLocation();
            }

            if (syntax.Expression is MemberBindingExpressionSyntax binding)
            {
                return binding.Name.GetLocation();
            }

            return syntax.Expression.GetLocation();
        }

        return invocation.Syntax.GetLocation();
    }
}
