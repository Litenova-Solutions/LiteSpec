using System.Text.Json;
using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Verify.Adversarial;

/// <summary>
///     The replay bodies one object probe body runs as: one variant per property, nested
///     properties included, with its JSON type swapped; one variant per string property with
///     an oversized value in its place; one variant per required property with the property
///     removed; one variant with an unexpected extra property added; then one variant with a
///     10,000-character string body. A property whose value is JSON null replays with a number
///     in its place, so a null-valued property still faces a wrong-type value instead of
///     escaping the input matrix. A required property the body does not carry raises no
///     missing-property variant, because the body never stated it.
/// </summary>
/// <follows>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</follows>
/// <follows>litespec/core/backend-persistence#store-idempotency-state-atomically</follows>
/// <follows>litespec/core/backend-application#separate-input-validation-from-invariants</follows>
internal static class AdversarialVariants
{
    /// <summary>The length of the oversized string the input matrix replays.</summary>
    public const int OversizedLength = 10000;

    /// <summary>The name of the unexpected property the extra-property variant adds.</summary>
    private const string ExtraPropertyName = "unexpectedAdversarialProperty";

    /// <summary>Builds the replay variants of one probe body.</summary>
    /// <param name="body">The resolved probe body, or null when the probe sends none.</param>
    /// <param name="requiredProperties">The top-level property names the carrying use case requires, in declaration order.</param>
    /// <returns>
    ///     One label and body per variant, in replay order: the type swaps at every property
    ///     position, then the oversized string fields, then the missing required properties,
    ///     then the unexpected extra property, then the oversized whole body.
    /// </returns>
    public static IReadOnlyList<(string Label, string BodyJson)> Build(JsonNode? body, IReadOnlyList<string> requiredProperties)
    {
        if (body is not JsonObject obj)
        {
            return [];
        }

        var variants = new List<(string Label, string BodyJson)>();
        var positions = new List<(List<object> Path, JsonNode? Value)>();
        CollectPositions(obj, [], positions);

        foreach (var (path, value) in positions)
        {
            if (Swapped(value) is not { } swapped)
            {
                continue;
            }

            var replay = (JsonObject)obj.DeepClone();
            SetAt(replay, path, swapped);
            variants.Add((PathLabel(path), replay.ToJsonString()));
        }

        foreach (var (path, value) in positions)
        {
            if (value is not JsonValue text || text.GetValueKind() != JsonValueKind.String)
            {
                continue;
            }

            var replay = (JsonObject)obj.DeepClone();
            SetAt(replay, path, JsonValue.Create(new string('x', OversizedLength)));
            variants.Add(($"{PathLabel(path)} oversized", replay.ToJsonString()));
        }

        foreach (var name in requiredProperties)
        {
            if (!obj.ContainsKey(name))
            {
                continue;
            }

            var replay = (JsonObject)obj.DeepClone();
            replay.Remove(name);
            variants.Add(($"missing {name}", replay.ToJsonString()));
        }

        var extraName = ExtraPropertyName;
        var suffix = 2;

        while (obj.ContainsKey(extraName))
        {
            extraName = ExtraPropertyName + suffix;
            suffix++;
        }

        var withExtra = (JsonObject)obj.DeepClone();
        withExtra[extraName] = JsonValue.Create("x");
        variants.Add(("unexpected extra property", withExtra.ToJsonString()));

        variants.Add(("10000-character body", JsonValue.Create(new string('x', OversizedLength)).ToJsonString()));

        return variants;
    }

    /// <summary>Collects every property and element position of the body, depth first, parents before their children.</summary>
    /// <param name="node">The node whose children are collected.</param>
    /// <param name="path">The segments from the body root to the current node.</param>
    /// <param name="positions">Collects one path and value per position.</param>
    private static void CollectPositions(JsonNode? node, List<object> path, List<(List<object> Path, JsonNode? Value)> positions)
    {
        if (node is JsonObject obj)
        {
            foreach (var (name, value) in obj)
            {
                path.Add(name);
                positions.Add((new List<object>(path), value));
                CollectPositions(value, path, positions);
                path.RemoveAt(path.Count - 1);
            }
        }
        else if (node is JsonArray array)
        {
            for (var index = 0; index < array.Count; index++)
            {
                path.Add(index);
                positions.Add((new List<object>(path), array[index]));
                CollectPositions(array[index], path, positions);
                path.RemoveAt(path.Count - 1);
            }
        }
    }

    /// <summary>Sets one variant value at one collected position of a cloned body.</summary>
    /// <param name="root">The cloned body root.</param>
    /// <param name="path">The segments from the root to the position, never empty.</param>
    /// <param name="value">The variant value to set.</param>
    private static void SetAt(JsonObject root, List<object> path, JsonNode? value)
    {
        JsonNode current = root;

        for (var depth = 0; depth < path.Count - 1; depth++)
        {
            current = path[depth] is string key
                ? ((JsonObject)current)[key]!
                : ((JsonArray)current)[(int)path[depth]]!;
        }

        if (path[^1] is string finalKey)
        {
            ((JsonObject)current)[finalKey] = value;
        }
        else
        {
            ((JsonArray)current)[(int)path[^1]] = value;
        }
    }

    /// <summary>The dotted label of one collected position, with array indexes in brackets.</summary>
    /// <param name="path">The segments from the body root to the position.</param>
    /// <returns>The label, such as address.city or lines[0].quantity.</returns>
    private static string PathLabel(IReadOnlyList<object> path)
    {
        var label = string.Empty;

        foreach (var segment in path)
        {
            if (segment is string key)
            {
                label = label.Length == 0 ? key : label + "." + key;
            }
            else
            {
                label += $"[{segment}]";
            }
        }

        return label;
    }

    /// <summary>The swapped value one property replays with.</summary>
    /// <param name="value">The original property value, or null when the property holds JSON null.</param>
    /// <returns>The swapped value, or null when the value has no swapped form. A null value swaps to a number, the same swap a string takes.</returns>
    private static JsonValue? Swapped(JsonNode? value) => value?.GetValueKind() switch
    {
        JsonValueKind.String or null => JsonValue.Create(12345),
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => JsonValue.Create("x"),
        JsonValueKind.Object or JsonValueKind.Array => JsonValue.Create("x"),
        _ => null,
    };
}
