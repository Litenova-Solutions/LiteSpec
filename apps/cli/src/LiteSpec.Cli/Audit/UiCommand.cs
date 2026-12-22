namespace LiteSpec.Cli.Audit;

/// <summary>The <c>litespec ui</c> command: manages controlled UI registry items.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static class UiCommand
{
    /// <summary>The usage text for the ui command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec ui registry list [--root <folder>] [--format json|text] [--help]
               litespec ui registry show <name> [--root <folder>] [--help]
               litespec ui registry add <name> [--root <folder>] [--frontend <name>] [--force] [--format json|text] [--help]
               litespec ui registry diff [<name>] [--all] [--root <folder>] [--frontend <name>] [--format json|text] [--help]
               litespec ui registry upgrade [<name>] [--root <folder>] [--frontend <name>] [--format json|text] [--help]
               litespec ui registry --help
               litespec ui --help

        Manages controlled UI registry components and blocks in the project's Svelte frontends.
        For rendered-page browser audits, run 'litespec verify --ui'.
        """;

    /// <summary>Runs the ui command's subcommand.</summary>
    /// <param name="args">The command arguments, the subcommand first.</param>
    /// <returns>The exit code: 0 on success, 1 on failure, 2 on usage error.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            CliHost.Out.WriteLine(Usage);
            return 2;
        }

        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (args[0] == "registry")
        {
            return UiRegistryCommand.Run(args[1..]);
        }

        return CommandFailure.UsageError($"Unknown command '{args[0]}'. Use 'registry'.", Usage, json: false);
    }
}
