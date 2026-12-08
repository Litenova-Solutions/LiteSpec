using System.Text.Json.Nodes;
using LiteSpec.CommandLine;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Audit;

/// <summary>The <c>litespec ui blocks</c> command: list, add and diff the blocks of this release, offline.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static class UiBlocksCommand
{
    /// <summary>The usage text for the blocks command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec ui blocks list [--format json|text] [--help]
               litespec ui blocks add <name> [--root <folder>] [--format json|text] [--help]
               litespec ui blocks diff [<name>] [--root <folder>] [--format json|text] [--help]
               litespec ui blocks --help

        Reads the block registry this LiteSpec release carries, with no network access:
        list names every block, add copies one block into a consumer folder, and diff
        compares the copied files with the copies this release carries.

          <name>            A registry block name, such as litespec-data-table. diff without a name checks every block.
          --root            The consumer folder add writes to and diff reads from. Defaults to the working directory.
          --format          text (the default) or json.
          --help            Print this text and exit.

        Exit codes: 0 the operation succeeded, 1 a file differs or is absent, a block file is missing from this
        release, or a target file already holds different content, 2 the options are invalid or the block is unknown.
        """;

    /// <summary>One file of a registry item: its bundled path and its consumer target.</summary>
    /// <param name="Path">The path inside this release, with forward slashes.</param>
    /// <param name="Target">The path inside the consumer folder, with forward slashes.</param>
    sealed record RegistryFile(string Path, string Target);

    /// <summary>One registry item: a block this release carries.</summary>
    /// <param name="Name">The registry name of the block.</param>
    /// <param name="Type">The registry item type.</param>
    /// <param name="Title">The display title of the block.</param>
    /// <param name="Description">What the block is.</param>
    /// <param name="Files">The files the block copies.</param>
    sealed record RegistryItem(string Name, string Type, string Title, string Description, IReadOnlyList<RegistryFile> Files);

    /// <summary>Runs the blocks subcommand its first argument names.</summary>
    /// <param name="args">The command arguments after blocks, the operation first.</param>
    /// <returns>The exit code: 0 on success, 1 on drift or a refused copy, 2 for a usage error.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            return CommandFailure.UsageError("Name a blocks operation: list, add or diff.", Usage, json: false);
        }

        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        return args[0] switch
        {
            "list" => List(args[1..]),
            "add" => Add(args[1..]),
            "diff" => Diff(args[1..]),
            var verb => CommandFailure.UsageError($"Unknown blocks operation '{verb}'. Use list, add or diff.", Usage, json: false),
        };
    }

    /// <summary>Lists every block this release carries.</summary>
    /// <param name="args">The arguments after list.</param>
    /// <returns>Exit code 0, or 1 when this release carries no readable registry, or 2 for a usage error.</returns>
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

            CliHost.Out.WriteLine(item.Title.Length > 0 ? $"{item.Name}\t{item.Title}\t{item.Type}" : $"{item.Name}\t{item.Type}");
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
                });
            }

            CliHost.Out.WriteLine(CliJson.Serialize(array));
        }

        return 0;
    }

    /// <summary>Copies one block of this release into the consumer folder.</summary>
    /// <param name="args">The arguments after add: the block name, then the options.</param>
    /// <returns>Exit code 0 when every file is in place, 1 when a target would lose different content, or 2 for a usage error.</returns>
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
            return CommandFailure.UsageError("The add operation needs a block name.", Usage, json: parsed.Json);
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
            return CommandFailure.UsageError($"Unknown block '{name}'.", Usage, json: parsed.Json);
        }

        var root = RootOf(parsed);
        var planned = new List<(RegistryFile File, string Source, string Target, bool Same)>();
        foreach (var file in item.Files)
        {
            var source = ReleasePath(file.Path);
            var target = ConsumerPath(root, file.Target);
            if (target is null)
            {
                return CommandFailure.Fail($"Block '{name}' names target '{file.Target}', which leaves the consumer folder.", parsed.Json, 1);
            }

            if (!File.Exists(source))
            {
                return CommandFailure.Fail($"This release does not carry '{file.Path}' for block '{name}'.", parsed.Json, 1);
            }

            var same = File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(source));
            if (File.Exists(target) && !same)
            {
                return CommandFailure.Fail(
                    $"Block '{name}' file '{file.Target}' already exists with different content; run 'litespec ui blocks diff {name}' first.",
                    parsed.Json,
                    1);
            }

            planned.Add((file, source, target, same));
        }

        var written = new JsonArray();
        foreach (var entry in planned)
        {
            if (!entry.Same)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(entry.Target)!);
                File.Copy(entry.Source, entry.Target, overwrite: true);
            }

            if (parsed.Json)
            {
                written.Add((JsonNode)new JsonObject { ["file"] = entry.File.Target, ["status"] = entry.Same ? "unchanged" : "added" });
            }
            else
            {
                CliHost.Out.WriteLine($"{(entry.Same ? "unchanged" : "added")}\t{entry.File.Target}");
            }
        }

        if (parsed.Json)
        {
            CliHost.Out.WriteLine(CliJson.Serialize(new JsonObject { ["name"] = item.Name, ["files"] = written }));
        }

        return 0;
    }

    /// <summary>Compares the copied block files with the copies this release carries.</summary>
    /// <param name="args">The arguments after diff: an optional block name, then the options.</param>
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
            return CommandFailure.UsageError($"Unknown block '{only}'.", Usage, json: parsed.Json);
        }

        var root = RootOf(parsed);
        var drift = false;
        var results = new JsonArray();
        foreach (var item in Items(items, only))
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
                    return CommandFailure.Fail($"This release does not carry '{file.Path}' for block '{item.Name}'.", parsed.Json, 1);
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

    /// <summary>The items to act on: every item, or the one named.</summary>
    /// <param name="items">Every registry item this release carries.</param>
    /// <param name="only">The one block name, or null for every block.</param>
    /// <returns>The items to act on, in registry order.</returns>
    static IEnumerable<RegistryItem> Items(IReadOnlyList<RegistryItem> items, string? only) =>
        only is null ? items : items.Where(item => string.Equals(item.Name, only, StringComparison.Ordinal));

    /// <summary>Finds one registry item by name.</summary>
    /// <param name="items">Every registry item this release carries.</param>
    /// <param name="name">The block name to find.</param>
    /// <returns>The item, or null when this release carries no block under that name.</returns>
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

    /// <summary>Reads the block registry this release carries.</summary>
    /// <param name="items">Every registry item, in registry order.</param>
    /// <returns>A failure writer for an unreadable registry, or null when the registry loaded.</returns>
    static Func<bool, int>? Load(out IReadOnlyList<RegistryItem> items)
    {
        items = [];
        if (LiteSpecHome.Root is not { } home)
        {
            return json => CommandFailure.Fail("No LiteSpec release was found for this tool; the block registry cannot be read.", json, 1);
        }

        var file = Path.Combine(home, "registry", "registry.json");
        if (!File.Exists(file))
        {
            return json => CommandFailure.Fail($"This LiteSpec release carries no block registry at '{file}'.", json, 1);
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return json => CommandFailure.Fail($"The block registry '{file}' cannot be read: {exception.Message}", json, 1);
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
                    files));
            }
        }

        items = parsed;
        return null;
    }

    /// <summary>Reads one string property of a registry entry.</summary>
    /// <param name="entry">The registry entry.</param>
    /// <param name="key">The property name.</param>
    /// <returns>The string value, or null.</returns>
    static string? Text(JsonObject entry, string key) =>
        entry[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
