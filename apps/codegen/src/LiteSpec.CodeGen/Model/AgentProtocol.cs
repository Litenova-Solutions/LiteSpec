using System.Text.RegularExpressions;
using LiteSpec.Cli.Agent;
using LiteSpec.Cli.Skill;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model;

/// <summary>
///     The generated region in a consumer's AGENTS.md, owned by <c>litespec sync</c>: the region the sync writes, the
///     template fill <c>litespec init</c> starts from, and the expected skill copy the checks compare against.
/// </summary>
/// <follows>litespec/core/agent#keep-the-agent-protocol-current</follows>
static partial class AgentProtocol
{
    /// <summary>The region name inside its fences: the single generated region <c>litespec sync</c> owns.</summary>
    internal const string RegionName = "litespec";

    /// <summary>The agent context file name at the consumer root.</summary>
    internal const string FileName = "AGENTS.md";

    /// <summary>
    ///     The handover-ready generated source code line of the generated region: Factory Law item 6, carried in the
    ///     consumer agent context under <c>litespec/core/principles#generate-handover-ready-enterprise-source-code</c>.
    /// </summary>
    internal const string HandoverReadyGeneratedCode =
        "Generated source code is handover-ready enterprise source code (`litespec/core/principles#generate-handover-ready-enterprise-source-code`): manufacture idiomatic, high-cohesion DDD, CQRS, and LiteBus files that a human team can own offline without LiteSpec or AI. Keep one architectural concern per file (`Inputs/`, `Outputs/`, `Definitions/*`, `*Validator`, `*Parser`/`*Parsed`, separated wiring); fix YAML explicitness and renderer precision rather than collapsing or deleting generated boundaries to reduce file count.";

    /// <summary>The expected project-scope skill files from the carried release, or null when the release carries none.</summary>
    /// <returns>Every file of the copy with its forward-slash path and text, or null.</returns>
    internal static IReadOnlyList<(string RelativePath, string Text)>? ExpectedSkills()
    {
        var home = LiteSpecHome.Root;
        var version = LiteSpecHome.Version;

        if (home is null || version is null)
        {
            return null;
        }

        try
        {
            return SkillFiles.Render(Path.Combine(home, "templates"), ReleaseVersion.PackageOf(version));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether a marked project-scope skill copy differs from the generated files.</summary>
    /// <param name="folder">The skill folder.</param>
    /// <param name="expected">Every generated file with its forward-slash path and text.</param>
    /// <returns>True when a file is missing, differs, or an extra file stands.</returns>
    internal static bool SkillDrifted(string folder, IReadOnlyList<(string RelativePath, string Text)> expected)
    {
        var wanted = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (relative, text) in expected)
        {
            wanted[relative] = text;
        }

        string[] actual;

        try
        {
            actual = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }

        if (actual.Length != wanted.Count)
        {
            return true;
        }

        foreach (var file in actual)
        {
            var relative = Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/');

            if (!wanted.TryGetValue(relative, out var want))
            {
                return true;
            }

            string have;

            try
            {
                have = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return true;
            }

            var release = LiteSpecHome.Version ?? string.Empty;

            // A candidate and its final release write the same copy apart from the version suffix.
            if (!string.Equals(ReleaseVersion.WithoutCandidateSuffix(have, release), ReleaseVersion.WithoutCandidateSuffix(want, release), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The region text the check compares against: the region <c>litespec sync</c> writes for the project, with LF line endings.</summary>
    /// <param name="model">The built project model the region renders from.</param>
    /// <returns>The expected region including its fences, or null when the carried release names no version.</returns>
    internal static string? ExpectedRegion(ProjectModel model) =>
        LiteSpecHome.Version is { } version
            ? BuildRegion(AgentSyncCommand.RegionBody(model.Config, version), "\n")
            : null;

    /// <summary>The marker that stands for the package version in <see cref="ExpectedRegionPattern" />.</summary>
    internal const string PackageMarker = "{{litespec-package-version}}";

    /// <summary>The marker that stands for the docs folder in <see cref="ExpectedRegionPattern" />.</summary>
    internal const string DocsMarker = "{{litespec-docs}}";

    /// <summary>
    ///     The region the check compares against, with the release version left as a marker: the version a region names
    ///     depends on where the CLI runs (a repository build, a packed tool, a NuGet cache path), so a region rendered by
    ///     one install never drifts from another install of the same release. The body is the one <c>litespec sync</c>
    ///     writes, so the check and the sync can never disagree about the region text.
    /// </summary>
    /// <param name="model">The built project model the region renders from.</param>
    /// <returns>The expected region with the version marker, or null when the carried release names no version.</returns>
    internal static string? ExpectedRegionPattern(ProjectModel model)
    {
        if (LiteSpecHome.Version is not { } version)
        {
            return null;
        }

        var body = AgentSyncCommand.RegionBody(model.Config, version)
            .Replace(version, PackageMarker, StringComparison.Ordinal);

        return BuildRegion(body, "\n");
    }

    /// <summary>The template's region body without its fences and surrounding newlines, or null when the template holds no region.</summary>
    /// <param name="template">The agent context template text.</param>
    /// <returns>The region body, or null.</returns>
    internal static string? TemplateBody(string template) =>
        FindRegion(template) is { } match ? match.Groups["body"].Value.Trim('\r', '\n') : null;

    /// <summary>Builds the full region text from a filled body: the fences with the body between them.</summary>
    /// <param name="body">The filled region body without fences.</param>
    /// <param name="newline">The line ending the region uses.</param>
    /// <returns>The region including its fences.</returns>
    internal static string BuildRegion(string body, string newline) =>
        $"<!-- generated:{RegionName} -->{newline}{body.ReplaceLineEndings(newline)}{newline}<!-- /generated:{RegionName} -->";

    /// <summary>The region match in a text, or null when the text holds no generated region. The retired agent-sync and agent-protocol regions match too, so a legacy region is replaced or reported instead of duplicated.</summary>
    /// <param name="text">The text to search.</param>
    /// <returns>The region match, or null.</returns>
    internal static Match? FindRegion(string text)
    {
        var match = Region().Match(text);

        return match.Success ? match : null;
    }

    /// <summary>Whether a text holds a generated region, current or retired.</summary>
    /// <param name="text">The text to search.</param>
    /// <returns>True when the text holds the region.</returns>
    internal static bool ContainsRegion(string text) => FindRegion(text) is not null;

    /// <summary>Inserts a region into a text that holds none: after the first heading, or at the end when no heading exists.</summary>
    /// <param name="text">The text without a region.</param>
    /// <param name="region">The region including its fences.</param>
    /// <param name="newline">The line ending the inserted blank lines use.</param>
    /// <returns>The text with the region inserted, leaving every other byte untouched.</returns>
    internal static string Insert(string text, string region, string newline)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return region + newline;
        }

        if (HeadingEnd(text) is { } headingEnd)
        {
            var insertion = headingEnd;
            var prefix = newline;

            if (insertion == text.Length && !text.EndsWith('\n'))
            {
                // The heading is the last line with no trailing newline; end it and leave a blank line.
                prefix = newline + newline;
            }
            else if (insertion < text.Length && text.AsSpan(insertion).StartsWith(newline.AsSpan()))
            {
                // A blank line after the heading already separates it from what follows, so the region starts after it.
                insertion += newline.Length;
                prefix = "";
            }

            // At the end the region closes the file; before content a blank line separates it from what follows.
            var suffix = insertion >= text.Length ? newline : newline + newline;

            return text[..insertion] + prefix + region + suffix + text[insertion..];
        }

        var end = text;

        if (!end.EndsWith('\n'))
        {
            end += newline;
        }

        // A blank line separates the region from the text above it.
        var separator = end.EndsWith(newline + newline, StringComparison.Ordinal) ? "" : newline;

        return end + separator + region + newline;
    }

    /// <summary>The offset after the first heading line's newline, or null when no line starts with a hash.</summary>
    /// <param name="text">The text to search.</param>
    /// <returns>The insertion offset after the first heading, or null.</returns>
    private static int? HeadingEnd(string text)
    {
        var offset = 0;

        foreach (var line in text.Split('\n'))
        {
            var stripped = line.EndsWith('\r') ? line[..^1] : line;
            var lineEnd = offset + line.Length;

            if (stripped.StartsWith('#'))
            {
                return lineEnd < text.Length && text[lineEnd] == '\n' ? lineEnd + 1 : lineEnd;
            }

            if (lineEnd >= text.Length)
            {
                break;
            }

            offset = lineEnd + 1;
        }

        return null;
    }

    /// <summary>Replaces every region placeholder in a text with its value.</summary>
    /// <param name="text">The template text with placeholders.</param>
    /// <param name="version">The LiteSpec release version, which names the schemas, selection indexes and links.</param>
    /// <param name="packageVersion">The LiteSpec package version the project follows, with a release candidate's suffix.</param>
    /// <param name="size">The project size, small or large.</param>
    /// <param name="shape">The project shape, server or client-only.</param>
    /// <param name="stacks">The selected stack keys, comma and space separated, or none.</param>
    /// <param name="extensions">The selected extension keys, comma and space separated, or none.</param>
    /// <param name="layers">The claimed layers with their practices.</param>
    /// <param name="docs">The docs of the carried release the protocol points at.</param>
    /// <param name="command">The command that runs the CLI in the project: dotnet litespec or litespec.</param>
    /// <param name="persistenceProvider">Optional .NET persistence provider (<c>postgresql</c> or <c>sqlite</c>).</param>
    /// <param name="persistenceOrm">Optional .NET persistence ORM (<c>marten</c> or <c>efcore</c>).</param>
    /// <returns>The text with each placeholder replaced by its value.</returns>
    internal static string Fill(string text, string version, string packageVersion, string size, string shape, string stacks, string extensions, string layers, string docs, string command, string? persistenceProvider = null, string? persistenceOrm = null) =>
        text.Replace("__LITESPEC_PACKAGE_VERSION__", packageVersion, StringComparison.Ordinal)
            .Replace("__LITESPEC_VERSION__", version, StringComparison.Ordinal)
            .Replace("__SIZE__", size, StringComparison.Ordinal)
            .Replace("__SHAPE__", shape, StringComparison.Ordinal)
            .Replace("__STACKS__", stacks, StringComparison.Ordinal)
            .Replace("__PERSISTENCE_EXTENSIONS__", PersistenceExtensions(stacks, extensions, persistenceProvider, persistenceOrm), StringComparison.Ordinal)
            .Replace("__EXTENSIONS__", extensions, StringComparison.Ordinal)
            .Replace("__LAYERS__", layers, StringComparison.Ordinal)
            .Replace("__LITESPEC_DOCS__", docs, StringComparison.Ordinal)
            .Replace("__LITESPEC_COMMAND__", command, StringComparison.Ordinal)
            .Replace("__HANDOVER_READY_GENERATED_CODE__", HandoverReadyGeneratedCode, StringComparison.Ordinal);

    /// <summary>The persistence and extensions segment as the region names it at template fill time.</summary>
    /// <param name="stacks">The selected stack keys, comma and space separated, or none.</param>
    /// <param name="extensions">The selected extension keys, comma and space separated, or none.</param>
    /// <param name="persistenceProvider">Optional .NET persistence provider.</param>
    /// <param name="persistenceOrm">Optional .NET persistence ORM.</param>
    /// <returns>The segment without the line prefix.</returns>
    static string PersistenceExtensions(string stacks, string extensions, string? persistenceProvider = null, string? persistenceOrm = null)
    {
        if (!stacks.Split(',').Any(stack => string.Equals(stack.Trim(), "dotnet", StringComparison.OrdinalIgnoreCase)))
        {
            return $"extensions {extensions}";
        }

        var provider = string.IsNullOrWhiteSpace(persistenceProvider) ? "postgresql" : persistenceProvider.Trim();
        var orm = string.IsNullOrWhiteSpace(persistenceOrm) ? "marten" : persistenceOrm.Trim();
        return $"{provider} with {orm}; extensions {extensions}";
    }

    /// <summary>The stacks as the region names them: none, or the keys comma and space separated.</summary>
    /// <param name="stacks">The stack keys in list order.</param>
    /// <returns>The region form of the list.</returns>
    internal static string FormatStacks(IReadOnlyList<string> stacks) =>
        stacks.Count == 0 ? "none" : string.Join(", ", stacks);

    /// <summary>The extensions as the region names them: none, or the keys comma and space separated.</summary>
    /// <param name="extensions">The extension keys in declaration order.</param>
    /// <returns>The region form of the list.</returns>
    internal static string FormatExtensions(IReadOnlyList<string> extensions) =>
        extensions.Count == 0 ? "none" : string.Join(", ", extensions);

    /// <summary>The layers as the region names them: each claimed pair with its practice, such as intent and behavior: litespec.</summary>
    /// <param name="layers">The claimed layers with their practices.</param>
    /// <returns>The region form of the claim, or none when no layer is claimed.</returns>
    internal static string FormatLayers(LayerClaims layers)
    {
        var groups = new List<string>();

        if (FirstLayerGroup(layers) is { } first)
        {
            groups.Add(first);
        }

        if (SecondLayerGroup(layers) is { } second)
        {
            groups.Add(second);
        }

        return groups.Count == 0 ? "none" : string.Join(", ", groups);
    }

    /// <summary>The intent and behavior pair as the region names it, or null when neither is claimed.</summary>
    /// <param name="layers">The claimed layers with their practices.</param>
    /// <returns>The pair form, or null.</returns>
    private static string? FirstLayerGroup(LayerClaims layers) => (layers.Intent, layers.Behavior) switch
    {
        (true, true) => "intent and behavior: litespec",
        (true, false) => "intent: litespec",
        (false, true) => "behavior: litespec",
        _ => null,
    };

    /// <summary>The implementation and proof pair as the region names it, or null when neither is claimed.</summary>
    /// <param name="layers">The claimed layers with their practices.</param>
    /// <returns>The pair form, or null.</returns>
    private static string? SecondLayerGroup(LayerClaims layers)
    {
        if (layers.Implementation is { } implementation && layers.Proof is { } proof && implementation == proof)
        {
            return $"implementation and proof: {LayerClaims.NameOf(implementation)}";
        }

        var parts = new List<string>();

        if (layers.Implementation is { } claimedImplementation)
        {
            parts.Add($"implementation: {LayerClaims.NameOf(claimedImplementation)}");
        }

        if (layers.Proof is { } claimedProof)
        {
            parts.Add($"proof: {LayerClaims.NameOf(claimedProof)}");
        }

        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>The docs folder as the protocol names it, the same on every machine that holds the same layout.</summary>
    /// <param name="docs">The absolute docs folder of the carried release.</param>
    /// <param name="root">The project root the protocol is written into.</param>
    /// <returns>A path relative to the project root when the docs sit beside it in one repository, a path under the home folder written with a tilde, or the absolute path.</returns>
    internal static string DocsFor(string docs, string root)
    {
        var full = Path.GetFullPath(docs);
        var relative = Path.GetRelativePath(Path.GetFullPath(root), full);

        if (!Path.IsPathRooted(relative) && SharesRepository(root, full))
        {
            return relative.Replace(Path.DirectorySeparatorChar, '/');
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (home.Length > 0 && full.StartsWith(Path.GetFullPath(home) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return "~/" + Path.GetRelativePath(home, full).Replace(Path.DirectorySeparatorChar, '/');
        }

        return full;
    }

    /// <summary>Whether the project root and the docs folder sit inside one git repository.</summary>
    /// <param name="root">The project root.</param>
    /// <param name="docs">The absolute docs folder.</param>
    /// <returns>True when the nearest repository above the root also holds the docs folder.</returns>
    private static bool SharesRepository(string root, string docs)
    {
        for (var folder = new DirectoryInfo(Path.GetFullPath(root)); folder is not null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, ".git")) || File.Exists(Path.Combine(folder.FullName, ".git")))
            {
                return docs.StartsWith(folder.FullName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
        }

        return false;
    }

    /// <summary>The command that runs the CLI in the project: dotnet litespec with a tool manifest, else litespec.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The command form the region names.</returns>
    internal static string CommandFor(string root) =>
        File.Exists(Path.Combine(root, ".config", "dotnet-tools.json")) ? "dotnet litespec" : "litespec";

    [GeneratedRegex("<!-- generated:(?<name>litespec|agent-sync|agent-protocol) -->(?<body>.*?)<!-- /generated:(?:litespec|agent-sync|agent-protocol) -->", RegexOptions.Singleline)]
    private static partial Regex Region();
}
