using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Ui;

/// <summary>One in-process validation run: the errors it collects.</summary>
/// <follows>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks</follows>
/// <follows>litespec/packs/svelte/ui-package#define-the-theme-once-in-the-application-stylesheet</follows>
sealed class UiSession
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="UiSession"/> class.
    /// </summary>
    /// <param name="root">The consumer root to validate.</param>
    public UiSession(string root)
    {
        Root = Path.GetFullPath(root);
    }

    /// <summary>Gets the consumer root the run checks.</summary>
    public string Root { get; }

    /// <summary>Gets the findings the checks reported.</summary>
    public List<Finding> Errors { get; } = [];

    /// <summary>Gets the parsed LiteSpec manifest, which names the pinned npm packages the stylesheet check reads.</summary>
    public JsonNode? Manifest { get; private set; }

    /// <summary>Gets the UI waivers read for this run.</summary>
    public IReadOnlyList<UiWaiver> Waivers { get; private set; } = [];

    /// <summary>Cached consumer configuration for model-aware UI checks.</summary>
    ConsumerConfig? cachedConfig;

    /// <summary>Cached record read for model-aware UI checks.</summary>
    RecordRead? cachedRecords;

    /// <summary>Whether <see cref="GetModelData"/> has already attempted to load configuration and records.</summary>
    bool loadedModelData;

    /// <summary>The LiteSpec pages the UI checks own waivers against.</summary>
    static readonly HashSet<string> UiWaiverPages = new(StringComparer.Ordinal)
    {
        "core/ui-ia", "core/ui-page-types", "core/ui-content", "core/ui-verification", "packs/svelte/ui-package", "packs/android/ui-primitives",
    };

    /// <summary>An ISO calendar date.</summary>
    static readonly Regex ExpiryDate = new("^[0-9]{4}-[0-9]{2}-[0-9]{2}$", RegexOptions.Compiled);

    /// <summary>
    ///     The platform a frontend declares, or null when it declares none.
    /// </summary>
    /// <param name="frontend">The declared frontend.</param>
    /// <returns>The declared platform.</returns>
    public static string? PlatformOf(JsonNode? frontend) =>
        JsonRead.Child(frontend, "platform") is { Node: JsonValue value } && value.TryGetValue<string>(out var platform)
            ? platform
            : null;

    /// <summary>
    ///     Records one finding.
    /// </summary>
    /// <param name="code">The finding code.</param>
    /// <param name="message">What is wrong, in one sentence.</param>
    /// <param name="file">The file as a full path.</param>
    /// <param name="line">The 1-based line.</param>
    /// <param name="subject">The record id the finding is about, when there is one.</param>
    public void Add(string code, string message, string file, int line = 1, string? subject = null) =>
        Errors.Add(new Finding(code, message, file, line, subject));

    /// <summary>
    ///     Runs every check and collects the report.
    /// </summary>
    /// <returns>The collected report.</returns>
    public UiReport Execute()
    {
        var projectFile = ConsumerRoot.ProjectFile(Root);
        if (!File.Exists(projectFile))
        {
            return new UiReport(2, [new Finding("project-invalid", $"No .litespec/project.yaml at {Root}", projectFile, 1, null)], Root, null, 0, Array.Empty<UiFrontend>(), false, Array.Empty<UiFrontend>());
        }

        var project = ReadData(projectFile, "project-invalid");
        // The manifest comes from the release the tool carries, the way every other command finds it.
        var manifestFile = LiteSpecHome.Root is { } home ? Path.Combine(home, LiteSpecHome.ManifestFile) : null;
        Manifest = manifestFile is not null && File.Exists(manifestFile) ? ReadData(manifestFile, "reader-missing") : null;

        var frontends = JsonRead.Chain(project, "frontends").Node is JsonArray array
            ? array.ToList()
            : new List<JsonNode?>();
        var controlled = frontends.Where(frontend => PlatformOf(frontend) is "svelte").ToList();
        var skipped = frontends.Where(frontend => JsonRead.Truthy(JsonRead.Child(frontend, "platform")) && PlatformOf(frontend) is not "svelte").ToList();
        var checkedCount = 0;

        var uiWaivers = ReadUiWaivers();
        Waivers = uiWaivers;

        // A waiver carries an expiry date and stops being live once that date
        // passes. A waiver with no expiry date is lasting and never expires. This
        // check is time dependent by design; every other check in this validator
        // depends only on repository files. Only waivers whose waives name a UI
        // page are read here; the rest belong to the checks that enforce them.
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var waiver in uiWaivers)
        {
            if (!waiver.Covers.Any(IsUiCover))
            {
                continue;
            }

            if (waiver.ExpiresOn is not JsonValue expiresValue || !expiresValue.TryGetValue<string>(out var expiresOn) || !ExpiryDate.IsMatch(expiresOn))
            {
                continue;
            }

            if (string.CompareOrdinal(expiresOn, today) < 0)
            {
                Add("waiver-expired", $"[{string.Join(", ", waiver.Covers)}] expiresOn {expiresOn} has passed; renew the waiver or close the gap", FilePath(waiver.File));
            }
        }

        // A controlled frontend composes the shared package, so the workspace declares
        // it once. A frontend that composes no shared component carries no UI block.
        // (litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks)
        var pkgValue = JsonRead.Chain(project, "ui", "package");
        var pkg = pkgValue.Found ? pkgValue.Node : null;
        var hasPkg = pkg is not null && JsonValues.IsTruthy(pkg);
        if (controlled.Count == 0 && hasPkg)
        {
            Add("ui-package-invalid", "ui.package is declared but no frontend declares a controlled platform (svelte)", projectFile);
        }
        UiSharedPackage? packageSummary = null;
        if (hasPkg)
        {
            var package = pkg!;
            var label = $"shared package '{JsonRead.ShowOr(JsonRead.Child(package, "name"), "(unnamed)")}'";

            var exports = ReadArray(package, "publicExports", label, "ui-package-invalid", projectFile);

            Unique(exports.Select(entry => new JsValue(true, entry)), $"{label}.publicExports", "ui-package-invalid", projectFile);

            var pathValue = JsonRead.Child(package, "path");
            var packageRoot = pathValue is { Node: JsonValue pathText } && pathText.TryGetValue<string>(out var pathRaw) && pathRaw.Length > 0
                ? FilePath(pathRaw)
                : null;
            if (packageRoot is not null && !FileWalk.Exists(packageRoot))
            {
                Add("ui-package-invalid", $"{label}: path does not exist '{JsonRead.Show(pathValue)}'", projectFile);
            }

            foreach (var key in new[] { "designContract" })
            {
                var value = JsonRead.Child(package, key);
                if (!JsonRead.Truthy(value))
                {
                    continue;
                }

                if (value.Node is not JsonValue textValue || !textValue.TryGetValue<string>(out var relative))
                {
                    continue;
                }

                var candidate = FilePath(relative);
                if (packageRoot is not null && !FileWalk.Within(packageRoot, candidate))
                {
                    Add("ui-package-invalid", $"{label}: {key} must live inside the shared package root '{JsonRead.Show(pathValue)}'", projectFile);
                }
                else if (!FileWalk.Exists(candidate))
                {
                    Add("ui-package-invalid", $"{label}: {key} path does not exist '{JsonRead.Show(value)}'", projectFile);
                }
            }

            if (packageRoot is not null)
            {
                foreach (var key in new[] { "tokens" })
                {
                    var value = JsonRead.Child(package, key);
                    if (!JsonRead.Truthy(value))
                    {
                        continue;
                    }

                    if (value.Node is not JsonValue textValue || !textValue.TryGetValue<string>(out var relative))
                    {
                        continue;
                    }

                    var candidate = FilePath(relative);
                    if (!FileWalk.Within(packageRoot, candidate))
                    {
                        Add("ui-package-invalid", $"{label}: {key} must live inside the shared package root '{JsonRead.Show(pathValue)}'", projectFile);
                    }
                    else if (!FileWalk.Exists(candidate))
                    {
                        Add("ui-package-invalid", $"{label}: {key} path does not exist '{JsonRead.Show(value)}'", projectFile);
                    }
                }

                var name = JsonRead.Child(package, "name");
                var path = JsonRead.Child(package, "path");
                packageSummary = new UiSharedPackage(name.Found, name.Node, path.Found, path.Node, exports);
            }

            new DependencyBoundaryChecks(this).ValidateDependencyBoundary();
        }

        foreach (var frontend in controlled)
        {
            var label = $"frontend '{JsonRead.Show(JsonRead.Child(frontend, "name"))}'";

            var frontendPath = JsonRead.Child(frontend, "path");
            var frontendRoot = frontendPath is { Node: JsonValue rootValue } && rootValue.TryGetValue<string>(out var rootText) && rootText.Length > 0
                ? FilePath(rootText)
                : null;
            if (frontendRoot is not null && !FileWalk.Exists(frontendRoot))
            {
                Add("ui-frontend-invalid", $"{label}: frontend path does not exist '{JsonRead.Show(frontendPath)}'", projectFile);
                continue;
            }

            checkedCount++;
            var uiBlock = JsonRead.Child(frontend, "ui");
            var globalCss = uiBlock.Node is JsonObject ? JsonRead.Child(uiBlock.Node, "globalCss") : new JsValue(false, null);
            if (JsonRead.Truthy(globalCss) && globalCss.Node is JsonValue cssValue && cssValue.TryGetValue<string>(out var cssRelative))
            {
                var stylesheet = FilePath(cssRelative);
                if (!FileWalk.Exists(stylesheet))
                {
                    Add("ui-frontend-invalid", $"{label}: globalCss path does not exist '{JsonRead.Show(globalCss)}'", projectFile);
                }
            }

            if (frontendRoot is not null)
            {
                var platform = PlatformOf(frontend)!;
                new ApplicationImportChecks(this).ValidateApplicationImports(frontendRoot, pkg is null ? "(undeclared)" : JsonRead.Show(JsonRead.Child(pkg, "name")), platform);

                var entryPointId = JsonRead.Child(frontend, "entryPoint").Node is JsonValue entryPointValue && entryPointValue.TryGetValue<string>(out var entryPointText) && entryPointText.Length > 0
                    ? entryPointText
                    : null;
                var routeSuitePath = JsonRead.Child(frontend, "routeSuite").Node is JsonValue routeSuiteValue && routeSuiteValue.TryGetValue<string>(out var routeSuiteText) && routeSuiteText.Length > 0
                    ? routeSuiteText
                    : null;

                new I18nDictionaryChecks(this).ValidateDictionaries(label, frontendRoot, entryPointId);
                new RouteCoverageChecks(this).ValidateRouteSuites(label, frontendRoot, platform, entryPointId, routeSuitePath);
            }
        }

        UiFrontend Describe(JsonNode? frontend)
        {
            var name = JsonRead.Child(frontend, "name");
            var platform = JsonRead.Child(frontend, "platform");
            return new UiFrontend(name.Found, name.Node, platform.Found, platform.Node);
        }

        return new UiReport(
            Errors.Count > 0 ? 1 : 0,
            Errors,
            Root,
            packageSummary,
            checkedCount,
            skipped.Select(Describe).ToList(),
            hasPkg,
            frontends.Select(Describe).ToList());
    }

    /// <summary>Whether a covers item names a UI page: a provision on it, or the page itself.</summary>
    /// <param name="cover">The covers item: a provision ID, a page or a finding code.</param>
    /// <returns>True when the item names one of the UI pages.</returns>
    static bool IsUiCover(string cover)
    {
        if (!cover.StartsWith("litespec/", StringComparison.Ordinal))
        {
            return false;
        }

        return UiWaiverPages.Contains(cover["litespec/".Length..].Split('#')[0]);
    }

    // A rule override is a waiver record: .litespec/governance/waivers/<name>.yaml
    // whose waives list names the provision it sets aside, with the reason and the
    // expiry date. The consumer validator owns the record shape; this validator reads
    // the waivers its own gates need and enforces the expiry date.
    /// <summary>
    ///     Loads and caches the consumer configuration and written records for model-aware UI checks,
    ///     returning nulls when the project configuration cannot be loaded.
    /// </summary>
    /// <returns>The loaded consumer configuration and record read, or nulls when unavailable.</returns>
    public (ConsumerConfig? Config, RecordRead? Records) GetModelData()
    {
        if (loadedModelData)
        {
            return (cachedConfig, cachedRecords);
        }

        loadedModelData = true;

        try
        {
            cachedConfig = ConsumerConfig.Load(Root);
            cachedRecords = RecordReader.Read(cachedConfig);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or JsonTextException)
        {
            cachedConfig = null;
            cachedRecords = null;
        }

        return (cachedConfig, cachedRecords);
    }

    /// <summary>
    ///     Every waiver record the project carries.
    /// </summary>
    /// <returns>The waiver records.</returns>
    List<UiWaiver> ReadUiWaivers()
    {
        var directory = FilePath(".litespec/governance/waivers");
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var found = new List<UiWaiver>();
        foreach (var fullPath in SourceTree.Files(directory, RecordFiles.Extension))
        {
            var raw = File.ReadAllText(fullPath);
            if (!RecordFile.TryParse(raw, out var root, out _, out _))
            {
                continue;
            }

            if (root.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (!root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String || type.GetString() != "waiver")
            {
                continue;
            }

            if (!root.TryGetProperty("waives", out var covers) || covers.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var names = covers.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .ToList();

            IReadOnlyList<string> appliesTo = root.TryGetProperty("appliesTo", out var appliesNode) && appliesNode.ValueKind == JsonValueKind.Array
                ? [.. appliesNode.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)]
                : [];

            IReadOnlyList<string> paths = root.TryGetProperty("paths", out var pathsNode) && pathsNode.ValueKind == JsonValueKind.Array
                ? [.. pathsNode.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)]
                : [];

            JsonNode? expiresOn = null;
            if (root.TryGetProperty("expiresOn", out var expires))
            {
                expiresOn = JsonNode.Parse(expires.GetRawText());
            }

            found.Add(new UiWaiver(PathText.Relative(Root, Path.GetFullPath(fullPath)), names, expiresOn, appliesTo, paths));
        }

        return found;
    }

    /// <summary>
    ///     Reads and parses a YAML or JSON data file, recording a finding when it cannot be parsed.
    /// </summary>
    /// <param name="file">The file to read.</param>
    /// <param name="code">The finding code.</param>
    /// <returns>The parsed value, or null.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "ReadData records any read or parse failure of the file as a finding and returns null, so malformed consumer input reports instead of crashing validation.")]
    public JsonNode? ReadData(string file, string code)
    {
        try
        {
            return RecordText.Read(file);
        }
        catch (Exception cause)
        {
            Add(code, $"cannot parse YAML or JSON ({cause.Message})", file);
            return null;
        }
    }

    /// <summary>
    ///     How a label reads inside a message: a label naming the finding's own file
    ///     is dropped, because the finding carries its path already.
    /// </summary>
    /// <param name="label">The label the message would name.</param>
    /// <param name="file">The finding file as a full path.</param>
    /// <param name="message">The message without its label.</param>
    /// <returns>The message with its label, unless the label is the file.</returns>
    string Labelled(string label, string file, string message) =>
        label == PathText.Relative(Root, Path.GetFullPath(file)) ? message : $"{label}: {message}";

    /// <summary>
    ///     Requires one property of a value, recording a finding when it is absent.
    /// </summary>
    /// <param name="node">The JSON value holding the property.</param>
    /// <param name="key">The property name.</param>
    /// <param name="label">The label the finding names.</param>
    /// <param name="code">The finding code.</param>
    /// <param name="file">The finding file as a full path.</param>
    /// <returns>True when the property is present.</returns>
    public bool Required(JsonNode? node, string key, string label, string code, string file)
    {
        if (node is null || !JsonValues.IsTruthy(node))
        {
            Add(code, Labelled(label, file, $"missing '{key}'"), file);
            return false;
        }

        var value = JsonRead.Child(node, key);
        if (!value.Found || value.Node is null || (value.Node is JsonValue text && text.TryGetValue<string>(out var raw) && raw.Length == 0))
        {
            Add(code, Labelled(label, file, $"missing '{key}'"), file);
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Reads one array property, recording a finding when it is no array.
    /// </summary>
    /// <param name="node">The JSON value holding the property.</param>
    /// <param name="key">The property name.</param>
    /// <param name="label">The label the finding names.</param>
    /// <param name="code">The finding code.</param>
    /// <param name="file">The finding file as a full path.</param>
    /// <returns>The array entries.</returns>
    public List<JsonNode?> ReadArray(JsonNode? node, string key, string label, string code, string file)
    {
        if (node is JsonObject found && found.TryGetPropertyValue(key, out var value) && value is JsonArray array)
        {
            return array.ToList();
        }

        Add(code, Labelled(label, file, $"'{key}' must be an array"), file);
        return [];
    }

    /// <summary>
    ///     Records a finding for every repeated value.
    /// </summary>
    /// <param name="values">The values to check.</param>
    /// <param name="label">The label the finding names.</param>
    /// <param name="code">The finding code.</param>
    /// <param name="file">The finding file as a full path.</param>
    public void Unique(IEnumerable<JsValue> values, string label, string code, string file)
    {
        var seen = new List<JsValue>();
        foreach (var value in values)
        {
            if (seen.Any(candidate => JsonRead.StrictEqual(candidate, value)))
            {
                Add(code, Labelled(label, file, $"duplicate '{JsonRead.Show(value)}'"), file);
            }

            seen.Add(value);
        }
    }

    /// <summary>
    ///     A path inside the consumer, from a recorded relative path.
    /// </summary>
    /// <param name="relative">The recorded relative path.</param>
    /// <returns>The full path.</returns>
    public string FilePath(string relative) => Path.GetFullPath(Path.Combine(Root, relative));

}
