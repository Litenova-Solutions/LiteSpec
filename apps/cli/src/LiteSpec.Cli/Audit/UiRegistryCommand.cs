using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Audit;

/// <summary>The <c>litespec ui registry</c> command: list, add and diff the UI Registry items of this release, offline.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static class UiRegistryCommand
{
    /// <summary>The usage text for the registry command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec ui registry list [--format json|text] [--help]
               litespec ui registry show <name> [--help]
               litespec ui registry add <name> [--root <folder>] [--format json|text] [--help]
               litespec ui registry diff [<name>] [--root <folder>] [--format json|text] [--help]
               litespec ui registry --help

        Reads the UI Registry this LiteSpec release carries, with no network access:
        list names every UI Registry item with its regions and archetypes, show prints one item's usage contract
        and provenance, add copies a UI Registry item with every UI Registry item it depends on, and diff compares
        the copied files with the copies this release carries.

        add writes the closure in dependency order: the named item and each UI Registry item it names, transitively.
        It writes nothing when a target file already holds different content, and names each such file. It installs
        nothing: it lists the upstream primitives and the npm packages the closure needs that the consumer lacks.
        An item an extension owns installs only when the project's selectedExtensions names that extension.

          <name>            A UI Registry item name, such as litespec-data-table. show requires it; diff without a name checks every UI Registry item.
          --root            The consumer folder add writes to and diff reads from. Defaults to the working directory.
          --format          text (the default) or json. add in json lists added, unchanged, needsPrimitives and needsPackages.
          --help            Print this text and exit.

        Exit codes: 0 the operation succeeded, 1 a file differs or is absent, a UI Registry item file is missing from this
        release, or a target file already holds different content, 2 the options are invalid or the item is unknown.
        """;

    /// <summary>One file of a UI Registry item: its bundled path and its consumer target.</summary>
    /// <param name="Path">The path inside this release, with forward slashes.</param>
    /// <param name="Target">The path inside the consumer folder, with forward slashes.</param>
    internal sealed record RegistryFile(string Path, string Target);

    /// <summary>One UI Registry item: an item this release carries.</summary>
    /// <param name="Name">The registry name of the UI Registry item.</param>
    /// <param name="Type">The registry item type.</param>
    /// <param name="Title">The display title of the UI Registry item.</param>
    /// <param name="Description">What the UI Registry item is.</param>
    /// <param name="RegistryDependencies">The names the UI Registry item depends on: UI Registry items of this release, or upstream primitives.</param>
    /// <param name="PackageDependencies">The npm packages the UI Registry item imports.</param>
    /// <param name="Files">The files the UI Registry item copies.</param>
    /// <param name="Meta">The meta object: pattern provenance and the usage contract, or null when the item carries none.</param>
    /// <param name="Extension">The extension that owns the item, or empty for a core item.</param>
    internal sealed record RegistryItem(
        string Name,
        string Type,
        string Title,
        string Description,
        IReadOnlyList<string> RegistryDependencies,
        IReadOnlyList<string> PackageDependencies,
        IReadOnlyList<RegistryFile> Files,
        JsonObject? Meta,
        string Extension);

    /// <summary>Runs the registry subcommand its first argument names.</summary>
    /// <param name="args">The command arguments after registry, the operation first.</param>
    /// <returns>The exit code: 0 on success, 1 on drift or a refused copy, 2 for a usage error.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            return CommandFailure.UsageError("Name a registry operation: list, show, add or diff.", Usage, json: false);
        }

        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        return args[0] switch
        {
            "list" => List(args[1..]),
            "show" => Show(args[1..]),
            "add" => Add(args[1..]),
            "diff" => Diff(args[1..]),
            var verb => CommandFailure.UsageError($"Unknown registry operation '{verb}'. Use list, show, add or diff.", Usage, json: false),
        };
    }

    /// <summary>Lists every UI Registry item this release carries.</summary>
    /// <param name="args">The arguments after list.</param>
    /// <returns>Exit code 0, or 1 when this release carries no readable UI Registry, or 2 for a usage error.</returns>
    static int List(string[] args)
    {
        var parsed = CliArgs.Parse(args, [], ["--format"], maxPositionals: 0);
        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        if (parsed.FormatError is { } formatError)
        {
            return CommandFailure.UsageError(formatError, Usage, json: false);
        }

        var load = Load(out var items);
        if (load is { } failure)
        {
            return failure(parsed.Json);
        }

        foreach (var item in Items(items, null))
        {
            if (parsed.Json)
            {
                continue;
            }

            CliHost.Out.WriteLine(ListLine(item));
        }

        if (parsed.Json)
        {
            var array = new JsonArray();
            foreach (var item in Items(items, null))
            {
                array.Add((JsonNode)new JsonObject
                {
                    ["name"] = item.Name,
                    ["type"] = item.Type,
                    ["title"] = item.Title.Length > 0 ? item.Title : null,
                    ["description"] = item.Description.Length > 0 ? item.Description : null,
                    ["meta"] = item.Meta?.DeepClone(),
                    ["extension"] = item.Extension,
                });
            }

            CliHost.Out.WriteLine(CliJson.Serialize(array));
        }

        return 0;
    }

    /// <summary>Prints one UI Registry item's usage contract and provenance as plain text.</summary>
    /// <param name="args">The arguments after show: the UI Registry item name.</param>
    /// <returns>Exit code 0, or 2 for a usage error or an unknown item.</returns>
    static int Show(string[] args)
    {
        var parsed = CliArgs.Parse(args, [], [], maxPositionals: 1);
        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        if (parsed.Positionals.Count == 0)
        {
            return CommandFailure.UsageError("The show operation needs a UI Registry item name.", Usage, json: false);
        }

        var name = parsed.Positionals[0];
        var load = Load(out var items);
        if (load is { } failure)
        {
            return failure(false);
        }

        var item = Find(items, name);
        if (item is null)
        {
            return CommandFailure.UsageError($"Unknown UI Registry item '{name}'.", Usage, json: false);
        }

        var meta = item.Meta;
        var lines = new List<string>
        {
            item.Name,
            $"Title: {Or(item.Title)}",
            $"Type: {item.Type}",
            $"Description: {Or(item.Description)}",
            $"Pattern: {Or(Text(meta, "pattern"))}",
            $"Source: {Or(Text(meta, "source"))}",
            $"Extension: {Or(item.Extension)}",
            $"Extension page: {Or(ExtensionPage(item.Extension))}",
        };
        if (item.Type != "registry:lib")
        {
            lines.Add($"Regions: {Words(meta, "regions")}");
            lines.Add($"Minimum container width: {Or(Text(meta, "minContainerWidth"))}");
            lines.Add($"Owns chrome: {(meta?["ownsChrome"] is JsonValue owns && owns.TryGetValue<bool>(out var ownsValue) && ownsValue ? "yes" : "no")}");
            lines.Add($"Heading policy: {Or(Text(meta, "headingPolicy"))}");
            lines.Add($"States: {Words(meta, "states")}");
            lines.Add($"Archetypes: {Words(meta, "archetypes")}");
        }

        lines.Add($"When to use: {Or(Text(meta, "whenToUse"))}");
        lines.Add($"When not to use: {Or(Text(meta, "whenNotToUse"))}");
        lines.Add("Departures:");
        if (meta?["departures"] is JsonArray departures && departures.Count > 0)
        {
            foreach (var departure in departures.OfType<JsonObject>())
            {
                lines.Add($"  - What: {Or(Text(departure, "what"))}");
                lines.Add($"    Why: {Or(Text(departure, "why"))}");
                lines.Add($"    Evidence: {Or(Text(departure, "evidence"))}");
            }
        }
        else
        {
            lines.Add("  -");
        }

        lines.Add("Files:");
        foreach (var file in item.Files)
        {
            lines.Add($"  {file.Path} -> {file.Target}");
        }

        foreach (var line in lines)
        {
            CliHost.Out.WriteLine(line);
        }

        return 0;
    }

    /// <summary>One line of the list operation: the name, the title, the type, the regions and archetypes the item serves, and its extension.</summary>
    /// <param name="item">The UI Registry item.</param>
    /// <returns>The tab-separated line.</returns>
    static string ListLine(RegistryItem item) =>
        string.Join('\t', item.Name, Or(item.Title), item.Type, $"regions: {Words(item.Meta, "regions")}", $"archetypes: {Words(item.Meta, "archetypes")}", $"extension: {Or(item.Extension)}");

    /// <summary>Joins the string entries of one list field of a meta object.</summary>
    /// <param name="meta">The meta object, or null.</param>
    /// <param name="key">The list field.</param>
    /// <returns>The entries separated by commas, or "-" when the field is absent or empty.</returns>
    internal static string Words(JsonObject? meta, string key) =>
        meta?[key] is JsonArray values && values.Count > 0
            ? string.Join(", ", values.Select(value => value?.GetValue<string>() ?? "-"))
            : "-";

    /// <summary>Shows a value, or "-" when it is empty.</summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The value, or "-".</returns>
    internal static string Or(string? value) => string.IsNullOrEmpty(value) ? "-" : value;

    /// <summary>Copies one UI Registry item and every UI Registry item it depends on into the consumer folder.</summary>
    /// <param name="args">The arguments after add: the UI Registry item name, then the options.</param>
    /// <returns>Exit code 0 when the closure is in place, 1 when a target would lose different content, or 2 for a usage error.</returns>
    static int Add(string[] args)
    {
        var parsed = CliArgs.Parse(args, [], ["--root", "--format"], maxPositionals: 1);
        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        if (parsed.FormatError is { } formatError)
        {
            return CommandFailure.UsageError(formatError, Usage, json: false);
        }

        if (parsed.Positionals.Count == 0)
        {
            return CommandFailure.UsageError("The add operation needs a UI Registry item name.", Usage, json: parsed.Json);
        }

        var name = parsed.Positionals[0];
        var load = Load(out var items);
        if (load is { } failure)
        {
            return failure(parsed.Json);
        }

        var item = Find(items, name);
        if (item is null)
        {
            return CommandFailure.UsageError($"Unknown UI Registry item '{name}'.", Usage, json: parsed.Json);
        }

        var root = RootOf(parsed);
        var primitives = new List<string>();
        var packages = new List<string>();
        var closure = Closure(items, item, primitives, packages);
        var selected = SelectedExtensions(root);
        if (closure.FirstOrDefault(member => !MayInstall(member, selected)) is { } unselected)
        {
            return CommandFailure.Fail(UnselectedMessage(unselected), parsed.Json, 1);
        }

        var planned = new List<(RegistryFile File, string Source, string Target, bool Same)>();
        var differing = new List<string>();
        foreach (var member in closure)
        {
            foreach (var file in member.Files)
            {
                var source = ReleasePath(file.Path);
                var target = ConsumerPath(root, file.Target);
                if (target is null)
                {
                    return CommandFailure.Fail($"UI Registry item '{member.Name}' names target '{file.Target}', which leaves the consumer folder.", parsed.Json, 1);
                }

                if (!File.Exists(source))
                {
                    return CommandFailure.Fail($"This release does not carry '{file.Path}' for UI Registry item '{member.Name}'.", parsed.Json, 1);
                }

                var same = File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(source));
                if (File.Exists(target) && !same)
                {
                    differing.Add(file.Target);
                }

                planned.Add((file, source, target, same));
            }
        }

        if (differing.Count > 0)
        {
            return CommandFailure.Fail(
                $"UI Registry item '{name}' was not added, and nothing was written. Each file below already exists with different content; "
                + $"run 'litespec ui registry diff' first:{string.Concat(differing.Select(path => $"\n  {path}"))}",
                parsed.Json,
                1);
        }

        var listed = ListedPackages(root, out var packageError);
        if (packageError is not null)
        {
            return CommandFailure.Fail(packageError, parsed.Json, 1);
        }

        var added = new JsonArray();
        var unchanged = new JsonArray();
        foreach (var entry in planned)
        {
            if (!entry.Same)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(entry.Target)!);
                File.Copy(entry.Source, entry.Target, overwrite: true);
                added.Add((JsonNode)entry.File.Target);
            }
            else
            {
                unchanged.Add((JsonNode)entry.File.Target);
            }

            if (!parsed.Json)
            {
                CliHost.Out.WriteLine($"{(entry.Same ? "unchanged" : "added")}\t{entry.File.Target}");
            }
        }

        var needsPrimitives = primitives.Where(primitive => !Directory.Exists(Path.Combine(root, "src", "lib", "components", "ui", primitive))).ToList();
        var needsPackages = packages.Where(package => !listed.Contains(package)).ToList();
        if (parsed.Json)
        {
            CliHost.Out.WriteLine(CliJson.Serialize(new JsonObject
            {
                ["name"] = item.Name,
                ["added"] = added,
                ["unchanged"] = unchanged,
                ["needsPrimitives"] = ToJsonArray(needsPrimitives),
                ["needsPackages"] = ToJsonArray(needsPackages),
            }));
        }
        else
        {
            foreach (var primitive in needsPrimitives)
            {
                CliHost.Out.WriteLine($"needs primitive {primitive}");
            }

            foreach (var package in needsPackages)
            {
                CliHost.Out.WriteLine($"needs package {package}");
            }
        }

        return 0;
    }

    /// <summary>
    ///     Resolves one UI Registry item and, transitively, every UI Registry item it names as a dependency. Each
    ///     item comes after the items it depends on. Names that are not UI Registry items are upstream primitives.
    /// </summary>
    /// <param name="items">Every UI Registry item this release carries.</param>
    /// <param name="root">The item to resolve.</param>
    /// <param name="primitives">Receives the upstream primitive names the closure names, in discovery order.</param>
    /// <param name="packages">Receives the npm packages the closure imports, in discovery order.</param>
    /// <returns>The closure, dependencies first and the item last within its branch.</returns>
    static List<RegistryItem> Closure(IReadOnlyList<RegistryItem> items, RegistryItem root, List<string> primitives, List<string> packages)
    {
        var closure = new List<RegistryItem>();
        var visited = new HashSet<string>(StringComparer.Ordinal);

        void Visit(RegistryItem item)
        {
            if (!visited.Add(item.Name))
            {
                return;
            }

            foreach (var dependency in item.RegistryDependencies)
            {
                if (Find(items, dependency) is { } child)
                {
                    Visit(child);
                }
                else if (!primitives.Contains(dependency, StringComparer.Ordinal))
                {
                    primitives.Add(dependency);
                }
            }

            closure.Add(item);
            foreach (var package in item.PackageDependencies.Where(package => !packages.Contains(package, StringComparer.Ordinal)))
            {
                packages.Add(package);
            }
        }

        Visit(root);
        return closure;
    }

    /// <summary>The npm packages the consumer's package.json lists in dependencies or devDependencies.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <param name="error">The reason package.json cannot be read, or null. A missing package.json lists no packages.</param>
    /// <returns>The listed package names.</returns>
    static HashSet<string> ListedPackages(string root, out string? error)
    {
        var listed = new HashSet<string>(StringComparer.Ordinal);
        error = null;
        var file = Path.Combine(root, "package.json");
        if (!File.Exists(file))
        {
            return listed;
        }

        try
        {
            if (JsonNode.Parse(File.ReadAllText(file)) is JsonObject manifest)
            {
                foreach (var section in new[] { "dependencies", "devDependencies" })
                {
                    if (manifest[section] is JsonObject packages)
                    {
                        foreach (var package in packages)
                        {
                            listed.Add(package.Key);
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            error = $"The consumer package.json '{file}' cannot be read: {exception.Message}";
        }

        return listed;
    }

    /// <summary>A JSON array of strings.</summary>
    /// <param name="values">The strings.</param>
    /// <returns>The array.</returns>
    static JsonArray ToJsonArray(IEnumerable<string> values)
    {
        var array = new JsonArray();
        foreach (var value in values)
        {
            array.Add((JsonNode)value);
        }

        return array;
    }

    /// <summary>Compares the copied UI Registry item files with the copies this release carries.</summary>
    /// <param name="args">The arguments after diff: an optional UI Registry item name, then the options.</param>
    /// <returns>Exit code 0 when every compared file matches, 1 on any difference or absence, or 2 for a usage error.</returns>
    static int Diff(string[] args)
    {
        var parsed = CliArgs.Parse(args, [], ["--root", "--format"], maxPositionals: 1);
        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        if (parsed.FormatError is { } formatError)
        {
            return CommandFailure.UsageError(formatError, Usage, json: false);
        }

        var load = Load(out var items);
        if (load is { } failure)
        {
            return failure(parsed.Json);
        }

        var only = parsed.Positionals.Count > 0 ? parsed.Positionals[0] : null;
        if (only is not null && Find(items, only) is null)
        {
            return CommandFailure.UsageError($"Unknown UI Registry item '{only}'.", Usage, json: parsed.Json);
        }

        var root = RootOf(parsed);
        var selected = SelectedExtensions(root);
        if (only is not null && Find(items, only) is { } named && !MayInstall(named, selected))
        {
            return CommandFailure.Fail(UnselectedMessage(named), parsed.Json, 1);
        }

        var drift = false;
        var results = new JsonArray();
        foreach (var item in Items(items, only).Where(item => MayInstall(item, selected)))
        {
            foreach (var file in item.Files)
            {
                var source = ReleasePath(file.Path);
                var target = ConsumerPath(root, file.Target);
                string status;
                if (target is null)
                {
                    status = "different";
                }
                else if (!File.Exists(source))
                {
                    return CommandFailure.Fail($"This release does not carry '{file.Path}' for UI Registry item '{item.Name}'.", parsed.Json, 1);
                }
                else if (!File.Exists(target))
                {
                    status = "missing";
                }
                else
                {
                    status = File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(source)) ? "same" : "different";
                }

                if (status != "same")
                {
                    drift = true;
                }

                if (parsed.Json)
                {
                    results.Add((JsonNode)new JsonObject { ["name"] = item.Name, ["file"] = file.Target, ["status"] = status });
                }
                else
                {
                    CliHost.Out.WriteLine($"{status}\t{file.Target}");
                }
            }
        }

        if (parsed.Json)
        {
            CliHost.Out.WriteLine(CliJson.Serialize(results));
        }

        return drift ? 1 : 0;
    }

    /// <summary>Whether the project may install an item: a core item, or an item of an extension the project selects.</summary>
    /// <param name="item">The UI Registry item.</param>
    /// <param name="selected">The extension ids the project selects.</param>
    /// <returns>True when the project may install the item.</returns>
    static bool MayInstall(RegistryItem item, HashSet<string> selected) => item.Extension.Length == 0 || selected.Contains(item.Extension);

    /// <summary>The refusal for an item whose extension the project does not select, naming the extension, its page and the selection to add.</summary>
    /// <param name="item">The extension item.</param>
    /// <returns>The message.</returns>
    static string UnselectedMessage(RegistryItem item) =>
        $"UI Registry item '{item.Name}' belongs to extension '{item.Extension}', which this project does not select. "
        + $"Its page is {Or(ExtensionPage(item.Extension))}. Add '{item.Extension}' to selectedExtensions in {ConsumerRoot.ProjectFileDisplay}, then run the command again.";

    /// <summary>The extension ids the project at the consumer root selects in selectedExtensions; none when the project file is missing or unreadable.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <returns>The selected extension ids.</returns>
    static HashSet<string> SelectedExtensions(string root)
    {
        var selected = new HashSet<string>(StringComparer.Ordinal);
        var file = ConsumerRoot.ProjectFile(root);
        if (!File.Exists(file))
        {
            return selected;
        }

        JsonNode? project;
        try
        {
            project = RecordText.Parse(File.ReadAllText(file), RecordText.IsYaml(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            return selected;
        }

        if (project is JsonObject document && document["selectedExtensions"] is JsonArray entries)
        {
            foreach (var entry in entries)
            {
                var id = JsonValues.AsString(entry) ?? (entry is JsonObject container ? JsonValues.PropString(container, "id") : null);
                if (!string.IsNullOrEmpty(id))
                {
                    selected.Add(id);
                }
            }
        }

        return selected;
    }

    /// <summary>The page path the release manifest gives an extension.</summary>
    /// <param name="name">The extension name, or empty for a core item.</param>
    /// <returns>The page path, or null when the extension is empty or the manifest names no page for it.</returns>
    static string? ExtensionPage(string name)
    {
        if (name.Length == 0 || LiteSpecHome.Root is not { } home)
        {
            return null;
        }

        try
        {
            return Text(LiteSpecHome.ReadManifest(home)["extensions"]?[name] as JsonObject, "path");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            return null;
        }
    }

    /// <summary>The items to act on: every item, or the one named.</summary>
    /// <param name="items">Every UI Registry item this release carries.</param>
    /// <param name="only">The one UI Registry item name, or null for every UI Registry item.</param>
    /// <returns>The items to act on, in registry order.</returns>
    static IEnumerable<RegistryItem> Items(IReadOnlyList<RegistryItem> items, string? only) =>
        only is null ? items : items.Where(item => string.Equals(item.Name, only, StringComparison.Ordinal));

    /// <summary>Finds one UI Registry item by name.</summary>
    /// <param name="items">Every UI Registry item this release carries.</param>
    /// <param name="name">The UI Registry item name to find.</param>
    /// <returns>The item, or null when this release carries no UI Registry item under that name.</returns>
    static RegistryItem? Find(IReadOnlyList<RegistryItem> items, string name) =>
        items.FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.Ordinal));

    /// <summary>The consumer folder the operation reads or writes.</summary>
    /// <param name="parsed">The parsed arguments.</param>
    /// <returns>The full consumer root.</returns>
    static string RootOf(CliArgs parsed) => Path.GetFullPath(parsed.Value("--root") ?? Directory.GetCurrentDirectory());

    /// <summary>A path inside this LiteSpec release, from a forward-slash registry path.</summary>
    /// <param name="relative">The forward-slash path inside the release.</param>
    /// <returns>The full path.</returns>
    static string ReleasePath(string relative) =>
        Path.GetFullPath(Path.Combine(LiteSpecHome.RequireRoot(), relative.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>A path inside the consumer folder, or null when the target leaves it.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <param name="target">The forward-slash consumer target.</param>
    /// <returns>The full target path, or null when it escapes the root.</returns>
    static string? ConsumerPath(string root, string target)
    {
        var full = Path.GetFullPath(Path.Combine(root, target.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.Ordinal) ? full : null;
    }

    /// <summary>Reads the UI Registry this release carries, for the commands that print a failure.</summary>
    /// <param name="items">Every UI Registry item, in registry order.</param>
    /// <returns>A failure writer for an unreadable UI Registry, or null when the UI Registry loaded.</returns>
    static Func<bool, int>? Load(out IReadOnlyList<RegistryItem> items)
    {
        var error = ReadItems(out items);
        return error is null ? null : json => CommandFailure.Fail(error, json, 1);
    }

    /// <summary>
    ///     Reads the UI Registry this release carries. This is the one lookup of the registry file: every reader of
    ///     the UI Registry in the tool, such as the page template mapping, reads it here.
    /// </summary>
    /// <param name="items">Every UI Registry item, in registry order; empty when the registry cannot be read.</param>
    /// <returns>The reason the UI Registry cannot be read, or null when it loaded.</returns>
    internal static string? ReadItems(out IReadOnlyList<RegistryItem> items)
    {
        items = [];
        if (LiteSpecHome.Root is not { } home)
        {
            return "No LiteSpec release was found for this tool; the UI Registry cannot be read.";
        }

        var file = Path.Combine(home, "registry", "registry.json");
        if (!File.Exists(file))
        {
            return $"This LiteSpec release carries no UI Registry at '{file}'.";
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return $"The UI Registry '{file}' cannot be read: {exception.Message}";
        }

        var parsed = new List<RegistryItem>();
        if (root is JsonObject registry && registry["items"] is JsonArray entries)
        {
            foreach (var entry in entries)
            {
                if (entry is not JsonObject item)
                {
                    continue;
                }

                var files = new List<RegistryFile>();
                if (item["files"] is JsonArray itemFiles)
                {
                    foreach (var candidate in itemFiles)
                    {
                        if (candidate is JsonObject candidateFile
                            && Text(candidateFile, "path") is { Length: > 0 } path
                            && Text(candidateFile, "target") is { Length: > 0 } target)
                        {
                            files.Add(new RegistryFile(path, target));
                        }
                    }
                }

                parsed.Add(new RegistryItem(
                    Text(item, "name") ?? "",
                    Text(item, "type") ?? "",
                    Text(item, "title") ?? "",
                    Text(item, "description") ?? "",
                    Names(item, "registryDependencies"),
                    Names(item, "dependencies"),
                    files,
                    item["meta"] as JsonObject,
                    Text(item["meta"] as JsonObject, "extension") ?? ""));
            }
        }

        items = parsed;
        return null;
    }

    /// <summary>Reads one string property of a UI Registry entry.</summary>
    /// <param name="entry">The UI Registry entry, or null.</param>
    /// <param name="key">The property name.</param>
    /// <returns>The string value, or null.</returns>
    internal static string? Text(JsonObject? entry, string key) =>
        entry?[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Reads one list of strings from a UI Registry entry, skipping entries that are not strings.</summary>
    /// <param name="entry">The UI Registry entry.</param>
    /// <param name="key">The list property name.</param>
    /// <returns>The string entries in file order; empty when the property is absent.</returns>
    static List<string> Names(JsonObject entry, string key) =>
        entry[key] is JsonArray values
            ? values.Select(value => value is JsonValue text && text.TryGetValue<string>(out var name) ? name : null).OfType<string>().ToList()
            : [];
}
