using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     The frontend paths one route render reads: the roots the plan resolves the route
///     files against. The import paths a generated route carries are SvelteKit aliases,
///     not file paths, so only the roots matter here.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record FrontendInfo(string Name, string Path, string RoutesRoot, string ModulesRoot, string FrameRoot)
{
    /// <summary>Reads the frontend paths from a declared frontend.</summary>
    /// <param name="frontend">The declared frontend.</param>
    /// <returns>The frontend paths one route render reads.</returns>
    public static FrontendInfo From(FrontendConfig frontend) =>
        new(frontend.Name, frontend.Path, frontend.RoutesRoot, frontend.ModulesRoot, frontend.FrameRoot);
}
