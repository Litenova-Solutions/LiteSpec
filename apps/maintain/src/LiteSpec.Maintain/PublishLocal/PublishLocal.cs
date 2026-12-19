using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LiteSpec.Maintain.PublishLocal;

/// <summary>
///     The file edits behind <c>litespec-maintain publish-local</c>: the dev version text, the
///     NuGet feed source, the tool manifest entry, the LiteSpec package versions in central
///     package files, the LiteSpec npm tarball references, and the reviewed release version
///     in the consumer project file.
/// </summary>
/// <follows>litespec/core/release#run-one-litespec-build</follows>
static class PublishLocal
{
    /// <summary>The NuGet source key the command adds to the consumer's config.</summary>
    internal const string FeedKey = "litespec-local";

    /// <summary>An MSBuild package element that can carry the analyzer version.</summary>
    static readonly Regex PackageElement = new(
        @"<\s*(PackageVersion|PackageReference)\b([^>]*?)(/?)>",
        RegexOptions.Singleline | RegexOptions.Compiled);

    /// <summary>The Include or Update attribute naming the analyzer package.</summary>
    static readonly Regex AnalyzerName = new(
        """\b(Include|Update)\s*=\s*["']LiteSpec\.Analyzers["']""",
        RegexOptions.Compiled);

    /// <summary>The Include or Update attribute naming any LiteSpec package.</summary>
    static readonly Regex LiteSpecPackageName = new(
        """\b(Include|Update)\s*=\s*["']LiteSpec\.[A-Za-z0-9_.\-]+["']""",
        RegexOptions.Compiled);

    /// <summary>The LiteSpec npm package a consumer may pin beside the lint plugin.</summary>
    internal const string UiAuditPackage = "@litespec/ui-audit";

    /// <summary>The dependency sections a consumer package.json scan covers for the ui-audit package.</summary>
    static readonly string[] NpmDependencySections = ["dependencies", "devDependencies", "peerDependencies", "optionalDependencies"];

    /// <summary>The reviewedLiteSpecVersion line of a project file, with the span holding its stated version.</summary>
    static readonly Regex ReviewedLine = new(
        """^(?<head>[ \t]*reviewedLiteSpecVersion[ \t]*:[ \t]*)(?<quote>["']?)(?<value>[^\s"'#]+)(?<tail>.*)$""",
        RegexOptions.Multiline | RegexOptions.Compiled);

    /// <summary>An overrides entry pinning the ui-audit package to a file: tarball on one workspace line.</summary>
    static readonly Regex UiAuditWorkspaceEntry = new(
        """["']?""" + Regex.Escape(UiAuditPackage) + """["']?[ \t]*:[ \t]*(?<q>["']?)(?<val>file:[^"'\s,}\]]+)\k<q>""",
        RegexOptions.Compiled);

    /// <summary>The overrides key that starts a workspace overrides block or flow map.</summary>
    static readonly Regex WorkspaceOverridesStart = new(
        """^\s*["']?(overrides|pnpm\.overrides)["']?\s*:\s*(?<rest>.*)$""",
        RegexOptions.Compiled);

    /// <summary>The Version attribute of a package element.</summary>
    static readonly Regex VersionAttribute = new(
        """\bVersion\s*=\s*["']""",
        RegexOptions.Compiled);

    /// <summary>The VersionOverride attribute of a direct package reference under central package management.</summary>
    static readonly Regex VersionOverrideAttribute = new(
        """\bVersionOverride\s*=\s*["']""",
        RegexOptions.Compiled);

    /// <summary>The value attribute of a package source element.</summary>
    static readonly Regex ValueAttribute = new(
        """\bvalue\s*=\s*["']""",
        RegexOptions.Compiled);

    /// <summary>The Version child element of a package reference.</summary>
    static readonly Regex VersionElement = new(
        @"<\s*Version\s*>([^<]+)<\s*/\s*Version\s*>",
        RegexOptions.Compiled);

    /// <summary>The VersionOverride child element of a direct package reference.</summary>
    static readonly Regex VersionOverrideElement = new(
        @"<\s*VersionOverride\s*>([^<]+)<\s*/\s*VersionOverride\s*>",
        RegexOptions.Compiled);

    /// <summary>The package source element naming the local feed.</summary>
    static readonly Regex FeedSource = new(
        """<add\b[^>]*?\bkey\s*=\s*["']""" + Regex.Escape(FeedKey) + """["'][^>]*?>""",
        RegexOptions.Singleline | RegexOptions.Compiled);

    /// <summary>An indentation run at the start of a line.</summary>
    static readonly Regex LineIndent = new(
        @"(?m)^(?<indent>[ \t]*)<add\b",
        RegexOptions.Compiled);

    /// <summary>The dev version for a release and a UTC stamp: the release with a <c>-dev</c> timestamp suffix.</summary>
    /// <param name="baseVersion">The manifest release, such as 7.0.0.</param>
    /// <param name="stampUtc">The UTC stamp the version carries.</param>
    /// <returns>The dev version, such as 7.0.0-dev.20261124090000.</returns>
    internal static string DevVersion(string baseVersion, DateTime stampUtc) =>
        $"{baseVersion}-dev.{stampUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}";

    /// <summary>The dev version CI publishes for a release-branch run: the release with a <c>-dev</c> run suffix.</summary>
    /// <param name="baseVersion">The manifest release, such as 7.0.0.</param>
    /// <param name="run">The CI run number, such as 42.</param>
    /// <returns>The dev version, such as 7.0.0-dev.42.</returns>
    internal static string CiDevVersion(string baseVersion, string run) =>
        $"{baseVersion}-dev.{run}";

    /// <summary>The packs a run performs, in run order.</summary>
    /// <param name="fast">True for a fast run, which skips the native package of the machine.</param>
    /// <param name="runtimeIdentifier">The machine's runtime identifier, which the native pack of a full run carries.</param>
    /// <returns>The analyzers pack with the CLI packs behind it: the top-level tool package, the framework-dependent package, then the native package of a full run.</returns>
    internal static IReadOnlyList<PublishPack> Packs(bool fast, string runtimeIdentifier)
    {
        // A fast run's top-level tool package lists only the framework-dependent build, so a consumer restores
        // that one instead of looking for the native package of its machine, which a fast run never packs.
        string[] topLevel = fast
            ? ["-p:TopLevelToolPackage=true", "-p:ToolPackageRuntimeIdentifiers=any"]
            : ["-p:TopLevelToolPackage=true"];
        var packs = new List<PublishPack>
        {
            new(PublishPackProject.Analyzers, []),
            new(PublishPackProject.Cli, topLevel),
            new(PublishPackProject.Cli, ["--runtime", "any", "-p:PublishAot=false"]),
        };

        if (!fast)
        {
            packs.Add(new(PublishPackProject.Cli, ["--runtime", PortableRuntimeIdentifier(runtimeIdentifier)]));
        }

        return packs;
    }

    /// <summary>
    ///     Normalises a host runtime identifier such as <c>ubuntu.26.04-x64</c>, <c>osx.15-arm64</c>,
    ///     or <c>win10-x64</c> to the portable runtime identifier listed in
    ///     <c>LiteSpec.Cli.csproj</c>'s <c>ToolPackageRuntimeIdentifiers</c>, so a consumer
    ///     restore selects the native package instead of falling back or linking against a
    ///     distribution-specific NativeAOT pack.
    /// </summary>
    /// <param name="runtimeIdentifier">The host runtime identifier reported by the runtime.</param>
    /// <returns>The matching portable runtime identifier, or <paramref name="runtimeIdentifier"/> when already portable or unknown.</returns>
    internal static string PortableRuntimeIdentifier(string runtimeIdentifier)
    {
        if (string.IsNullOrWhiteSpace(runtimeIdentifier))
        {
            return runtimeIdentifier;
        }

        var dash = runtimeIdentifier.LastIndexOf('-');

        if (dash <= 0 || dash >= runtimeIdentifier.Length - 1)
        {
            return runtimeIdentifier;
        }

        var os = runtimeIdentifier[..dash];
        var arch = runtimeIdentifier[(dash + 1)..];

        if (os.StartsWith("win", StringComparison.OrdinalIgnoreCase))
        {
            return $"win-{arch}";
        }

        if (os.StartsWith("osx", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("macos", StringComparison.OrdinalIgnoreCase))
        {
            return $"osx-{arch}";
        }

        if (os.Contains("musl", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("alpine", StringComparison.OrdinalIgnoreCase))
        {
            return $"linux-musl-{arch}";
        }

        if (os.Equals("linux", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("ubuntu", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("debian", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("fedora", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("rhel", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("centos", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("opensuse", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("sles", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("arch", StringComparison.OrdinalIgnoreCase)
            || os.StartsWith("linux.", StringComparison.OrdinalIgnoreCase))
        {
            return $"linux-{arch}";
        }

        return runtimeIdentifier;
    }

    /// <summary>Whether a <c>--from-ci</c> value names a CI run: a positive whole number.</summary>
    /// <param name="value">The option value.</param>
    /// <returns>True when the value holds ASCII digits naming a number above zero; otherwise false.</returns>
    internal static bool IsRunNumber(string value)
    {
        if (value.Length == 0)
        {
            return false;
        }

        var nonzero = false;

        foreach (var digit in value)
        {
            if (!char.IsAsciiDigit(digit))
            {
                return false;
            }

            if (digit != '0')
            {
                nonzero = true;
            }
        }

        return nonzero;
    }

    /// <summary>The feed value the NuGet config carries: relative to the consumer when the feed sits under it, else absolute.</summary>
    /// <param name="feed">The absolute feed folder.</param>
    /// <param name="consumer">The absolute consumer folder holding the NuGet config.</param>
    /// <returns>The config value with forward-slash segments.</returns>
    internal static string FeedValueFor(string feed, string consumer)
    {
        var relative = Path.GetRelativePath(consumer, feed);

        return Path.IsPathRooted(relative)
            ? feed.Replace(Path.DirectorySeparatorChar, '/')
            : relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    /// <summary>Adds the local feed source to a NuGet config, or moves it to the feed.</summary>
    /// <param name="text">The config text, or null when the consumer holds no config.</param>
    /// <param name="feedValue">The feed value the source carries.</param>
    /// <returns>The config text and whether it changed.</returns>
    /// <exception cref="InvalidOperationException">The config holds no configuration element to add the source to.</exception>
    internal static (string Text, bool Changed) EnsureFeedSource(string? text, string feedValue)
    {
        var value = Escape(feedValue);

        if (text is null)
        {
            return ($"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <add key="{FeedKey}" value="{value}" />
                  </packageSources>
                </configuration>

                """, true);
        }

        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var source = FeedSource.Match(text);

        if (source.Success)
        {
            return SetSourceValue(text, source, value);
        }

        var sourcesOpen = text.IndexOf("<packageSources", StringComparison.Ordinal);

        if (sourcesOpen >= 0)
        {
            var tagEnd = text.IndexOf('>', sourcesOpen);

            if (tagEnd < 0)
            {
                throw new InvalidOperationException("The NuGet config holds a <packageSources> element with no closing bracket.");
            }

            if (text[tagEnd - 1] == '/')
            {
                var replacement = $"<packageSources>{newline}    <add key=\"{FeedKey}\" value=\"{value}\" />{newline}</packageSources>";

                return (text[..sourcesOpen] + replacement + text[(tagEnd + 1)..], true);
            }

            var close = text.IndexOf("</packageSources>", sourcesOpen, StringComparison.Ordinal);

            if (close < 0)
            {
                throw new InvalidOperationException("The NuGet config holds a <packageSources> element with no closing tag.");
            }

            var block = text[sourcesOpen..close];
            var indentMatch = LineIndent.Match(block);
            var lineStart = text.LastIndexOf('\n', close) + 1;
            var closingIndent = text[lineStart..close].TakeWhile(char.IsWhiteSpace);
            var indent = indentMatch.Success
                ? indentMatch.Groups["indent"].Value
                : new string([.. closingIndent]) + "  ";
            var entry = $"{indent}<add key=\"{FeedKey}\" value=\"{value}\" />{newline}";

            return (text[..lineStart] + entry + text[lineStart..], true);
        }

        var configurationClose = text.IndexOf("</configuration>", StringComparison.Ordinal);

        if (configurationClose < 0)
        {
            throw new InvalidOperationException("The NuGet config holds no <configuration> element to add the feed source to.");
        }

        var insertAt = text.LastIndexOf('\n', configurationClose) + 1;
        var section = $"  <packageSources>{newline}    <add key=\"{FeedKey}\" value=\"{value}\" />{newline}  </packageSources>{newline}";

        return (text[..insertAt] + section + text[insertAt..], true);
    }

    /// <summary>Moves the feed source in a config to the feed.</summary>
    /// <param name="text">The config text.</param>
    /// <param name="source">The source element match.</param>
    /// <param name="value">The escaped feed value the source carries.</param>
    /// <returns>The config text and whether it changed.</returns>
    static (string Text, bool Changed) SetSourceValue(string text, Match source, string value)
    {
        var element = source.Value;
        var valueMatch = ValueAttribute.Match(element);

        if (!valueMatch.Success)
        {
            var insertAt = element.EndsWith("/>", StringComparison.Ordinal) ? element.Length - 2 : element.Length - 1;
            var withValue = element[..insertAt] + $" value=\"{value}\"" + element[insertAt..];

            return (text[..source.Index] + withValue + text[(source.Index + source.Length)..], true);
        }

        var quote = element[valueMatch.Index + valueMatch.Length - 1];
        var open = source.Index + valueMatch.Index + valueMatch.Length;
        var close = text.IndexOf(quote, open);

        if (close < 0 || close > source.Index + source.Length)
        {
            var repaired = element[..(valueMatch.Index + valueMatch.Length)] + $"{value}\"" + ">";

            return (text[..source.Index] + repaired + text[(source.Index + source.Length)..], true);
        }

        if (string.Equals(text[open..close], value, StringComparison.Ordinal))
        {
            return (text, false);
        }

        return (text[..open] + value + text[close..], true);
    }

    /// <summary>Escapes a config value for an XML attribute.</summary>
    /// <param name="value">The raw value.</param>
    /// <returns>The value with XML metacharacters escaped.</returns>
    static string Escape(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal);

    /// <summary>The local tool manifest pinning the LiteSpec.Cli tool at a version.</summary>
    /// <param name="version">The LiteSpec package version to pin.</param>
    /// <returns>The dotnet-tools manifest JSON text.</returns>
    internal static string ToolManifest(string version) => $$"""
        {
          "version": 1,
          "isRoot": true,
          "tools": {
            "LiteSpec.Cli": {
              "version": "{{version}}",
              "commands": ["litespec"]
            }
          }
        }
        """ + "\n";

    /// <summary>Sets the LiteSpec.Cli version in a tool manifest, creating the manifest when the consumer holds none.</summary>
    /// <param name="text">The manifest text, or null when the consumer holds no manifest.</param>
    /// <param name="version">The LiteSpec package version to pin.</param>
    /// <returns>The manifest text and whether it changed.</returns>
    /// <exception cref="InvalidOperationException">The manifest is not valid JSON or holds no tools object.</exception>
    internal static (string Text, bool Changed) SetToolVersion(string? text, string version)
    {
        if (text is null)
        {
            return (ToolManifest(version), true);
        }

        JsonNode? manifest;

        try
        {
            manifest = JsonNode.Parse(text);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The tool manifest is not valid JSON: {exception.Message}", exception);
        }

        if ((manifest as JsonObject)?["tools"] is not JsonObject tools)
        {
            throw new InvalidOperationException("The tool manifest holds no tools object to pin LiteSpec.Cli in.");
        }

        string? current = null;

        if (tools["LiteSpec.Cli"] is JsonObject entry
            && entry["version"] is JsonValue value
            && value.TryGetValue<string>(out var pinned)
            && pinned.Length > 0)
        {
            current = pinned;
        }

        if (current == version)
        {
            return (text, false);
        }

        // A version-only change keeps the file byte for byte except the version itself.
        if (current is { Length: > 0 } && ReplaceVersionValue(text, current, version) is { } replaced)
        {
            return (replaced, true);
        }

        tools["LiteSpec.Cli"] = new JsonObject
        {
            ["version"] = version,
            ["commands"] = new JsonArray("litespec"),
        };

        return (manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n", true);
    }

    /// <summary>Replaces the pinned tool version in the manifest text without touching anything else.</summary>
    /// <param name="text">The manifest text.</param>
    /// <param name="current">The version the manifest pins now.</param>
    /// <param name="version">The version to pin.</param>
    /// <returns>The manifest text with the version replaced, or null when the text does not hold the version where the entry stands.</returns>
    static string? ReplaceVersionValue(string text, string current, string version)
    {
        var key = text.IndexOf("\"LiteSpec.Cli\"", StringComparison.Ordinal);

        if (key < 0)
        {
            return null;
        }

        var name = text.IndexOf("\"version\"", key, StringComparison.Ordinal);

        if (name < 0)
        {
            return null;
        }

        var colon = text.IndexOf(':', name);

        if (colon < 0)
        {
            return null;
        }

        var open = text.IndexOf('"', colon);

        if (open < 0)
        {
            return null;
        }

        var close = text.IndexOf('"', open + 1);

        if (close < 0 || !string.Equals(text[(open + 1)..close], current, StringComparison.Ordinal))
        {
            return null;
        }

        return text[..(open + 1)] + version + text[close..];
    }

    /// <summary>Reads the LiteSpec.Analyzers version one MSBuild file states.</summary>
    /// <param name="text">The file text.</param>
    /// <returns>The first analyzer version the file states, or null when it states none.</returns>
    internal static string? AnalyzerVersionIn(string text)
    {
        foreach (var edit in PackageEdits(text, AnalyzerName))
        {
            return edit.Version;
        }

        return null;
    }

    /// <summary>Sets the LiteSpec.Analyzers version one MSBuild file states.</summary>
    /// <param name="text">The file text.</param>
    /// <param name="version">The LiteSpec package version to state.</param>
    /// <returns>The file text and how many stated versions changed.</returns>
    internal static (string Text, int Changed) SetAnalyzerVersion(string text, string version) =>
        SetPackageVersions(text, version, AnalyzerName);

    /// <summary>Reads the first LiteSpec package version one MSBuild file states.</summary>
    /// <param name="text">The file text.</param>
    /// <returns>The first LiteSpec package version the file states, or null when it states none.</returns>
    internal static string? LiteSpecPackageVersionIn(string text)
    {
        foreach (var edit in PackageEdits(text, LiteSpecPackageName))
        {
            return edit.Version;
        }

        return null;
    }

    /// <summary>Sets every LiteSpec package version one MSBuild file states.</summary>
    /// <param name="text">The file text.</param>
    /// <param name="version">The LiteSpec package version to state.</param>
    /// <returns>The file text and how many stated versions changed.</returns>
    internal static (string Text, int Changed) SetLiteSpecPackageVersions(string text, string version) =>
        SetPackageVersions(text, version, LiteSpecPackageName);

    /// <summary>Sets every stated version of the packages one name pattern selects in one MSBuild file.</summary>
    /// <param name="text">The file text.</param>
    /// <param name="version">The LiteSpec package version to state.</param>
    /// <param name="packageName">The pattern naming the packages to move.</param>
    /// <returns>The file text and how many stated versions changed.</returns>
    static (string Text, int Changed) SetPackageVersions(string text, string version, Regex packageName)
    {
        var edits = PackageEdits(text, packageName).ToList();
        var changed = 0;
        var result = text;

        foreach (var (offset, length, current) in edits.OrderByDescending(edit => edit.Offset))
        {
            if (current == version)
            {
                continue;
            }

            result = result[..offset] + version + result[(offset + length)..];
            changed++;
        }

        return (result, changed);
    }

    /// <summary>
    ///     Every MSBuild file under a consumer that states a LiteSpec package
    ///     version, with its text rewritten to one version: the central package
    ///     files and the project files alike, so a direct project reference moves
    ///     with the tool manifest pin and the running CLI to the same build
    ///     instead of standing at the version it last stated. Files that state
    ///     no LiteSpec package version, already state the version, or cannot be
    ///     read are left out.
    /// </summary>
    /// <param name="consumer">The absolute consumer folder to search.</param>
    /// <param name="version">The LiteSpec package version to state everywhere.</param>
    /// <returns>The files to rewrite, in path order, each with its new text and change count.</returns>
    internal static List<(string File, string Text, int Changed)> PinLiteSpecReferences(string consumer, string version)
    {
        var pinned = new List<(string File, string Text, int Changed)>();

        foreach (var file in SourceTree.Files(
                     consumer,
                     name => name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                         || name.Equals("Directory.Packages.props", StringComparison.OrdinalIgnoreCase)))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (LiteSpecPackageVersionIn(text) is null)
            {
                continue;
            }

            var (updated, changed) = SetLiteSpecPackageVersions(text, version);

            if (changed > 0)
            {
                pinned.Add((file, updated, changed));
            }
        }

        return pinned;
    }

    /// <summary>Reads the reviewedLiteSpecVersion one project file states.</summary>
    /// <param name="text">The project file text.</param>
    /// <returns>The stated version, or null when the file states none.</returns>
    internal static string? ReviewedVersionIn(string text)
    {
        var match = ReviewedLine.Match(text);

        return match.Success ? match.Groups["value"].Value : null;
    }

    /// <summary>Whether one stated review version names an older release base than another version.</summary>
    /// <param name="current">The stated reviewed version.</param>
    /// <param name="baseVersion">The release base version to compare against, such as 7.0.0.</param>
    /// <returns>True when both versions give a numeric major, minor and patch base and the stated base is older; otherwise false.</returns>
    internal static bool IsOlderReviewedVersion(string current, string baseVersion)
    {
        if (!TryBaseParts(current, out var currentParts) || !TryBaseParts(baseVersion, out var baseParts))
        {
            return false;
        }

        if (currentParts.Major != baseParts.Major)
        {
            return currentParts.Major < baseParts.Major;
        }

        if (currentParts.Minor != baseParts.Minor)
        {
            return currentParts.Minor < baseParts.Minor;
        }

        return currentParts.Patch < baseParts.Patch;
    }

    /// <summary>
    ///     Moves reviewedLiteSpecVersion in a project file to the release base version: when the
    ///     stated version names an older release base, or whenever a sync is asked for. The value
    ///     written is the base version only, so a dev version never reaches the project file. A
    ///     project file that states no reviewed version, or a base version with no numeric release
    ///     base, is left unchanged.
    /// </summary>
    /// <param name="text">The project file text.</param>
    /// <param name="baseVersion">The release base version, such as 7.0.0; any suffix is dropped.</param>
    /// <param name="syncReviewed">True when the stated version moves to the base version even when it is not older.</param>
    /// <returns>The project file text and whether it changed.</returns>
    internal static (string Text, bool Changed) SetReviewedVersion(string text, string baseVersion, bool syncReviewed)
    {
        if (!TryBaseParts(baseVersion, out var baseParts))
        {
            return (text, false);
        }

        var releaseBase = $"{baseParts.Major.ToString(CultureInfo.InvariantCulture)}.{baseParts.Minor.ToString(CultureInfo.InvariantCulture)}.{baseParts.Patch.ToString(CultureInfo.InvariantCulture)}";
        var match = ReviewedLine.Match(text);

        if (!match.Success)
        {
            return (text, false);
        }

        var current = match.Groups["value"].Value;

        if (current == releaseBase || (!syncReviewed && !IsOlderReviewedVersion(current, releaseBase)))
        {
            return (text, false);
        }

        var replaced = text[..match.Index]
            + match.Groups["head"].Value
            + match.Groups["quote"].Value
            + releaseBase
            + match.Groups["tail"].Value
            + text[(match.Index + match.Length)..];

        return (replaced, true);
    }

    /// <summary>The numeric major, minor and patch base of one version text, ignoring any suffix after the patch.</summary>
    /// <param name="version">The version text to read.</param>
    /// <param name="parts">The base parts when the text opens with three numeric segments.</param>
    /// <returns>True when the text opens with a numeric major, minor and patch base.</returns>
    static bool TryBaseParts(string version, out (long Major, long Minor, long Patch) parts)
    {
        parts = default;
        var dash = version.IndexOf('-');
        var dotted = dash >= 0 ? version[..dash] : version;
        var segments = dotted.Split('.');

        if (segments.Length != 3)
        {
            return false;
        }

        var values = new long[3];

        for (var index = 0; index < segments.Length; index++)
        {
            if (segments[index].Length == 0
                || !segments[index].All(char.IsAsciiDigit)
                || !long.TryParse(segments[index], NumberStyles.None, CultureInfo.InvariantCulture, out values[index]))
            {
                return false;
            }
        }

        parts = (values[0], values[1], values[2]);
        return true;
    }

    /// <summary>Whether a package.json names the ui-audit package in a dependency section or a file: tarball override.</summary>
    /// <param name="text">The package.json text.</param>
    /// <returns>True when a dependency section names the ui-audit package, or a pnpm overrides entry pins it to a file: value.</returns>
    /// <exception cref="InvalidOperationException">The text is not valid JSON or holds no object.</exception>
    internal static bool NamesUiAuditPackage(string text)
    {
        JsonNode? root;

        try
        {
            root = JsonNode.Parse(text);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The package file is not valid JSON: {exception.Message}", exception);
        }

        if (root as JsonObject is not JsonObject package)
        {
            throw new InvalidOperationException("The package file holds no object to update the LiteSpec packages in.");
        }

        foreach (var section in NpmDependencySections)
        {
            if (package[section] is JsonObject dependencies && dependencies[UiAuditPackage] is not null)
            {
                return true;
            }
        }

        if (package["pnpm"] is JsonObject pnpm
            && pnpm["overrides"] is JsonObject overrides
            && overrides[UiAuditPackage] is JsonValue pinned
            && pinned.TryGetValue<string>(out var stated)
            && stated.StartsWith("file:", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }

    /// <summary>Whether a pnpm workspace file pins the ui-audit package to a file: tarball in its overrides.</summary>
    /// <param name="text">The pnpm-workspace.yaml text.</param>
    /// <returns>True when an overrides entry names the ui-audit package with a file: value.</returns>
    internal static bool NamesUiAuditWorkspaceOverride(string text) => UiAuditWorkspaceValues(text).Count > 0;

    /// <summary>Rewrites the file: tarball the ui-audit overrides entry pins, line by line.</summary>
    /// <param name="text">The pnpm-workspace.yaml text.</param>
    /// <param name="packageDir">The absolute consumer folder holding the workspace file.</param>
    /// <param name="tarballPath">The absolute ui-audit tarball path.</param>
    /// <returns>The workspace file text and whether it changed; every other line, comment, and indentation stays untouched.</returns>
    internal static (string Text, bool Changed) SetUiAuditWorkspaceReferences(string text, string packageDir, string tarballPath)
    {
        var values = UiAuditWorkspaceValues(text);

        if (values.Count == 0)
        {
            return (text, false);
        }

        var reference = PublishNpm.FileReference(packageDir, tarballPath);
        var lines = text.Split('\n');
        var changed = false;

        foreach (var (line, index, length, value) in values.OrderByDescending(entry => entry.Line).ThenByDescending(entry => entry.Index))
        {
            if (value == reference)
            {
                continue;
            }

            var core = lines[line];
            lines[line] = core[..index] + reference + core[(index + length)..];
            changed = true;
        }

        return changed ? (string.Join("\n", lines), true) : (text, false);
    }

    /// <summary>Every overrides entry that pins the ui-audit package to a file: value, with the span holding the value.</summary>
    /// <param name="text">The pnpm-workspace.yaml text.</param>
    /// <returns>Each entry with its line number, value span, and stated value.</returns>
    static List<(int Line, int Index, int Length, string Value)> UiAuditWorkspaceValues(string text)
    {
        var values = new List<(int Line, int Index, int Length, string Value)>();
        var lines = text.Split('\n');
        var inBlock = false;
        var blockIndent = 0;
        var flowDepth = 0;

        void Scan(string core, int line)
        {
            var match = UiAuditWorkspaceEntry.Match(core);

            if (match.Success)
            {
                var value = match.Groups["val"];
                values.Add((line, value.Index, value.Length, value.Value));
            }
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var core = lines[i].TrimEnd('\r');

            if (string.IsNullOrWhiteSpace(core) || core.TrimStart().StartsWith('#'))
            {
                continue;
            }

            var indent = core.Length - core.TrimStart().Length;

            if (inBlock && indent <= blockIndent)
            {
                inBlock = false;
            }

            if (flowDepth == 0 && WorkspaceOverridesStart.Match(core) is { Success: true } start)
            {
                var rest = start.Groups["rest"].Value.TrimStart();

                if (rest.Length == 0 || rest.StartsWith('#'))
                {
                    inBlock = true;
                    blockIndent = indent;
                }
                else if (rest.StartsWith('{'))
                {
                    Scan(core, i);
                    flowDepth = WorkspaceBraceBalance(rest);
                }

                continue;
            }

            if (inBlock)
            {
                Scan(core, i);
            }
            else if (flowDepth > 0)
            {
                Scan(core, i);
                flowDepth = Math.Max(0, flowDepth + WorkspaceBraceBalance(core));
            }
        }

        return values;
    }

    /// <summary>The net count of opening over closing braces on one line.</summary>
    /// <param name="line">The line text.</param>
    /// <returns>Opening braces minus closing braces.</returns>
    static int WorkspaceBraceBalance(string line)
    {
        var balance = 0;

        foreach (var character in line)
        {
            if (character == '{')
            {
                balance++;
            }
            else if (character == '}')
            {
                balance--;
            }
        }

        return balance;
    }

    /// <summary>Every package version one MSBuild file states for the packages one name pattern selects, with the span holding it.</summary>
    /// <param name="text">The file text.</param>
    /// <param name="packageName">The pattern naming the packages to read.</param>
    /// <returns>The offset, length, and current text of each stated version.</returns>
    static List<(int Offset, int Length, string Version)> PackageEdits(string text, Regex packageName)
    {
        var edits = new List<(int Offset, int Length, string Version)>();

        foreach (Match element in PackageElement.Matches(text))
        {
            var attributes = element.Groups[2].Value;

            if (!packageName.IsMatch(attributes))
            {
                continue;
            }

            var version = VersionAttribute.Match(element.Value);

            if (!version.Success)
            {
                // A direct reference under central package management overrides the
                // central version through VersionOverride instead of Version.
                version = VersionOverrideAttribute.Match(element.Value);
            }

            if (version.Success)
            {
                var quote = element.Value[version.Index + version.Length - 1];
                var open = element.Index + version.Index + version.Length;
                var close = text.IndexOf(quote, open);

                if (close >= 0 && close <= element.Index + element.Length)
                {
                    edits.Add((open, close - open, text[open..close]));
                    continue;
                }
            }

            // A direct project reference can carry its version as a child element instead.
            if (element.Groups[3].Value.Length == 0 && element.Groups[1].Value == "PackageReference")
            {
                var body = text.Substring(element.Index, Math.Min(2000, text.Length - element.Index));
                var end = body.IndexOf("</PackageReference", StringComparison.Ordinal);

                if (end >= 0)
                {
                    var child = VersionElement.Match(body[..end]);

                    if (!child.Success)
                    {
                        child = VersionOverrideElement.Match(body[..end]);
                    }

                    if (child.Success)
                    {
                        var value = child.Groups[1].Value;
                        var start = value.Length - value.TrimStart().Length;
                        var trimmed = value.Trim();

                        edits.Add((element.Index + child.Groups[1].Index + start, trimmed.Length, trimmed));
                    }
                }
            }
        }

        return edits;
    }

    /// <summary>Takes every <c>--consumer</c> value out of the command arguments, in order.</summary>
    /// <param name="args">The raw command arguments.</param>
    /// <returns>
    ///     The consumer values in the order given, either <c>--consumer value</c> or <c>--consumer=value</c>; the arguments that remain for the shared parser, with the value of <c>--feed</c> and <c>--from-ci</c> kept beside its option; and the usage error when a <c>--consumer</c> holds no value, or null when every <c>--consumer</c> holds one.
    /// </returns>
    internal static (List<string> Consumers, List<string> Remaining, string? Error) ExtractConsumers(IReadOnlyList<string> args)
    {
        var consumers = new List<string>();
        var remaining = new List<string>();
        string? error = null;

        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];

            if (arg == "--consumer")
            {
                if (index + 1 < args.Count && !args[index + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    consumers.Add(args[++index]);
                }
                else
                {
                    error ??= "Option --consumer needs a value.";
                }
            }
            else if (arg.StartsWith("--consumer=", StringComparison.Ordinal))
            {
                consumers.Add(arg["--consumer=".Length..]);
            }
            else if (arg is "--feed" or "--from-ci")
            {
                remaining.Add(arg);

                if (index + 1 < args.Count && !args[index + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    remaining.Add(args[++index]);
                }
            }
            else
            {
                remaining.Add(arg);
            }
        }

        return (consumers, remaining, error);
    }

    /// <summary>The folders a PATH value names, in order.</summary>
    /// <param name="pathVariable">The PATH value, or null when the variable is not set.</param>
    /// <returns>The folder names with surrounding quotes removed; empty entries are left out.</returns>
    internal static List<string> PathFolders(string? pathVariable)
    {
        return (pathVariable ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => folder.Trim('"'))
            .ToList();
    }

    /// <summary>Whether a program file stands in one of the folders.</summary>
    /// <param name="name">The program name, such as <c>pnpm</c> or <c>corepack</c>.</param>
    /// <param name="folders">The folders to search, in order.</param>
    /// <returns>True when a folder holds the program, with a Windows shim extension on Windows; otherwise false.</returns>
    internal static bool IsOnPath(string name, IEnumerable<string> folders)
    {
        foreach (var folder in folders)
        {
            if (folder.Length == 0)
            {
                continue;
            }

            if (IsExecutableFile(Path.Combine(folder, name)))
            {
                return true;
            }

            if (OperatingSystem.IsWindows())
            {
                foreach (var extension in new[] { ".exe", ".cmd", ".bat", ".com" })
                {
                    if (File.Exists(Path.Combine(folder, name + extension)))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Whether a file can run as a program: it exists, and on Unix it carries an execute permission bit.</summary>
    /// <param name="candidate">The absolute candidate file path.</param>
    /// <returns>True when the file exists and, off Windows, holds the user, group or other execute bit; otherwise false.</returns>
    static bool IsExecutableFile(string candidate)
    {
        if (!File.Exists(candidate))
        {
            return false;
        }

        if (OperatingSystem.IsWindows())
        {
            return true;
        }

        try
        {
            var mode = File.GetUnixFileMode(candidate);

            return (mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The program that runs pnpm, and the arguments that stand before the pnpm arguments.</summary>
    /// <param name="pnpmOnPath">Whether <c>pnpm</c> is on the PATH.</param>
    /// <param name="corepackOnPath">Whether <c>corepack</c> is on the PATH.</param>
    /// <returns>
    ///     The <c>pnpm</c> program with no leading arguments when pnpm is on the PATH; the <c>corepack</c> program with <c>pnpm</c> leading when only corepack is there; and <c>pnpm</c> with no leading arguments when neither is there, so the run reports pnpm missing as it always has.
    /// </returns>
    internal static PnpmLaunch PnpmLaunch(bool pnpmOnPath, bool corepackOnPath)
    {
        if (pnpmOnPath)
        {
            return new PnpmLaunch("pnpm", []);
        }

        if (corepackOnPath)
        {
            return new PnpmLaunch("corepack", ["pnpm"]);
        }

        return new PnpmLaunch("pnpm", []);
    }

    /// <summary>Copies packed packages from one feed to another, so every consumer restores from its own feed.</summary>
    /// <param name="sourceFeed">The absolute feed folder the pack wrote to.</param>
    /// <param name="targetFeed">The absolute feed folder that takes the copies.</param>
    /// <param name="nugetPackages">The NuGet package file names the pack wrote.</param>
    /// <param name="npmPackages">The npm tarball file names the pack wrote.</param>
    /// <returns>The package file names copied, in copy order; empty when both feeds are the same folder.</returns>
    internal static List<string> CopyFeedPackages(string sourceFeed, string targetFeed, IReadOnlyList<string> nugetPackages, IReadOnlyList<string> npmPackages)
    {
        var copied = new List<string>();
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (string.Equals(Path.GetFullPath(sourceFeed), Path.GetFullPath(targetFeed), comparison))
        {
            return copied;
        }

        Directory.CreateDirectory(targetFeed);

        foreach (var package in nugetPackages)
        {
            File.Copy(Path.Combine(sourceFeed, package), Path.Combine(targetFeed, package), overwrite: true);
            copied.Add(package);
        }

        if (npmPackages.Count > 0)
        {
            var sourceNpm = PublishNpm.NpmFeedFor(sourceFeed);
            var targetNpm = PublishNpm.NpmFeedFor(targetFeed);
            Directory.CreateDirectory(targetNpm);

            foreach (var package in npmPackages)
            {
                File.Copy(Path.Combine(sourceNpm, package), Path.Combine(targetNpm, package), overwrite: true);
                copied.Add(package);
            }
        }

        return copied;
    }

    /// <summary>The elapsed milliseconds of one publish-local run, one phase per line.</summary>
    /// <param name="feReaderMs">The milliseconds the frontend reader build took; 0 when the run built no reader.</param>
    /// <param name="nugetPackMs">The milliseconds the NuGet packs took; 0 when the run packed no NuGet package.</param>
    /// <param name="npmPackMs">The milliseconds the npm pack took; 0 when the run packed no npm package.</param>
    /// <param name="consumerRestoreMs">The milliseconds pinning the consumers and restoring them took.</param>
    /// <param name="totalMs">The milliseconds the whole run took so far.</param>
    /// <returns>The timings text, with the phases in run order and the total last.</returns>
    internal static string FormatTimings(long feReaderMs, long nugetPackMs, long npmPackMs, long consumerRestoreMs, long totalMs)
    {
        return string.Join(
            Environment.NewLine,
            [
                "Timings:",
                $"fe-reader: {feReaderMs} ms",
                $"nuget-pack: {nugetPackMs} ms",
                $"npm-pack: {npmPackMs} ms",
                $"consumer-restore: {consumerRestoreMs} ms",
                $"total: {totalMs} ms",
            ]);
    }
}
