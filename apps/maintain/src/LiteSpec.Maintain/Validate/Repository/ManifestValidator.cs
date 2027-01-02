using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The manifest contract: references, stacks, shapes, extensions, schema validation, and analyzer version pin.
/// </summary>
internal sealed partial class ManifestValidator
{
    /// <summary>The published home every schema id names, followed by the release version.</summary>
    public const string SchemaHome = "https://litespec.dev/";

    /// <summary>Gets the known lean documentation areas.</summary>
    private static readonly string[] KnownAreas =
    [
        "docs/start/",
        "docs/architecture/",
        "docs/cli/",
        "docs/reference/",
        "docs/maintain/",
        "docs/packs/svelte/",
    ];

    /// <summary>Initializes a new instance of the <see cref="ManifestValidator"/> class.</summary>
    /// <param name="context">The shared validation context.</param>
    public ManifestValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    /// <summary>Reads a JSON node as a string, or null when it holds no string.</summary>
    /// <param name="node">The JSON node.</param>
    /// <returns>The string value, or null.</returns>
    public static string? JsonString(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Reads a JSON array as its string values.</summary>
    /// <param name="node">The JSON node.</param>
    /// <returns>The string values.</returns>
    public static List<string> JsonStrings(JsonNode? node) => node is JsonArray array
        ? array.Select(JsonString).Where(text => text is not null).Select(text => text!).ToList()
        : [];

    /// <summary>Checks the manifest references, stacks, shapes, extensions, and docs area layout.</summary>
    /// <param name="sharedPages">The read pages by repository-relative path, or null to read a page here.</param>
    /// <param name="docsFiles">The Markdown files under <c>docs/</c> as absolute paths, or null to list them here.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CheckManifest reports a manifest that cannot be read or parsed as a MANIFEST_YAML diagnostic instead of crashing the validation run on malformed repository input.")]
    internal void CheckManifest(IReadOnlyDictionary<string, PageReader>? sharedPages, List<string>? docsFiles)
    {
        var root = Context.Root;
        var add = Context.Add;
        var manifestFile = Path.Combine(root, LiteSpecHome.ManifestFile);
        if (!File.Exists(manifestFile))
        {
            return;
        }

        JsonObject manifest;
        try
        {
            manifest = LiteSpecHome.ReadManifest(root);
        }
        catch (Exception exception)
        {
            add(LiteSpecHome.ManifestFile, 1, MaintainerDiagnostics.Codes.ManifestYaml, exception.Message);
            return;
        }

        var references = new List<string>();
        var agentsEntry = JsonString(manifest["agentsEntry"]);
        if (agentsEntry is not null)
        {
            references.Add(agentsEntry);
        }

        var stacks = manifest["stacks"] as JsonObject;
        var shapes = manifest["shapes"] as JsonObject;
        var extensions = manifest["extensions"] as JsonObject;
        if (extensions is not null)
        {
            foreach (var (_, extensionNode) in extensions)
            {
                var path = JsonString((extensionNode as JsonObject)?["path"]);
                if (path is not null)
                {
                    references.Add(path);
                }
            }
        }

        if (shapes is not null)
        {
            foreach (var (_, shapeNode) in shapes)
            {
                references.AddRange(JsonStrings((shapeNode as JsonObject)?["backendPages"] as JsonArray));
            }
        }

        foreach (var reference in references)
        {
            if (reference.Length == 0)
            {
                continue;
            }

            var parts = reference.Split('#');
            var relative = parts[0];
            var anchor = parts.Length > 1 ? parts[1] : "";
            var target = JoinRoot(root, relative);
            if (!File.Exists(target) && !Directory.Exists(target))
            {
                add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.ManifestPath, $"path '{relative}' does not exist");
                continue;
            }

            if (anchor.Length > 0 && File.Exists(target) && !(sharedPages is not null && sharedPages.TryGetValue(FileText.Slash(relative), out var sharedTarget) ? sharedTarget : PageReader.Parse(FileText.ReadText(target))).Anchors.Contains(anchor))
            {
                add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.ManifestAnchor, $"anchor '#{anchor}' does not exist in '{relative}'");
            }
        }

        CheckStackFolders(stacks);
        CheckStackReferences(manifest);
        CheckShapePages(shapes);
        CheckUnlistedExtensions(extensions, docsFiles);
        CheckLayerCoverage(stacks, docsFiles);
        CheckStrayPages(docsFiles);
    }

    /// <summary>Checks that every stack names its kind and points to an existing folder under <c>docs/</c>.</summary>
    /// <param name="stacks">The manifest stacks object.</param>
    private void CheckStackFolders(JsonObject? stacks)
    {
        var root = Context.Root;
        var add = Context.Add;
        if (stacks is null)
        {
            return;
        }

        foreach (var (id, stackNode) in stacks)
        {
            var folder = JsonString((stackNode as JsonObject)?["folder"]);
            if (folder is null || folder.Length == 0)
            {
                continue;
            }

            var trimmed = folder.Replace('\\', '/').TrimEnd('/');
            if (!trimmed.StartsWith("docs/", StringComparison.Ordinal))
            {
                add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.StackFolder, $"stack '{id}' folder '{folder}' is not under 'docs/'");
                continue;
            }

            var kind = JsonString((stackNode as JsonObject)?["kind"]);
            if (kind is not "backend" and not "frontend")
            {
                add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.StackFolder, $"stack '{id}' names kind '{kind ?? "null"}'; a stack names 'backend' or 'frontend'");
                continue;
            }

            if (!Directory.Exists(JoinRoot(root, trimmed)))
            {
                add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.StackFolder, $"stack '{id}' folder '{folder}' does not exist");
                continue;
            }

            if (trimmed.StartsWith("docs/packs/", StringComparison.Ordinal) && !File.Exists(JoinRoot(root, trimmed + "/stack.md")))
            {
                add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.StackFolder, $"stack '{id}' folder '{folder}' holds no 'stack.md'");
            }
        }
    }

    /// <summary>Checks that stack requires and pairsWith references name shipped stacks.</summary>
    /// <param name="manifest">The manifest object.</param>
    private void CheckStackReferences(JsonObject manifest)
    {
        var add = Context.Add;
        var stacks = manifest["stacks"] as JsonObject;
        if (stacks is null)
        {
            return;
        }

        var kinds = StackSelection.Stacks(manifest).ToDictionary(stack => stack.Id, stack => stack.Kind, StringComparer.Ordinal);
        foreach (var (id, stackNode) in stacks)
        {
            var stack = stackNode as JsonObject;
            foreach (var required in JsonStrings(stack?["requires"]))
            {
                if (!stacks.ContainsKey(required))
                {
                    add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.StackReference, $"stack '{id}' requires '{required}', which the manifest does not ship");
                }
            }

            foreach (var partner in JsonStrings(stack?["pairsWith"]))
            {
                if (!stacks.ContainsKey(partner))
                {
                    add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.StackReference, $"stack '{id}' pairs with '{partner}', which the manifest does not ship");
                }
                else if (kinds.GetValueOrDefault(partner) == "frontend")
                {
                    add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.StackReference, $"stack '{id}' pairs with '{partner}', which is a frontend stack");
                }
            }
        }
    }

    /// <summary>Checks that shape backend pages sit directly in <c>docs/architecture/</c>.</summary>
    /// <param name="shapes">The manifest shapes object.</param>
    private void CheckShapePages(JsonObject? shapes)
    {
        var add = Context.Add;
        if (shapes is null)
        {
            return;
        }

        const string archPrefix = "docs/architecture/";
        foreach (var (id, shapeNode) in shapes)
        {
            var pagesNode = (shapeNode as JsonObject)?["backendPages"] as JsonArray;
            if (pagesNode is null)
            {
                continue;
            }

            var pages = JsonStrings(pagesNode);
            if (pagesNode.All(node => JsonString(node) is not null)
                && new HashSet<string>(pages, StringComparer.Ordinal).Count != pagesNode.Count)
            {
                add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.ManifestDuplicatePath, $"shape '{id}' contains a duplicate backend page path");
            }

            foreach (var page in pages)
            {
                var rest = page.StartsWith(archPrefix, StringComparison.Ordinal) ? page[archPrefix.Length..] : null;
                if (rest is null || rest.Length <= ".md".Length || rest.Contains('/') || !rest.EndsWith(".md", StringComparison.Ordinal))
                {
                    add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.ShapePage, $"shape '{id}' backend page '{page}' is not a page directly in 'docs/architecture/'");
                }
            }
        }
    }

    /// <summary>Checks that every extension page inside an <c>ext/</c> folder is listed in the manifest.</summary>
    /// <param name="extensions">The manifest extensions object.</param>
    /// <param name="docsFiles">The Markdown files under <c>docs/</c>.</param>
    private void CheckUnlistedExtensions(JsonObject? extensions, List<string>? docsFiles)
    {
        var root = Context.Root;
        var add = Context.Add;
        if (extensions is null)
        {
            return;
        }

        var listed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, extensionNode) in extensions)
        {
            if (JsonString((extensionNode as JsonObject)?["path"]) is { } path)
            {
                listed.Add(path.Split('#')[0]);
            }
        }

        if (docsFiles is null && !Directory.Exists(Path.Combine(root, "docs")))
        {
            return;
        }

        foreach (var file in docsFiles ?? Directory.GetFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories).OrderBy(name => name, StringComparer.Ordinal).ToList())
        {
            var relative = PathText.Relative(root, file);
            if (Path.GetFileName(relative) != "README.md"
                && relative.Contains("/ext/", StringComparison.Ordinal)
                && !listed.Contains(relative))
            {
                add(relative, 1, MaintainerDiagnostics.Codes.ExtensionUnlisted, "page is in an ext/ folder but no extension in litespec.manifest.yaml lists it");
            }
        }
    }

    /// <summary>Checks that every pack page under <c>docs/packs/</c> is reached by a stack selection.</summary>
    /// <param name="stacks">The manifest stacks object.</param>
    /// <param name="docsFiles">The Markdown files under <c>docs/</c>.</param>
    private void CheckLayerCoverage(JsonObject? stacks, List<string>? docsFiles)
    {
        var root = Context.Root;
        var add = Context.Add;
        if (stacks is null)
        {
            return;
        }

        var covered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, stackNode) in stacks)
        {
            var folder = JsonString((stackNode as JsonObject)?["folder"]);
            if (folder is null || folder.Length == 0)
            {
                continue;
            }

            var normalized = folder.Replace('\\', '/').TrimEnd('/');
            if (!normalized.StartsWith("docs/packs/", StringComparison.Ordinal))
            {
                continue;
            }

            covered.Add(normalized);
            covered.UnionWith(StackSelection.CompanionFolders(root, normalized));
        }

        const string area = "docs/packs";
        var directory = JoinRoot(root, area);
        if (docsFiles is null && !Directory.Exists(directory))
        {
            return;
        }

        var packFiles = docsFiles?.Where(file => PathText.Relative(root, file).StartsWith(area + "/", StringComparison.Ordinal))
            ?? Directory.GetFiles(directory, "*.md", SearchOption.AllDirectories).OrderBy(name => name, StringComparer.Ordinal);
        foreach (var file in packFiles)
        {
            var relative = PathText.Relative(root, file);
            if (Path.GetFileName(relative) == "README.md" || relative.Contains("/ext/", StringComparison.Ordinal))
            {
                continue;
            }

            var folder = FileText.Slash(Path.GetDirectoryName(relative) ?? "");
            if (!covered.Contains(folder))
            {
                add(relative, 1, MaintainerDiagnostics.Codes.LayerUnreachable, "page is applied by no stack selection in litespec.manifest.yaml");
            }
        }
    }

    /// <summary>Checks that every documentation page lives in one of the known lean documentation areas.</summary>
    /// <param name="docsFiles">The Markdown files under <c>docs/</c>.</param>
    private void CheckStrayPages(List<string>? docsFiles)
    {
        var root = Context.Root;
        var add = Context.Add;
        if (docsFiles is null && !Directory.Exists(Path.Combine(root, "docs")))
        {
            return;
        }

        foreach (var file in docsFiles ?? Directory.GetFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories).OrderBy(name => name, StringComparer.Ordinal).ToList())
        {
            var relative = PathText.Relative(root, file);
            if (relative == "docs/README.md" || KnownAreas.Any(area => relative.StartsWith(area, StringComparison.Ordinal)))
            {
                continue;
            }

            add(relative, 1, MaintainerDiagnostics.Codes.LayerUnlisted, "page is outside the active docs areas");
        }
    }

    /// <summary>Whether a resolved version satisfies a manifest pin.</summary>
    /// <param name="pin">The manifest pin.</param>
    /// <param name="version">The resolved package version text.</param>
    /// <returns>True when the version is inside the pin; otherwise false.</returns>
    internal static bool SatisfiesPin(string pin, string version)
    {
        var isFloor = pin.EndsWith('+');
        var isWildcard = !isFloor && pin.EndsWith(".x", StringComparison.Ordinal);

        if (!isFloor && !isWildcard)
        {
            return pin.Equals(version, StringComparison.Ordinal);
        }

        var headParts = (isFloor ? pin[..^1] : pin[..^2]).Split('.');
        var pinnedMinor = 0;

        if (headParts.Length > 2
            || !int.TryParse(headParts[0], out var pinnedMajor)
            || (isFloor && headParts.Length != 2)
            || (headParts.Length == 2 && !int.TryParse(headParts[1], out pinnedMinor)))
        {
            return pin.Equals(version, StringComparison.Ordinal);
        }

        if (version.Length == 0 || version.Contains('-'))
        {
            return false;
        }

        var parts = version.Split('.');

        if (!int.TryParse(parts[0], out var major) || major != pinnedMajor)
        {
            return false;
        }

        if (headParts.Length == 1)
        {
            return true;
        }

        var minor = 0;

        if (parts.Length > 1 && !int.TryParse(parts[1], out minor))
        {
            return false;
        }

        return isFloor ? minor >= pinnedMinor : minor == pinnedMinor;
    }

    /// <summary>Checks that every schema id names its published home and release.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CheckSchemaIds reports a schema or manifest that cannot be read or parsed as a diagnostic, or skips it, instead of crashing the validation run on malformed repository input.")]
    internal void CheckSchemaIds()
    {
        var root = Context.Root;
        var add = Context.Add;
        var schemas = Path.Combine(root, "schemas");
        var manifest = Path.Combine(root, LiteSpecHome.ManifestFile);
        if (!Directory.Exists(schemas) || !File.Exists(manifest))
        {
            return;
        }

        string? version;
        try
        {
            version = LiteSpecHome.ReadManifest(root)["version"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
        }
        catch (Exception)
        {
            return;
        }

        if (version is null)
        {
            return;
        }

        foreach (var file in Directory.GetFiles(schemas, "*.schema.yaml", SearchOption.AllDirectories).OrderBy(name => name, StringComparer.Ordinal))
        {
            var relative = PathText.Relative(root, file).Replace('\\', '/');
            var expected = $"{SchemaHome}{version}/{relative}";
            string? id;
            try
            {
                id = RecordText.Read(file)?["$id"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
            }
            catch (Exception exception)
            {
                add(relative, 1, MaintainerDiagnostics.Codes.SchemaYaml, exception.Message);
                continue;
            }

            if (id is null)
            {
                add(relative, 1, MaintainerDiagnostics.Codes.SchemaId, $"schema has no $id; it must be '{expected}'");
            }
            else if (id != expected)
            {
                add(relative, 1, MaintainerDiagnostics.Codes.SchemaId, $"schema $id '{id}' must be '{expected}'");
            }
        }
    }

    /// <summary>Validates one shipped value against one shipped schema.</summary>
    /// <param name="schemaRelative">The schema path, relative to the root.</param>
    /// <param name="valueRelative">The value path, relative to the root.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "ValidateSchemaConsumer reports a schema, value, or validation failure as a SCHEMA_YAML diagnostic or a collected error instead of crashing the validation run on malformed repository input.")]
    internal void ValidateSchemaConsumer(string schemaRelative, string valueRelative)
    {
        var root = Context.Root;
        var add = Context.Add;
        var schemaFile = JoinRoot(root, schemaRelative);
        var valueFile = JoinRoot(root, valueRelative);
        if (!File.Exists(schemaFile) || !File.Exists(valueFile))
        {
            return;
        }

        JsonNode? schema;
        JsonNode? value;
        try
        {
            schema = RecordText.Read(schemaFile);
            value = RecordText.Read(valueFile);
        }
        catch (Exception exception)
        {
            add(valueRelative, 1, MaintainerDiagnostics.Codes.SchemaYaml, exception.Message);
            return;
        }

        JsonSchema.UnsupportedKeywords(WithoutLinkAnnotations(schema), schemaRelative, "#", add);
        var errors = new List<string>();
        try
        {
            JsonSchema.Validate(value, schema, schema!, valueRelative, errors);
        }
        catch (Exception exception)
        {
            errors.Add(exception.Message);
        }

        foreach (var error in errors)
        {
            add(valueRelative, 1, MaintainerDiagnostics.Codes.SchemaInvalid, error);
        }
    }

    /// <summary>Checks that the analyzer package pin in the manifest matches the analyzer project version.</summary>
    internal void CheckAnalyzerPin()
    {
        var pin = ReadAnalyzerPin();
        if (pin is null)
        {
            return;
        }

        var projectVersion = ReadAnalyzerProjectVersion();
        if (projectVersion is not null && pin != projectVersion)
        {
            Context.Add("litespec.manifest.yaml", 1, MaintainerDiagnostics.Codes.ManifestAnalyzerPin, $"analyzer pin '{pin}' differs from analyzer project version '{projectVersion}'");
        }
    }

    /// <summary>Reads the pinned analyzer package version from the manifest, or null when there is none.</summary>
    /// <returns>The pinned version, or null.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "ReadAnalyzerPin returns null when the manifest cannot be read or parsed.")]
    internal string? ReadAnalyzerPin()
    {
        var root = Context.Root;
        var manifestFile = Path.Combine(root, LiteSpecHome.ManifestFile);
        if (!File.Exists(manifestFile))
        {
            return null;
        }

        try
        {
            var manifest = LiteSpecHome.ReadManifest(root);
            var packages = manifest?["packages"] as JsonObject;
            var nuget = packages?["nuget"] as JsonObject;
            return JsonString(nuget?["LiteSpec.Analyzers"]);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Reads the analyzer project version, or null when there is none.</summary>
    /// <returns>The project version, or null.</returns>
    private string? ReadAnalyzerProjectVersion()
    {
        var projectFile = JoinRoot(Context.Root, "apps/analyzers/src/LiteSpec.Analyzers/LiteSpec.Analyzers.csproj");
        if (!File.Exists(projectFile))
        {
            return null;
        }

        var match = AnalyzerVersionPattern().Match(FileText.ReadText(projectFile));
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    /// <summary>Returns a deep copy of a schema node with custom <c>x-litespec-*</c> link annotations stripped.</summary>
    /// <param name="node">The schema node.</param>
    /// <returns>The cleaned schema node copy.</returns>
    private static JsonNode? WithoutLinkAnnotations(JsonNode? node)
    {
        if (node is null)
        {
            return null;
        }

        var copy = node.DeepClone();
        StripAnnotations(copy);
        return copy;
    }

    /// <summary>Recursively strips <c>x-litespec-</c> extension properties from a schema node.</summary>
    /// <param name="node">The schema node to clean in place.</param>
    private static void StripAnnotations(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            var toRemove = obj
                .Where(pair => pair.Key.StartsWith("x-litespec-", StringComparison.Ordinal))
                .Select(pair => pair.Key)
                .ToList();
            foreach (var key in toRemove)
            {
                obj.Remove(key);
            }

            foreach (var pair in obj)
            {
                StripAnnotations(pair.Value);
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                StripAnnotations(item);
            }
        }
    }

    /// <summary>Gets the pattern that captures a project version.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"<Version>([^<]+)</Version>")] private static partial Regex AnalyzerVersionPattern();
}
