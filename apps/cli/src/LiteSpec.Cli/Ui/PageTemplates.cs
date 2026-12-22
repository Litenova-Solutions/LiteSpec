using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;

namespace LiteSpec.Cli.Ui;

/// <summary>
///     The archetype-to-template mapping of the UI Registry. Each archetype has one default page template: the
///     UI Registry item whose meta names it in defaultTemplateFor. The template's component is the base name of its
///     block file. The sync, the task packet and the scaffold read the mapping here, and nowhere else.
/// </summary>
/// <follows>litespec/core/ui-page-types#select-one-screen-archetype</follows>
static class PageTemplates
{
    /// <summary>The archetype a screen without a declared archetype uses.</summary>
    internal const string CustomArchetype = "custom";

    /// <summary>One default page template: the archetype it serves, its UI Registry item and its component name.</summary>
    /// <param name="Archetype">The archetype the template is the default for.</param>
    /// <param name="Item">The UI Registry item name.</param>
    /// <param name="Component">The component name, the base name of the item's block file without .svelte.</param>
    internal sealed record Template(string Archetype, string Item, string Component);

    /// <summary>One UI Registry item an archetype allows, with the regions it may occupy.</summary>
    /// <param name="Name">The UI Registry item name.</param>
    /// <param name="Regions">The regions the item may occupy, comma separated.</param>
    /// <param name="WhenToUse">The when-to-use sentence of the item.</param>
    internal sealed record AllowedItem(string Name, string Regions, string WhenToUse);

    /// <summary>The archetype a screen uses: its declared archetype, or custom when it declares none.</summary>
    /// <param name="declared">The declared archetype, or null or empty when the screen declares none.</param>
    /// <returns>The archetype the template mapping is read with.</returns>
    internal static string ArchetypeOf(string? declared) => string.IsNullOrEmpty(declared) ? CustomArchetype : declared;

    /// <summary>Finds the default page template of one archetype.</summary>
    /// <param name="archetype">The archetype, such as list.</param>
    /// <param name="template">The default template, or null when the lookup fails.</param>
    /// <param name="error">The reason the lookup fails, or null when it succeeds.</param>
    /// <returns>True when exactly one page template serves the archetype.</returns>
    internal static bool TryTemplateOf(string archetype, out Template? template, out string? error)
    {
        template = null;
        if (UiRegistryCommand.ReadItems(out var items) is { } failure)
        {
            error = failure;
            return false;
        }

        var named = items
            .Where(item => item.Type == "registry:block" && UiRegistryCommand.Text(item.Meta, "defaultTemplateFor") == archetype)
            .ToList();
        if (named.Count == 0)
        {
            error = $"The UI Registry names no default page template for archetype '{archetype}'.";
            return false;
        }

        if (named.Count > 1)
        {
            error = $"The UI Registry names more than one default page template for archetype '{archetype}': {string.Join(", ", named.Select(item => item.Name))}.";
            return false;
        }

        var item = named[0];
        var block = item.Files.FirstOrDefault(file => file.Path.EndsWith(".svelte", StringComparison.OrdinalIgnoreCase));
        if (block is null)
        {
            error = $"UI Registry item '{item.Name}' is a page template but names no .svelte file.";
            return false;
        }

        template = new Template(archetype, item.Name, Path.GetFileNameWithoutExtension(block.Path));
        error = null;
        return true;
    }

    /// <summary>Lists the UI Registry items whose usage contract allows one archetype, in registry order.</summary>
    /// <param name="archetype">The archetype, such as list.</param>
    /// <param name="allowed">The allowed items; empty when no item names the archetype.</param>
    /// <param name="error">The reason the registry cannot be read, or null when it loaded.</param>
    /// <returns>True when the UI Registry loaded.</returns>
    internal static bool TryAllowedItems(string archetype, out IReadOnlyList<AllowedItem> allowed, out string? error)
    {
        allowed = [];
        if (UiRegistryCommand.ReadItems(out var items) is { } failure)
        {
            error = failure;
            return false;
        }

        allowed = items
            .Where(item => item.Meta?["archetypes"] is JsonArray serves && serves.Any(value => value?.GetValue<string>() == archetype))
            .Select(item => new AllowedItem(
                item.Name,
                UiRegistryCommand.Words(item.Meta, "regions"),
                UiRegistryCommand.Or(UiRegistryCommand.Text(item.Meta, "whenToUse"))))
            .ToList();
        error = null;
        return true;
    }
}
