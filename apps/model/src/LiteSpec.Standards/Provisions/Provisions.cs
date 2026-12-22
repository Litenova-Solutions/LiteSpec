using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LiteSpec.Standards;

/// <summary>
///     The shared builder for <c>docs/reference/provisions.md</c> and
///     <c>docs/reference/provisions.json</c>. The validator and the generator both call
///     <see cref="BuildIndex(string)"/> and <see cref="BuildJson(string)"/>, so the checked-in pages and their
///     freshness gate cannot disagree.
/// </summary>
/// <follows>litespec/core/authoring#regenerate-the-provision-index</follows>
public static class Provisions
{
    /// <summary>The generated provision index, relative to the repository root.</summary>
    public const string IndexPath = "docs/reference/provisions.md";

    /// <summary>The generated provision data, relative to the repository root.</summary>
    public const string JsonPath = "docs/reference/provisions.json";

    /// <summary>The generated page index the site reads, relative to the repository root.</summary>
    public const string PagesPath = "docs/reference/pages.json";

    /// <summary>Every provision kind (PROVISION_KINDS).</summary>
    public static readonly IReadOnlyList<string> Kinds = ["convention", "rule"];

    /// <summary>The provision identifier pattern as a .NET regex source (PROVISION_ID_SOURCE).</summary>
    public static readonly string IdSource = "litespec\\/[a-z0-9]+(?:-[a-z0-9]+)*(?:\\/[a-z0-9]+(?:-[a-z0-9]+)*)*#[a-z0-9]+(?:-[a-z0-9]+)*";

    // Every provision identifier is litespec/<page>#<heading-slug>. The page is the
    // owning page path relative to docs/ without its extension, and the slug is the
    // heading slug. The ID line right below the heading states it, so a reader
    // copies the identifier without composing it. No segment carries a sequence number.
    /// <summary>The pattern a whole provision identifier matches.</summary>
    static readonly Regex ProvisionIdPattern = new($"^{IdSource}$");
    /// <summary>The pattern that splits a provision identifier into its page and slug.</summary>
    static readonly Regex ParseIdPattern = new(@"^litespec\/([a-z0-9]+(?:-[a-z0-9]+)*(?:\/[a-z0-9]+(?:-[a-z0-9]+)*)*)#([a-z0-9]+(?:-[a-z0-9]+)*)$");
    /// <summary>The trailing explicit anchor suffix a heading carries.</summary>
    static readonly Regex AnchorSuffix = new(@"\s+\{#[^}]+\}\s*$");
    /// <summary>The characters a heading slug drops.</summary>
    static readonly Regex SlugStrip = new(@"[^a-z0-9\s-]");
    /// <summary>One run of whitespace in a heading.</summary>
    static readonly Regex WhitespaceRun = new(@"\s+");
    /// <summary>One run of dashes in a slug.</summary>
    static readonly Regex DashRun = new(@"-+");

    // The index groups the top-level docs folders into four without moving any folder, so a
    // physical move never renames the provision IDs derived from page paths. A folder the map
    // does not name joins Standard: a new area states new concerns beside the standard ones.
    /// <summary>The index group each top-level docs folder belongs to.</summary>
    static readonly Dictionary<string, string> DocGroups = new(StringComparer.Ordinal)
    {
        ["backend"] = "Standard",
        ["core"] = "Standard",
        ["ext"] = "Standard",
        ["frontend"] = "Standard",
        ["quality"] = "Standard",
        ["workspace"] = "Standard",
        ["analyzers"] = "Reference",
        ["assets"] = "Reference",
        ["maintain"] = "Reference",
        ["reference"] = "Reference",
        ["tools"] = "Reference",
        ["example"] = "Learn",
        ["guide"] = "Learn",
        ["learn"] = "Learn",
        ["tutorial"] = "Learn",
        ["implementation"] = "LiteSpec's Own Records",
        ["intent"] = "LiteSpec's Own Records",
    };

    /// <summary>The index groups in display order.</summary>
    static readonly IReadOnlyList<string> GroupOrder = ["Standard", "Reference", "Learn", "LiteSpec's Own Records"];

    /// <summary>Turns a heading into the anchor slug the index links to.</summary>
    /// <param name="value">The heading text.</param>
    /// <returns>The anchor slug.</returns>
    public static string HeadingSlug(string value)
    {
        var slug = AnchorSuffix.Replace(value, string.Empty).ToLowerInvariant().Replace("`", string.Empty, StringComparison.Ordinal);
        slug = SlugStrip.Replace(slug, string.Empty).Trim();
        slug = WhitespaceRun.Replace(slug, "-");
        return DashRun.Replace(slug, "-");
    }

    /// <summary>
    ///     Splits a provision identifier into its page and slug. The page is the owning
    ///     page path relative to <c>docs/</c> without its extension, so two pages named
    ///     <c>structure.md</c> in two folders stay distinct. Returns null when the
    ///     identifier is malformed.
    /// </summary>
    /// <param name="id">The provision identifier.</param>
    /// <returns>The parsed identifier, or null when the identifier is malformed.</returns>
    public static ProvisionId? Parse(string id)
    {
        var match = ParseIdPattern.Match(id);

        if (!match.Success)
        {
            return null;
        }

        return new ProvisionId(match.Groups[1].Value, match.Groups[2].Value);
    }

    /// <summary>Whether the identifier matches the provision identifier pattern.</summary>
    /// <param name="id">The provision identifier.</param>
    /// <returns>True when the identifier is a provision identifier.</returns>
    public static bool IsProvisionId(string id) => ProvisionIdPattern.IsMatch(id);

    // A provision is a ### heading inside a page's Standards or Conventions section,
    // on any page under docs/ except the lookup areas and the navigation pages, which
    // own no provisions.
    /// <summary>The repository-relative areas that own no provisions.</summary>
    static readonly string[] ExcludedAreas = ["docs/tools/", "docs/maintain/", "docs/reference/", "docs/tutorial/", "docs/guide/", "docs/learn/", "docs/analyzers/", "docs/example/"];

    /// <summary>Whether provisions are collected from this repository-relative path.</summary>
    /// <param name="relative">The repository-relative path, with forward slashes.</param>
    /// <returns>True when the path is a standards page that owns provisions.</returns>
    public static bool IsProvisionPage(string relative) =>
        relative.StartsWith("docs/", StringComparison.Ordinal)
        && relative.EndsWith(".md", StringComparison.Ordinal)
        && !relative.EndsWith("/README.md", StringComparison.Ordinal)
        && !ExcludedAreas.Any(area => relative.StartsWith(area, StringComparison.Ordinal));

    /// <summary>
    ///     The page path a provision identifier names: the repository-relative page path
    ///     without the <c>docs/</c> prefix and the <c>.md</c> extension.
    /// </summary>
    /// <param name="relative">The repository-relative page path, with forward slashes.</param>
    /// <returns>The page path the identifier names.</returns>
    public static string PagePath(string relative) => relative["docs/".Length..^".md".Length];

    // A page gives its provisions one record layer by default. The pages named here take
    // the layer their content governs. The other docs/core pages govern every layer, so
    // they take any. Every other standards page takes the layer its concern governs: tests
    // are Proof, and the rest are Implementation. A provision whose layer differs states it
    // on its Applies to line, and a provision whose trace is yes states it there too.
    // docs/core/scopes.md states this table.
    /// <summary>The record layer of each page the folder rule does not name.</summary>
    static readonly Dictionary<string, string> NamedPageLayers = new(StringComparer.Ordinal)
    {
        ["docs/core/intent.md"] = "intent",
        ["docs/core/behavior.md"] = "behavior",
        ["docs/core/use-cases.md"] = "behavior",
        ["docs/core/access.md"] = "behavior",
        ["docs/core/release.md"] = "implementation",
        ["docs/core/backend-api.md"] = "implementation",
        ["docs/core/backend-application.md"] = "implementation",
        ["docs/core/backend-architecture.md"] = "implementation",
        ["docs/core/backend-domain.md"] = "implementation",
        ["docs/core/backend-persistence.md"] = "implementation",
        ["docs/core/rulebooks.md"] = "implementation",
        ["docs/core/audit.md"] = "implementation",
        ["docs/core/concurrency.md"] = "implementation",
        ["docs/core/integrations.md"] = "implementation",
        ["docs/core/jobs.md"] = "implementation",
        ["docs/core/lifecycle.md"] = "implementation",
        ["docs/core/locale.md"] = "implementation",
        ["docs/core/outbox.md"] = "implementation",
        ["docs/core/tenancy.md"] = "implementation",
        ["docs/core/ui-ia.md"] = "implementation",
        ["docs/core/testing.md"] = "proof",
        ["docs/core/ui-verification.md"] = "proof",
    };

    /// <summary>The record layer a page gives its provisions by default.</summary>
    /// <param name="relative">The repository-relative page path, with forward slashes.</param>
    /// <param name="concerns">The concern values the page declares.</param>
    /// <returns>The page layer, or empty when the path sits outside <c>docs/</c>.</returns>
    public static string PageLayer(string relative, IReadOnlyList<string> concerns)
    {
        if (NamedPageLayers.TryGetValue(relative, out var named))
        {
            return named;
        }

        if (relative.StartsWith("docs/core/", StringComparison.Ordinal))
        {
            return "any";
        }

        if (relative.StartsWith("docs/", StringComparison.Ordinal))
        {
            return concerns.Contains("tests") ? "proof" : "implementation";
        }

        return "";
    }

    /// <summary>The collected rows per release root, with the stamp of the pages they were read from.</summary>
    static readonly ConcurrentDictionary<string, Lazy<(string Stamp, ProvisionRow[] Rows)>> Collected = new(StringComparer.Ordinal);

    /// <summary>
    ///     Collects every provision row from the standards pages, sorted by identifier. One
    ///     command asks several times (the record reader, the checker, the waiver check), so
    ///     the rows are read once per process and read again only when a page under
    ///     <c>docs/</c> is added, removed or written. Each caller gets its own list.
    /// </summary>
    /// <param name="root">The repository root.</param>
    /// <returns>Every provision row, sorted by identifier.</returns>
    public static List<ProvisionRow> Collect(string root)
    {
        var full = Path.GetFullPath(root);
        var stamp = PagesStamp(full);

        while (true)
        {
            var lazy = Collected.GetOrAdd(full, key => new Lazy<(string Stamp, ProvisionRow[] Rows)>(() => (stamp, [.. CollectPages(key)])));
            var entry = lazy.Value;

            if (entry.Stamp == stamp)
            {
                return [.. entry.Rows];
            }

            Collected.TryRemove(new KeyValuePair<string, Lazy<(string Stamp, ProvisionRow[] Rows)>>(full, lazy));
        }
    }

    /// <summary>A stamp of the pages under <c>docs/</c>: each file's path, size and write time.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>The stamp, which changes when any page is added, removed or written.</returns>
    static string PagesStamp(string root)
    {
        var docs = Path.Combine(root, "docs");

        if (!Directory.Exists(docs))
        {
            return "";
        }

        var hash = default(HashCode);
        var count = 0;

        foreach (var file in Walk(docs))
        {
            var info = new FileInfo(file);
            hash.Add(file, StringComparer.Ordinal);
            hash.Add(info.Length);
            hash.Add(info.LastWriteTimeUtc.Ticks);
            count++;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{count}:{hash.ToHashCode()}");
    }

    /// <summary>Reads every provision row from the standards pages, sorted by identifier.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>Every provision row, sorted by identifier.</returns>
    static List<ProvisionRow> CollectPages(string root)
    {
        var rows = new List<ProvisionRow>();

        foreach (var file in Walk(Path.Combine(root, "docs")))
        {
            var relative = PathText.Relative(root, file);

            if (!IsProvisionPage(relative))
            {
                continue;
            }

            CollectPageRows(relative, PageReader.Parse(File.ReadAllText(file)), rows);
        }

        rows.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
        return rows;
    }

    /// <summary>
    ///     Collects every provision row from pages a caller already read, sorted by identifier.
    ///     The pages are keyed by repository-relative path with forward slashes; a page the
    ///     standards do not collect from contributes no rows.
    /// </summary>
    /// <param name="pagesByRelative">The read pages, by repository-relative path.</param>
    /// <returns>Every provision row, sorted by identifier.</returns>
    public static List<ProvisionRow> CollectFromPages(IReadOnlyDictionary<string, PageReader> pagesByRelative)
    {
        var keys = pagesByRelative.Keys
            .Where(IsProvisionPage)
            .OrderBy(key => key, Comparer<string>.Create(ComparePagePaths))
            .ToList();

        // Each page's rows stay in its own slot and merge in page order afterward,
        // so the parallel collection sorts exactly as the sequential one does.
        var slots = new List<ProvisionRow>?[keys.Count];
        Parallel.ForEach(Enumerable.Range(0, keys.Count), index =>
        {
            var rows = new List<ProvisionRow>();
            CollectPageRows(keys[index], pagesByRelative[keys[index]], rows);
            slots[index] = rows;
        });

        var merged = new List<ProvisionRow>();
        foreach (var slot in slots)
        {
            if (slot is not null)
            {
                merged.AddRange(slot);
            }
        }

        merged.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
        return merged;
    }

    /// <summary>Compares two page paths segment by segment, in the order a folder walk visits them.</summary>
    /// <param name="left">The first path.</param>
    /// <param name="right">The second path.</param>
    /// <returns>A negative value when the first path sorts first, a positive value when it sorts last, or zero when they match.</returns>
    static int ComparePagePaths(string left, string right)
    {
        var leftParts = left.Split('/');
        var rightParts = right.Split('/');
        for (var index = 0; index < Math.Min(leftParts.Length, rightParts.Length); index++)
        {
            var comparison = string.CompareOrdinal(leftParts[index], rightParts[index]);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return leftParts.Length.CompareTo(rightParts.Length);
    }

    /// <summary>Reads every provision row one page states.</summary>
    /// <param name="relative">The repository-relative page path, with forward slashes.</param>
    /// <param name="reader">The page read.</param>
    /// <param name="rows">The rows collected so far.</param>
    static void CollectPageRows(string relative, PageReader reader, List<ProvisionRow> rows)
    {
        var page = PagePath(relative);
        var marks = CollectInlineMarks(reader, page, relative);
        var scope = Scopes.ReadPageScope(reader);
        var pageStacks = JoinScope(scope, "stack");
        var pageConcerns = ScopeValues(scope, "concern");
        var section = "";
        var headings = reader.Headings;

        for (var index = 0; index < headings.Count; index++)
        {
            var heading = headings[index];
            if (heading.Level == 2)
            {
                section = PageReader.StripAnchorSuffix(heading.Text).Trim();
            }

            if (heading.Level != 3)
            {
                continue;
            }

            if (section != "Standards" && section != "Conventions")
            {
                continue;
            }

            var title = heading.Text.Trim();
            var slug = HeadingSlug(title);
            var id = IdOf(reader, page, heading);
            var end = headings
                .Skip(index + 1)
                .Where(next => next.Level == 2 || next.Level == 3)
                .Select(next => next.Line)
                .Append(reader.Lines.Length + 1)
                .First();
            var body = ReadBody(reader, heading.Line, end, section == "Standards");
            var verification = marks.TryGetValue(id, out var found) ? found : (Mark: "", Evidence: "");
            rows.Add(new ProvisionRow(
                id,
                title,
                relative,
                slug,
                section == "Standards" ? "rule" : "convention",
                verification.Mark,
                verification.Evidence,
                body.Stacks.Length > 0 ? body.Stacks : pageStacks,
                string.Join(", ", pageConcerns),
                body.Artifact,
                body.Layer.Length > 0 ? body.Layer : PageLayer(relative, pageConcerns),
                body.Trace == "yes",
                body.When,
                body.Strength,
                body.Statement,
                body.Rationale,
                body.Example));
        }
    }

    /// <summary>Builds the provision index text with <c>\n</c> line ends, without a trailing newline.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>The provision index text.</returns>
    public static string BuildIndex(string root) => BuildIndex(Collect(root), DeclaringPages(root));

    /// <summary>Builds the provision index text from collected rows, with <c>\n</c> line ends and no trailing newline.</summary>
    /// <param name="rows">The provision rows, sorted by identifier.</param>
    /// <returns>The provision index text.</returns>
    public static string BuildIndex(IReadOnlyList<ProvisionRow> rows) => BuildIndex(rows, []);

    /// <summary>Builds the provision index text from collected rows and the pages that declare Standards or Conventions sections, with <c>\n</c> line ends and no trailing newline. A declaring page with no provision still holds a checked-share row.</summary>
    /// <param name="rows">The provision rows, sorted by identifier.</param>
    /// <param name="declaringPages">The repository-relative pages that declare Standards or Conventions sections.</param>
    /// <returns>The provision index text.</returns>
    public static string BuildIndex(IReadOnlyList<ProvisionRow> rows, IReadOnlyList<string> declaringPages)
    {
        var areas = new Dictionary<string, List<ProvisionRow>>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            var area = row.Page.Split('/').Length > 1 ? row.Page.Split('/')[1] : "";
            if (!areas.TryGetValue(area, out var group))
            {
                areas[area] = group = [];
            }

            group.Add(row);
        }

        var lines = new List<string>
        {
            "# Provisions",
            "",
            "Each provision ID resolves here to its heading, owning page, scope, record layer, trace, strength, and verification mark, with the share of each page's rules a tool checks.",
            "",
            "Run `litespec-maintain provisions` after any provision change. The repository validator fails when this page and the active standards disagree.",
            "",
            $"The active release states {rows.Count} {(rows.Count == 1 ? "provision" : "provisions")} in {GroupOrder.Count} groups across {areas.Count} {(areas.Count == 1 ? "area" : "areas")}.",
            "",
            "## Checked Share by Page",
            "",
            "| Page | Rules | Checked | Checked Share |",
            "|:---|:---|:---|:---|",
        };

        // Every declaring page holds a checked-share row, so a page that declares
        // Standards or Conventions sections and holds no provision still appears
        // with zero rules, zero checked, and no share.
        var rowsByPage = rows
            .GroupBy(row => row.Page, StringComparer.Ordinal)
            .ToDictionary(pageGroup => pageGroup.Key, pageGroup => pageGroup.ToList(), StringComparer.Ordinal);
        var sharePages = new SortedSet<string>(rowsByPage.Keys, StringComparer.Ordinal);
        sharePages.UnionWith(declaringPages);
        foreach (var relative in sharePages)
        {
            var pageRows = rowsByPage.TryGetValue(relative, out var found) ? found : [];
            var rules = pageRows.Where(row => row.Strength == "required").ToList();
            var checkedCount = rules.Count(row => row.Mark == "checkable");
            var share = rules.Count == 0
                ? "-"
                : ((int)Math.Round(100.0 * checkedCount / rules.Count)).ToString(CultureInfo.InvariantCulture) + "%";
            var page = PagePath(relative);
            lines.Add($"| [{page}](../{page}.md) | {rules.Count} | {checkedCount} | {share} |");
        }

        lines.Add("");

        foreach (var group in GroupOrder)
        {
            lines.Add($"## {group}");
            lines.Add("");
            var grouped = areas.Keys
                .Where(area => GroupOf(area) == group)
                .OrderBy(area => area, StringComparer.Ordinal)
                .ToList();
            if (grouped.Count == 0)
            {
                lines.Add("None.");
                lines.Add("");
                continue;
            }

            foreach (var area in grouped)
            {
                lines.Add($"### {area}");
                lines.Add("");
                lines.Add("| ID | Provision | Kind | Stack | Concern | Artifact | Layer | Trace | Strength | Mark | Evidence |");
                lines.Add("|:---|:---|:---|:---|:---|:---|:---|:---|:---|:---|:---|");

                foreach (var row in areas[area])
                {
                    var page = PagePath(row.Page);
                    lines.Add($"| {row.Id} | [{EscapeCell(row.Heading)}](../{page}.md#{row.Anchor}) | {row.Kind} | {Cell(row.Stack)} | {Cell(row.Concern)} | {Cell(row.Artifact)} | {Cell(row.Layer)} | {(row.Trace ? "yes" : "no")} | {Cell(row.Strength)} | {Cell(row.Mark)} | {Cell(row.Evidence)} |");
                }

                lines.Add("");
            }
        }

        return string.Join("\n", lines);
    }

    /// <summary>Lists the provision pages under the repository root that declare Standards or Conventions sections, including pages that hold no provision.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>The repository-relative declaring pages, in walk order.</returns>
    public static List<string> DeclaringPages(string root)
    {
        var pages = new List<string>();
        foreach (var file in Walk(Path.Combine(root, "docs")))
        {
            var relative = PathText.Relative(root, file);
            if (IsProvisionPage(relative) && DeclaresProvisions(PageReader.Parse(File.ReadAllText(file))))
            {
                pages.Add(relative);
            }
        }

        return pages;
    }

    /// <summary>Lists the given pages that are provision pages declaring Standards or Conventions sections, including pages that hold no provision.</summary>
    /// <param name="pagesByRelative">The read pages, by repository-relative path.</param>
    /// <returns>The repository-relative declaring pages.</returns>
    public static List<string> DeclaringPages(IReadOnlyDictionary<string, PageReader> pagesByRelative) =>
        pagesByRelative.Keys
            .Where(relative => IsProvisionPage(relative) && DeclaresProvisions(pagesByRelative[relative]))
            .ToList();

    /// <summary>Reports whether a page declares a Standards or Conventions section.</summary>
    /// <param name="reader">The page read.</param>
    /// <returns>True when the page holds a second-level Standards or Conventions heading.</returns>
    static bool DeclaresProvisions(PageReader reader) =>
        reader.Headings.Any(heading =>
            heading.Level == 2
            && (PageReader.StripAnchorSuffix(heading.Text).Trim() == "Standards"
                || PageReader.StripAnchorSuffix(heading.Text).Trim() == "Conventions"));

    /// <summary>Builds the provision data text with <c>\n</c> line ends, without a trailing newline.</summary>
    /// <param name="root">The repository root.</param>
    /// <returns>The provision data text.</returns>
    public static string BuildJson(string root) => BuildJson(Collect(root));

    /// <summary>Builds the provision data text from collected rows, with <c>\n</c> line ends and no trailing newline.</summary>
    /// <param name="rows">The provision rows, sorted by identifier.</param>
    /// <returns>The provision data text.</returns>
    public static string BuildJson(IReadOnlyList<ProvisionRow> rows)
    {
        var provisions = new JsonArray();

        foreach (var row in rows)
        {
            var entry = new JsonObject
            {
                ["id"] = row.Id,
                ["heading"] = row.Heading,
                ["page"] = row.Page,
                ["anchor"] = row.Anchor,
                ["kind"] = row.Kind,
                ["mark"] = row.Mark,
                ["evidence"] = row.Evidence,
                ["stack"] = row.Stack,
                ["concern"] = row.Concern,
                ["artifact"] = row.Artifact,
                ["layer"] = row.Layer,
                ["trace"] = row.Trace,
            };
            if (row.When.Length > 0)
            {
                entry["when"] = row.When;
            }

            entry["strength"] = row.Strength;
            entry["statement"] = row.Statement;
            entry["rationale"] = row.Rationale;
            entry["example"] = row.Example;
            provisions.Add((JsonNode)entry);
        }

        return new JsonObject { ["provisions"] = provisions }.ToJsonString(JsonOptions);
    }

    /// <summary>
    ///     Builds the page index text from <see cref="StackSelection.PageIndex"/>, without a trailing newline.
    ///     A root without a manifest ships no stacks, so its index lists pages and no selections.
    /// </summary>
    /// <param name="root">The repository root.</param>
    /// <returns>The page index text.</returns>
    public static string BuildPages(string root)
    {
        var file = Path.Combine(root, LiteSpecHome.ManifestFile);
        var manifest = File.Exists(file) ? LiteSpecHome.ReadManifest(root) : [];
        return StackSelection.PageIndex(root, manifest).ToJsonString(JsonOptions);
    }

    /// <summary>The provision data layout: indented with <c>\n</c> line ends, and the default escaping.</summary>
    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, NewLine = "\n" };

    /// <summary>Names the index group a top-level docs folder belongs to.</summary>
    /// <param name="area">The top-level docs folder.</param>
    /// <returns>The index group.</returns>
    static string GroupOf(string area) => DocGroups.TryGetValue(area, out var group) ? group : "Standard";

    /// <summary>Writes one index cell, or a dash when the row carries no value.</summary>
    /// <param name="value">The cell text.</param>
    /// <returns>The cell text, or a dash.</returns>
    static string Cell(string value) => value.Length > 0 ? EscapeCell(value) : "-";

    /// <summary>Joins the values of one scope field from a page scope.</summary>
    /// <param name="scope">The page scope fields.</param>
    /// <param name="field">The field name.</param>
    /// <returns>The values joined with a comma and a space.</returns>
    static string JoinScope(IReadOnlyList<Scopes.ScopeField> scope, string field) =>
        string.Join(", ", ScopeValues(scope, field));

    /// <summary>Lists the values of one scope field from a page scope or a provision's Applies to line.</summary>
    /// <param name="scope">The scope fields.</param>
    /// <param name="field">The field name.</param>
    /// <returns>The values in written order.</returns>
    static List<string> ScopeValues(IReadOnlyList<Scopes.ScopeField> scope, string field) =>
        scope.Where(entry => entry.Name == field).SelectMany(entry => entry.Values).ToList();

    /// <summary>One provision body: its scope, strength, and labeled text.</summary>
    /// <param name="Strength">The named strength, or empty.</param>
    /// <param name="Stacks">The narrowed stack values, or empty.</param>
    /// <param name="Artifact">The narrowed artifact values, or empty.</param>
    /// <param name="Layer">The record layer the provision states, or empty when it takes its page layer.</param>
    /// <param name="Trace">The trace the provision states, <c>yes</c> or <c>no</c>, or empty when it takes its page trace.</param>
    /// <param name="When">The applicability condition the provision states, or empty when it states none.</param>
    /// <param name="Statement">The assertive line, or empty.</param>
    /// <param name="Rationale">The Rationale paragraph, or empty.</param>
    /// <param name="Example">The Example block, or empty.</param>
    sealed record ProvisionBody(string Strength, string Stacks, string Artifact, string Layer, string Trace, string When, string Statement, string Rationale, string Example);

    // One provision body: the lines between its heading and the next heading. The Strength and
    // Applies to lines read as frame; the Statement, or the Default of a convention,
    // reads as the assertive line; the Rationale paragraph joins with spaces and the Example
    // block keeps its lines, fences included, so generated clients render code as written.
    /// <summary>Reads one provision body between its heading line and its end line.</summary>
    /// <param name="reader">The page read.</param>
    /// <param name="start">The 1-based provision heading line.</param>
    /// <param name="end">The 1-based first line after the body.</param>
    /// <param name="standard">Whether the provision sits in a Standards section.</param>
    /// <returns>The provision body.</returns>
    static ProvisionBody ReadBody(PageReader reader, int start, int end, bool standard)
    {
        var strength = "";
        var stacks = "";
        var artifact = "";
        var layer = "";
        var trace = "";
        var when = "";
        var statement = "";
        var rationale = "";
        var example = "";
        var assertion = standard ? "**Statement:**" : "**Default:**";
        var appliesRead = false;
        for (var number = start + 1; number < end; number++)
        {
            var line = reader.Lines[number - 1];
            if (strength.Length == 0 && PageReader.TryParseStrengthLine(line, out var named))
            {
                strength = Scopes.Unquote(named);
            }

            if (!appliesRead && PageReader.TryParseAppliesToLine(line, out var narrowed))
            {
                appliesRead = true;
                var fields = Scopes.ParseScopeFields(narrowed);
                stacks = JoinScope(fields, "stack");
                artifact = JoinScope(fields, "artifact");
                layer = JoinScope(fields, "layer");
                trace = JoinScope(fields, "trace");
                when = JoinScope(fields, "when");
            }

            if (statement.Length == 0 && line.StartsWith(assertion, StringComparison.Ordinal))
            {
                statement = line[assertion.Length..].Trim();
            }

            if (rationale.Length == 0 && reader.LabelAtLine.TryGetValue(number, out var rationaleLabel) && rationaleLabel == "Rationale")
            {
                rationale = ReadField(reader, number, end, "**Rationale:**", false);
            }

            if (example.Length == 0 && reader.LabelAtLine.TryGetValue(number, out var exampleLabel) && exampleLabel == "Example")
            {
                example = ReadField(reader, number, end, "**Example:**", true);
            }
        }

        return new ProvisionBody(strength, stacks, artifact, layer, trace, when, statement, rationale, example);
    }

    // One labeled field: its label line rest with the lines below it, until the next label, frame
    // line, or verification line. The Rationale paragraph joins with spaces; the Example block
    // keeps its lines so fences survive, and drops fenced lines nowhere.
    /// <summary>Reads one labeled field of a provision body.</summary>
    /// <param name="reader">The page read.</param>
    /// <param name="start">The 1-based label line.</param>
    /// <param name="end">The 1-based first line after the body.</param>
    /// <param name="label">The label prefix.</param>
    /// <param name="keepLines">Whether the field keeps its line breaks.</param>
    /// <returns>The field text.</returns>
    static string ReadField(PageReader reader, int start, int end, string label, bool keepLines)
    {
        var parts = new List<string>();
        for (var number = start; number < end; number++)
        {
            var line = reader.Lines[number - 1];
            if (number > start
                && (reader.LabelAtLine.ContainsKey(number)
                    || PageReader.TryParseIdLine(line, out _)
                    || PageReader.TryParseVerificationLine(line, out _, out _)
                    || PageReader.TryParseStrengthLine(line, out _)
                    || PageReader.TryParseAppliesToLine(line, out _)))
            {
                break;
            }

            if (reader.FencedLines.Contains(number))
            {
                if (keepLines)
                {
                    parts.Add(line);
                }

                continue;
            }

            var text = number == start && line.StartsWith(label, StringComparison.Ordinal) ? line[label.Length..].Trim() : line.Trim();
            if (text.Length > 0 || keepLines)
            {
                parts.Add(text);
            }
        }

        while (parts.Count > 0 && parts[^1].Length == 0)
        {
            parts.RemoveAt(parts.Count - 1);
        }

        return keepLines ? string.Join("\n", parts).Trim() : string.Join(" ", parts).Trim();
    }

    /// <summary>Lists every Markdown file under the folder, in ordinal order.</summary>
    /// <param name="directory">The folder to walk.</param>
    /// <returns>Every Markdown file under the folder.</returns>
    static List<string> Walk(string directory)
    {
        var result = new List<string>();

        if (!Directory.Exists(directory))
        {
            return result;
        }

        foreach (var entry in Directory.GetFileSystemEntries(directory).OrderBy(name => name, StringComparer.Ordinal))
        {
            if (Directory.Exists(entry))
            {
                result.AddRange(Walk(entry));
            }
            else if (entry.EndsWith(".md", StringComparison.Ordinal))
            {
                result.Add(entry);
            }
        }

        return result;
    }

    // A provision carries its verification beside its heading: an ID line first,
    // then its fields, then exactly one verification line, last. The label names
    // the mark: "Checked by" is checkable with the command that checks it, and
    // "Reviewed for" is guidance with the question a reviewer answers. The index
    // keeps its Mark column, derived from the label.
    /// <summary>Reads each provision's inline verification mark from its page.</summary>
    /// <param name="reader">The page read.</param>
    /// <param name="page">The page path the identifiers name.</param>
    /// <param name="relative">The repository-relative page path, with forward slashes.</param>
    /// <returns>The verification mark and evidence by provision identifier.</returns>
    static Dictionary<string, (string Mark, string Evidence)> CollectInlineMarks(PageReader reader, string page, string relative)
    {
        var marks = new Dictionary<string, (string Mark, string Evidence)>(StringComparer.Ordinal);
        var verifications = new Dictionary<int, (string Mark, string Evidence)>();
        foreach (var entry in reader.LabelAtLine)
        {
            if (entry.Value is "Checked by" or "Reviewed for"
                && PageReader.TryParseVerificationLine(reader.Lines[entry.Key - 1], out var label, out var evidence))
            {
                verifications[entry.Key] = (label == "Checked by" ? "checkable" : "guidance", evidence);
            }
        }

        var section = "";
        string? current = null;
        var headings = reader.Headings.Where(heading => heading.Level == 2 || heading.Level == 3).ToList();
        var lines = headings.Select(heading => heading.Line).Concat(verifications.Keys).OrderBy(line => line).ToList();
        var byLine = headings.ToDictionary(heading => heading.Line);

        foreach (var line in lines)
        {
            if (verifications.TryGetValue(line, out var verification))
            {
                if (current is not null && !marks.ContainsKey(current))
                {
                    marks[current] = verification;
                }

                continue;
            }

            var heading = byLine[line];
            if (heading.Level == 2)
            {
                section = PageReader.StripAnchorSuffix(heading.Text).Trim();
                current = null;
                continue;
            }

            if (section == "Standards" || section == "Conventions")
            {
                current = IdOf(reader, page, heading);
            }
        }

        return marks;
    }

    /// <summary>
    ///     The identifier a provision states on the ID line under its heading, which is its
    ///     identity; the heading slug stands in only where no ID line names this page.
    /// </summary>
    /// <param name="reader">The page read.</param>
    /// <param name="page">The page path the identifiers name.</param>
    /// <param name="heading">The provision heading.</param>
    /// <returns>The provision identifier.</returns>
    static string IdOf(PageReader reader, string page, PageReader.ReaderHeading heading)
    {
        for (var index = heading.Line; index < reader.Lines.Length; index++)
        {
            var line = reader.Lines[index];

            if (line.Trim().Length == 0)
            {
                continue;
            }

            if (PageReader.TryParseIdLine(line, out var stated) && Parse(stated)?.Page == page)
            {
                return stated;
            }

            break;
        }

        return $"litespec/{page}#{HeadingSlug(heading.Text.Trim())}";
    }

    /// <summary>Escapes a table cell value.</summary>
    /// <param name="value">The cell text.</param>
    /// <returns>The cell text with each bar escaped.</returns>
    static string EscapeCell(string value) => value.Replace("|", "\\|", StringComparison.Ordinal);
}
