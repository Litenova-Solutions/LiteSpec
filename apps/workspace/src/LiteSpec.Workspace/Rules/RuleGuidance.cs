using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;

namespace LiteSpec.Cli.Rules;

/// <summary>
///     Resolves the owning architecture guide, design skill, compiled Roslyn and CLI rules,
///     and project conventions and waivers that govern a file path or record target.
/// </summary>
internal static class RuleGuidance
{
    /// <summary>Resolved guidance for one rules target.</summary>
    /// <param name="Context">The resolved path or record context.</param>
    /// <param name="Guide">The owning architecture guide path under <c>docs/</c>.</param>
    /// <param name="Skill">The owning design skill name.</param>
    /// <param name="RoslynRules">Active compile-time Roslyn rules governing this context.</param>
    /// <param name="CliRules">Active cross-repository CLI checks governing this context.</param>
    /// <param name="Conventions">Matching project conventions from <c>.litespec/governance/conventions/</c>.</param>
    /// <param name="Waivers">Live waivers from <c>.litespec/governance/waivers/</c> covering this target.</param>
    internal sealed record Guidance(
        PathContext Context,
        string Guide,
        string Skill,
        IReadOnlyList<ExecutableRule> RoslynRules,
        IReadOnlyList<ExecutableRule> CliRules,
        IReadOnlyList<ProvisionEntry> Conventions,
        IReadOnlyList<WaiverFiles.Waiver> Waivers);

    /// <summary>Intent-layer record artifacts.</summary>
    private static readonly HashSet<string> IntentArtifacts = new(StringComparer.Ordinal)
    {
        "product", "goal", "problem", "feature", "requirement", "direction",
        "constraint", "research", "actor", "role", "flow", "decision",
    };

    /// <summary>Behavior-layer record artifacts.</summary>
    private static readonly HashSet<string> BehaviorArtifacts = new(StringComparer.Ordinal)
    {
        "module", "aggregate", "use-case", "result", "scenario", "rule", "rulebook",
        "domain-event", "integration-event", "reaction", "job", "notification",
        "permission", "permission-set", "setting", "external-system", "entry-point",
        "screen", "process", "read-model", "rule-table", "refusal-set",
    };

    /// <summary>Computes the compiled Rule-as-Code guidance for <paramref name="context"/>.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="context">The resolved target context.</param>
    /// <param name="conventions">Loaded project conventions.</param>
    /// <param name="waivers">Loaded live waivers.</param>
    /// <returns>The resolved guidance bundle.</returns>
    public static Guidance For(
        ConsumerConfig config,
        PathContext context,
        IReadOnlyList<ProvisionEntry> conventions,
        IReadOnlyList<WaiverFiles.Waiver> waivers)
    {
        var (guide, skill) = GuideAndSkillFor(context);
        var roslyn = RoslynRulesFor(context);
        var cli = CliRulesFor(context);

        var candidates = context.GlobCandidates(config);
        var matchingConventions = conventions
            .Where(convention => ConventionApplies(convention, context, candidates))
            .OrderBy(convention => convention.Id, StringComparer.Ordinal)
            .ToList();
        var coveringWaivers = waivers
            .Where(waiver => WaiverFiles.Covers(waiver, context, candidates))
            .OrderBy(waiver => waiver.Id, StringComparer.Ordinal)
            .ToList();

        return new Guidance(context, guide, skill, roslyn, cli, matchingConventions, coveringWaivers);
    }

    /// <summary>Selects the owning architecture guide and design skill for <paramref name="context"/>.</summary>
    /// <param name="context">The resolved target context.</param>
    /// <returns>The docs-relative guide path and owning design skill name.</returns>
    internal static (string Guide, string Skill) GuideAndSkillFor(PathContext context) =>
        context.Concern switch
        {
            "domain" => ("docs/architecture/domain.md", "litespec-domain-design"),
            "application" => ("docs/architecture/application.md", "litespec-application-design"),
            "infrastructure" or "ports" => ("docs/architecture/persistence.md", "litespec-application-design"),
            "web-api" => ("docs/architecture/webapi.md", "litespec-application-design"),
            "tests" => ("docs/architecture/verification.md", "litespec-verification-design"),
            "frontend-ui" or "frontend-data" => ("docs/architecture/svelte.md", "litespec-svelte-design"),
            "records" when IntentArtifacts.Contains(context.Artifact) => ("docs/architecture/intent.md", "litespec"),
            "records" when BehaviorArtifacts.Contains(context.Artifact) => ("docs/architecture/behavior.md", "litespec"),
            _ => ("docs/architecture/layers-and-records.md", "litespec"),
        };

    /// <summary>Filters compiled Roslyn rules that apply to <paramref name="context"/>.</summary>
    /// <param name="context">The target context.</param>
    /// <returns>Applicable Roslyn rules in ID order.</returns>
    private static List<ExecutableRule> RoslynRulesFor(PathContext context)
    {
        if (context.IsRecord || context.Concern is "records" or "frontend-ui" or "frontend-data" or "operations" or "workspace")
        {
            return [];
        }

        return context.Concern switch
        {
            "domain" => RuleCatalog.Roslyn
                .Where(rule => rule.Category is "LiteSpec.Domain" or "LiteSpec.Style")
                .ToList(),
            "application" => RuleCatalog.Roslyn
                .Where(rule => rule.DocPage is "architecture/application" or "architecture/analyzers")
                .ToList(),
            "infrastructure" or "ports" => RuleCatalog.Roslyn
                .Where(rule => rule.DocPage is "architecture/persistence" or "architecture/application" or "architecture/analyzers")
                .ToList(),
            "web-api" => RuleCatalog.Roslyn
                .Where(rule => rule.DocPage is "architecture/webapi" or "architecture/analyzers")
                .ToList(),
            "tests" => RuleCatalog.Roslyn
                .Where(rule => rule.Category is "LiteSpec.Tests" or "LiteSpec.Traceability")
                .ToList(),
            _ => [],
        };
    }

    /// <summary>Filters compiled CLI checks that apply to <paramref name="context"/>.</summary>
    /// <param name="context">The target context.</param>
    /// <returns>Applicable CLI rules in code order.</returns>
    private static List<ExecutableRule> CliRulesFor(PathContext context)
    {
        string[] allowedPages = context.Concern switch
        {
            "records" when IntentArtifacts.Contains(context.Artifact) => ["architecture/intent", "architecture/layers-and-records"],
            "records" when BehaviorArtifacts.Contains(context.Artifact) => ["architecture/behavior", "architecture/layers-and-records"],
            "tests" => ["architecture/verification"],
            "frontend-ui" or "frontend-data" => ["architecture/svelte", "architecture/layers-and-records"],
            _ => ["architecture/layers-and-records"],
        };

        var set = new HashSet<string>(allowedPages, StringComparer.Ordinal);
        return RuleCatalog.Cli
            .Where(rule => rule.DocPage is not null && set.Contains(rule.DocPage))
            .ToList();
    }

    /// <summary>Reports whether a project convention applies to <paramref name="context"/>.</summary>
    /// <param name="convention">The project convention entry.</param>
    /// <param name="context">The target context.</param>
    /// <param name="candidates">Path spellings for glob matching.</param>
    /// <returns>True when the convention applies to this target.</returns>
    private static bool ConventionApplies(ProvisionEntry convention, PathContext context, IReadOnlyList<string> candidates)
    {
        if (string.IsNullOrWhiteSpace(convention.AppliesTo))
        {
            return true;
        }

        if (ConventionFiles.IsGlobForm(convention.AppliesTo))
        {
            return candidates.Any(candidate => Glob.Matches(convention.AppliesTo, candidate));
        }

        if (ConventionFiles.IsScopeForm(convention.AppliesTo))
        {
            var fields = LiteSpec.Standards.Scopes.ParseScopeFields(convention.AppliesTo);
            foreach (var field in fields)
            {
                var ok = field.Name.ToLowerInvariant() switch
                {
                    "stack" => context.Stack.Length > 0 && field.Values.Contains(context.Stack, StringComparer.OrdinalIgnoreCase),
                    "concern" => context.Concern.Length > 0 && field.Values.Contains(context.Concern, StringComparer.OrdinalIgnoreCase),
                    "artifact" => field.Values.Contains("any", StringComparer.OrdinalIgnoreCase)
                        || (context.Artifact.Length > 0 && field.Values.Contains(context.Artifact, StringComparer.OrdinalIgnoreCase)),
                    _ => true,
                };
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }
}
