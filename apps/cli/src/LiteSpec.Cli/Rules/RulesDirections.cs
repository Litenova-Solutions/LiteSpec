using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;

namespace LiteSpec.Cli.Rules;

/// <summary>
///     The Directions group of <c>litespec rules</c>: every product direction declared under
///     <c>.litespec/intent/directions/</c>, printed on core design targets so an author weighs
///     future growth before fixing a core model, stored shape, contract, rulebook, or decision.
/// </summary>
/// <follows>litespec/core/principles#weigh-declared-directions-on-core-changes</follows>
internal static class RulesDirections
{
    /// <summary>Record artifacts whose shape commits a core model, contract, rulebook, or decision.</summary>
    static readonly HashSet<string> CoreRecordArtifacts = new(StringComparer.Ordinal)
    {
        "aggregate",
        "decision",
        "domain-event",
        "entry-point",
        "module",
        "module-event",
        "process",
        "rule",
        "rule-table",
        "rulebook",
        "screen",
        "setting",
        "use-case",
    };

    /// <summary>One declared product direction with its identifier and statement.</summary>
    /// <param name="Id">The direction identifier.</param>
    /// <param name="Statement">The present-tense statement describing how the product may grow.</param>
    internal sealed record DeclaredDirection(string Id, string Statement);

    /// <summary>Whether the rules target is a core design surface where declared directions must be weighed.</summary>
    /// <param name="target">The resolved rules target.</param>
    /// <returns>True when the target names a core record or core model, contract, persistence, rulebook, or design-contract path.</returns>
    public static bool AppliesTo(PathContext target)
    {
        if (target.IsRecord || target.Concern == "records")
        {
            return CoreRecordArtifacts.Contains(target.Artifact);
        }

        if (!target.IsCodePath)
        {
            return false;
        }

        if (target.Concern is "domain" or "persistence")
        {
            return true;
        }

        var path = target.RelativePath;
        return path.Contains("/Domain/", StringComparison.OrdinalIgnoreCase)
            || path.Contains(".Contracts/", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/Rulebooks/", StringComparison.OrdinalIgnoreCase)
            || path.Contains(".Kernel/", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/DESIGN.md", StringComparison.OrdinalIgnoreCase)
            || string.Equals(path, "DESIGN.md", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Loads every declared direction record from the consumer's record roots, sorted by identifier.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <returns>The declared directions in identifier order, or an empty list when the consumer declares none.</returns>
    public static IReadOnlyList<DeclaredDirection> Load(ConsumerConfig config)
    {
        var found = new Dictionary<string, DeclaredDirection>(StringComparer.Ordinal);

        foreach (var root in config.RecordRoots)
        {
            var directionsRoot = Path.Combine(root, "intent", "directions");

            if (!Directory.Exists(directionsRoot))
            {
                continue;
            }

            string[] files;

            try
            {
                files = Directory.GetFiles(directionsRoot, "*.yaml", SearchOption.AllDirectories);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files.OrderBy(name => name, StringComparer.Ordinal))
            {
                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (!RecordFile.TryParse(text, out var parsed, out _, out _)
                    || parsed.ValueKind != JsonValueKind.Object
                    || !string.Equals(Text(parsed, "type"), "direction", StringComparison.Ordinal))
                {
                    continue;
                }

                var id = Text(parsed, "id");

                if (id.Length > 0 && !found.ContainsKey(id))
                {
                    found[id] = new DeclaredDirection(id, Text(parsed, "statement"));
                }
            }
        }

        return found.Values.OrderBy(direction => direction.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Prints the Directions group when the target is a core design surface and the consumer declares directions.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <param name="target">The resolved rules target.</param>
    public static void Print(ConsumerConfig config, PathContext target)
    {
        if (!AppliesTo(target))
        {
            return;
        }

        var directions = Load(config);

        if (directions.Count == 0)
        {
            return;
        }

        CliHost.Out.WriteLine("Directions:");

        foreach (var direction in directions)
        {
            CliHost.Out.WriteLine(direction.Statement.Length > 0
                ? $"- {direction.Id}: {direction.Statement}"
                : $"- {direction.Id}");
        }
    }

    /// <summary>One string property of a JSON object, or empty when it holds none.</summary>
    /// <param name="item">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property text, or empty.</returns>
    static string Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}
