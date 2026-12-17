namespace LiteSpec.Maintain.PublishLocal;

/// <summary>
///     Finds files by name under a repository folder for <c>publish-local</c>. The walk skips
///     <c>node_modules</c> and <c>.git</c>, which hold no file the command edits, and every folder
///     that is a symbolic link or junction: pnpm links each package into <c>node_modules</c>, and
///     following those links walks the same packages again and again.
/// </summary>
/// <follows>litespec/core/release#run-one-litespec-build</follows>
internal static class SourceTree
{
    /// <summary>Lists every file under the root whose name the filter accepts.</summary>
    /// <param name="root">The absolute folder to start from.</param>
    /// <param name="accepts">Answers whether a file name is wanted.</param>
    /// <returns>The absolute paths of the files found, in ordinal order; folders that cannot be read are skipped.</returns>
    internal static List<string> Files(string root, Func<string, bool> accepts)
    {
        ArgumentNullException.ThrowIfNull(accepts);

        var found = new List<string>();
        var waiting = new Stack<DirectoryInfo>();
        waiting.Push(new DirectoryInfo(root));

        while (waiting.Count > 0)
        {
            var folder = waiting.Pop();
            FileSystemInfo[] entries;

            try
            {
                entries = folder.GetFileSystemInfos();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry is DirectoryInfo child)
                {
                    if (!Skipped(child))
                    {
                        waiting.Push(child);
                    }

                    continue;
                }

                if (accepts(entry.Name))
                {
                    found.Add(entry.FullName);
                }
            }
        }

        found.Sort(StringComparer.Ordinal);

        return found;
    }

    /// <summary>Answers whether the walk leaves a folder out.</summary>
    /// <param name="folder">The folder found.</param>
    /// <returns>True for a linked folder, <c>node_modules</c>, and <c>.git</c>.</returns>
    static bool Skipped(DirectoryInfo folder)
    {
        return folder.Attributes.HasFlag(FileAttributes.ReparsePoint)
            || folder.Name.Equals("node_modules", StringComparison.OrdinalIgnoreCase)
            || folder.Name.Equals(".git", StringComparison.Ordinal);
    }
}
