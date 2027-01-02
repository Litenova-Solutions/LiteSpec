using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Rules;

/// <summary>
///     The <c>litespec record rules</c> command: lists the owning architecture guide, design skill,
///     compiled Roslyn and CLI executable rules, project conventions, and live waivers that govern
///     a path, record identifier, rule identifier, or git change set.
/// </summary>
static class RulesCommand
{
    /// <summary>The usage text for the rules command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage:
          litespec record rules [--root <consumer>] <path, record id, or rule id> [--full] [--all]
          litespec record rules [--root <consumer>] --since <ref>
          litespec record rules --help

        Exit codes: 0 the rules are listed, 1 the target names no file, record, or rule, 2 usage error or an unreadable consumer.
        """;

    /// <summary>Runs the rules command.</summary>
    /// <param name="args">The command arguments, the target first.</param>
    /// <returns>The exit code: 0 listed, 1 unknown target, 2 usage error or unreadable input.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0 || args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        var parsed = CliArgs.Parse(args, ["--full", "--all"], ["--root", "--since"], maxPositionals: 1);

        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        if (parsed.Value("--since") is null && parsed.Positionals is [var single] && RuleCatalog.Find(single) is { } directRule)
        {
            return ExplainCommand.Run([directRule.Id]);
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var backendStack = ResolveBackendStack(config);

        if (parsed.Value("--since") is { } sinceRef)
        {
            if (parsed.Positionals.Count > 0)
            {
                return CommandFailure.UsageError("Rules --since takes no path or record id.", Usage, json: false);
            }

            return RunSince(config, backendStack, sinceRef);
        }

        if (parsed.Positionals is not [var target])
        {
            return CommandFailure.UsageError("Rules needs a path, record id, or rule id.", Usage, json: false);
        }

        var context = PathContext.Resolve(config, backendStack, target);

        if (context is not null)
        {
            var conventions = ConventionFiles.Load(config);
            var waivers = WaiverFiles.Load(config, DateOnly.FromDateTime(DateTime.UtcNow));
            var guidance = RuleGuidance.For(config, context, conventions, waivers);
            IReadOnlyList<RulesDecided.DecidedDecision> decided = context.IsCodePath ? RulesDecided.LoadDecisions(config, context) : [];

            Print(config, guidance, parsed.Has("--full"), parsed.Has("--all"), decided);
            return 0;
        }

        return CommandFailure.Fail($"No file, record, or rule '{target}'.", json: false, code: 1);
    }

    /// <summary>Resolves the backend stack identifier for <paramref name="config"/>.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The backend stack id, or empty.</returns>
    static string ResolveBackendStack(ConsumerConfig config)
    {
        if (LiteSpecHome.Root is { } home && LoadManifest(home) is { } manifest)
        {
            return StackSelection.Stacks(manifest)
                .FirstOrDefault(stack => stack.Kind == "backend" && config.Stacks.Contains(stack.Id, StringComparer.Ordinal))
                ?.Id ?? "";
        }

        return config.Stacks.Contains("dotnet", StringComparer.OrdinalIgnoreCase) ? "dotnet" : "";
    }

    /// <summary>Runs change-set mode: summarizes the architecture guides, skills, conventions, and compiled rule counts across changed files.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="backendStack">The selected backend stack id, or empty.</param>
    /// <param name="sinceRef">The git revision to diff the working tree against.</param>
    /// <returns>The exit code: 0 listed, 2 when the changes cannot be read.</returns>
    static int RunSince(ConsumerConfig config, string backendStack, string sinceRef)
    {
        var conventions = ConventionFiles.Load(config);
        var waivers = WaiverFiles.Load(config, DateOnly.FromDateTime(DateTime.UtcNow));
        var (files, error) = RulesSince.ChangedFiles(config.Root, sinceRef);

        if (files is null)
        {
            return CommandFailure.Fail(error, json: false, code: 2);
        }

        var guides = new Dictionary<string, int>(StringComparer.Ordinal);
        var skills = new HashSet<string>(StringComparer.Ordinal);
        var conventionHits = new Dictionary<string, ProvisionEntry>(StringComparer.Ordinal);
        var roslynHits = new Dictionary<string, ExecutableRule>(StringComparer.Ordinal);
        var cliHits = new Dictionary<string, ExecutableRule>(StringComparer.Ordinal);
        var queried = 0;

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!IsUnder(config.Root, file) || (!File.Exists(file) && !Directory.Exists(file)))
            {
                continue;
            }

            var context = PathContext.Resolve(config, backendStack, file);

            if (context is null)
            {
                continue;
            }

            queried++;
            var guidance = RuleGuidance.For(config, context, conventions, waivers);
            guides[guidance.Guide] = guides.GetValueOrDefault(guidance.Guide) + 1;
            skills.Add(guidance.Skill);

            foreach (var convention in guidance.Conventions)
            {
                conventionHits.TryAdd(convention.Id, convention);
            }

            foreach (var rule in guidance.RoslynRules)
            {
                roslynHits.TryAdd(rule.Id, rule);
            }

            foreach (var rule in guidance.CliRules)
            {
                cliHits.TryAdd(rule.Id, rule);
            }
        }

        CliHost.Out.WriteLine($"Rules since {sinceRef} ({queried} files, {roslynHits.Count} Roslyn rules, {cliHits.Count} CLI checks):");

        foreach (var (guide, count) in guides.OrderByDescending(entry => entry.Value).ThenBy(entry => entry.Key, StringComparer.Ordinal))
        {
            CliHost.Out.WriteLine($"- Guide: {guide} ({count} {(count == 1 ? "file" : "files")})");
        }

        if (skills.Count > 0)
        {
            CliHost.Out.WriteLine($"Skills: {string.Join(", ", skills.OrderBy(skill => skill, StringComparer.Ordinal))}");
        }

        if (conventionHits.Count > 0)
        {
            CliHost.Out.WriteLine("Project conventions:");
            foreach (var convention in conventionHits.Values.OrderBy(entry => entry.Id, StringComparer.Ordinal))
            {
                CliHost.Out.WriteLine($"- {convention.Id}: {convention.Statement}");
            }
        }

        return 0;
    }

    /// <summary>Prints the compiled guidance for one path or record target.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="guidance">The resolved guidance bundle.</param>
    /// <param name="full">Whether to print full summaries for each compiled rule.</param>
    /// <param name="showAll">Whether to print every individual rule ID.</param>
    /// <param name="decided">Followed decisions on a code path.</param>
    static void Print(
        ConsumerConfig config,
        RuleGuidance.Guidance guidance,
        bool full,
        bool showAll,
        IReadOnlyList<RulesDecided.DecidedDecision> decided)
    {
        var context = guidance.Context;
        var parts = new List<string>();

        if (context.Stack.Length > 0)
        {
            parts.Add($"stack: {context.Stack}");
        }

        if (context.Concern.Length > 0)
        {
            parts.Add($"concern: {context.Concern}");
        }

        if (context.Artifact.Length > 0)
        {
            parts.Add($"artifact: {context.Artifact}");
        }

        CliHost.Out.WriteLine(parts.Count > 0
            ? $"Rules for {context.Display} ({string.Join(", ", parts)})"
            : $"Rules for {context.Display}");
        CliHost.Out.WriteLine($"Guide: {guidance.Guide}");
        CliHost.Out.WriteLine($"Skill: {guidance.Skill}");

        RulesContractCard.Print(config, context);
        RulesScreenCard.Print(config, context);
        PrintExtensions(config, context);

        if (context.IsCodePath)
        {
            RulesDecided.Print(decided, guidance.Waivers);
        }

        RulesDirections.Print(config, context);

        if (guidance.Conventions.Count > 0)
        {
            CliHost.Out.WriteLine("Project conventions:");
            foreach (var convention in guidance.Conventions)
            {
                CliHost.Out.WriteLine($"- {convention.Id}: {convention.Statement}");
            }
        }

        if (showAll || full)
        {
            if (guidance.RoslynRules.Count > 0)
            {
                CliHost.Out.WriteLine($"Roslyn rules ({guidance.RoslynRules.Count}):");
                foreach (var rule in guidance.RoslynRules)
                {
                    var fixTag = rule.HasCodeFix ? " [codefix]" : "";
                    CliHost.Out.WriteLine(full
                        ? $"- {rule.Id}{fixTag}: {rule.Title} -- {rule.Summary}"
                        : $"- {rule.Id}{fixTag}: {rule.Title}");
                }
            }

            if (guidance.CliRules.Count > 0)
            {
                CliHost.Out.WriteLine($"CLI checks ({guidance.CliRules.Count}):");
                foreach (var rule in guidance.CliRules)
                {
                    CliHost.Out.WriteLine(full
                        ? $"- {rule.Id} [{rule.Severity}]: {rule.Summary}"
                        : $"- {rule.Id} [{rule.Severity}]: {rule.Title}");
                }
            }
        }
        else
        {
            CliHost.Out.WriteLine(
                $"Executable rules: {guidance.RoslynRules.Count} Roslyn rule(s), {guidance.CliRules.Count} CLI check(s). Pass --all to list every rule ID or run 'litespec explain <rule-id>'.");
        }
    }

    /// <summary>Prints the declared project folder extensions the target falls under.</summary>
    /// <param name="config">The consumer configuration holding the declared structure extensions.</param>
    /// <param name="context">The rules target.</param>
    static void PrintExtensions(ConsumerConfig config, PathContext context)
    {
        if (context.IsRecord || context.RelativePath.Length == 0)
        {
            return;
        }

        var matches = config.StructureExtensions
            .Where(extension => extension.CoversPath(context.RelativePath))
            .ToList();

        if (matches.Count == 0)
        {
            return;
        }

        CliHost.Out.WriteLine("Project extensions:");

        foreach (var extension in matches)
        {
            CliHost.Out.WriteLine($"- {extension.Path}: {extension.Reason} [files {string.Join(", ", extension.Files)}; subfolders {extension.Subfolders}]");
        }
    }

    /// <summary>Whether the folder holds the path.</summary>
    /// <param name="folder">The absolute folder.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>True when the folder holds the path.</returns>
    static bool IsUnder(string folder, string path)
    {
        var full = Path.GetFullPath(path);
        var basePath = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(basePath, StringComparison.OrdinalIgnoreCase)
            || string.Equals(full.TrimEnd(Path.DirectorySeparatorChar), basePath.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads the release manifest object, or null when it cannot be read.</summary>
    /// <param name="home">The carried LiteSpec release root.</param>
    /// <returns>The manifest object, or null.</returns>
    static JsonObject? LoadManifest(string home)
    {
        try
        {
            return LiteSpecHome.ReadManifest(home);
        }
        catch (Exception exception) when (exception is IOException or JsonTextException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
