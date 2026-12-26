using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Review;

/// <summary>The effects queries budget: a use case reads through at most three inline queries, and wider reads move to a local read model or screen composition.</summary>
/// <follows>litespec/core/backend-application#read-another-modules-state-through-a-read-model</follows>
internal static class EffectsQueriesBudgetChecks
{
    /// <summary>
    ///     The most inline queries one use case declares in its effects: a use case past three
    ///     queries composes screens or reads a local read model instead of fanning out to every
    ///     owner query.
    /// </summary>
    internal const int MaxQueries = 3;

    /// <summary>Reports each use case declaring more than the inline queries budget, in identifier order.</summary>
    /// <param name="model">The loaded project model that holds every use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers("effects-queries-limit", model.Config.Extensions))
        {
            return;
        }

        foreach (var useCase in model.Records
            .Where(record => !record.Derived && record.Type == RecordTypes.UseCase)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var count = EffectEdges.UseCaseEdges(useCase).Count(edge => edge.Verb == RecordFields.Queries);

            if (count <= MaxQueries)
            {
                continue;
            }

            findings.Add(new Finding(
                "effects-queries-limit",
                $"Use case '{useCase.Id}' declares {count} effects.queries; move the reads to a local ReadModel or compose the screens that own them.",
                useCase.File,
                useCase.Line,
                SubjectOf(useCase)));
        }
    }
}
