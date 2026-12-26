using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Model.Records;

/// <summary>
///     Where a record file sits in the consumer: the folder it is in, relative to the
///     consumer root, and the module folder it is under.
/// </summary>
/// <follows>litespec/core/model#give-every-record-one-parent</follows>
static class RecordPlacement
{
    /// <summary>The folder a record file sits in, relative to the consumer root with forward slashes.</summary>
    /// <param name="file">The absolute record file path, or empty for a derived record.</param>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <returns>The folder path, or an empty string when the record has no file.</returns>
    public static string FolderOf(string file, ConsumerConfig config)
    {
        var folder = file.Length == 0 ? null : Path.GetDirectoryName(file);

        return folder is null
            ? ""
            : Path.GetRelativePath(config.Root, folder).Replace('\\', '/');
    }

    /// <summary>Whether a record file sits under an implementation decisions folder.</summary>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <param name="file">The absolute record file path.</param>
    /// <returns>True when the file sits under <c>implementation/decisions</c> or <c>implementation/modules/&lt;module&gt;/decisions</c>.</returns>
    public static bool UnderImplementationDecisions(ConsumerConfig config, string file)
    {
        if (file.Length == 0)
        {
            return false;
        }

        var segments = RelativeToRoot(file, config).Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        for (var at = 0; at + 1 < segments.Length; at++)
        {
            if (string.Equals(segments[at], "implementation", StringComparison.Ordinal))
            {
                if (string.Equals(segments[at + 1], "decisions", StringComparison.Ordinal))
                {
                    return true;
                }

                if (at + 3 < segments.Length
                    && string.Equals(segments[at + 1], "modules", StringComparison.Ordinal)
                    && string.Equals(segments[at + 3], "decisions", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The module home of a technical decision file under <c>implementation/modules/&lt;module&gt;/decisions</c>, or null at product level.</summary>
    /// <param name="model">The loaded project model that holds the record roots.</param>
    /// <param name="file">The full path of the decision file.</param>
    /// <returns>The module folder under <c>implementation/modules</c>, or null for a product-level decisions file.</returns>
    public static string? DecisionHomeModuleOf(ProjectModel model, string file)
    {
        var comparison = Path.DirectorySeparatorChar == '\\'
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        foreach (var root in model.Config.RecordRoots)
        {
            var modules = Path.Combine(root, "implementation", "modules") + Path.DirectorySeparatorChar;

            if (file.StartsWith(modules, comparison))
            {
                var rest = file[modules.Length..].Split(Path.DirectorySeparatorChar);

                if (rest.Length >= 3 && string.Equals(rest[1], "decisions", comparison))
                {
                    return rest[0];
                }
            }
        }

        return null;
    }

    /// <summary>The module folder a record file sits under.</summary>
    /// <param name="file">The absolute record file path, or empty for a derived record.</param>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <returns>The name of the first module folder above the file, or null when no module folder holds it.</returns>
    public static string? ModuleOf(string file, ConsumerConfig config)
    {
        if (file.Length == 0)
        {
            return null;
        }

        var segments = RelativeToRoot(file, config).Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        for (var at = 0; at + 1 < segments.Length; at++)
        {
            if (string.Equals(segments[at], "modules", StringComparison.Ordinal))
            {
                return segments[at + 1];
            }
        }

        return null;
    }

    /// <summary>The problem a feature file sits under: the name segment before its <c>features</c> folder.</summary>
    /// <param name="file">The absolute record file path, or empty for a derived record.</param>
    /// <returns>The problem folder name, or null when the file sits in no problem's features folder.</returns>
    public static string? ProblemOf(string file)
    {
        var segments = file.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        for (var at = segments.Length - 3; at >= 0; at--)
        {
            if (string.Equals(segments[at], "problems", StringComparison.Ordinal)
                && string.Equals(segments[at + 2], "features", StringComparison.Ordinal))
            {
                return segments[at + 1];
            }
        }

        return null;
    }

    /// <summary>The file path relative to its record root, or the file itself outside every root.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <returns>The path relative to the record root holding the file, or the file itself.</returns>
    static string RelativeToRoot(string file, ConsumerConfig config)
    {
        foreach (var root in config.RecordRoots)
        {
            var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return file[prefix.Length..];
            }
        }

        return file;
    }
}
