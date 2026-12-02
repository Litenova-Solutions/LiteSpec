namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     One generated route: the page file and the load file of a screen, with the paths
///     the frontend reads them at. The command writes both beside the browser entry point
///     routes; the sync-drift check compares both.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal sealed record GeneratedRoute(string SveltePath, string Svelte, string TypeScriptPath, string TypeScript)
{
    /// <summary>The absolute page file path under a frontend root.</summary>
    /// <param name="frontendPath">The absolute frontend path.</param>
    /// <returns>The absolute page file path.</returns>
    public string SvelteAbsolutePath(string frontendPath) => Combine(frontendPath, SveltePath);

    /// <summary>The absolute load file path under a frontend root.</summary>
    /// <param name="frontendPath">The absolute frontend path.</param>
    /// <returns>The absolute load file path.</returns>
    public string TypeScriptAbsolutePath(string frontendPath) => Combine(frontendPath, TypeScriptPath);

    /// <summary>Combines a frontend root with a forward-slash relative route path.</summary>
    /// <param name="root">The absolute frontend path.</param>
    /// <param name="relative">The relative path, written with forward slashes.</param>
    /// <returns>The absolute combined path.</returns>
    static string Combine(string root, string relative) =>
        Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
}
