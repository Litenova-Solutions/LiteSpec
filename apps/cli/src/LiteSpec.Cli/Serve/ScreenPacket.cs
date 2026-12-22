using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     The screen a task packet target names: the screen record itself, the screen
///     serving a route address, or the screen a route file marks. The packet prints
///     that screen with its page type definition and the regions it fills, instead
///     of the whole set of records the target implements.
/// </summary>
/// <follows>litespec/core/agent#select-task-context</follows>
static class ScreenPacket
{
    /// <summary>The screen a task packet target names, or null when the target names no screen.</summary>
    /// <param name="model">The built project model holding the records and route screens.</param>
    /// <param name="config">The consumer configuration holding the frontends.</param>
    /// <param name="target">The file path or record id.</param>
    /// <returns>The screen record, or null.</returns>
    internal static Record? TryResolve(ProjectModel model, ConsumerConfig config, string target)
    {
        if (model.ById.TryGetValue(target, out var named)
            && string.Equals(named.Type, RecordTypes.Screen, StringComparison.Ordinal))
        {
            return named;
        }

        var full = AbsolutePath(config, target);

        foreach (var record in model.Records)
        {
            if (!string.Equals(record.Type, RecordTypes.Screen, StringComparison.Ordinal) || record.Derived)
            {
                continue;
            }

            if (full is not null && SameFile(record.File, full))
            {
                return record;
            }

            if (record.Field(RecordFields.Route) is { Length: > 0 } route
                && (string.Equals(route, target, StringComparison.Ordinal)
                    || string.Equals(route, "/" + target.TrimStart('/'), StringComparison.Ordinal)))
            {
                return record;
            }
        }

        foreach (var screen in model.Screens)
        {
            if (screen.ScreenId is not { Length: > 0 } id
                || !model.ById.TryGetValue(id, out var record)
                || !string.Equals(record.Type, RecordTypes.Screen, StringComparison.Ordinal))
            {
                continue;
            }

            if (screen.Route.Length > 0
                && (string.Equals(screen.Route, target, StringComparison.Ordinal)
                    || string.Equals(screen.Route, "/" + target.TrimStart('/'), StringComparison.Ordinal)))
            {
                return record;
            }

            if (full is not null && ScreenFile(config, screen.Frontend, screen.File) is { } screenFull
                && string.Equals(screenFull, full, StringComparison.OrdinalIgnoreCase))
            {
                return record;
            }
        }

        return null;
    }

    /// <summary>The absolute path a target names, or null when it cannot be resolved.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="target">The file path, absolute or root-relative.</param>
    /// <returns>The absolute path, or null.</returns>
    static string? AbsolutePath(ConsumerConfig config, string target)
    {
        try
        {
            return Path.IsPathFullyQualified(target)
                ? Path.GetFullPath(target)
                : Path.GetFullPath(Path.Combine(config.Root, target));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>Whether a record file is the resolved target file.</summary>
    /// <param name="recordFile">The absolute record file path.</param>
    /// <param name="full">The resolved target file.</param>
    /// <returns>True when both name one file.</returns>
    static bool SameFile(string recordFile, string full)
    {
        try
        {
            return string.Equals(Path.GetFullPath(recordFile), full, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    /// <summary>The absolute file of a route screen, or null when the frontend or file cannot be resolved.</summary>
    /// <param name="config">The consumer configuration holding the frontends.</param>
    /// <param name="frontend">The frontend name the screen was read from.</param>
    /// <param name="file">The route file, relative to the frontend root with forward slashes.</param>
    /// <returns>The absolute path, or null.</returns>
    static string? ScreenFile(ConsumerConfig config, string frontend, string file)
    {
        var root = config.Frontends.FirstOrDefault(candidate => string.Equals(candidate.Name, frontend, StringComparison.Ordinal))?.Path;

        if (root is null)
        {
            return null;
        }

        try
        {
            return Path.GetFullPath(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar)));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}
