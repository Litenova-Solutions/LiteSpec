using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     Renders the starting route of a screen whose page type is not generated: the page file
///     a person finishes by hand, composing the page type component with the regions the
///     screen fills in its slots. The file carries no generated header, so
///     <c>litespec sync</c> never owns it and never overwrites it.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ScreenScaffoldRender
{
    /// <summary>Renders the starting page file of a special or project page type screen.</summary>
    /// <param name="screen">The screen record holding the title and slots.</param>
    /// <param name="pageType">The page type the route composes.</param>
    /// <param name="regions">The page type regions in display order.</param>
    /// <param name="model">The built project model holding the screens the slots name.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string Render(
        Record screen,
        string pageType,
        IReadOnlyList<ScreenScaffoldPlan.ScreenRegion> regions,
        ProjectModel model)
    {
        var lines = new List<string>();
        lines.AddRange(MarkLines(screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add($"  import {{ {pageType} }} from \"@litespec/ui-svelte\";");
        lines.Add("</script>");
        lines.Add("");
        lines.Add($"<{pageType}");
        lines.Add($"  title={{{Quoted(screen.Title)}}}");

        foreach (var region in regions)
        {
            if (SlotOf(screen, region.Name) is not { } slot)
            {
                continue;
            }

            lines.Add($"  {region.Name}={{{ValueOf(slot, region, screen, model)}}}");
        }

        lines.Add("/>");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the starting page file of a local custom layout screen: the region components it names.</summary>
    /// <param name="screen">The screen record holding the title.</param>
    /// <param name="regions">The custom regions in display order.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string RenderCustom(Record screen, IReadOnlyList<ScreenScaffoldPlan.ScreenRegion> regions)
    {
        var lines = new List<string>();
        lines.AddRange(MarkLines(screen.Id));
        lines.Add("<script lang=\"ts\">");

        foreach (var region in regions.Where(region => region.Component is { Length: > 0 }))
        {
            lines.Add($"  import {region.Component} from \"./{region.Component}.visual.svelte\";");
        }

        lines.Add("</script>");
        lines.Add("");

        foreach (var region in regions)
        {
            if (region.Component is not { Length: > 0 })
            {
                continue;
            }

            lines.Add($"<{region.Component} />");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The module script marking the route file with the screen record it implements.</summary>
    /// <param name="screenId">The screen identifier.</param>
    /// <returns>The module script lines.</returns>
    private static List<string> MarkLines(string screenId) =>
        Sync.Screens.ScreenRouteMark.Lines(screenId);

    /// <summary>The Svelte expression of one filled region: the address a screen slot resolves to, or the slot JSON.</summary>
    /// <param name="slot">The slot value the screen states.</param>
    /// <param name="region">The region the slot fills.</param>
    /// <param name="screen">The screen record holding the route the address reads.</param>
    /// <param name="model">The built project model holding the screens the slot names.</param>
    /// <returns>The expression text.</returns>
    private static string ValueOf(JsonElement slot, ScreenScaffoldPlan.ScreenRegion region, Record screen, ProjectModel model)
    {
        if (region.Holds == "screen")
        {
            return AddressOf(slot, screen, model);
        }

        if (region.Holds == "screens" && slot.ValueKind == JsonValueKind.Array)
        {
            var hrefs = slot.EnumerateArray().Select(entry => AddressOf(entry, screen, model));

            return $"[{string.Join(", ", hrefs)}]";
        }

        return Compact(slot);
    }

    /// <summary>The address a screen slot resolves to: the target screen's route reading the current page, or the stated value when it resolves to none.</summary>
    /// <param name="slot">The slot value naming the screen.</param>
    /// <param name="screen">The screen record holding the route the address reads.</param>
    /// <param name="model">The built project model holding the screen records.</param>
    /// <returns>The address expression, or the quoted stated value.</returns>
    private static string AddressOf(JsonElement slot, Record screen, ProjectModel model)
    {
        if (slot.ValueKind == JsonValueKind.String
            && slot.GetString() is { Length: > 0 } target
            && model.ById.TryGetValue(target, out var record)
            && record.Field(RecordFields.Route) is { Length: > 0 } route)
        {
            return Sync.Screens.ScreenRouteRenderers.PageAddress(
                screen.Id,
                screen.Field(RecordFields.Route) ?? "",
                route);
        }

        return slot.ValueKind == JsonValueKind.String ? Quoted(slot.GetString() ?? "") : Compact(slot);
    }

    /// <summary>The slots object entry of one region, or null when the screen fills none.</summary>
    /// <param name="screen">The screen record holding the slots.</param>
    /// <param name="region">The region name.</param>
    /// <returns>The slot value, or null.</returns>
    private static JsonElement? SlotOf(Record screen, string region)
    {
        if (screen.Raw.ValueKind == JsonValueKind.Object
            && screen.Raw.TryGetProperty(RecordFields.Slots, out var slots)
            && slots.ValueKind == JsonValueKind.Object
            && slots.TryGetProperty(region, out var value))
        {
            return value;
        }

        return null;
    }

    /// <summary>The double-quoted form of a label, escaped for a Svelte expression.</summary>
    /// <param name="text">The label text.</param>
    /// <returns>The quoted literal.</returns>
    private static string Quoted(string text) =>
        "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal) + "\"";

    /// <summary>The compact JSON of a slot value, with each opening angle bracket escaped for Svelte.</summary>
    /// <param name="slot">The slot value.</param>
    /// <returns>The compact JSON text.</returns>
    private static string Compact(JsonElement slot) => Write(slot).Replace("<", "\\u003c", StringComparison.Ordinal);

    /// <summary>Writes one JSON value in compact form, preserving the record's member order.</summary>
    /// <param name="node">The value to write.</param>
    /// <returns>The compact JSON text.</returns>
    private static string Write(JsonElement node)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Object:
                var members = new List<string>();

                foreach (var property in node.EnumerateObject())
                {
                    members.Add($"{Quoted(property.Name)}: {Write(property.Value)}");
                }

                return $"{{{string.Join(", ", members)}}}";
            case JsonValueKind.Array:
                return $"[{string.Join(", ", node.EnumerateArray().Select(Write))}]";
            case JsonValueKind.String:
                return Quoted(node.GetString() ?? "");
            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return "null";
            default:
                return node.GetRawText();
        }
    }
}
