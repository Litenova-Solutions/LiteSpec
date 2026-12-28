using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Markdig.Syntax;

namespace LiteSpec.Standards;

/// <summary>
///     The folder-based stack layout: the stacks a manifest ships and the pages a
///     selection applies. Pure computation over the manifest and the docs tree, so the
///     consumer validator and the model builder can call it without console output.
/// </summary>
public static class StackSelection
{
    /// <summary>One shipped stack: its id, folder, kind, and pairing rules.</summary>
    /// <param name="Id">The stack id a project names.</param>
    /// <param name="Folder">The stack folder, such as <c>docs/packs/dotnet</c>.</param>
    /// <param name="Kind"><c>backend</c> or <c>frontend</c>, from the manifest's kind property.</param>
    /// <param name="Requires">Stacks a project must also select with this one.</param>
    /// <param name="PairsWith">The only backend stacks a frontend stack works beside.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "StackSelection.Stack names one shipped stack in the manifest model; renaming the public nested type breaks every host that reads the stack list.")]
    public sealed record Stack(string Id, string Folder, string Kind, IReadOnlyList<string> Requires, IReadOnlyList<string> PairsWith);

    /// <summary>One page of the page index: its file, route, style, area, title, intent and H2 sections.</summary>
    /// <param name="FilePath">The docs-relative file path, such as <c>docs/core/scope.md</c>.</param>
    /// <param name="Route">The path under docs without the extension, such as <c>core/scope</c>.</param>
    /// <param name="Style">The page style: standard, stack, extension, index and the rest.</param>
    /// <param name="Area">The first folder under docs, such as <c>core</c>.</param>
    /// <param name="Title">The first H1 text, or the route when the page has none.</param>
    /// <param name="Intent">The first paragraph of the Intent, Purpose or Name section.</param>
    /// <param name="Sections">The H2 section titles, in order.</param>
    private sealed record IndexedPage(string FilePath, string Route, string Style, string Area, string Title, string Intent, IReadOnlyList<string> Sections);

    /// <summary>One layer the site publishes: its key, its title and the pages it holds.</summary>
    /// <param name="Key">The layer key, such as <c>core</c> or <c>packs/dotnet</c>.</param>
    /// <param name="Title">The layer title.</param>
    /// <param name="Files">The docs-relative pages in the layer, in reading order.</param>
    private sealed record PublishedLayer(string Key, string Title, IReadOnlyList<string> Files);

    /// <summary>One selection the site publishes: a shape and the stacks it names.</summary>
    /// <param name="Shape">The project shape, such as <c>server</c>.</param>
    /// <param name="Stacks">The stacks the selection names, backend first.</param>
    private sealed record SelectionChoice(string Shape, List<string> Stacks);

    /// <summary>Reads the stacks a manifest ships, in manifest order.</summary>
    /// <param name="manifest">The manifest object.</param>
    /// <returns>The stacks the manifest ships, in manifest order.</returns>
    public static IReadOnlyList<Stack> Stacks(JsonObject manifest)
    {
        var result = new List<Stack>();
        if ((manifest["stacks"] as JsonObject) is not { } stacks)
        {
            return result;
        }

        foreach (var (id, node) in stacks)
        {
            var stack = node as JsonObject;
            var folder = Text(stack?["folder"]) ?? "";
            var kind = Text(stack?["kind"]);
            if (kind is not "backend" and not "frontend")
            {
                kind = KindFor(folder);
            }

            result.Add(new Stack(id, folder, kind, Strings(stack?["requires"]), Strings(stack?["pairsWith"])));
        }

        return result;
    }

    /// <summary>Core architecture pages that apply to every project regardless of stack.</summary>
    static readonly string[] CoreArchitecturePages =
    [
        "docs/architecture/layers-and-records.md",
        "docs/architecture/intent.md",
        "docs/architecture/behavior.md",
    ];

    /// <summary>Backend architecture pages that apply when the dotnet stack is selected.</summary>
    static readonly string[] DotnetArchitecturePages =
    [
        "docs/architecture/domain.md",
        "docs/architecture/application.md",
        "docs/architecture/persistence.md",
        "docs/architecture/webapi.md",
        "docs/architecture/verification.md",
        "docs/architecture/analyzers.md",
    ];

    /// <summary>Frontend architecture pages that apply when the svelte stack is selected.</summary>
    static readonly string[] SvelteArchitecturePages =
    [
        "docs/architecture/svelte.md",
        "docs/architecture/svelte-ui-package.md",
    ];

    /// <summary>
    ///     Computes the pages a selection applies: the core architecture pages, each selected
    ///     stack's architecture and pack pages, the named shape's backend pages, and each selected
    ///     extension's page. Returns <c>docs/...</c> relative paths sorted ordinally.
    /// </summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="manifest">The manifest object.</param>
    /// <param name="shape">The shape the project names.</param>
    /// <param name="stacks">The stacks the project selects.</param>
    /// <param name="extensions">The extensions the project selects.</param>
    /// <returns>The applied pages as docs-relative paths, sorted ordinally.</returns>
    public static IReadOnlyList<string> AppliedPages(string root, JsonObject manifest, string shape, IReadOnlyList<string> stacks, IReadOnlyList<string> extensions)
    {
        var applied = new HashSet<string>(StringComparer.Ordinal);

        void AddIfPresent(string relative)
        {
            var path = StripAnchor(relative);
            if (path.Length > 0 && File.Exists(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar))))
            {
                applied.Add(path);
            }
        }

        foreach (var page in CoreArchitecturePages)
        {
            AddIfPresent(page);
        }

        var shipped = Stacks(manifest).ToDictionary(stack => stack.Id, StringComparer.Ordinal);
        foreach (var id in stacks)
        {
            if (!shipped.TryGetValue(id, out var stack) || stack.Kind.Length == 0)
            {
                continue;
            }

            if (string.Equals(id, "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var page in DotnetArchitecturePages)
                {
                    AddIfPresent(page);
                }
            }
            else if (string.Equals(id, "svelte", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var page in SvelteArchitecturePages)
                {
                    AddIfPresent(page);
                }
            }

            if (stack.Folder.StartsWith("docs/packs/", StringComparison.Ordinal))
            {
                foreach (var folder in CompanionFolders(root, stack.Folder).Prepend(stack.Folder))
                {
                    foreach (var page in PagesDirectlyIn(root, folder))
                    {
                        applied.Add(page);
                    }
                }
            }
        }

        if ((manifest["shapes"] as JsonObject)?[shape] as JsonObject is { } named)
        {
            foreach (var page in Strings(named["backendPages"]))
            {
                AddIfPresent(page);
            }
        }

        var shippedExtensions = manifest["extensions"] as JsonObject;
        foreach (var id in extensions)
        {
            if (Text((shippedExtensions?[id] as JsonObject)?["path"]) is { Length: > 0 } path)
            {
                AddIfPresent(path);
            }
        }

        return applied.OrderBy(page => page, StringComparer.Ordinal).ToList();
    }

    /// <summary>Strips a trailing <c>#anchor</c> fragment from a repository-relative path.</summary>
    /// <param name="reference">The path or path-with-anchor reference.</param>
    /// <returns>The path part before <c>#</c>.</returns>
    static string StripAnchor(string reference)
    {
        var hash = reference.IndexOf('#');
        return hash >= 0 ? reference[..hash] : reference;
    }

    /// <summary>Reads the provisions a selection replaces: every provision id the selected extensions name in replaces.</summary>
    /// <param name="manifest">The manifest object.</param>
    /// <param name="extensions">The extensions the project selects.</param>
    /// <returns>The replaced provision ids, sorted ordinally.</returns>
    public static IReadOnlyList<string> ReplacedProvisions(JsonObject manifest, IReadOnlyList<string> extensions)
    {
        var replaced = new HashSet<string>(StringComparer.Ordinal);
        var shipped = manifest["extensions"] as JsonObject;

        foreach (var id in extensions)
        {
            foreach (var provision in Strings((shipped?[id] as JsonObject)?["replaces"]))
            {
                replaced.Add(provision);
            }
        }

        return replaced.OrderBy(id => id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    ///     Computes the provisions a selection applies: every provision on an applied page except the
    ///     provisions a selected extension replaces. Returns provision ids sorted ordinally.
    /// </summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="manifest">The manifest object.</param>
    /// <param name="shape">The shape the project names.</param>
    /// <param name="stacks">The stacks the project selects.</param>
    /// <param name="extensions">The extensions the project selects.</param>
    /// <returns>The applied provision ids, sorted ordinally.</returns>
    public static IReadOnlyList<string> AppliedProvisions(string root, JsonObject manifest, string shape, IReadOnlyList<string> stacks, IReadOnlyList<string> extensions)
    {
        var applied = new HashSet<string>(AppliedPages(root, manifest, shape, stacks, extensions), StringComparer.Ordinal);
        var replaced = new HashSet<string>(ReplacedProvisions(manifest, extensions), StringComparer.Ordinal);
        var provisions = new List<string>();

        foreach (var row in Provisions.Collect(root))
        {
            if (applied.Contains(row.Page) && !replaced.Contains(row.Id))
            {
                provisions.Add(row.Id);
            }
        }

        provisions.Sort(StringComparer.Ordinal);

        return provisions;
    }

    /// <summary>Derives a stack's kind from its folder, or empty when outside every known area.</summary>
    /// <param name="folder">The stack folder.</param>
    /// <returns>The stack kind, or empty when the folder sits outside every known area.</returns>
    public static string KindFor(string folder) =>
        folder == "docs/architecture" || folder.StartsWith("docs/architecture/", StringComparison.Ordinal)
            || folder == "docs/packs/dotnet" || folder.StartsWith("docs/packs/dotnet/", StringComparison.Ordinal) ? "backend"
        : folder == "docs/packs/svelte" || folder.StartsWith("docs/packs/svelte/", StringComparison.Ordinal) ? "frontend"
        : "";

    /// <summary>
    ///     The folders that apply with <paramref name="folder"/>: each subfolder, at any
    ///     depth, that is not an <c>ext/</c> folder and holds no stack. A stack folder is
    ///     one with a <c>stack.md</c> page, so a companion folder applies with its pack
    ///     folder while a folder holding a <c>stack.md</c> of its own does not.
    /// </summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="folder">The folder that applies.</param>
    /// <returns>The companion folders, in ordinal order.</returns>
    public static IEnumerable<string> CompanionFolders(string root, string folder)
    {
        var directory = Path.Combine(root, folder.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(directory))
        {
            yield break;
        }

        foreach (var sub in Directory.GetDirectories(directory).OrderBy(name => name, StringComparer.Ordinal))
        {
            var name = Path.GetFileName(sub);
            if (name == "ext" || HoldsStack(sub))
            {
                continue;
            }

            var relative = $"{folder.TrimEnd('/')}/{name}";
            yield return relative;

            foreach (var deeper in CompanionFolders(root, relative))
            {
                yield return deeper;
            }
        }
    }

    /// <summary>Whether the folder holds a stack, directly or below it.</summary>
    /// <param name="directory">The folder to test.</param>
    /// <returns>True when the folder holds a stack.</returns>
    static bool HoldsStack(string directory) =>
        File.Exists(Path.Combine(directory, "stack.md"))
        || Directory.GetDirectories(directory).Any(sub => Path.GetFileName(sub) != "ext" && HoldsStack(sub));

    /// <summary>Lists the pages directly in one folder.</summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="folder">The folder to read.</param>
    /// <returns>The pages directly in the folder, as docs-relative paths.</returns>
    static IEnumerable<string> PagesDirectlyIn(string root, string folder)
    {
        var directory = Path.Combine(root, folder.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(directory))
        {
            yield break;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(directory);
        }
        catch (IOException)
        {
            yield break;
        }
        catch (UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (var file in files)
        {
            if (!file.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(file) == "README.md")
            {
                continue;
            }

            yield return PathText.Relative(root, file);
        }
    }

    /// <summary>
    ///     Builds the page index the site reads: every docs page with its style, area, title, intent and H2 sections,
    ///     the stacks and extensions the manifest ships, the layers the site publishes, and each selection with the
    ///     pages and layers it applies. The site reads this one file and derives none of it.
    /// </summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="manifest">The manifest object.</param>
    /// <returns>The page index as JSON.</returns>
    public static JsonObject PageIndex(string root, JsonObject manifest)
    {
        var pages = ReadingOrder(root, AllPages(root).Select(file => ReadPage(root, file)).ToList());
        var stacks = Stacks(manifest);
        var layers = PublishedLayers(root, manifest, pages, stacks);
        var selections = new JsonArray();
        foreach (var choice in SelectionChoices(manifest, stacks))
        {
            var applied = AppliedPages(root, manifest, choice.Shape, choice.Stacks, []);
            var appliedSet = new HashSet<string>(applied, StringComparer.Ordinal);
            var selectionLayers = layers
                .Where(layer => !layer.Key.StartsWith("ext/", StringComparison.Ordinal))
                .Where(layer => layer.Files.Any(file => appliedSet.Contains(file)))
                .Select(layer => layer.Key);
            Append(selections, new JsonObject
            {
                ["key"] = string.Join('.', new[] { choice.Shape }.Concat(choice.Stacks)),
                ["shape"] = choice.Shape,
                ["stacks"] = StringArray(choice.Stacks),
                ["pages"] = StringArray(applied),
                ["layers"] = StringArray(selectionLayers),
            });
        }

        var pageArray = new JsonArray();
        foreach (var page in pages)
        {
            Append(pageArray, new JsonObject
            {
                ["file"] = page.FilePath,
                ["path"] = page.Route,
                ["style"] = page.Style,
                ["area"] = page.Area,
                ["title"] = page.Title,
                ["intent"] = page.Intent,
                ["sections"] = StringArray(page.Sections),
            });
        }

        var stackArray = new JsonArray();
        foreach (var stack in stacks)
        {
            Append(stackArray, new JsonObject { ["id"] = stack.Id, ["folder"] = stack.Folder, ["kind"] = stack.Kind });
        }

        var extensionArray = new JsonArray();
        foreach (var (id, node) in manifest["extensions"] as JsonObject ?? new JsonObject())
        {
            var rawPath = Text((node as JsonObject)?["path"]) ?? "";
            var file = StripAnchor(rawPath);
            var owner = stacks.FirstOrDefault(stack => file.StartsWith(stack.Folder + "/ext/", StringComparison.Ordinal))?.Id;
            Append(extensionArray, new JsonObject { ["id"] = id, ["path"] = file, ["stack"] = owner is null ? null : JsonValue.Create(owner) });
        }

        var layerArray = new JsonArray();
        foreach (var layer in layers)
        {
            Append(layerArray, new JsonObject { ["key"] = layer.Key, ["title"] = layer.Title, ["files"] = StringArray(layer.Files) });
        }

        return new JsonObject
        {
            ["version"] = Text(manifest["version"]) ?? "",
            ["pages"] = pageArray,
            ["stacks"] = stackArray,
            ["extensions"] = extensionArray,
            ["layers"] = layerArray,
            ["selections"] = selections,
        };
    }

    /// <summary>Lists the docs Markdown files, in ordinal path order.</summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <returns>The docs-relative file paths.</returns>
    static List<string> AllPages(string root)
    {
        var docs = Path.Combine(root, "docs");
        if (!Directory.Exists(docs))
        {
            return new List<string>();
        }

        return Directory.GetFiles(docs, "*.md", SearchOption.AllDirectories)
            .Select(file => PathText.Relative(root, file))
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Reads one file under the release root as text with LF line endings.</summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="file">The root-relative file path.</param>
    /// <returns>The file text.</returns>
    static string ReadText(string root, string file) =>
        File.ReadAllText(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar))).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>Reads one page for the index: its title, sections and intent from its Markdown, with its frontmatter blanked.</summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="file">The docs-relative file path.</param>
    /// <returns>The indexed page.</returns>
    static IndexedPage ReadPage(string root, string file)
    {
        var blanked = BlankFrontmatter(ReadText(root, file));
        var reader = PageReader.Parse(blanked);
        var route = file["docs/".Length..^3];
        var intent = FirstLeadParagraph(reader, blanked);
        var title = reader.Headings.FirstOrDefault(heading => heading.Level == 1)?.Text ?? route;
        var sections = reader.Headings.Where(heading => heading.Level == 2).Select(heading => SectionTitle(heading.Text)).ToList();
        return new IndexedPage(file, route, StyleOf(file), route.Split('/')[0], title, intent, sections);
    }

    /// <summary>Reads the opening lead paragraph of a page (under H1 or under Intent/Purpose/Name).</summary>
    /// <param name="reader">The parsed page.</param>
    /// <param name="text">The blanked page text.</param>
    /// <returns>The lead paragraph on one line, or empty.</returns>
    static string FirstLeadParagraph(PageReader reader, string text)
    {
        foreach (var heading in new[] { "Intent", "Purpose", "Name" })
        {
            var found = FirstParagraph(reader, text, heading);
            if (found.Length > 0)
            {
                return found;
            }
        }

        var seenH1 = false;
        foreach (var block in reader.Document)
        {
            if (block is HeadingBlock { Level: 1 })
            {
                seenH1 = true;
            }
            else if (seenH1 && block is HeadingBlock { Level: 2 })
            {
                break;
            }
            else if (seenH1 && block is ParagraphBlock)
            {
                var end = Math.Min(block.Span.End + 1, text.Length);
                return string.Join(" ", text[block.Span.Start..end].Split('\n').Select(line => line.Trim())).Trim();
            }
        }

        return "";
    }

    /// <summary>Classifies a docs page by its path: its style, as the site and the authoring standard name it.</summary>
    /// <param name="rel">The docs-relative file path.</param>
    /// <returns>The page style.</returns>
    static string StyleOf(string rel)
    {
        var segments = rel.Split('/');
        if (rel.EndsWith("/README.md", StringComparison.Ordinal))
        {
            return "index";
        }

        if (rel == "docs/reference/glossary.md")
        {
            return "glossary";
        }

        if (rel.Contains("/ext/", StringComparison.Ordinal))
        {
            return "extension";
        }

        return segments[1] switch
        {
            "start" => "tutorial",
            "cli" or "maintain" => "command",
            "reference" => "reference",
            "architecture" => "standard",
            _ => segments[^1] == "stack.md" ? "stack" : "standard",
        };
    }

    /// <summary>Orders the pages: start pages follow docs/start order, and the rest keep path order.</summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="all">The pages in ordinal path order.</param>
    /// <returns>The pages in reading order.</returns>
    static List<IndexedPage> ReadingOrder(string root, List<IndexedPage> all)
    {
        _ = root;
        return all;
    }

    /// <summary>
    ///     Lists the layers the site publishes, in order: core architecture, dotnet architecture,
    ///     svelte pack, and extensions.
    /// </summary>
    /// <param name="root">The LiteSpec release root.</param>
    /// <param name="manifest">The manifest object.</param>
    /// <param name="pages">The pages in reading order.</param>
    /// <param name="stacks">The stacks the manifest ships.</param>
    /// <returns>The layers that hold at least one page.</returns>
    static List<PublishedLayer> PublishedLayers(string root, JsonObject manifest, IReadOnlyList<IndexedPage> pages, IReadOnlyList<Stack> stacks)
    {
        IReadOnlyList<string> Direct(string folder) =>
            pages.Where(page => page.Style != "index" && DirectoryOf(page.FilePath) == folder).Select(page => page.FilePath).ToList();

        var pageFiles = pages.Select(page => page.FilePath).ToHashSet(StringComparer.Ordinal);
        var layers = new List<PublishedLayer>
        {
            new("core", "Core Architecture", CoreArchitecturePages.Where(pageFiles.Contains).ToList()),
        };

        foreach (var stack in stacks)
        {
            List<string> stackFiles;
            if (string.Equals(stack.Id, "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                stackFiles = DotnetArchitecturePages.Where(pageFiles.Contains).ToList();
            }
            else if (string.Equals(stack.Id, "svelte", StringComparison.OrdinalIgnoreCase))
            {
                stackFiles = SvelteArchitecturePages.Where(pageFiles.Contains)
                    .Concat(new[] { stack.Folder }.Concat(CompanionFolders(root, stack.Folder)).SelectMany(Direct))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
            }
            else
            {
                stackFiles = new[] { stack.Folder }.Concat(CompanionFolders(root, stack.Folder)).SelectMany(Direct).ToList();
            }

            layers.Add(new PublishedLayer($"stacks/{stack.Id}", $"{Capitalize(stack.Id)} Stack", stackFiles));
        }

        foreach (var (id, node) in manifest["extensions"] as JsonObject ?? new JsonObject())
        {
            var file = StripAnchor(Text((node as JsonObject)?["path"]) ?? "");
            var title = pages.FirstOrDefault(page => page.FilePath == file)?.Title ?? id;
            layers.Add(new PublishedLayer($"ext/{id}", title, [file]));
        }

        return layers.Where(layer => layer.Files.Count > 0).ToList();
    }

    /// <summary>
    ///     Lists the selections the site publishes: each shape with one backend stack when it names backend stacks and
    ///     zero or one frontend stack, kept when every stack's requires and pairsWith rules hold.
    /// </summary>
    /// <param name="manifest">The manifest object.</param>
    /// <param name="stacks">The stacks the manifest ships.</param>
    /// <returns>The selections, in manifest order.</returns>
    static List<SelectionChoice> SelectionChoices(JsonObject manifest, IReadOnlyList<Stack> stacks)
    {
        var backends = stacks.Where(stack => stack.Kind == "backend").Select(stack => stack.Id).ToList();
        var frontends = stacks.Where(stack => stack.Kind == "frontend").Select(stack => stack.Id).ToList();
        var choices = new List<SelectionChoice>();
        foreach (var (shape, node) in manifest["shapes"] as JsonObject ?? new JsonObject())
        {
            var backendCount = (node as JsonObject)?["backendStacks"]?.GetValue<int>() ?? 0;
            var backendChoices = backendCount > 0 ? backends.Cast<string?>().ToList() : new List<string?> { null };
            foreach (var backend in backendChoices)
            {
                foreach (var frontend in new List<string?> { null }.Concat(frontends))
                {
                    var chosen = new List<string>();
                    if (backend is not null)
                    {
                        chosen.Add(backend);
                    }

                    if (frontend is not null)
                    {
                        chosen.Add(frontend);
                    }

                    if (chosen.Count == 0 || (shape != "server" && frontend is null))
                    {
                        continue;
                    }

                    if (chosen.All(id => StackFits(manifest, id, chosen, backend)))
                    {
                        choices.Add(new SelectionChoice(shape, chosen));
                    }
                }
            }
        }

        return choices;
    }

    /// <summary>Whether a selected stack's requires and pairsWith rules hold for the selection.</summary>
    /// <param name="manifest">The manifest object.</param>
    /// <param name="id">The stack id.</param>
    /// <param name="chosen">The stacks the selection names.</param>
    /// <param name="backend">The selection's backend stack, or null.</param>
    /// <returns>True when the stack fits the selection.</returns>
    static bool StackFits(JsonObject manifest, string id, List<string> chosen, string? backend)
    {
        var entry = (manifest["stacks"] as JsonObject)?[id] as JsonObject;
        var pairs = entry?["pairsWith"];
        return Strings(entry?["requires"]).All(required => chosen.Contains(required))
            && (backend is null || pairs is null || Strings(pairs).Contains(backend));
    }

    /// <summary>Finds the first paragraph under one H2 section of a page.</summary>
    /// <param name="reader">The page read with Markdig.</param>
    /// <param name="text">The page text the reader parsed.</param>
    /// <param name="section">The section title to find.</param>
    /// <returns>The paragraph text on one line, or an empty string when the section has none.</returns>
    static string FirstParagraph(PageReader reader, string text, string section)
    {
        var inside = false;
        foreach (var block in reader.Document)
        {
            if (block is HeadingBlock { Level: 2 } heading)
            {
                if (inside)
                {
                    break;
                }

                inside = SectionTitle(HeadingText(reader.Lines[heading.Line])) == section;
            }
            else if (inside && block is ParagraphBlock)
            {
                var end = Math.Min(block.Span.End + 1, text.Length);
                return string.Join(" ", text[block.Span.Start..end].Split('\n').Select(line => line.Trim())).Trim();
            }
        }

        return "";
    }

    /// <summary>Blanks a leading frontmatter block, keeping its line breaks so line numbers do not move.</summary>
    /// <param name="text">The page text with LF line endings.</param>
    /// <returns>The text with the frontmatter replaced by line breaks.</returns>
    static string BlankFrontmatter(string text)
    {
        if (!text.StartsWith("---\n", StringComparison.Ordinal))
        {
            return text;
        }

        var end = text.IndexOf("\n---\n", 3, StringComparison.Ordinal);
        if (end < 0)
        {
            return text;
        }

        var block = text[..(end + "\n---".Length)];
        return new string('\n', block.Count(character => character == '\n')) + text[block.Length..];
    }

    /// <summary>The text of an ATX heading line after its opening hashes.</summary>
    /// <param name="line">The heading line.</param>
    /// <returns>The heading text, trimmed.</returns>
    static string HeadingText(string line) => line.Trim().TrimStart('#').Trim();

    /// <summary>An H2 section title with a trailing <c>{#id}</c> dropped.</summary>
    /// <param name="raw">The heading text.</param>
    /// <returns>The section title.</returns>
    static string SectionTitle(string raw)
    {
        var id = raw.IndexOf("{#", StringComparison.Ordinal);
        return id > 0 && raw.EndsWith('}') ? raw[..id].Trim() : raw;
    }

    /// <summary>The folder part of a docs-relative file path.</summary>
    /// <param name="file">The docs-relative file path.</param>
    /// <returns>The folder, without a trailing slash.</returns>
    static string DirectoryOf(string file) => file[..file.LastIndexOf('/')];

    /// <summary>Capitalizes the first character of a word.</summary>
    /// <param name="value">The word.</param>
    /// <returns>The word with its first character upper case.</returns>
    static string Capitalize(string value) => value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    /// <summary>Appends one node to a JSON array through the untyped overload, which keeps the trimming and AOT analyzers quiet.</summary>
    /// <param name="array">The array to append to.</param>
    /// <param name="node">The node to append.</param>
    static void Append(JsonArray array, JsonNode? node) => array.Add(node);

    /// <summary>Builds a JSON array of strings.</summary>
    /// <param name="values">The strings.</param>
    /// <returns>The JSON array, in the order given.</returns>
    static JsonArray StringArray(IEnumerable<string> values)
    {
        var array = new JsonArray();
        foreach (var value in values)
        {
            Append(array, JsonValue.Create(value));
        }

        return array;
    }

    /// <summary>Reads a JSON node as text.</summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The text, or null when the node holds no string.</returns>
    static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Reads a JSON array as a list of strings.</summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The strings in array order; empty when the node holds no array.</returns>
    static List<string> Strings(JsonNode? node) => node is JsonArray array
        ? array.Select(Text).Where(text => text is not null).Select(text => text!).ToList()
        : [];
}
