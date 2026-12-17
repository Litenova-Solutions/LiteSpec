using System.Text.RegularExpressions;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     One additive folder extension declared under <c>structure.extensions</c> in
///     <c>.litespec/project.yaml</c>: the relative folder pattern, the literal reason the
///     folder exists, the allowed file suffix globs, and whether concept subfolders are allowed.
/// </summary>
/// <param name="Path">The relative folder pattern from the repository root using forward slashes, with optional single-segment <c>*</c> wildcards.</param>
/// <param name="Reason">The non-empty literal explanation for why the project declares this folder.</param>
/// <param name="Files">The explicit file suffix globs allowed directly under this extension, such as <c>*Upgrade.cs</c>.</param>
/// <param name="Subfolders">Whether subfolders are permitted: <c>none</c> (default) or <c>concept</c>.</param>
sealed record StructureExtensionConfig(
    string Path,
    string Reason,
    IReadOnlyList<string> Files,
    string Subfolders)
{
    /// <summary>Vague bucket folder names that no project extension may declare.</summary>
    public static readonly HashSet<string> VagueBucketNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Parts", "Helpers", "Common", "Shared", "Misc", "Utils",
    };

    /// <summary>Gets a value indicating whether the extension allows concept subfolders beneath its matched folder.</summary>
    public bool AllowsConceptSubfolders => string.Equals(Subfolders, "concept", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets a value indicating whether the extension path names a standalone root outside module folders (where <c>*.cs</c> is allowed).</summary>
    public bool IsStandaloneProjectRoot =>
        !Normalize(Path).Contains("/Modules/", StringComparison.OrdinalIgnoreCase)
        && !Normalize(Path).StartsWith("Modules/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets a value indicating whether the extension path ends in or contains a banned vague bucket segment.</summary>
    public bool HasVagueBucketSegment =>
        Normalize(Path)
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => VagueBucketNames.Contains(segment));

    /// <summary>Whether a repository-relative forward-slash folder path matches this extension's declared path exactly.</summary>
    /// <param name="relativeFolder">The repository-relative folder path.</param>
    /// <returns>True when every segment matches.</returns>
    public bool MatchesFolderExact(string relativeFolder) =>
        MatchesSegments(Normalize(Path).Split('/', StringSplitOptions.RemoveEmptyEntries),
                        Normalize(relativeFolder).Split('/', StringSplitOptions.RemoveEmptyEntries),
                        allowExtraDepth: 0);

    /// <summary>Whether a repository-relative folder path sits at or inside this extension (honoring <see cref="Subfolders" />).</summary>
    /// <param name="relativeFolder">The repository-relative folder path.</param>
    /// <returns>True when the folder is covered by this extension.</returns>
    public bool CoversFolder(string relativeFolder)
    {
        var pattern = Normalize(Path).Split('/', StringSplitOptions.RemoveEmptyEntries);
        var actual = Normalize(relativeFolder).Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (MatchesSegments(pattern, actual, allowExtraDepth: 0))
        {
            return true;
        }

        if (!AllowsConceptSubfolders)
        {
            return false;
        }

        var extraAllowed = IsStandaloneProjectRoot ? int.MaxValue : 1;
        return MatchesSegments(pattern, actual, allowExtraDepth: extraAllowed);
    }

    /// <summary>Whether a repository-relative file or folder path falls under this extension.</summary>
    /// <param name="relativePath">The repository-relative file or folder path.</param>
    /// <returns>True when the path or its parent folder is covered by this extension.</returns>
    public bool CoversPath(string relativePath)
    {
        var normalized = Normalize(relativePath);
        if (CoversFolder(normalized))
        {
            return true;
        }

        var slash = normalized.LastIndexOf('/');
        return slash > 0 && CoversFolder(normalized[..slash]);
    }

    /// <summary>Whether a file name matches at least one declared file glob of this extension.</summary>
    /// <param name="fileName">The file name (without directory path).</param>
    /// <returns>True when any pattern in <see cref="Files" /> matches.</returns>
    public bool MatchesFileName(string fileName)
    {
        foreach (var pattern in Files)
        {
            if (MatchesGlob(pattern, fileName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Normalizes slashes and trims leading/trailing slashes.</summary>
    /// <param name="value">The raw path text.</param>
    /// <returns>The normalized relative path.</returns>
    public static string Normalize(string value) =>
        value.Replace('\\', '/').Trim().Trim('/');

    /// <summary>Matches a single-segment glob pattern (with <c>*</c> and <c>?</c>) against text.</summary>
    /// <param name="glob">The glob pattern.</param>
    /// <param name="text">The candidate segment or file name.</param>
    /// <returns>True on a case-insensitive full match.</returns>
    public static bool MatchesGlob(string glob, string text)
    {
        var regex = "^" + Regex.Escape(glob).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return Regex.IsMatch(text, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>Matches normalized path segments against pattern segments with optional extra depth.</summary>
    /// <param name="pattern">The pattern segments.</param>
    /// <param name="actual">The candidate path segments.</param>
    /// <param name="allowExtraDepth">The maximum number of extra segments allowed beyond the pattern.</param>
    /// <returns>True when the pattern segments match and depth stays within the limit.</returns>
    private static bool MatchesSegments(string[] pattern, string[] actual, int allowExtraDepth)
    {
        if (actual.Length < pattern.Length)
        {
            return false;
        }

        if (actual.Length - pattern.Length > allowExtraDepth)
        {
            return false;
        }

        for (var index = 0; index < pattern.Length; index++)
        {
            if (!MatchesGlob(pattern[index], actual[index]))
            {
                return false;
            }
        }

        return true;
    }
}
