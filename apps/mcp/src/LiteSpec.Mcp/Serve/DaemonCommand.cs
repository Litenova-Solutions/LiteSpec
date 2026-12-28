using System.Diagnostics;
using System.Globalization;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     Manages the resident background LiteSpec workspace daemon (<c>litespec daemon start|stop|status|run</c>)
///     that holds the parsed <see cref="ProjectModel" /> and findings snapshot hot in memory over
///     <see cref="ServeIpcServer" /> so <c>litespec check</c> and <c>litespec serve call</c> answer in
///     tens of milliseconds.
/// </summary>
/// <follows>litespec/core/agent#select-task-context</follows>
public static class DaemonCommand
{
    /// <summary>Default idle timeout in minutes before a background daemon exits cleanly.</summary>
    private const int DefaultIdleMinutes = 30;

    /// <summary>Usage text printed for help and argument errors.</summary>
    public const string Usage = """
        Usage:
          litespec daemon start [--root <consumer>] [--module <module>] [--idle-minutes <minutes>]
          litespec daemon status [--root <consumer>]
          litespec daemon stop [--root <consumer>]
          litespec daemon run [--root <consumer>] [--module <module>] [--idle-minutes <minutes>]

        Starts, inspects, or stops a resident LiteSpec workspace daemon backed by FileSystemWatcher
        and Unix domain sockets (or Windows named pipes) so 'litespec check' responds in milliseconds.
        """;

    /// <summary>Dispatches <c>litespec daemon &lt;subcommand&gt;</c>.</summary>
    /// <param name="args">Arguments after <c>daemon</c>.</param>
    /// <returns>Zero on success, one when stopped/failed, two on usage error.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0 || args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        var subcommand = args[0];
        var rest = args[1..];
        var parsed = CliArgs.Parse(rest, [], ["--root", "--module", "--idle-minutes"]);
        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        var idleMinutes = DefaultIdleMinutes;
        if (parsed.Value("--idle-minutes") is { Length: > 0 } idleText)
        {
            if (!int.TryParse(idleText, NumberStyles.Integer, CultureInfo.InvariantCulture, out idleMinutes) || idleMinutes < 1)
            {
                return CommandFailure.UsageError("--idle-minutes must be a positive integer.", Usage, json: false);
            }
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);
        if (config is null)
        {
            return openExit;
        }

        var onlyModule = parsed.Value("--module");

        return subcommand switch
        {
            "start" => StartDaemon(config.Root, onlyModule, idleMinutes),
            "status" => StatusDaemon(config.Root),
            "stop" => StopDaemon(config.Root),
            "run" => RunForeground(config, onlyModule, idleMinutes),
            _ => CommandFailure.UsageError($"Unknown daemon subcommand '{subcommand}'.", Usage, json: false),
        };
    }

    /// <summary>Starts a detached background daemon when none is running for <paramref name="root" />.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="onlyModule">Optional module scope.</param>
    /// <param name="idleMinutes">Idle timeout in minutes.</param>
    /// <returns>Zero when running; one when startup timed out.</returns>
    private static int StartDaemon(string root, string? onlyModule, int idleMinutes)
    {
        if (ServeIpcServer.TryPing(root, out var existingInfo, out var existingEndpoint))
        {
            CliHost.Out.WriteLine($"LiteSpec daemon already running ({existingInfo}, {existingEndpoint}).");
            return 0;
        }

        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            CliHost.Error.WriteLine("Could not resolve current LiteSpec executable path.");
            return 1;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = processPath,
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardInput = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false,
            CreateNoWindow = true,
        };

        var fileName = Path.GetFileNameWithoutExtension(processPath);
        if (fileName.Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            var entryDll = Environment.GetCommandLineArgs().FirstOrDefault();
            if (string.IsNullOrWhiteSpace(entryDll) || !entryDll.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                CliHost.Error.WriteLine("Could not resolve entry assembly for dotnet host.");
                return 1;
            }

            startInfo.ArgumentList.Add(entryDll);
        }

        startInfo.ArgumentList.Add("daemon");
        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add("--root");
        startInfo.ArgumentList.Add(root);
        startInfo.ArgumentList.Add("--idle-minutes");
        startInfo.ArgumentList.Add(idleMinutes.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(onlyModule))
        {
            startInfo.ArgumentList.Add("--module");
            startInfo.ArgumentList.Add(onlyModule);
        }

        using var child = Process.Start(startInfo);
        if (child is null)
        {
            CliHost.Error.WriteLine("Failed to spawn LiteSpec daemon process.");
            return 1;
        }

        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(30))
        {
            if (child.HasExited)
            {
                CliHost.Error.WriteLine($"LiteSpec daemon exited prematurely with code {child.ExitCode}.");
                return 1;
            }

            if (ServeIpcServer.TryPing(root, out var info, out var endpoint))
            {
                CliHost.Out.WriteLine($"LiteSpec daemon started ({info}, {endpoint}, ready in {deadline.ElapsedMilliseconds} ms).");
                return 0;
            }

            Thread.Sleep(50);
        }

        CliHost.Error.WriteLine("Timed out waiting for LiteSpec daemon to become ready.");
        return 1;
    }

    /// <summary>Prints whether a daemon is currently listening for <paramref name="root" />.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <returns>Zero when running; one when stopped.</returns>
    private static int StatusDaemon(string root)
    {
        if (ServeIpcServer.TryPing(root, out var info, out var endpoint))
        {
            CliHost.Out.WriteLine($"running ({info}, {endpoint})");
            return 0;
        }

        CliHost.Out.WriteLine("stopped");
        return 1;
    }

    /// <summary>Stops a running daemon for <paramref name="root" />.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <returns>Zero when stopped or already stopped.</returns>
    private static int StopDaemon(string root)
    {
        if (!ServeIpcServer.TryShutdown(root))
        {
            CliHost.Out.WriteLine("LiteSpec daemon is not running.");
            return 0;
        }

        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(5))
        {
            if (!ServeIpcServer.TryPing(root, out _, out _))
            {
                CliHost.Out.WriteLine("LiteSpec daemon stopped.");
                return 0;
            }

            Thread.Sleep(50);
        }

        CliHost.Out.WriteLine("LiteSpec daemon shutdown requested.");
        return 0;
    }

    /// <summary>Runs the warm model and IPC server in the foreground until shutdown or idle expiry.</summary>
    /// <param name="config">The loaded consumer configuration.</param>
    /// <param name="onlyModule">Optional module scope.</param>
    /// <param name="idleMinutes">Idle timeout in minutes.</param>
    /// <returns>Zero on clean shutdown.</returns>
    private static int RunForeground(ConsumerConfig config, string? onlyModule, int idleMinutes)
    {
        using var shutdown = new ManualResetEventSlim(false);
        ConsoleCancelEventHandler cancelHandler = (_, e) =>
        {
            e.Cancel = true;
            shutdown.Set();
        };
        Console.CancelKeyPress += cancelHandler;

        try
        {
            using var model = new ServeModel(config, onlyModule);
            using var ipc = ServeIpcServer.Start(model, shutdown.Set);
            var idleTimeout = TimeSpan.FromMinutes(idleMinutes);

            while (!shutdown.Wait(TimeSpan.FromSeconds(5)))
            {
                var lastTicks = ipc.LastActivityTicks;
                if (DateTime.UtcNow - new DateTime(lastTicks, DateTimeKind.Utc) >= idleTimeout)
                {
                    break;
                }
            }

            return 0;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }
}
