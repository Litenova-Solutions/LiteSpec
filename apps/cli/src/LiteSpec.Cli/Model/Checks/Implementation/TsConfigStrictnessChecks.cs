using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>Checks that every declared Svelte frontend's <c>tsconfig.json</c> enables every required strict compiler flag.</summary>
/// <follows>litespec/packs/svelte/structure#apply-strict-typescript-flags</follows>
internal static class TsConfigStrictnessChecks
{
    /// <summary>Reports tsconfig-strictness-drift.</summary>
    /// <param name="model">The loaded project model that holds the declared frontends and the parsed tsconfig flags.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: false))
        {
            return;
        }

        var flagsByFrontend = ModelBuilder.FrontendCodingFactsOf(model).TsConfigFlags;

        foreach (var frontend in model.Config.Frontends)
        {
            if (!IsSvelte(frontend) || !flagsByFrontend.TryGetValue(frontend.Name, out var flags))
            {
                continue;
            }

            var missing = MissingFlagsOf(flags);

            if (missing.Count == 0)
            {
                continue;
            }

            findings.Add(new Finding(
                "tsconfig-strictness-drift",
                $"Frontend '{frontend.Name}' tsconfig.json omits '{string.Join("', '", missing)}'.",
                flags.File,
                1,
                null)
            {
                Reader = Finding.TypeScriptReader,
                ReaderIsQualified = model.TypeScriptQualified,
            });
        }
    }

    /// <summary>The required strict compiler flags <paramref name="flags" /> leaves off, in declaration order.</summary>
    /// <param name="flags">The parsed tsconfig strict flags of one frontend.</param>
    /// <returns>The omitted flag names.</returns>
    private static List<string> MissingFlagsOf(TsConfigFlagsFact flags)
    {
        var missing = new List<string>();

        if (!flags.Strict)
        {
            missing.Add("strict");
        }

        if (!flags.NoUncheckedIndexedAccess)
        {
            missing.Add("noUncheckedIndexedAccess");
        }

        if (!flags.NoImplicitOverride)
        {
            missing.Add("noImplicitOverride");
        }

        if (!flags.NoFallthroughCasesInSwitch)
        {
            missing.Add("noFallthroughCasesInSwitch");
        }

        if (!flags.VerbatimModuleSyntax)
        {
            missing.Add("verbatimModuleSyntax");
        }

        return missing;
    }

    /// <summary>Whether the frontend is a Svelte frontend, the platform whose tsconfig strict flags this check governs.</summary>
    /// <param name="frontend">The declared frontend under test.</param>
    /// <returns>True when the frontend declares the svelte platform; otherwise false.</returns>
    private static bool IsSvelte(FrontendConfig frontend) =>
        string.Equals(frontend.Platform, "svelte", StringComparison.OrdinalIgnoreCase);
}
