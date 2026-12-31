namespace LiteSpec.Cli.Ui;

/// <summary>
///     Maps each LiteSpec screen archetype to its default LiteUI locked page frame
///     from <c>@liteui/svelte</c>. The sync, task packet, and scaffold read the mapping
///     here and nowhere else.
/// </summary>
static class PageTemplates
{
    /// <summary>The archetype a screen without a declared archetype uses.</summary>
    internal const string CustomArchetype = "custom";

    /// <summary>The package that ships every sealed LiteUI page frame.</summary>
    internal const string PackageName = "@liteui/svelte";

    /// <summary>One default page frame: the archetype it serves, the LiteUI package, and the frame component name.</summary>
    /// <param name="Archetype">The archetype the frame is the default for.</param>
    /// <param name="Item">The LiteUI package name that exports the frame.</param>
    /// <param name="Component">The LiteUI locked page frame component name.</param>
    internal sealed record Template(string Archetype, string Item, string Component);

    /// <summary>The archetype a screen uses: its declared archetype, or custom when it declares none.</summary>
    /// <param name="declared">The declared archetype, or null or empty when the screen declares none.</param>
    /// <returns>The archetype the frame mapping is read with.</returns>
    internal static string ArchetypeOf(string? declared) => string.IsNullOrEmpty(declared) ? CustomArchetype : declared;

    /// <summary>Finds the default LiteUI locked page frame of one archetype.</summary>
    /// <param name="archetype">The archetype, such as list or dashboard.</param>
    /// <param name="template">The resolved frame template.</param>
    /// <param name="error">Always null for known or custom archetypes.</param>
    /// <returns>True when a LiteUI page frame serves the archetype.</returns>
    internal static bool TryTemplateOf(string archetype, out Template? template, out string? error)
    {
        var component = archetype.Trim().ToLowerInvariant() switch
        {
            "home" or "dashboard" or "report" => "DashboardPage",
            "list" => "ListPage",
            "detail" => "DetailPage",
            "settings" => "SettingsPage",
            _ => "WorkbenchPage",
        };

        template = new Template(archetype, PackageName, component);
        error = null;
        return true;
    }
}
