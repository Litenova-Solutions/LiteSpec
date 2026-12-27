using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2052: a repository under Infrastructure/Persistence/{Aggregates}/ queries and stages only its own aggregate root and never calls a Domain service.</summary>
/// <follows>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SingleAggregateRepositoryAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2052);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Infrastructure;

    /// <summary>
    ///     Registers the analysis actions for the single aggregate repository analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterOperationAction(c => Analyze(c, scope, map), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope, CodeMap map)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        if (InnermostRepository(context.ContainingSymbol) is not INamedTypeSymbol repository)
        {
            return;
        }

        if (!IsAggregatePersistenceFile(context.Operation.Syntax.SyntaxTree.FilePath))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        var expected = AggregateOf(repository.Name);
        if (method.TypeArguments.Length == 1
            && method.TypeArguments[0] is INamedTypeSymbol queried
            && IsAggregateLoadMethod(method.Name)
            && Aggregates.IsRoot(queried)
            && !queried.Name.Equals(expected, StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2052, TypeArgumentLocation(invocation), repository.Name, "names '" + queried.Name + "', the root of another aggregate"));
            return;
        }

        if (IsDomainServiceCall(method, context.Compilation))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2052, MemberLocation(invocation), repository.Name, "calls Domain service '" + method.ContainingType.Name + "." + method.Name + "'"));
        }
    }

    /// <summary>Returns the repository class holding the operation, or null when the operation sits in no *Repository class.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The repository class, or null when none holds the operation.</returns>
    private static INamedTypeSymbol? InnermostRepository(ISymbol symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type
                && type.TypeKind == TypeKind.Class
                && type.Name.EndsWith("Repository", StringComparison.Ordinal))
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns true when the file sits in an aggregate persistence folder: below Infrastructure/Persistence/ but outside its ReadModels/ folder; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when an aggregate persistence folder holds the file; otherwise false.</returns>
    private static bool IsAggregatePersistenceFile(string filePath)
    {
        var unified = filePath.Replace('\\', '/');
        var marker = unified.IndexOf("/Infrastructure/Persistence/", StringComparison.Ordinal);
        if (marker < 0)
        {
            return false;
        }

        var rest = unified.Substring(marker + "/Infrastructure/Persistence/".Length);
        return !rest.Equals("ReadModels", StringComparison.Ordinal)
            && !rest.StartsWith("ReadModels/", StringComparison.Ordinal);
    }

    /// <summary>Returns the aggregate the repository declares: its class name without the Repository suffix and without a Marten or EfCore prefix.</summary>
    /// <param name="repositoryName">The repository class name.</param>
    /// <returns>The declared aggregate name.</returns>
    private static string AggregateOf(string repositoryName)
    {
        var stem = repositoryName.Substring(0, repositoryName.Length - "Repository".Length);

        if (stem.StartsWith("LitePersist", StringComparison.Ordinal) && stem.Length > "LitePersist".Length)
        {
            stem = stem.Substring("LitePersist".Length);
        }
        else if (stem.StartsWith("Marten", StringComparison.Ordinal) && stem.Length > "Marten".Length)
        {
            stem = stem.Substring("Marten".Length);
        }
        else if (stem.StartsWith("EfCore", StringComparison.Ordinal) && stem.Length > "EfCore".Length)
        {
            stem = stem.Substring("EfCore".Length);
        }

        if (stem.EndsWith("LitePersist", StringComparison.Ordinal) && stem.Length > "LitePersist".Length)
        {
            stem = stem.Substring(0, stem.Length - "LitePersist".Length);
        }
        else if (stem.EndsWith("Marten", StringComparison.Ordinal) && stem.Length > "Marten".Length)
        {
            stem = stem.Substring(0, stem.Length - "Marten".Length);
        }
        else if (stem.EndsWith("EfCore", StringComparison.Ordinal) && stem.Length > "EfCore".Length)
        {
            stem = stem.Substring(0, stem.Length - "EfCore".Length);
        }

        return stem;
    }

    /// <summary>Returns true when the method name loads a typed aggregate set or document; otherwise false.</summary>
    /// <param name="name">The method name under inspection.</param>
    /// <returns>True for Set, Query, LoadAsync and LoadManyAsync; otherwise false.</returns>
    private static bool IsAggregateLoadMethod(string name) =>
        name.Equals("Set", StringComparison.Ordinal)
        || name.Equals("Query", StringComparison.Ordinal)
        || name.Equals("LoadAsync", StringComparison.Ordinal)
        || name.Equals("LoadManyAsync", StringComparison.Ordinal);

    /// <summary>Returns true when the call targets a type declared under a Domain/Services/ folder; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when a Domain Services file declares the method's type.</returns>
    private static bool IsDomainServiceCall(IMethodSymbol method, Compilation compilation)
    {
        var file = CodeMap.SourceFileOf(method.ContainingType, compilation);
        return !string.IsNullOrEmpty(file)
            && (file!.Replace('\\', '/').Contains("/Domain/Services/", StringComparison.Ordinal));
    }

    /// <summary>Returns the location of the first type argument.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location.</returns>
    private static Location TypeArgumentLocation(IInvocationOperation invocation)
    {
        if (invocation.Syntax is InvocationExpressionSyntax syntax
            && syntax.Expression is MemberAccessExpressionSyntax access
            && access.Name is GenericNameSyntax generic
            && generic.TypeArgumentList.Arguments.Count > 0)
        {
            return generic.TypeArgumentList.Arguments[0].GetLocation();
        }

        return MemberLocation(invocation);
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
