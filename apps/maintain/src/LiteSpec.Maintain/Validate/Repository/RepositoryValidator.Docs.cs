using System.Text.RegularExpressions;
using LiteSpec.Maintain.Validate.Pages;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Maintain.Validate.Repository.ManifestValidator;
using static LiteSpec.Maintain.Validate.RepositoryWalk;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>
///     The checks that bind the documentation to the tools: a page cites only finding
///     codes and templates that exist, and the index links every page.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed partial class RepositoryValidator
{
    /// <summary>The template folder a page cites a path under.</summary>
    private const string TemplateFolder = "templates/";

    /// <summary>The page that indexes the documentation.</summary>
    private const string DocsIndex = "docs/README.md";

    /// <summary>The generated pages the index does not list: each is written by a tool and reached through the page that owns it.</summary>
    private static readonly HashSet<string> IndexExempt = new(StringComparer.Ordinal)
    {
        Provisions.IndexPath,
        Provisions.JsonPath,
        Provisions.PagesPath,
        ReferenceTables.FindingCodesPath,
        ReferenceTables.FoldersPath,
    };

    /// <summary>The source folders whose usage texts declare the commands the command pages describe.</summary>
    private static readonly string[] CommandSourceFolders = ["apps/cli/src/LiteSpec.Cli", "apps/mcp/src/LiteSpec.Mcp", "apps/maintain/src/LiteSpec.Maintain"];

    // A lane or subcommand usage text names the head it was first written under, while the
    // command a page documents is the dispatcher that reaches it: `litespec check --design`
    // runs the design lane and `--semantic` runs the semantic lane, and `litespec record`
    // dispatches to the new, rename, and rules commands. The options of such a text count
    // for the dispatching command as well.
    /// <summary>The dispatching commands a usage head also serves.</summary>
    private static readonly Dictionary<string, string[]> CommandHeadAliases = new(StringComparer.Ordinal)
    {
        ["litespec design"] = ["litespec check"],
        ["litespec audit"] = ["litespec check"],
        ["litespec new"] = ["litespec record"],
        ["litespec rename"] = ["litespec record"],
        ["litespec rules"] = ["litespec record"],
        ["litespec model"] = ["litespec check", "litespec record"],
    };

    /// <summary>The research records, which are dated evidence and may name finding codes that were weighed and never adopted.</summary>
    private const string ResearchPages = "docs/intent/research/";

    /// <summary>The agent protocol file at the repository root, whose authored lines carry the same citations as the documentation pages. Its Fuse-generated region is tool output and stays exempt.</summary>
    private const string AgentsFile = "AGENTS.md";

    /// <summary>The capitalized product names a page may name as its worked example. The library product example is lowercase and holds no capitalized name.</summary>
    private static readonly HashSet<string> AllowedProductExamples = new(StringComparer.Ordinal) { "Claimwick" };

    /// <summary>Checks that every finding code a docs page or the agent protocol file cites exists in the finding code table or ships from the <c>litespec verify --ui</c> browser pass, and that a level claim beside a table code states the level the table holds for it; research records are evidence and are not checked.</summary>
    /// <param name="parsedPages">The parsed pages.</param>
    internal void CheckFindingCitations(List<ParsedPage> parsedPages)
    {
        var add = Context.Add;
        var targets = parsedPages.Where(page => (page.Relative.StartsWith("docs/", StringComparison.Ordinal) || page.Relative == AgentsFile) && !page.Relative.StartsWith(ResearchPages, StringComparison.Ordinal)).ToList();

        // Each page's findings stay in its own slot and merge in page order
        // afterward, so the parallel scans never reorder the diagnostics.
        var slots = new List<StandardsDiagnostic>?[targets.Count];
        Parallel.ForEach(Enumerable.Range(0, targets.Count), index =>
        {
            var page = targets[index];
            var found = new List<StandardsDiagnostic>();
            foreach (var (number, line) in ProseLines(page.Reader))
            {
                // A Checked by line names its finding code in the provision check, which owns that message.
                if (PageReader.TryParseVerificationLine(line, out var label, out _) && label == "Checked by")
                {
                    continue;
                }

                foreach (var span in InlineCodes(line).Distinct(StringComparer.Ordinal))
                {
                    if (ProvisionValidator.FindingCodePattern().IsMatch(span) && !ProvisionValidator.IsRecognizedFindingCode(span))
                    {
                        found.Add(new StandardsDiagnostic(page.Relative, number, MaintainerDiagnostics.Codes.FindingCodeUnknown, $"'{span}' is not a finding code in the finding code table"));
                    }
                }

                foreach (Match claim in ProvisionValidator.LevelClaimPattern().Matches(line))
                {
                    var code = claim.Groups[1].Value;
                    var claimed = claim.Groups[2].Success ? claim.Groups[2].Value : claim.Groups[3].Value;
                    if (FindingCodes.IsKnown(code) && !string.Equals(claimed, FindingCodes.Of(code).Level, StringComparison.Ordinal))
                    {
                        found.Add(new StandardsDiagnostic(page.Relative, number, MaintainerDiagnostics.Codes.FindingCodeUnknown, $"'{code}' is stated at level {claimed}, but the finding code table puts it at level {FindingCodes.Of(code).Level}"));
                    }
                }
            }

            slots[index] = found;
        });

        foreach (var slot in slots)
        {
            if (slot is not null)
            {
                foreach (var diagnostic in slot)
                {
                    add(diagnostic.Relative, diagnostic.Line, diagnostic.Code, diagnostic.Message);
                }
            }
        }
    }

    /// <summary>Checks that every template path a docs page cites exists under <c>templates/</c>.</summary>
    /// <param name="parsedPages">The parsed pages.</param>
    internal void CheckTemplateCitations(List<ParsedPage> parsedPages)
    {
        var root = Context.Root;
        var add = Context.Add;
        var targets = parsedPages.Where(page => page.Relative.StartsWith("docs/", StringComparison.Ordinal) || page.Relative == AgentsFile).ToList();

        // Each page's findings stay in its own slot and merge in page order
        // afterward, so the parallel scans never reorder the diagnostics.
        var slots = new List<StandardsDiagnostic>?[targets.Count];
        Parallel.ForEach(Enumerable.Range(0, targets.Count), index =>
        {
            var page = targets[index];
            var found = new List<StandardsDiagnostic>();
            foreach (var (number, line) in ProseLines(page.Reader))
            {
                foreach (var span in InlineCodes(line).Distinct(StringComparer.Ordinal))
                {
                    var path = span.TrimEnd('/');
                    if (!path.StartsWith(TemplateFolder, StringComparison.Ordinal) || !TemplatePathPattern().IsMatch(path))
                    {
                        continue;
                    }

                    var target = JoinRoot(root, path);
                    if (!File.Exists(target) && !Directory.Exists(target))
                    {
                        found.Add(new StandardsDiagnostic(page.Relative, number, MaintainerDiagnostics.Codes.TemplateCitedUnknown, $"'{span}' names no file or folder under templates/"));
                    }
                }
            }

            slots[index] = found;
        });

        foreach (var slot in slots)
        {
            if (slot is not null)
            {
                foreach (var diagnostic in slot)
                {
                    add(diagnostic.Relative, diagnostic.Line, diagnostic.Code, diagnostic.Message);
                }
            }
        }
    }

    /// <summary>
    ///     Checks that every standards page holds a row in the checked-share table of the
    ///     provision index. The share is recomputed over all provisions, and a standards
    ///     page that declares Standards or Conventions sections but holds no provision
    ///     still holds a row, so a zero-provision page cannot hide from the index. A
    ///     repository without the generated index stands aside; the staleness check
    ///     reports the missing index.
    /// </summary>
    /// <param name="parsedPages">The parsed pages.</param>
    /// <param name="readers">The read pages by repository-relative path.</param>
    internal void CheckCheckedShare(List<ParsedPage> parsedPages, IReadOnlyDictionary<string, PageReader> readers)
    {
        var root = Context.Root;
        var add = Context.Add;
        var indexFile = JoinRoot(root, Provisions.IndexPath);
        if (!File.Exists(indexFile))
        {
            return;
        }

        var listed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in PageText.SplitLines(FileText.ReadText(indexFile)))
        {
            var row = CheckedShareRowField.Match(line);
            if (row.Success)
            {
                listed.Add($"docs/{row.Groups[1].Value}");
            }
        }

        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in Provisions.CollectFromPages(readers))
        {
            expected.Add(row.Page);
        }

        foreach (var page in parsedPages)
        {
            if (!Provisions.IsProvisionPage(page.Relative))
            {
                continue;
            }

            var declaresProvisions = page.Reader.Headings.Any(heading =>
                heading.Level == 2 && (heading.Text.Trim() == "Standards" || heading.Text.Trim() == "Conventions"));
            if (declaresProvisions)
            {
                expected.Add(page.Relative);
            }
        }

        foreach (var page in expected.OrderBy(page => page, StringComparer.Ordinal))
        {
            if (!listed.Contains(page))
            {
                add(page, 1, MaintainerDiagnostics.Codes.ProvisionPageUnlisted, $"'{page}' holds no row in the checked-share table of the provision index; run litespec-maintain provisions");
            }
        }
    }

    /// <summary>
    ///     Checks that every named product example is the Claimwick example or the library
    ///     product example. A page names a product example as <c>In the &lt;Name&gt; product</c>,
    ///     <c>In the &lt;Name&gt; console</c>, <c>the &lt;Name&gt; product</c>, <c>the &lt;Name&gt; console</c>,
    ///     or the sentence-initial <c>The &lt;Name&gt; product</c> and <c>The &lt;Name&gt; console</c> in prose.
    ///     A name holds one or more capitalized words.
    /// </summary>
    /// <param name="parsedPages">The parsed pages.</param>
    internal void CheckExampleProducts(List<ParsedPage> parsedPages)
    {
        var add = Context.Add;
        foreach (var page in parsedPages.Where(page => page.Relative.StartsWith("docs/", StringComparison.Ordinal) && !page.Relative.StartsWith("docs/reference/", StringComparison.Ordinal)))
        {
            foreach (var (number, line) in ProseLines(page.Reader))
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (Match match in InTheNamedProductField.Matches(line))
                {
                    names.Add(match.Groups[1].Value);
                }

                foreach (Match match in TheNamedProductField.Matches(line))
                {
                    names.Add(match.Groups[1].Value);
                }

                foreach (var name in names)
                {
                    if (!AllowedProductExamples.Contains(name))
                    {
                        add(page.Relative, number, MaintainerDiagnostics.Codes.ExampleProductUnknown, $"named product example '{name}' is outside the Claimwick and library product examples");
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Checks that every option a command page shows in its Synopsis or Options section is an option its command parses.
    ///     A parsed option is an option token of the command's usage text, the raw string literal named <c>Usage</c> in a source
    ///     file of the CLI or the maintainer. A usage text also serves the command that dispatches to it: the design lane and the
    ///     semantic lane serve <c>litespec check</c>, and the new, rename, and rules commands serve <c>litespec record</c>, so the
    ///     options those lanes parse count for the dispatching command. A page names its command by the LiteSpec command its
    ///     Synopsis starts with, so a page whose synopsis names another program is not checked, and a LiteSpec command no usage
    ///     text declares is reported.
    /// </summary>
    /// <param name="parsedPages">The parsed pages.</param>
    internal void CheckCommandOptions(List<ParsedPage> parsedPages)
    {
        var add = Context.Add;
        var usages = CommandUsages(Context.Root);
        foreach (var page in parsedPages.Where(page => page.Parsed.Kind == "command"))
        {
            (int Number, string Command)? head = null;
            foreach (var (number, line) in ShownLines(page.Reader, "Synopsis"))
            {
                if (CommandHeadPattern().Match(line) is { Success: true } match)
                {
                    head = (number, $"{match.Groups[1].Value} {match.Groups[2].Value}");
                    break;
                }
            }

            if (head is not { } named)
            {
                continue;
            }

            var declared = usages.Where(usage => usage.Commands.Contains(named.Command)).ToList();
            if (declared.Count == 0)
            {
                add(page.Relative, named.Number, MaintainerDiagnostics.Codes.CommandOptionUnknown, $"'{named.Command}' names no command with a usage text in source");
                continue;
            }

            var parsed = declared.SelectMany(usage => usage.Options).ToHashSet(StringComparer.Ordinal);
            foreach (var (number, line) in ShownLines(page.Reader, "Synopsis", "Options"))
            {
                foreach (var option in OptionPattern().Matches(line).Select(match => match.Value).Distinct(StringComparer.Ordinal))
                {
                    if (!parsed.Contains(option))
                    {
                        add(page.Relative, number, MaintainerDiagnostics.Codes.CommandOptionUnknown, $"'{option}' is not an option '{named.Command}' parses");
                    }
                }
            }
        }
    }

    /// <summary>Reads the usage text of each command the CLI and the maintainer declare.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>Each usage text with the commands it names and the option tokens it contains.</returns>
    private static List<(HashSet<string> Commands, HashSet<string> Options)> CommandUsages(string root)
    {
        var files = CommandSourceFolders.SelectMany(folder => Walk(JoinRoot(root, folder), candidate => candidate.EndsWith(".cs", StringComparison.Ordinal))).ToList();

        // Each file's usage texts stay in its own slot and merge in file order
        // afterward, so the parallel reads never reorder them.
        var slots = new List<(HashSet<string> Commands, HashSet<string> Options)>?[files.Count];
        Parallel.ForEach(Enumerable.Range(0, files.Count), index =>
        {
            var perFile = new List<(HashSet<string> Commands, HashSet<string> Options)>();
            foreach (Match usage in UsageConstantPattern().Matches(FileText.ReadText(files[index])))
            {
                var text = usage.Groups[2].Value;
                var commands = CommandHeadPattern().Matches(text).Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}").ToHashSet(StringComparer.Ordinal);
                foreach (var head in commands.ToList())
                {
                    if (CommandHeadAliases.TryGetValue(head, out var aliases))
                    {
                        commands.UnionWith(aliases);
                    }
                }

                var options = OptionPattern().Matches(text).Select(match => match.Value).ToHashSet(StringComparer.Ordinal);
                perFile.Add((commands, options));

                // The top-level usage text lists each command with the options that select
                // its lanes, such as the verify lane flags, beside the command name.
                foreach (Match line in CommandListLinePattern().Matches(text))
                {
                    var lineCommands = new HashSet<string>(StringComparer.Ordinal) { $"litespec {line.Groups[1].Value}" };
                    var lineOptions = OptionPattern().Matches(line.Value).Select(match => match.Value).ToHashSet(StringComparer.Ordinal);
                    perFile.Add((lineCommands, lineOptions));
                }
            }

            slots[index] = perFile;
        });

        var usages = new List<(HashSet<string> Commands, HashSet<string> Options)>();
        foreach (var slot in slots)
        {
            if (slot is not null)
            {
                usages.AddRange(slot);
            }
        }

        return usages;
    }

    /// <summary>The lines under the named H2 sections of a page, each with its 1-based number.</summary>
    /// <param name="reader">The page reader.</param>
    /// <param name="sections">The H2 section names to include.</param>
    /// <returns>Each included line's 1-based number and text.</returns>
    private static IEnumerable<(int Number, string Line)> ShownLines(PageReader reader, params string[] sections)
    {
        var inside = false;
        for (var index = 0; index < reader.Lines.Length; index++)
        {
            var line = reader.Lines[index];
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                inside = sections.Contains(line[3..].Trim(), StringComparer.Ordinal);
            }
            else if (inside)
            {
                yield return (index + 1, line);
            }
        }
    }

    /// <summary>Checks that the documentation index links every page under <c>docs/</c>, directly or through a section index.</summary>
    /// <param name="files">The standards files, as absolute paths.</param>
    internal void CheckIndexCoverage(List<string> files) => CheckIndexCoverage(files, null);

    /// <summary>Checks that the documentation index links every page under <c>docs/</c>, directly or through a section index, following links in pages a caller already read.</summary>
    /// <param name="files">The standards files, as absolute paths.</param>
    /// <param name="parsedPages">The read pages, or null to read a page here.</param>
    internal void CheckIndexCoverage(List<string> files, List<ParsedPage>? parsedPages)
    {
        var readers = parsedPages?.ToDictionary(page => page.Relative, page => page.Reader, StringComparer.Ordinal);
        var root = Context.Root;
        var add = Context.Add;
        if (!File.Exists(Path.Combine(root, "docs", "README.md")))
        {
            return;
        }

        // A reader starts at the index and follows links, so a page is indexed when some page
        // reached from the index links it. Three kinds are exempt: a generated page, which the
        // page that owns its generator reaches; a record's explanation file, which the record
        // reaches through its file name beside it; and the index itself.
        var reached = new HashSet<string>(StringComparer.Ordinal) { DocsIndex };
        var queue = new Queue<string>();
        queue.Enqueue(DocsIndex);
        while (queue.Count > 0)
        {
            foreach (var target in LinkedPages(root, queue.Dequeue(), readers).Where(target => target.StartsWith("docs/", StringComparison.Ordinal) && target.EndsWith(".md", StringComparison.Ordinal)))
            {
                if (reached.Add(target))
                {
                    queue.Enqueue(target);
                }
            }
        }

        var pages = files
            .Select(file => PathText.Relative(root, file))
            .Where(relative => relative.StartsWith("docs/", StringComparison.Ordinal) && relative.EndsWith(".md", StringComparison.Ordinal))
            .Where(relative => !IndexExempt.Contains(relative) && !File.Exists(Path.ChangeExtension(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)), ".yaml")))
            .OrderBy(relative => relative, StringComparer.Ordinal);
        foreach (var page in pages.Where(page => !reached.Contains(page)))
        {
            add(page, 1, MaintainerDiagnostics.Codes.IndexPageMissing, $"'{page}' is reached by no link from the documentation index");
        }
    }

    /// <summary>The prose lines of a page: each line with its number, skipping fenced code, generated regions and Fuse-generated regions.</summary>
    /// <param name="reader">The page reader.</param>
    /// <returns>Each prose line's 1-based number and text.</returns>
    private static IEnumerable<(int Number, string Line)> ProseLines(PageReader reader)
    {
        var fuseLines = ProseLints.FuseLines(reader);
        for (var index = 0; index < reader.Lines.Length; index++)
        {
            var number = index + 1;
            if (!reader.FencedLines.Contains(number) && !reader.GeneratedLines.Contains(number) && !fuseLines.Contains(number))
            {
                yield return (number, reader.Lines[index]);
            }
        }
    }

    /// <summary>The repository-relative paths of the local pages a page links to, anchors removed.</summary>
    /// <param name="root">The repository root.</param>
    /// <param name="relative">The repository-relative path of the linking page.</param>
    /// <param name="readers">The read pages by repository-relative path, or null to read the page here.</param>
    /// <returns>Each linked page's repository-relative path.</returns>
    private static HashSet<string> LinkedPages(string root, string relative, Dictionary<string, PageReader>? readers)
    {
        var linked = new HashSet<string>(StringComparer.Ordinal);
        var file = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(file))
        {
            return linked;
        }

        var reader = readers is not null && readers.TryGetValue(relative, out var shared) ? shared : PageReader.Parse(FileText.ReadText(file));
        foreach (var link in reader.Links)
        {
            var href = link.Target.Trim();
            var part = href.Split('#')[0];
            if (part.Length == 0 || LinkValidator.AbsoluteUriPattern().IsMatch(href) || !LinkValidator.TryDecodeURIComponent(part, out var decoded))
            {
                continue;
            }

            var target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, decoded));
            linked.Add(PathText.Relative(root, target));
        }

        return linked;
    }

    /// <summary>Gets the pattern that matches a template path a page cites.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"^templates/[A-Za-z0-9_./-]+$")]
    private static partial Regex TemplatePathPattern();

    /// <summary>Gets the pattern that matches the usage text of a command source file, which a raw string literal whose name ends in <c>Usage</c> holds, such as <c>Usage</c>, <c>CheckUsage</c>, and <c>RecordUsage</c>.</summary>
    /// <returns>The compiled pattern; its first group is the constant name and its second group is the text.</returns>
    [GeneratedRegex(@"const string (\w*Usage) = \x22\x22\x22\s*\r?\n(.*?)^\s*\x22\x22\x22", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex UsageConstantPattern();

    /// <summary>Gets the pattern that matches one command-list line of the top-level usage text, which names a command and the options that select its lanes.</summary>
    /// <returns>The compiled pattern; its first group is the command word.</returns>
    [GeneratedRegex(@"^\s+(init|record|sync|check|verify|ui|book|serve|hook)\s{2,}[^\n]*", RegexOptions.Multiline)]
    private static partial Regex CommandListLinePattern();

    /// <summary>Gets the pattern that matches the LiteSpec program and the command word a usage line or a synopsis starts with.</summary>
    /// <returns>The compiled pattern; its groups are the program and the command word.</returns>
    [GeneratedRegex(@"^\s*(?:Usage:\s*)?(litespec(?:-maintain)?)\s+([a-z][a-z-]*)", RegexOptions.Multiline)]
    private static partial Regex CommandHeadPattern();

    /// <summary>Gets the pattern that matches one long option token.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"(?<![A-Za-z0-9-])--[a-z][a-z0-9-]*")]
    private static partial Regex OptionPattern();

    /// <summary>The pattern that matches one checked-share table row and captures its page path in the first group.</summary>
    private static readonly Regex CheckedShareRowField = new(@"^\| \[[^\]]+\]\(\.\./([^)]+)\) \| \d+ \| \d+ \|", RegexOptions.Compiled);

    /// <summary>The pattern that matches a named product example a sentence opens with; its first group is the product name, one or more capitalized words.</summary>
    private static readonly Regex InTheNamedProductField = new(@"\bIn the ([A-Z][A-Za-z0-9]+(?: [A-Z][A-Za-z0-9]+)*) (?:product|console)(?![-\w])", RegexOptions.Compiled);

    /// <summary>The pattern that matches a named product example in running prose, including at a sentence start; its first group is the product name, one or more capitalized words.</summary>
    private static readonly Regex TheNamedProductField = new(@"\b[Tt]he ([A-Z][A-Za-z0-9]+(?: [A-Z][A-Za-z0-9]+)*) (?:product|console)(?![-\w])", RegexOptions.Compiled);
}
