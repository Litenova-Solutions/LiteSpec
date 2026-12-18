namespace LiteSpec.Cli;

/// <summary>The design dispatch linked from the CLI entry.</summary>
static partial class CliEntry
{
    /// <summary>Runs the design command when linked.</summary>
    /// <param name="args">The design command arguments.</param>
    /// <param name="exitCode">The exit code populated by the linked implementation.</param>
    static partial void RunDesign(string[] args, ref int? exitCode) =>
        exitCode = LiteSpec.Cli.Design.DesignCheckCommand.Run(args);
}
