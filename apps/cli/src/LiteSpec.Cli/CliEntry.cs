using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Audit.Semantic;
using LiteSpec.Cli.Book;
using LiteSpec.Cli.Design;
using LiteSpec.Cli.Explore;
using LiteSpec.Cli.Hook;
using LiteSpec.Cli.Init;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.PlanWaves;
using LiteSpec.Cli.RecordEditing;
using LiteSpec.Cli.Rules;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Verify.Adversarial;
using LiteSpec.Cli.Verify.Persistence;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Cli.Verify.Production;
using LiteSpec.Standards;

namespace LiteSpec.Cli;

/// <summary>The command dispatch: one command line in, one exit code out, for the executable and for in-process runs.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static partial class CliEntry
{
    /// <summary>The usage text the CLI prints for help and for a missing command.</summary>
    const string Usage = """
        Usage: litespec <command> [options]

        Commands in a consumer repository:
          init      Write .litespec/project.yaml and optional starter from a preset.
          record    Create, rename, query, inspect edges, or list rules for records (new|rename|query|edges|rules).
          sync      Format records, render derived files, generate sealed code, write AGENTS.md and .agents/rules/, or scaffold a slice (--check, --clients, --module <module>, --kind <kind>, --scaffold <id>).
          check     Run the closed-world static gate: schema, graph, placement, design smells, sync freshness, waivers, and prose review (--since <ref>, --review).
          plan      Generate a disjoint plan-compile wave ledger from the model graph, findings, or diff (--format ledger, --from-findings <path>, --since <ref>).
          verify    Run full factory verification by default, or one lane (--probes, --adversarial, --persistence, --production, --ui, --explore).
          ui        Manage UI registry items (registry list|show|add|diff|upgrade).
          book      Generate the project book from the records.
          serve     Serve the warm project model over MCP or call a warm tool (serve call).

        Harness callback:
          hook      Run the agent harness hooks for one edit or the stop.

        Run 'litespec <command> --help' for a command's options.
        'litespec --version' prints the LiteSpec release this tool ships in.
        """;

    /// <summary>The usage text printed for <c>litespec record</c>.</summary>
    const string RecordUsage = """
        Usage: litespec record <subcommand> [options]

        Subcommands:
          new       Scaffold a record page and reserve its identifier.
          rename    Rename a record identifier and rewrite every link.
          query     Inspect a record by id, search text, or list records by type.
          edges     List the cross-module and system dependency edges from the records.
          rules     List the provisions that govern a path or record.

        Run 'litespec record <subcommand> --help' for subcommand options.
        """;

    /// <summary>The usage text printed for <c>litespec check</c>.</summary>
    const string CheckUsage = """
        Usage: litespec check [--root <consumer>] [--format json] [--release] [--since <ref>] [--changed [<ref>]] [--module <module>] [--only-paths <paths...>] [--record-proof] [--review] [--intent] [--design] [--strict] [--semantic] [--verbose] [--help]

        Runs the closed-world static gate: schema, graph, placement whitelists, sync freshness, waivers, and code traceability.
        With --review it reports prose quality findings (level R) and intent provenance advisories.
        With --design it runs the pre-code specification-smell gate and projected sync readiness.
        With --semantic it writes the semantic review packets for changed use cases since --since <ref>.

        Exit codes: 0 no open blocking finding, 1 an open blocking finding, 2 usage error or unreadable record, 3 no blocking finding but incomplete inspection.
        """;

    /// <summary>Runs the command the first argument names.</summary>
    /// <param name="args">The command line.</param>
    /// <returns>The command's exit code.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            CliHost.Error.WriteLine(Usage);
            return 2;
        }

        var rest = args[1..];

        return CommandFailure.Run(
            () => args[0] switch
            {
                "--help" or "-h" or "help" => Help(),
                "--version" => Version(),
                "init" => InitCommand.Run(rest),
                "record" => Record(rest),
                "sync" => SyncCommand.Run(rest),
                "check" => Check(rest),
                "plan" => PlanCommand.Run(rest),
                "verify" => Verify(rest),
                "ui" => UiCommand.Run(rest),
                "book" => BookCommand.Run(rest),
                "serve" => ServeCommand.Run(rest),
                "hook" => HookCommand.Run(rest),
                _ => Unknown(args[0]),
            },
            args);
    }

    /// <summary>Runs one <c>litespec record</c> subcommand: new, rename, query, edges, or rules.</summary>
    /// <param name="args">The arguments after <c>record</c>.</param>
    /// <returns>The subcommand's exit code.</returns>
    static int Record(string[] args)
    {
        if (args.Length == 0)
        {
            CliHost.Error.WriteLine(RecordUsage);
            return 2;
        }

        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(RecordUsage);
            return 0;
        }

        var rest = args[1..];

        return args[0] switch
        {
            "new" => NewCommand.Run(rest),
            "rename" => RenameCommand.Run(rest),
            "query" => ModelCommand.Run(["query", .. rest]),
            "edges" => ModelCommand.Run(["edges", .. rest]),
            "rules" => RulesCommand.Run(rest),
            _ => CommandFailure.UsageError($"Unknown record subcommand '{args[0]}'.", RecordUsage, json: false),
        };
    }

    /// <summary>Runs <c>litespec check</c>, dispatching --review, --design, --semantic, or the full closed-world static check.</summary>
    /// <param name="args">The arguments after <c>check</c>.</param>
    /// <returns>The check exit code.</returns>
    static int Check(string[] args)
    {
        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(CheckUsage);
            return 0;
        }

        if (args.Contains("--review", StringComparer.Ordinal))
        {
            return ModelCommand.Run(["review", .. WithoutFlag(args, "--review")]);
        }

        if (args.Contains("--design", StringComparer.Ordinal))
        {
            return DesignCheckCommand.Run(["check", .. WithoutFlag(args, "--design")]);
        }

        if (args.Contains("--semantic", StringComparer.Ordinal))
        {
            return SemanticCommand.Run(WithoutFlag(args, "--semantic"));
        }

        return ModelCommand.Run(["check", .. args]);
    }

    /// <summary>
    ///     Runs <c>litespec verify</c>: full factory verification by default, or one named lane
    ///     (--probes, --adversarial, --persistence, --production, --ui, or --explore).
    /// </summary>
    /// <param name="args">The arguments after <c>verify</c>.</param>
    /// <returns>The command's exit code.</returns>
    static int Verify(string[] args) => args switch
    {
        _ when args.Contains("--probes", StringComparer.Ordinal) => VerifyCommand.Run(WithoutFlag(args, "--probes")),
        _ when args.Contains("--adversarial", StringComparer.Ordinal) => AdversarialCommand.Run(args),
        _ when args.Contains("--persistence", StringComparer.Ordinal) => PersistenceCompatCommand.Run(WithoutFlag(args, "--persistence")),
        _ when args.Contains("--production", StringComparer.Ordinal) => ProductionSmokeCommand.Run(WithoutFlag(args, "--production")),
        _ when args.Contains("--ui", StringComparer.Ordinal) => AuditCommand.Run(WithoutFlag(args, "--ui")),
        _ when args.Contains("--explore", StringComparer.Ordinal) => ExploreCommand.Run(WithoutFlag(args, "--explore")),
        _ => DispatchFullVerify(args),
    };

    /// <summary>Returns <paramref name="args"/> with every occurrence of <paramref name="flag"/> removed.</summary>
    /// <param name="args">The argument list.</param>
    /// <param name="flag">The selector flag to strip before forwarding to the lane command.</param>
    /// <returns>The remaining arguments.</returns>
    static string[] WithoutFlag(string[] args, string flag) =>
        [.. args.Where(arg => !string.Equals(arg, flag, StringComparison.Ordinal))];

    /// <summary>Dispatches full verification to its linked command implementation.</summary>
    /// <param name="args">The full-verify command arguments.</param>
    /// <returns>The exit code, or 2 when the full-verify implementation is not linked.</returns>
    static int DispatchFullVerify(string[] args)
    {
        int? exitCode = null;
        RunFullVerify(args, ref exitCode);
        return exitCode ?? CommandFailure.Fail("Full verification command is not linked.", json: false, code: 2);
    }

    /// <summary>Runs the full verification orchestrator when linked.</summary>
    /// <param name="args">The full-verify command arguments.</param>
    /// <param name="exitCode">The exit code populated by the linked implementation.</param>
    static partial void RunFullVerify(string[] args, ref int? exitCode);

    /// <summary>Prints the usage text.</summary>
    /// <returns>Exit code 0.</returns>
    static int Help()
    {
        CliHost.Out.WriteLine(Usage);
        return 0;
    }

    /// <summary>Prints the LiteSpec package version this tool ships as, with a release candidate's suffix.</summary>
    /// <returns>Exit code 0.</returns>
    static int Version()
    {
        CliHost.Out.WriteLine(LiteSpecHome.Version is { } release ? ReleaseVersion.PackageOf(release) : "unknown");
        return 0;
    }

    /// <summary>Reports a command the CLI does not have.</summary>
    /// <param name="command">The unknown command name.</param>
    /// <returns>The usage error exit code.</returns>
    static int Unknown(string command) =>
        CommandFailure.UsageError($"Unknown command '{command}'.", Usage, json: false);
}
