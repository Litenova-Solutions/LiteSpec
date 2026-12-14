using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Audit;

/// <summary>The <c>litespec ui registry</c> command: list, add, diff and upgrade the UI Registry items of this release, offline.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static class UiRegistryCommand
{
    /// <summary>The usage text for the registry command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec ui registry list [--root <folder>] [--format json|text] [--help]
               litespec ui registry show <name> [--root <folder>] [--help]
               litespec ui registry add <name> [--root <folder>] [--frontend <name>] [--force] [--format json|text] [--help]
               litespec ui registry diff [<name>] [--all] [--root <folder>] [--frontend <name>] [--format json|text] [--help]
               litespec ui registry upgrade [<name>] [--root <folder>] [--frontend <name>] [--format json|text] [--help]
               litespec ui registry --help

        Reads the UI Registry this LiteSpec release carries, with no network access:
        list names every UI Registry item with its regions and archetypes, show prints one item's usage contract
        and provenance, add copies a UI Registry item with every UI Registry item it depends on, diff compares
        the copied files with the copies this release carries, and upgrade fast-forwards copied files that carry
        no local edits to the copies this release carries.

        add writes the closure in dependency order: the named item and each UI Registry item it names, transitively.
        It writes nothing when a file of the named item already holds different content, and names each such file.
        A file of a dependency with local edits does not stop the install: add writes the remaining files, skips
        that file, and lists every skipped file at the end; --force overwrites it instead. It installs nothing:
        it lists the upstream primitives and the npm packages the closure needs that the consumer lacks.
        An item an extension owns installs only when the project's selectedExtensions names that extension.

        add and upgrade record the files they write in .litespec/ui-registry.lock.yaml with the SHA-256 hash of
        this release's copy of each file. upgrade overwrites a file only when its on-disk hash equals the hash
        the lock file recorded, so a file with local edits stays unchanged and upgrade prints how to compare
        and merge it. upgrade without a name upgrades every item the lock file records. diff without a name
        compares only the items the lock file records; diff --all compares every applicable UI Registry item.

          <name>            A UI Registry item name, such as litespec-data-table. show and add require it; diff and upgrade without a name act on the items the lock file records.
          --root            The consumer folder that holds .litespec/project.yaml and .litespec/ui-registry.lock.yaml. Defaults to the working directory. list and show accept it and otherwise ignore it.
          --frontend        add, diff and upgrade only: the Svelte frontend, by the name .litespec/project.yaml declares, whose folder receives the copied files. Defaults to the first Svelte frontend the project declares, or to --root when it declares none.
          --all             diff only: compare every applicable UI Registry item instead of only the recorded items. It cannot combine with an item name.
          --force           add only: overwrite a dependency file with local edits instead of skipping it.
          --format          text (the default) or json. add in json lists added, unchanged, updated, skippedLocallyModified, needsPrimitives and needsPackages.
          --help            Print this text and exit.

        Exit codes: 0 the operation succeeded, 1 a file differs or is absent, a UI Registry item file is missing from this
        release, a file of the named item already holds different content, or the lock file cannot be read or written,
        2 the options are invalid or the item is unknown.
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

    /// <summary>One frontend a consumer project declares in its project file.</summary>
    /// <param name="Name">The declared frontend name.</param>
    /// <param name="Path">The full frontend folder.</param>
    /// <param name="Platform">The declared platform, or empty when the declaration names none.</param>
    internal sealed record DeclaredFrontend(string Name, string Path, string Platform);

    /// <summary>Runs the registry subcommand its first argument names.</summary>
    /// <param name="args">The command arguments after registry, the operation first.</param>
    /// <returns>The exit code: 0 on success, 1 on drift or a refused copy, 2 for a usage error.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            return CommandFailure.UsageError("Name a registry operation: list, show, add, diff or upgrade.", Usage, json: false);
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
            "upgrade" => Upgrade(args[1..]),
            var verb => CommandFailure.UsageError($"Unknown registry operation '{verb}'. Use list, show, add, diff or upgrade.", Usage, json: false),
        };
    }

    /// <summary>Lists every UI Registry item this release carries.</summary>
    /// <param name="args">The arguments after list.</param>
    /// <returns>Exit code 0, or 1 when this release carries no readable UI Registry, or 2 for a usage error.</returns>
    static int List(string[] args)
    {
        var parsed = CliArgs.Parse(args, [], ["--format", "--root"], maxPositionals: 0);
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
        var parsed = CliArgs.Parse(args, [], ["--root"], maxPositionals: 1);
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
    /// <returns>Exit code 0 when the closure is in place, with locally edited dependency files skipped and named, 1 when a file of the named item would lose different content, or 2 for a usage error.</returns>
    static int Add(string[] args)
    {
        var parsed = CliArgs.Parse(args, ["--force"], ["--root", "--frontend", "--format"], maxPositionals: 1);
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
        var frontendRoot = FrontendRootOf(root, parsed.Value("--frontend"), out var frontendError);
        if (frontendError is not null)
        {
            return CommandFailure.UsageError(frontendError, Usage, json: parsed.Json);
        }

        var force = parsed.Has("--force");
        var lockData = ReadLock(root, out var lockError);
        if (lockError is not null)
        {
            return CommandFailure.Fail(lockError, parsed.Json, 1);
        }

        var primitives = new List<string>();
        var packages = new List<string>();
        var closure = Closure(items, item, primitives, packages);
        var selected = SelectedExtensions(root);
        if (closure.FirstOrDefault(member => !MayInstall(member, selected)) is { } unselected)
        {
            return CommandFailure.Fail(UnselectedMessage(unselected), parsed.Json, 1);
        }

        var planned = new List<(RegistryItem Member, RegistryFile File, string Source, string Target, bool Exists, bool Same)>();
        var differing = new List<string>();
        var skipped = new List<RegistryFile>();
        var skippedIndexes = new HashSet<int>();
        foreach (var member in closure)
        {
            foreach (var file in member.Files)
            {
                var source = ReleasePath(file.Path);
                var target = ConsumerPath(frontendRoot, file.Target);
                if (target is null)
                {
                    return CommandFailure.Fail($"UI Registry item '{member.Name}' names target '{file.Target}', which leaves the consumer folder.", parsed.Json, 1);
                }

                if (!File.Exists(source))
                {
                    return CommandFailure.Fail($"This release does not carry '{file.Path}' for UI Registry item '{member.Name}'.", parsed.Json, 1);
                }

                var exists = File.Exists(target);
                var same = exists && File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(source));
                if (exists && !same && !force)
                {
                    if (string.Equals(member.Name, item.Name, StringComparison.Ordinal))
                    {
                        differing.Add(file.Target);
                    }
                    else if (BaseHash(lockData, member.Name, file.Target) is not { } baseHash
                        || !string.Equals(baseHash, HashOfFile(target), StringComparison.Ordinal))
                    {
                        skipped.Add(file);
                        skippedIndexes.Add(planned.Count);
                    }
                }

                planned.Add((member, file, source, target, exists, same));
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

        var listed = ListedPackages(frontendRoot, out var packageError);
        if (packageError is not null)
        {
            return CommandFailure.Fail(packageError, parsed.Json, 1);
        }

        var added = new JsonArray();
        var unchanged = new JsonArray();
        var updated = new JsonArray();
        for (var index = 0; index < planned.Count; index++)
        {
            var entry = planned[index];
            if (skippedIndexes.Contains(index))
            {
                continue;
            }

            if (!entry.Same)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(entry.Target)!);
                File.Copy(entry.Source, entry.Target, overwrite: true);
                (entry.Exists ? updated : added).Add((JsonNode)entry.File.Target);
            }
            else
            {
                unchanged.Add((JsonNode)entry.File.Target);
            }

            RecordLock(lockData, entry.Member.Name, entry.File.Target, HashOfFile(entry.Source));
            if (!parsed.Json)
            {
                CliHost.Out.WriteLine($"{(entry.Same ? "unchanged" : entry.Exists ? "updated" : "added")}\t{entry.File.Target}");
            }
        }

        var lockWriteError = WriteLock(root, lockData);
        if (lockWriteError is not null)
        {
            return CommandFailure.Fail(lockWriteError, parsed.Json, 1);
        }

        var needsPrimitives = primitives.Where(primitive => !Directory.Exists(Path.Combine(frontendRoot, "src", "lib", "components", "ui", primitive))).ToList();
        var needsPackages = packages.Where(package => !listed.Contains(package)).ToList();
        if (parsed.Json)
        {
            CliHost.Out.WriteLine(CliJson.Serialize(new JsonObject
            {
                ["name"] = item.Name,
                ["added"] = added,
                ["unchanged"] = unchanged,
                ["updated"] = updated,
                ["skippedLocallyModified"] = ToJsonArray(skipped.Select(file => file.Target)),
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

            if (skipped.Count > 0)
            {
                CliHost.Out.WriteLine("Skipped locally modified dependencies:");
                foreach (var file in skipped)
                {
                    CliHost.Out.WriteLine($"  {file.Target}");
                }

                CliHost.Out.WriteLine($"Run 'litespec ui registry add {item.Name} --force' to overwrite them with this release's copies.");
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
        var parsed = CliArgs.Parse(args, ["--all"], ["--root", "--frontend", "--format"], maxPositionals: 1);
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

        if (only is not null && parsed.Has("--all"))
        {
            return CommandFailure.UsageError("The diff operation takes either an item name or --all, not both.", Usage, json: parsed.Json);
        }

        var root = RootOf(parsed);
        var frontendRoot = FrontendRootOf(root, parsed.Value("--frontend"), out var frontendError);
        if (frontendError is not null)
        {
            return CommandFailure.UsageError(frontendError, Usage, json: parsed.Json);
        }

        var selected = SelectedExtensions(root);
        if (only is not null && Find(items, only) is { } named && !MayInstall(named, selected))
        {
            return CommandFailure.Fail(UnselectedMessage(named), parsed.Json, 1);
        }

        List<RegistryItem> scope;
        if (only is not null)
        {
            scope = Items(items, only).Where(item => MayInstall(item, selected)).ToList();
        }
        else if (parsed.Has("--all"))
        {
            scope = Items(items, null).Where(item => MayInstall(item, selected)).ToList();
        }
        else
        {
            var lockData = ReadLock(root, out var lockError);
            if (lockError is not null)
            {
                return CommandFailure.Fail(lockError, parsed.Json, 1);
            }

            scope = Items(items, null)
                .Where(item => lockData.ContainsKey(item.Name) && MayInstall(item, selected))
                .ToList();
            if (scope.Count == 0)
            {
                if (parsed.Json)
                {
                    CliHost.Out.WriteLine(CliJson.Serialize(new JsonArray()));
                }
                else
                {
                    CliHost.Out.WriteLine($"No UI Registry items are recorded in '{LockPath(root)}'; nothing to compare.");
                }

                return 0;
            }
        }

        var drift = false;
        var results = new JsonArray();
        foreach (var item in scope)
        {
            foreach (var file in item.Files)
            {
                var source = ReleasePath(file.Path);
                var target = ConsumerPath(frontendRoot, file.Target);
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

    /// <summary>Fast-forwards copied UI Registry item files that carry no local edits to this release's copies.</summary>
    /// <param name="args">The arguments after upgrade: an optional UI Registry item name, then the options.</param>
    /// <returns>Exit code 0 when every unmodified file is current, with locally edited files preserved and named, 1 when this release lacks a file or the lock file cannot be read or written, or 2 for a usage error.</returns>
    static int Upgrade(string[] args)
    {
        var parsed = CliArgs.Parse(args, [], ["--root", "--frontend", "--format"], maxPositionals: 1);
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
        RegistryItem? named = null;
        if (only is not null)
        {
            named = Find(items, only);
            if (named is null)
            {
                return CommandFailure.UsageError($"Unknown UI Registry item '{only}'.", Usage, json: parsed.Json);
            }
        }

        var root = RootOf(parsed);
        var frontendRoot = FrontendRootOf(root, parsed.Value("--frontend"), out var frontendError);
        if (frontendError is not null)
        {
            return CommandFailure.UsageError(frontendError, Usage, json: parsed.Json);
        }

        var lockData = ReadLock(root, out var lockError);
        if (lockError is not null)
        {
            return CommandFailure.Fail(lockError, parsed.Json, 1);
        }

        var selected = SelectedExtensions(root);

        List<RegistryItem> scope;
        if (named is not null)
        {
            scope = Closure(items, named, [], []);
        }
        else
        {
            scope = [];
            foreach (var lockedName in lockData.Keys)
            {
                if (Find(items, lockedName) is { } locked && MayInstall(locked, selected) && !scope.Contains(locked))
                {
                    scope.Add(locked);
                }
            }
        }

        if (scope.FirstOrDefault(member => !MayInstall(member, selected)) is { } unselected)
        {
            return CommandFailure.Fail(UnselectedMessage(unselected), parsed.Json, 1);
        }

        var upgraded = new List<string>();
        var unchanged = new List<string>();
        var added = new List<string>();
        var locallyModified = new List<(RegistryItem Member, RegistryFile File)>();
        foreach (var member in scope)
        {
            foreach (var file in member.Files)
            {
                var source = ReleasePath(file.Path);
                var target = ConsumerPath(frontendRoot, file.Target);
                if (target is null)
                {
                    return CommandFailure.Fail($"UI Registry item '{member.Name}' names target '{file.Target}', which leaves the consumer folder.", parsed.Json, 1);
                }

                if (!File.Exists(source))
                {
                    return CommandFailure.Fail($"This release does not carry '{file.Path}' for UI Registry item '{member.Name}'.", parsed.Json, 1);
                }

                var upstreamHash = HashOfFile(source);
                if (!File.Exists(target))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(source, target, overwrite: true);
                    added.Add(file.Target);
                    RecordLock(lockData, member.Name, file.Target, upstreamHash);
                    if (!parsed.Json)
                    {
                        CliHost.Out.WriteLine($"added\t{file.Target}");
                    }

                    continue;
                }

                var diskHash = HashOfFile(target);
                var baseHash = BaseHash(lockData, member.Name, file.Target);
                if (string.Equals(diskHash, upstreamHash, StringComparison.Ordinal))
                {
                    unchanged.Add(file.Target);
                    RecordLock(lockData, member.Name, file.Target, upstreamHash);
                    if (!parsed.Json)
                    {
                        CliHost.Out.WriteLine($"unchanged\t{file.Target}");
                    }
                }
                else if (baseHash is not null && string.Equals(diskHash, baseHash, StringComparison.Ordinal))
                {
                    File.Copy(source, target, overwrite: true);
                    upgraded.Add(file.Target);
                    RecordLock(lockData, member.Name, file.Target, upstreamHash);
                    if (!parsed.Json)
                    {
                        CliHost.Out.WriteLine($"upgraded\t{file.Target}");
                    }
                }
                else
                {
                    locallyModified.Add((member, file));
                    if (!parsed.Json)
                    {
                        CliHost.Out.WriteLine($"locally modified\t{file.Target}");
                    }
                }
            }
        }

        if (scope.Count == 0)
        {
            if (parsed.Json)
            {
                CliHost.Out.WriteLine(CliJson.Serialize(new JsonObject
                {
                    ["upgraded"] = new JsonArray(),
                    ["unchanged"] = new JsonArray(),
                    ["added"] = new JsonArray(),
                    ["locallyModified"] = new JsonArray(),
                }));
            }
            else
            {
                CliHost.Out.WriteLine($"No UI Registry items are recorded in '{LockPath(root)}'; nothing to upgrade.");
            }

            return 0;
        }

        var lockWriteError = WriteLock(root, lockData);
        if (lockWriteError is not null)
        {
            return CommandFailure.Fail(lockWriteError, parsed.Json, 1);
        }

        if (parsed.Json)
        {
            CliHost.Out.WriteLine(CliJson.Serialize(new JsonObject
            {
                ["upgraded"] = ToJsonArray(upgraded),
                ["unchanged"] = ToJsonArray(unchanged),
                ["added"] = ToJsonArray(added),
                ["locallyModified"] = ToJsonArray(locallyModified.Select(entry => entry.File.Target)),
            }));
        }
        else
        {
            foreach (var entry in locallyModified)
            {
                CliHost.Out.WriteLine($"Run 'litespec ui registry diff {entry.Member.Name} --root {root}' to compare '{entry.File.Target}' with this release, then merge the upstream changes manually.");
            }
        }

        return 0;
    }

    /// <summary>The UI Registry lock file of the consumer folder.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <returns>The full lock file path.</returns>
    static string LockPath(string root) => Path.Combine(root, ".litespec", "ui-registry.lock.yaml");

    /// <summary>The SHA-256 hash of one file, in the lock file form <c>sha256:&lt;hex&gt;</c>.</summary>
    /// <param name="path">The full file path.</param>
    /// <returns>The hash.</returns>
    static string HashOfFile(string path) =>
        "sha256:" + Convert.ToHexStringLower(Sha256.Hash(File.ReadAllBytes(path)));

    /// <summary>Reads the UI Registry lock file: each recorded item name to the recorded hash of each of its files. A missing lock file records nothing.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <param name="error">The reason the lock file cannot be read, or null when it read or is absent.</param>
    /// <returns>The recorded items and hashes.</returns>
    static Dictionary<string, Dictionary<string, string>> ReadLock(string root, out string? error)
    {
        var recorded = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        error = null;
        var file = LockPath(root);
        if (!File.Exists(file))
        {
            return recorded;
        }

        JsonObject? document;
        try
        {
            document = RecordText.Parse(File.ReadAllText(file), true) as JsonObject;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            error = $"The UI Registry lock file '{file}' cannot be read: {exception.Message}";
            return recorded;
        }

        if (document?["items"] is not JsonObject items)
        {
            return recorded;
        }

        foreach (var itemProperty in items)
        {
            if (itemProperty.Value is not JsonObject item || item["files"] is not JsonObject files)
            {
                continue;
            }

            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var fileProperty in files)
            {
                if (fileProperty.Value is JsonValue value && value.TryGetValue<string>(out var hash))
                {
                    hashes[fileProperty.Key] = hash;
                }
            }

            recorded[itemProperty.Key] = hashes;
        }

        return recorded;
    }

    /// <summary>Writes the UI Registry lock file with the recorded items and hashes, in name order.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <param name="recorded">Each recorded item name to the recorded hash of each of its files.</param>
    /// <returns>The reason the lock file cannot be written, or null when it was written.</returns>
    static string? WriteLock(string root, Dictionary<string, Dictionary<string, string>> recorded)
    {
        var items = new JsonObject();
        foreach (var item in recorded.OrderBy(property => property.Key, StringComparer.Ordinal))
        {
            if (item.Value.Count == 0)
            {
                continue;
            }

            var files = new JsonObject();
            foreach (var file in item.Value.OrderBy(property => property.Key, StringComparer.Ordinal))
            {
                files[file.Key] = file.Value;
            }

            items[item.Key] = new JsonObject { ["files"] = files };
        }

        var document = new JsonObject
        {
            ["schemaVersion"] = JsonValue.Create(1),
            ["litespecVersion"] = LiteSpecHome.Version ?? "unknown",
            ["items"] = items,
        };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LockPath(root))!);
            File.WriteAllText(LockPath(root), YamlWriter.Write(RecordText.TextOf(document)));
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"The UI Registry lock file '{LockPath(root)}' cannot be written: {exception.Message}";
        }
    }

    /// <summary>Records the base hash of one installed file under its UI Registry item.</summary>
    /// <param name="recorded">Each recorded item name to the recorded hash of each of its files.</param>
    /// <param name="itemName">The UI Registry item name.</param>
    /// <param name="target">The installed file target, with forward slashes.</param>
    /// <param name="hash">The SHA-256 hash of this release's copy of the file.</param>
    static void RecordLock(Dictionary<string, Dictionary<string, string>> recorded, string itemName, string target, string hash)
    {
        if (!recorded.TryGetValue(itemName, out var hashes))
        {
            hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            recorded[itemName] = hashes;
        }

        hashes[target] = hash;
    }

    /// <summary>The recorded base hash of one installed file.</summary>
    /// <param name="recorded">Each recorded item name to the recorded hash of each of its files.</param>
    /// <param name="itemName">The UI Registry item name.</param>
    /// <param name="target">The installed file target, with forward slashes.</param>
    /// <returns>The recorded hash, or null when the lock file records none for the file.</returns>
    static string? BaseHash(Dictionary<string, Dictionary<string, string>> recorded, string itemName, string target) =>
        recorded.TryGetValue(itemName, out var hashes) && hashes.TryGetValue(target, out var hash) ? hash : null;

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

    /// <summary>
    ///     The Svelte frontend folder an operation writes to and reads from: the frontend <c>--frontend</c> names, else
    ///     the first Svelte frontend the project declares, else the consumer root itself. The project file and the lock
    ///     file stay at the consumer root either way.
    /// </summary>
    /// <param name="root">The full consumer root.</param>
    /// <param name="frontendName">The frontend name <c>--frontend</c> gave, or null.</param>
    /// <param name="error">The reason the named frontend cannot be resolved, or null.</param>
    /// <returns>The full frontend folder.</returns>
    static string FrontendRootOf(string root, string? frontendName, out string? error)
    {
        error = null;
        var frontends = DeclaredFrontends(root);
        if (frontendName is not null)
        {
            var match = frontends.FirstOrDefault(frontend => string.Equals(frontend.Name, frontendName, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                var declared = frontends.Count > 0 ? string.Join(", ", frontends.Select(frontend => frontend.Name)) : "none";
                error = $"Unknown frontend '{frontendName}'. The project at '{root}' declares these frontends: {declared}.";
                return root;
            }

            return match.Path;
        }

        var svelte = frontends.FirstOrDefault(frontend =>
            frontend.Platform.Length == 0 || string.Equals(frontend.Platform, "svelte", StringComparison.OrdinalIgnoreCase));
        return svelte?.Path ?? root;
    }

    /// <summary>The frontends the project file declares, in declaration order; none when the file is missing or unreadable.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <returns>The declared frontends.</returns>
    static List<DeclaredFrontend> DeclaredFrontends(string root)
    {
        var found = new List<DeclaredFrontend>();
        var document = ReadProjectDocument(root);
        if (document?["frontends"] is not JsonArray entries)
        {
            return found;
        }

        foreach (var entry in entries.OfType<JsonObject>())
        {
            var name = JsonValues.PropString(entry, "name");
            var path = JsonValues.PropString(entry, "path");
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path))
            {
                continue;
            }

            var full = Path.IsPathRooted(path)
                ? Path.GetFullPath(path)
                : Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
            found.Add(new DeclaredFrontend(name, full, JsonValues.PropString(entry, "platform") ?? ""));
        }

        return found;
    }

    /// <summary>The consumer project file as an object, or null when it is missing or unreadable.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <returns>The project file object, or null.</returns>
    static JsonObject? ReadProjectDocument(string root)
    {
        var file = ConsumerRoot.ProjectFile(root);
        if (!File.Exists(file))
        {
            return null;
        }

        try
        {
            return RecordText.Parse(File.ReadAllText(file), RecordText.IsYaml(file)) as JsonObject;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            return null;
        }
    }

    /// <summary>The extension ids the project at the consumer root selects in selectedExtensions; none when the project file is missing or unreadable.</summary>
    /// <param name="root">The full consumer root.</param>
    /// <returns>The selected extension ids.</returns>
    static HashSet<string> SelectedExtensions(string root)
    {
        var selected = new HashSet<string>(StringComparer.Ordinal);
        var document = ReadProjectDocument(root);
        if (document?["selectedExtensions"] is JsonArray entries)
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
