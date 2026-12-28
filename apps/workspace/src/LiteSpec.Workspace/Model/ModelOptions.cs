using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model;

/// <summary>
///     The scoping options of <c>litespec model check</c>: the <c>--only-paths</c> paths a
///     parallel worker owns, the <c>--changed</c> base the changed files are read against,
///     and the <c>--module</c> name the backend read is limited to.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
static class ModelOptions
{
    /// <summary>The <c>--only-paths</c> flag: every following path belongs to it until the next option.</summary>
    const string OnlyPathsFlag = "--only-paths";

    /// <summary>The <c>--changed</c> flag: the check scopes to the files changed against its base.</summary>
    const string ChangedFlag = "--changed";

    /// <summary>The base <c>--changed</c> reads against when it names none.</summary>
    const string DefaultChangedBase = "HEAD";

    /// <summary>
    ///     Splits the <c>--only-paths</c> paths out of the check arguments, leaving the rest
    ///     for the option parser. The flag takes any number of paths and repeats, so
    ///     <c>--only-paths a b --only-paths c</c> names three paths.
    /// </summary>
    /// <param name="args">The command arguments after the subcommand.</param>
    /// <returns>The named paths with the remaining arguments and the usage error, or null when the flag was well formed.</returns>
    public static (IReadOnlyList<string> Paths, string[] Remaining, string? Error) SplitOnlyPaths(string[] args)
    {
        var paths = new List<string>();
        var rest = new List<string>(args.Length);
        string? error = null;

        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];

            if (arg == OnlyPathsFlag)
            {
                var taken = 0;

                while (index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    paths.Add(args[++index]);
                    taken++;
                }

                if (taken == 0)
                {
                    error ??= "Option --only-paths needs a value.";
                }

                continue;
            }

            if (arg.StartsWith(OnlyPathsFlag + "=", StringComparison.Ordinal))
            {
                var value = arg[(OnlyPathsFlag.Length + 1)..];

                if (value.Length == 0)
                {
                    error ??= "Option --only-paths needs a value.";
                }
                else
                {
                    paths.Add(value);
                }

                continue;
            }

            rest.Add(arg);
        }

        return (paths, [.. rest], error);
    }

    /// <summary>
    ///     Splits the <c>--changed</c> option out of the check arguments, leaving the rest
    ///     for the option parser. The base is optional: <c>--changed</c> alone reads against
    ///     <c>HEAD</c>, <c>--changed &lt;ref&gt;</c> and <c>--changed=&lt;ref&gt;</c> read against the
    ///     named ref, and a repeated flag is a usage error.
    /// </summary>
    /// <param name="args">The command arguments after the subcommand.</param>
    /// <returns>Whether the flag was passed, its base, the remaining arguments and the usage error, or null when the flag was well formed.</returns>
    public static (bool Present, string Base, string[] Remaining, string? Error) SplitChanged(string[] args)
    {
        var present = false;
        var baseRef = DefaultChangedBase;
        var rest = new List<string>(args.Length);
        string? error = null;

        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];

            if (arg == ChangedFlag)
            {
                if (present)
                {
                    error ??= "Option --changed is repeated.";
                }

                present = true;

                // The base is optional, so only a following non-option word is taken as
                // the ref; a following option or the end of the arguments leaves HEAD.
                if (index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    baseRef = args[++index];

                    if (baseRef.Length == 0)
                    {
                        error ??= "Option --changed needs a value.";
                    }
                }

                continue;
            }

            if (arg.StartsWith(ChangedFlag + "=", StringComparison.Ordinal))
            {
                if (present)
                {
                    error ??= "Option --changed is repeated.";
                }

                present = true;
                var value = arg[(ChangedFlag.Length + 1)..];

                if (value.Length == 0)
                {
                    error ??= "Option --changed needs a value.";
                }
                else
                {
                    baseRef = value;
                }

                continue;
            }

            rest.Add(arg);
        }

        return (present, baseRef, [.. rest], error);
    }

    /// <summary>
    ///     Roots one named path at the consumer: an absolute path stays, a relative path
    ///     resolves under the root, with forward slashes read as folder separators.
    /// </summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="path">The named path, relative or absolute.</param>
    /// <returns>The absolute normalized path.</returns>
    public static string Rooted(ConsumerConfig config, string path) =>
        Path.GetFullPath(Path.IsPathRooted(path)
            ? path
            : Path.Combine(config.Root, path.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>
    ///     Whether the finding belongs to the named paths: its file is one of them or sits
    ///     under one of them, or its subject record's file does. A finding on no record and
    ///     no named file belongs to no path, so a scoped check omits it.
    /// </summary>
    /// <param name="model">The built project model resolving the finding subject.</param>
    /// <param name="config">The consumer configuration the named paths resolve against.</param>
    /// <param name="finding">The finding to test.</param>
    /// <param name="roots">The named paths, rooted at the consumer.</param>
    /// <returns>True when the finding sits on the named paths or their records.</returns>
    public static bool InOnlyPaths(ProjectModel model, ConsumerConfig config, Finding finding, IReadOnlyList<string> roots)
    {
        if (UnderAny(finding.Path, roots))
        {
            return true;
        }

        if (finding.Subject is not null
            && model.ById.TryGetValue(Identifiers.BaseId(finding.Subject), out var record)
            && record.File.Length > 0
            && UnderAny(record.File, roots))
        {
            return true;
        }

        return false;
    }

    /// <summary>Whether the file is one of the rooted paths or sits under one of them.</summary>
    /// <param name="file">The finding or record file path.</param>
    /// <param name="roots">The named paths, rooted at the consumer.</param>
    /// <returns>True when the file equals a named path or sits under one.</returns>
    static bool UnderAny(string file, IReadOnlyList<string> roots)
    {
        if (file.Length == 0)
        {
            return false;
        }

        var full = Path.GetFullPath(file);

        foreach (var root in roots)
        {
            var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;

            if (full.Equals(root, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether a module folder and a module name spell one module: case, hyphens and
    ///     underscores ignored, so <c>Library.Lending</c> keeps <c>lending</c>.
    /// </summary>
    /// <param name="folder">The module folder name as written on disk.</param>
    /// <param name="name">The module name the check keeps.</param>
    /// <returns>True when both names agree with case, hyphens and underscores ignored; otherwise false.</returns>
    public static bool ModuleMatches(string folder, string name)
    {
        var left = folder.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);
        var right = name.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);

        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Whether the backend file belongs to the module: the module layout names the
    ///     module folder first. A file under the Kernel, the Platform, a host or the
    ///     composition folder belongs to no module, so a module read skips it.
    /// </summary>
    /// <param name="config">The consumer configuration holding each module root.</param>
    /// <param name="file">The full path of the backend file.</param>
    /// <param name="module">The module name the read keeps.</param>
    /// <returns>True when the file sits under the module's projects.</returns>
    public static bool BelongsToModule(ConsumerConfig config, string file, string module)
    {
        if (SourceRoots.ModulePath(config, file) is { Length: > 0 } segments && ModuleMatches(segments[0], module))
        {
            return true;
        }

        if (SourceRoots.ModuleProjectOf(config, file) is { } project
            && !SourceRoots.IsSingleModulesProject(project)
            && SourceRoots.ModuleNameOf(project) is { Length: > 0 } owner
            && ModuleMatches(owner, module))
        {
            return true;
        }

        return false;
    }

    /// <summary>Parsed v7 check output, filtering, and semantic-compile flags.</summary>
    /// <param name="GroupBy">Optional grouping mode (currently <c>root-cause</c>).</param>
    /// <param name="Brief">Whether concise repair packets are attached to each group or finding.</param>
    /// <param name="BaselinePath">Optional path to a baseline findings JSON file.</param>
    /// <param name="Tier">Optional tier filter (<c>G</c>, <c>S</c>, or <c>P</c>).</param>
    /// <param name="NoSemanticCompile">Whether to skip in-process Roslyn semantic compilation and rely on syntax/Fuse Roslyn analyzers.</param>
    public sealed record CheckFormattingOptions(
        string? GroupBy,
        bool Brief,
        string? BaselinePath,
        string? Tier,
        bool NoSemanticCompile);

    /// <summary>
    ///     Splits v7 check formatting and execution flags (<c>--group-by</c>, <c>--brief</c>,
    ///     <c>--baseline</c>, <c>--tier</c>, and <c>--no-semantic-compile</c>) out of the check arguments.
    /// </summary>
    /// <param name="args">The command arguments after the subcommand.</param>
    /// <returns>The parsed options, remaining arguments, and usage error or null.</returns>
    public static (CheckFormattingOptions Options, string[] Remaining, string? Error) SplitCheckOptions(string[] args)
    {
        string? groupBy = null;
        var brief = false;
        string? baseline = null;
        string? tier = null;
        var noSemanticCompile = false;
        var rest = new List<string>(args.Length);
        string? error = null;

        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];

            if (arg == "--brief")
            {
                brief = true;
                continue;
            }

            if (arg == "--no-semantic-compile")
            {
                noSemanticCompile = true;
                continue;
            }

            if (TryReadValueOption(args, ref index, "--group-by", out var groupValue, ref error))
            {
                if (groupValue is not null)
                {
                    if (!string.Equals(groupValue, "root-cause", StringComparison.Ordinal))
                    {
                        error ??= $"Unknown --group-by value '{groupValue}'. Use root-cause.";
                    }
                    else
                    {
                        groupBy = groupValue;
                    }
                }

                continue;
            }

            if (TryReadValueOption(args, ref index, "--baseline", out var baselineValue, ref error))
            {
                if (baselineValue is not null)
                {
                    baseline = baselineValue;
                }

                continue;
            }

            if (TryReadValueOption(args, ref index, "--tier", out var tierValue, ref error))
            {
                if (tierValue is not null)
                {
                    var normalized = tierValue.Trim().ToUpperInvariant();
                    if (normalized is not ("G" or "S" or "P"))
                    {
                        error ??= $"Unknown --tier value '{tierValue}'. Use G, S, or P.";
                    }
                    else
                    {
                        tier = normalized;
                    }
                }

                continue;
            }

            rest.Add(arg);
        }

        return (new CheckFormattingOptions(groupBy, brief, baseline, tier, noSemanticCompile), [.. rest], error);
    }

    /// <summary>Reads a single value-taking option in <c>--flag value</c> or <c>--flag=value</c> form.</summary>
    /// <param name="args">The full argument array.</param>
    /// <param name="index">The current index, advanced past the value when consumed.</param>
    /// <param name="flag">The option flag name.</param>
    /// <param name="value">The parsed value, or null when missing.</param>
    /// <param name="error">The first usage error encountered.</param>
    /// <returns>True when the current argument matched <paramref name="flag" />.</returns>
    private static bool TryReadValueOption(string[] args, ref int index, string flag, out string? value, ref string? error)
    {
        value = null;
        var arg = args[index];

        if (arg == flag)
        {
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                error ??= $"Option {flag} needs a value.";
                return true;
            }

            value = args[++index];
            if (value.Length == 0)
            {
                error ??= $"Option {flag} needs a value.";
                value = null;
            }

            return true;
        }

        if (arg.StartsWith(flag + "=", StringComparison.Ordinal))
        {
            var raw = arg[(flag.Length + 1)..];
            if (raw.Length == 0)
            {
                error ??= $"Option {flag} needs a value.";
            }
            else
            {
                value = raw;
            }

            return true;
        }

        return false;
    }
}
