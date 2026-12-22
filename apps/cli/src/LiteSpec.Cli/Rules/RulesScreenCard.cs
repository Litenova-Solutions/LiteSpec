using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Rules;

/// <summary>
///     The screen card of <c>litespec rules</c>: one restatement of the screen record a
///     route or a screen names, with its advisory archetype, offered use cases,
///     navigation targets, and states, printed before the provisions.
/// </summary>
/// <follows>litespec/core/agent#load-applicable-provisions-before-editing</follows>
static class RulesScreenCard
{
    /// <summary>Prints the screen card when the target names a screen: the screen record itself, a marked route, or a route file.</summary>
    /// <param name="config">The consumer configuration holding the record roots and frontends.</param>
    /// <param name="context">The rules target.</param>
    public static void Print(ConsumerConfig config, PathContext context)
    {
        if (FindRaw(config, context) is not { } found)
        {
            return;
        }

        foreach (var line in DescribeRaw(config, found.Id, found.File, found.Raw))
        {
            CliHost.Out.WriteLine(line);
        }
    }

    /// <summary>The screen card lines for one screen record: identity, job, route, archetype, offers, leadsTo, and states.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="id">The screen record id.</param>
    /// <param name="file">The screen record file, root-relative or absolute.</param>
    /// <param name="raw">The parsed screen record object.</param>
    /// <returns>The card lines.</returns>
    internal static List<string> DescribeRaw(ConsumerConfig config, string id, string file, JsonElement raw)
    {
        _ = config;
        var lines = new List<string>();
        var title = Text(raw, RecordFields.Title);
        lines.Add(title.Length > 0 ? $"Screen: {id} - {title}" : $"Screen: {id}");
        lines.Add($"file: {file}");

        if (Text(raw, RecordFields.Job) is { Length: > 0 } job)
        {
            lines.Add($"job: {job}");
        }

        if (Text(raw, RecordFields.Route) is { Length: > 0 } route)
        {
            lines.Add($"route: {route}");
            lines.Add($"route mark: export const litespec = {{ implements: \"{id}\" }} as const satisfies LiteSpecMark; in the <script module> of the route file, with import type {{ LiteSpecMark }} from \"#lib/app/litespec-records.ts\"");
        }

        if (Text(raw, "archetype") is { Length: > 0 } archetype)
        {
            lines.Add($"archetype: {archetype}");
        }

        var offers = StringList(raw, RecordFields.Offers);
        if (offers.Count > 0)
        {
            lines.Add($"offers: {string.Join(", ", offers)}");
            lines.Add("offer rule: the route calls each offered use case or links to a screen whose route offers it, and it calls no use case the screen does not offer; the check reads a link written as an href on a link or Button, an href entry in an object literal in markup or in the route script, a goto() call, or a path literal or resolve() call in them, or a call through the contract leadsTo map with a literal screen id such as contract.leadsTo[\"screen/<id>\"]()");
        }

        var leadsTo = StringList(raw, RecordFields.LeadsTo);
        if (leadsTo.Count > 0)
        {
            lines.Add($"leadsTo: {string.Join(", ", leadsTo)}");
        }

        var states = StateNames(raw);
        if (states.Count > 0)
        {
            lines.Add($"states: {string.Join(", ", states)}");
        }

        return lines;
    }

    /// <summary>Reads a string array property from a JSON object.</summary>
    /// <param name="raw">The parsed screen record object.</param>
    /// <param name="property">The property name.</param>
    /// <returns>The non-empty string entries.</returns>
    static List<string> StringList(JsonElement raw, string property)
    {
        var result = new List<string>();
        if (raw.ValueKind == JsonValueKind.Object
            && raw.TryGetProperty(property, out var list)
            && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in list.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } value)
                {
                    result.Add(value);
                }
            }
        }

        return result;
    }

    /// <summary>Reads declared state names from a screen record.</summary>
    /// <param name="raw">The parsed screen record object.</param>
    /// <returns>The state names.</returns>
    static List<string> StateNames(JsonElement raw)
    {
        var result = new List<string>();
        if (raw.ValueKind == JsonValueKind.Object
            && raw.TryGetProperty(RecordFields.States, out var list)
            && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in list.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object && Text(entry, RecordFields.Name) is { Length: > 0 } name)
                {
                    result.Add(name);
                }
            }
        }

        return result;
    }

    /// <summary>Finds the raw screen record that a rules target names.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="context">The rules target.</param>
    /// <returns>The screen id, file and raw record, or null.</returns>
    static (string Id, string File, JsonElement Raw)? FindRaw(ConsumerConfig config, PathContext context)
    {
        if (context.IsRecord)
        {
            return string.Equals(PathContext.ArtifactOf(context.Display), RecordTypes.Screen, StringComparison.Ordinal)
                ? LoadById(config, context.Display)
                : null;
        }

        if (!context.IsRecord
            && string.Equals(context.Artifact, RecordTypes.Screen, StringComparison.Ordinal)
            && context.RelativePath.Length > 0
            && LoadFile(Path.Combine(config.Root, context.RelativePath.Replace('/', Path.DirectorySeparatorChar))) is { } filed)
        {
            return (filed.Id, context.RelativePath, filed.Raw);
        }

        foreach (var marked in context.Marked)
        {
            if (marked.StartsWith("screen/", StringComparison.Ordinal) && LoadById(config, marked) is { } found)
            {
                return found;
            }
        }

        if (RouteAddressOf(config, context) is { } address)
        {
            return LoadByRoute(config, address);
        }

        return null;
    }

    /// <summary>Loads one screen record by id from the consumer's record roots.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="id">The screen record id.</param>
    /// <returns>The screen id, file and raw record, or null.</returns>
    static (string Id, string File, JsonElement Raw)? LoadById(ConsumerConfig config, string id)
    {
        foreach (var file in RecordFiles(config))
        {
            if (RecordFile.TryParse(ReadFile(file), out var parsed, out _, out _)
                && parsed.ValueKind == JsonValueKind.Object
                && string.Equals(Text(parsed, RecordFields.Id), id, StringComparison.Ordinal)
                && string.Equals(Text(parsed, RecordFields.Type), RecordTypes.Screen, StringComparison.Ordinal))
            {
                return (id, PathText.Relative(config.Root, file), parsed);
            }
        }

        return null;
    }

    /// <summary>Loads one screen record from its file.</summary>
    /// <param name="file">The absolute record file path.</param>
    /// <returns>The screen id, file and raw record, or null.</returns>
    static (string Id, string File, JsonElement Raw)? LoadFile(string file)
    {
        var text = ReadFile(file);

        if (RecordFile.TryParse(text, out var parsed, out _, out _)
            && parsed.ValueKind == JsonValueKind.Object
            && string.Equals(Text(parsed, RecordFields.Type), RecordTypes.Screen, StringComparison.Ordinal)
            && Text(parsed, RecordFields.Id) is { Length: > 0 } id)
        {
            return (id, file, parsed);
        }

        return null;
    }

    /// <summary>Loads the screen record serving one route address.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="address">The route address.</param>
    /// <returns>The screen id, file and raw record, or null.</returns>
    static (string Id, string File, JsonElement Raw)? LoadByRoute(ConsumerConfig config, string address)
    {
        foreach (var file in RecordFiles(config))
        {
            if (RecordFile.TryParse(ReadFile(file), out var parsed, out _, out _)
                && parsed.ValueKind == JsonValueKind.Object
                && string.Equals(Text(parsed, RecordFields.Type), RecordTypes.Screen, StringComparison.Ordinal)
                && string.Equals(Text(parsed, RecordFields.Route), address, StringComparison.Ordinal)
                && Text(parsed, RecordFields.Id) is { Length: > 0 } id)
            {
                return (id, PathText.Relative(config.Root, file), parsed);
            }
        }

        return null;
    }

    /// <summary>Returns the route address a route file serves, or null.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="context">The rules target.</param>
    /// <returns>The route address, or null.</returns>
    static string? RouteAddressOf(ConsumerConfig config, PathContext context)
    {
        if (context.IsRecord || context.RelativePath.Length == 0)
        {
            return null;
        }

        var absolute = Path.Combine(config.Root, context.RelativePath.Replace('/', Path.DirectorySeparatorChar));

        foreach (var frontend in config.Frontends)
        {
            if (!Under(absolute, frontend.RoutesRoot))
            {
                continue;
            }

            var relative = Path.GetRelativePath(frontend.RoutesRoot, absolute).Replace(Path.DirectorySeparatorChar, '/');

            foreach (var entry in new[] { "/+page.svelte", "/+page.ts", "+page.svelte", "+page.ts" })
            {
                if (relative.EndsWith(entry, StringComparison.Ordinal))
                {
                    var stem = relative[..^entry.Length].Trim('/');
                    return stem.Length == 0 ? "/" : "/" + stem;
                }
            }
        }

        return null;
    }

    /// <summary>Lists every YAML record file under the consumer's record roots.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The absolute record file paths.</returns>
    static List<string> RecordFiles(ConsumerConfig config)
    {
        var files = new List<string>();

        foreach (var root in config.RecordRoots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            string[] found;

            try
            {
                found = Directory.GetFiles(root, "*.yaml", SearchOption.AllDirectories);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            files.AddRange(found.OrderBy(name => name, StringComparer.Ordinal));
        }

        return files;
    }

    /// <summary>Reads one file's text, or empty when it cannot be read.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <returns>The file text, or empty.</returns>
    static string ReadFile(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    /// <summary>Whether the folder holds the path.</summary>
    /// <param name="folder">The absolute folder.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>True when the folder holds the path.</returns>
    static bool Under(string folder, string path)
    {
        var full = Path.GetFullPath(path);
        var basePath = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(basePath, StringComparison.OrdinalIgnoreCase)
            || string.Equals(full.TrimEnd(Path.DirectorySeparatorChar), basePath.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads one string property of a JSON object, or empty.</summary>
    /// <param name="item">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property text, or empty.</returns>
    static string Text(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object
        && item.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}
