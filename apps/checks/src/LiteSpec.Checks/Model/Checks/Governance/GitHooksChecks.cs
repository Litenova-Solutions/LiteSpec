using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Governance;

/// <summary>
///     The repository-hooks check: a project that ships its enforcement hooks in
///     <c>.githooks/</c> inside a git repository has them active only when git reads its
///     <c>core.hooksPath</c> configuration toward that folder. The configured path is read by
///     parsing the repository configuration file directly, so the check answers the same in a
///     plain folder with a <c>.git</c> folder as in a spawned git process.
/// </summary>
/// <follows>litespec/core/waivers#record-accepted-gaps-as-waivers</follows>
internal static class GitHooksChecks
{
    /// <summary>The folder the shipped enforcement hooks sit in, from the project root.</summary>
    private const string HooksFolder = ".githooks";

    /// <summary>The finding code a shipped but unactivated hooks folder reports.</summary>
    private const string HooksNotActivatedCode = "hooks-not-activated";

    /// <summary>
    ///     Reports <c>hooks-not-activated</c> when the project root holds a <c>.githooks</c>
    ///     folder inside a git repository (a <c>.git</c> folder or file at the root) and the
    ///     repository configuration does not set <c>core.hooksPath</c> to that folder. A root
    ///     with no hooks folder, or no git repository, reports nothing.
    /// </summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <returns>The hooks-not-activated finding, or no finding when the hooks are absent or activated.</returns>
    public static IEnumerable<Finding> Run(ProjectModel model)
    {
        var root = model.Config.Root;
        var hooks = Path.Combine(root, HooksFolder);

        if (!Directory.Exists(hooks))
        {
            return [];
        }

        var gitEntry = Path.Combine(root, ".git");

        if (!Directory.Exists(gitEntry) && !File.Exists(gitEntry))
        {
            return [];
        }

        var configFile = GitConfigFile(gitEntry);

        if (HooksPathActivates(configFile, hooks))
        {
            return [];
        }

        var settingFile = configFile is not null && File.Exists(configFile) ? configFile : hooks;
        var finding = new Finding(
            HooksNotActivatedCode,
            "Repository hooks in '.githooks' are not activated: git config core.hooksPath is not set to '.githooks'. Run `git config core.hooksPath .githooks` or `dotnet litespec sync`.",
            settingFile,
            1,
            null);

        return [finding];
    }

    /// <summary>The configuration file of the repository at one <c>.git</c> entry: the file itself when the entry is a folder, or the file in the folder a worktree or submodule file names.</summary>
    /// <param name="gitEntry">The root's <c>.git</c> folder or file path.</param>
    /// <returns>The repository configuration file path, or null when a <c>.git</c> file names no readable folder.</returns>
    private static string? GitConfigFile(string gitEntry)
    {
        if (Directory.Exists(gitEntry))
        {
            return Path.Combine(gitEntry, "config");
        }

        try
        {
            var text = File.ReadAllText(gitEntry).Trim();

            const string marker = "gitdir:";

            return text.StartsWith(marker, StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(text[marker.Length..].Trim(), "config")
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether the repository configuration file sets <c>core.hooksPath</c> to the hooks folder: the stated value names that folder, relative to the repository root or as its absolute path.</summary>
    /// <param name="configFile">The repository configuration file path, or null when none reads.</param>
    /// <param name="hooks">The absolute path of the project's <c>.githooks</c> folder.</param>
    /// <returns>True when the configuration activates the hooks folder; otherwise false.</returns>
    private static bool HooksPathActivates(string? configFile, string hooks)
    {
        var stated = configFile is null ? null : ReadCoreHooksPath(configFile);

        return stated is not null && NamesHooksFolder(stated, hooks);
    }

    /// <summary>The <c>core.hooksPath</c> value the configuration file states, or null when it states none or cannot be read.</summary>
    /// <param name="configFile">The repository configuration file path.</param>
    /// <returns>The stated hooks path value, or null.</returns>
    private static string? ReadCoreHooksPath(string configFile)
    {
        string text;

        try
        {
            text = File.ReadAllText(configFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var inCore = false;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();

            if (line.StartsWith('['))
            {
                inCore = line.StartsWith("[core", StringComparison.OrdinalIgnoreCase)
                    && line.Length > 5
                    && line[5] is ']' or ' ' or '\t';
                continue;
            }

            if (!inCore)
            {
                continue;
            }

            var equals = line.IndexOf('=');

            if (equals < 0
                || !line[..equals].Trim().Equals("hooksPath", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = line[(equals + 1)..].Trim().Trim('"');

            // A comment after the value is no part of the path git reads.
            var comment = value.IndexOfAny([';', '#']);

            return (comment >= 0 ? value[..comment] : value).Trim();
        }

        return null;
    }

    /// <summary>Whether one stated hooks path names the hooks folder: it reads as that folder from the repository root, with or without a leading <c>./</c> or a trailing slash, or as the folder's absolute path.</summary>
    /// <param name="stated">The hooks path value the configuration states.</param>
    /// <param name="hooks">The absolute path of the project's <c>.githooks</c> folder.</param>
    /// <returns>True when the stated value names the hooks folder.</returns>
    private static bool NamesHooksFolder(string stated, string hooks)
    {
        var value = stated.Trim().Trim('"').Replace('\\', '/').TrimEnd('/');

        if (value.StartsWith("./", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        if (string.Equals(value, HooksFolder, StringComparison.Ordinal))
        {
            return true;
        }

        return Path.IsPathRooted(value)
            && string.Equals(
                Path.GetFullPath(value).Replace('\\', '/').TrimEnd('/'),
                Path.GetFullPath(hooks).Replace('\\', '/').TrimEnd('/'),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
