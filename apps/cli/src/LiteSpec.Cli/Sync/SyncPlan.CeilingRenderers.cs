using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The ceiling-renderer part of <see cref="SyncPlan" />: partial collector hooks for the seven
///     high-automation ceiling sync kinds (<c>command-handlers</c>, <c>query-handlers</c>,
///     <c>external-systems</c>, <c>notifications</c>, <c>screen-data-slices</c>,
///     <c>screen-forms</c>, and <c>screen-shells</c>), target path validation helpers, clock
///     abstraction expressions, and orphan deletion for generated frontend slices and shells.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
#pragma warning disable SA1649 // The partial sync plan hook lives in its own file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated command handler partials when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="warnings">The non-blocking warning list.</param>
    static partial void CollectCommandHandlers(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors, List<string> warnings);

    /// <summary>Collects generated sweep selection ports, Marten readers, and dispatch command handlers when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectSweepPersistence(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated query handler partials when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="warnings">The non-blocking warning list.</param>
    static partial void CollectQueryHandlers(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors, List<string> warnings);

    /// <summary>Collects generated external-system ports, clients, adapters, and port stubs when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectExternalSystems(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated typed notifications, deduplication keys, dispatchers, and registries when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectNotifications(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated screen data slices (<c>queries.generated.ts</c>, <c>commands.generated.ts</c>, <c>prefetch.generated.ts</c>, and <c>+page.ts</c>) when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScreenDataSlices(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated headless screen form controllers (<c>forms.generated.svelte.ts</c>) when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScreenForms(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Collects generated opt-in Svelte 5 screen archetype shells (<c>*ScreenShell.generated.svelte</c>) when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectScreenShells(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors);

    /// <summary>Validates path constraints specific to ceiling sync targets (<c>{screen}</c> placeholder for slice/form targets, and <c>src/</c> containment for <c>screen-shells</c>).</summary>
    /// <param name="config">The consumer project configuration.</param>
    /// <param name="target">The sync target under validation.</param>
    /// <param name="error">The diagnostic message when validation fails.</param>
    /// <returns>True when the target passes ceiling path validation; otherwise false.</returns>
    internal static bool ValidateCeilingTarget(ConsumerConfig config, SyncTarget target, out string? error)
    {
        error = null;

        if (target.Kind is "screen-data-slices" or "screen-forms")
        {
            if (!target.Path.Contains("{screen}", StringComparison.Ordinal))
            {
                error = $"Sync target '{target.Kind}' path '{target.Path}' must contain the '{{screen}}' placeholder.";
                return false;
            }

            return true;
        }

        if (target.Kind == "screen-shells")
        {
            var resolved = Path.GetFullPath(Path.Combine(config.Root, target.Path.Replace('/', Path.DirectorySeparatorChar)));
            var svelteFrontends = config.Frontends.Where(frontend => frontend.Platform == "svelte").ToList();

            if (svelteFrontends.Count > 0)
            {
                var insideAnyFrontendSrc = svelteFrontends.Any(frontend =>
                {
                    var srcRoot = Path.GetFullPath(Path.Combine(frontend.Path, "src"));
                    return string.Equals(resolved, srcRoot, StringComparison.OrdinalIgnoreCase)
                        || resolved.StartsWith(srcRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                });

                if (!insideAnyFrontendSrc)
                {
                    error = $"Sync target 'screen-shells' path '{target.Path}' must resolve inside a Svelte frontend's 'src/' directory.";
                    return false;
                }
            }
            else
            {
                var normalized = "/" + target.Path.Replace('\\', '/').Trim('/') + "/";

                if (!normalized.Contains("/src/", StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Sync target 'screen-shells' path '{target.Path}' must resolve inside a Svelte frontend's 'src/' directory.";
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Returns the canonical injected parameter type, field name, and timestamp expression for <see cref="TimeProvider" />.</summary>
    /// <param name="clockAbstraction">Unused legacy parameter; LiteSpec 7.0.0 always injects <see cref="TimeProvider" />.</param>
    /// <returns>The parameter type, private field name, and UTC timestamp expression.</returns>
    internal static (string TypeName, string FieldName, string NowExpression) ClockAbstractionOf(string? clockAbstraction = null) =>
        ("TimeProvider", "_timeProvider", "_timeProvider.GetUtcNow()");

    /// <summary>Finds orphaned generated frontend slice files (<c>*.generated.ts</c>, <c>*.generated.svelte.ts</c> under <c>src/lib/screens/</c>) and orphaned <c>*ScreenShell.generated.svelte</c> files under declared <c>screen-shells</c> folders.</summary>
    /// <param name="model">The built project model holding frontends and sync targets.</param>
    /// <param name="produced">The full paths of every file produced by the current sync plan.</param>
    /// <param name="deleted">The set of already scheduled deletion paths to avoid duplicates.</param>
    /// <param name="deletions">The deletion list to append orphaned generated files to.</param>
    internal static void CollectFrontendOrphanDeletions(
        ProjectModel model,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        var screenRoots = new List<string>();
        var seenScreenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var frontend in model.Config.Frontends)
        {
            if (frontend.Platform != "svelte")
            {
                continue;
            }

            var screensRoot = Path.GetFullPath(Path.Combine(frontend.Path, "src", "lib", "screens"));

            if (Directory.Exists(screensRoot) && seenScreenRoots.Add(screensRoot))
            {
                screenRoots.Add(screensRoot);
            }
        }

        foreach (var target in model.Config.Sync.Where(t => t.Kind is "screen-data-slices" or "screen-forms" && t.Stack == "svelte"))
        {
            var idx = target.Path.IndexOf("{screen}", StringComparison.Ordinal);

            if (idx <= 0)
            {
                continue;
            }

            var baseRel = target.Path[..idx].TrimEnd('/', '\\');

            if (baseRel.Length == 0)
            {
                continue;
            }

            var baseAbs = Path.GetFullPath(Path.Combine(model.Config.Root, baseRel.Replace('/', Path.DirectorySeparatorChar)));

            if (Directory.Exists(baseAbs) && seenScreenRoots.Add(baseAbs))
            {
                screenRoots.Add(baseAbs);
            }
        }

        foreach (var root in screenRoots.OrderBy(path => path, StringComparer.Ordinal))
        {
            CollectMatchingOrphans(root, "*.generated.ts", SearchOption.AllDirectories, produced, deleted, deletions);
            CollectMatchingOrphans(root, "*.generated.svelte.ts", SearchOption.AllDirectories, produced, deleted, deletions);
        }

        var shellRoots = new List<string>();
        var seenShellRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var target in model.Config.Sync.Where(t => t.Kind == "screen-shells" && t.Stack == "svelte"))
        {
            var abs = Path.GetFullPath(Path.Combine(model.Config.Root, target.Path.Replace('/', Path.DirectorySeparatorChar)));

            if (Directory.Exists(abs) && seenShellRoots.Add(abs))
            {
                shellRoots.Add(abs);
            }
        }

        foreach (var root in shellRoots.OrderBy(path => path, StringComparer.Ordinal))
        {
            CollectMatchingOrphans(root, "*ScreenShell.generated.svelte", SearchOption.TopDirectoryOnly, produced, deleted, deletions);
        }
    }

    /// <summary>Scans a directory for generated files matching <paramref name="pattern" /> that are absent from <paramref name="produced" />.</summary>
    /// <param name="directory">The root directory to scan.</param>
    /// <param name="pattern">The generated filename wildcard pattern.</param>
    /// <param name="option">Whether to search subdirectories.</param>
    /// <param name="produced">The normalized paths produced by the current sync plan.</param>
    /// <param name="deleted">The set tracking already scheduled deletion paths.</param>
    /// <param name="deletions">The deletion list receiving orphaned files.</param>
    private static void CollectMatchingOrphans(
        string directory,
        string pattern,
        SearchOption option,
        HashSet<string> produced,
        HashSet<string> deleted,
        List<DeletedFile> deletions)
    {
        string[] found;

        try
        {
            found = Directory.GetFiles(directory, pattern, option);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var candidate in found.Select(Path.GetFullPath).OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!produced.Contains(candidate) && deleted.Add(candidate))
            {
                deletions.Add(new DeletedFile(candidate, candidate));
            }
        }
    }
}
#pragma warning restore SA1649
