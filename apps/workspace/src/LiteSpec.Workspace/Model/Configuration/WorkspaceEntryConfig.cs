namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     One explicit workspace entry declared under <c>workspace.entries</c> in
///     <c>.litespec/project.yaml</c>: the relative path the closed workspace walk admits, the literal
///     reason the path stands outside the built-in root set, whether the path is a file, folder, or
///     project, the allowed file suffix globs, and whether concept subfolders are allowed.
/// </summary>
/// <param name="Path">The repository-relative path from the consumer root using forward slashes, with no wildcards.</param>
/// <param name="Reason">The non-empty literal explanation for why the project declares this entry.</param>
/// <param name="Kind">Whether the declared path is a <c>file</c>, a <c>folder</c>, or a <c>project</c>.</param>
/// <param name="Files">The explicit file suffix globs allowed directly under this entry, such as <c>*Upgrade.cs</c>.</param>
/// <param name="Subfolders">Whether subfolders are permitted: <c>none</c> (default) or <c>concept</c>.</param>
sealed record WorkspaceEntryConfig(
    string Path,
    string Reason,
    string Kind,
    IReadOnlyList<string> Files,
    string Subfolders)
{
    /// <summary>Gets a value indicating whether the entry allows concept subfolders beneath its declared path.</summary>
    public bool AllowsConceptSubfolders => string.Equals(Subfolders, "concept", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets a value indicating whether the entry path ends in or contains a banned vague bucket segment.</summary>
    public bool HasVagueBucketSegment =>
        StructureExtensionConfig.Normalize(Path)
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => StructureExtensionConfig.VagueBucketNames.Contains(segment));

    /// <summary>Whether a repository-relative candidate path is this entry or sits under this entry.</summary>
    /// <param name="relativePath">The repository-relative file or folder path.</param>
    /// <returns>True when the candidate path equals the declared path or sits under it.</returns>
    public bool CoversPath(string relativePath)
    {
        var candidate = StructureExtensionConfig.Normalize(relativePath);
        var declared = StructureExtensionConfig.Normalize(Path);

        return string.Equals(candidate, declared, StringComparison.OrdinalIgnoreCase)
            || candidate.StartsWith(declared + "/", StringComparison.OrdinalIgnoreCase);
    }
}
