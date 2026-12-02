using LiteSpec.Model;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Review;

/// <summary>The repository method budget: an aggregate repository declares its own writes, and analytical and reporting queries move to ReadModels or the read context.</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
internal static class RepositoryBudgetChecks
{
    /// <summary>
    ///     The most methods one repository interface declares: a repository past twelve methods
    ///     answers analytical and reporting questions that belong in a read model or the read
    ///     context instead of the aggregate boundary.
    /// </summary>
    internal const int MaxMethods = 12;

    /// <summary>Reports each repository interface declaring more than the method budget.</summary>
    /// <param name="model">The loaded project model that holds the consumer configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers("repository-method-limit", model.Config.Extensions))
        {
            return;
        }

        foreach (var source in ReviewSources.Trees(model.Config))
        {
            foreach (var declared in source.Tree.GetRoot().DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                var name = declared.Identifier.ValueText;

                if (!IsRepository(name))
                {
                    continue;
                }

                var count = declared.Members.OfType<MethodDeclarationSyntax>().Count();

                if (count <= MaxMethods)
                {
                    continue;
                }

                findings.Add(new Finding(
                    "repository-method-limit",
                    $"Interface '{name}' declares {count} methods; move analytical and reporting queries to ReadModels/ or IReadDbContext so the interface declares {MaxMethods} or fewer.",
                    source.File,
                    LineOf(source, declared),
                    null));
            }
        }
    }

    /// <summary>Whether the interface name states an aggregate repository: an I-prefixed name ending in Repository.</summary>
    /// <param name="name">The interface name.</param>
    /// <returns>True when the name states a repository interface.</returns>
    private static bool IsRepository(string name) =>
        name.StartsWith('I') && name.EndsWith("Repository", StringComparison.Ordinal);

    /// <summary>The line the interface name sits on, counted from one.</summary>
    /// <param name="source">The file with its parsed tree.</param>
    /// <param name="declared">The interface declaration.</param>
    /// <returns>The 1-based line of the interface name.</returns>
    private static int LineOf(ReviewSources.ReviewSource source, InterfaceDeclarationSyntax declared) =>
        source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
}
