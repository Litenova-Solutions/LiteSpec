using System.Text.Json;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The published block registry check: the registry payload parses as the
///     copy-in block list, and every block file an item names exists in the checkout.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed class RegistryValidator
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="RegistryValidator"/> class.
    /// </summary>
    /// <param name="context">The shared validation context.</param>
    public RegistryValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>The published block registry, relative to the repository root.</summary>
    private const string RegistryRelative = "registry/registry.json";

    /// <summary>Checks the published block registry payload and its block files.</summary>
    internal void CheckRegistry()
    {
        var add = Context.Add;
        var file = JoinRoot(Context.Root, RegistryRelative);
        if (!File.Exists(file))
        {
            return;
        }

        string text;
        try
        {
            text = FileText.ReadText(file);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        JsonDocument registry;
        try
        {
            registry = JsonDocument.Parse(text);
        }
        catch (JsonException exception)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"block registry is not valid JSON: {exception.Message}");
            return;
        }

        using (registry)
        {
            if (registry.RootElement.ValueKind != JsonValueKind.Object)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "block registry holds no object at its root");
                return;
            }

            if (!registry.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "block registry names no items array");
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items.EnumerateArray())
            {
                CheckRegistryItem(item, seen);
            }
        }
    }

    /// <summary>Checks one registry item: it names one block and files the checkout holds.</summary>
    /// <param name="item">The registry item.</param>
    /// <param name="seen">The item names already reported, in order.</param>
    private void CheckRegistryItem(JsonElement item, HashSet<string> seen)
    {
        var add = Context.Add;
        if (item.ValueKind != JsonValueKind.Object)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "block registry holds an item that is no object");
            return;
        }

        var name = item.TryGetProperty("name", out var nameNode) && nameNode.ValueKind == JsonValueKind.String
            ? nameNode.GetString() ?? string.Empty
            : string.Empty;
        if (name.Length == 0)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, "block registry holds an item with no name");
            return;
        }

        if (!seen.Add(name))
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"block registry names `{name}` twice");
        }

        if (!item.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array || files.GetArrayLength() == 0)
        {
            add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"block registry item `{name}` names no files");
            return;
        }

        foreach (var entry in files.EnumerateArray())
        {
            var path = entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty("path", out var pathNode)
                && pathNode.ValueKind == JsonValueKind.String
                ? pathNode.GetString() ?? string.Empty
                : string.Empty;
            if (path.Length == 0)
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"block registry item `{name}` names a file with no path");
                continue;
            }

            if (!File.Exists(JoinRoot(Context.Root, path)))
            {
                add(RegistryRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, $"block registry item `{name}` names missing file `{path}`");
            }
        }
    }
}
