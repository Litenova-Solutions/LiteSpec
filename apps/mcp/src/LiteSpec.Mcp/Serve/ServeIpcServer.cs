using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Hook;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Consumer;
using LiteSpec.CommandLine;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     The local IPC endpoint a warm serve session listens on, and the client side the
///     hook commands and the <c>serve call</c> bridge use to reach it: one JSON line in
///     and one JSON line out per connection, with up to
///     <see cref="MaxConcurrentConnections"/> connections handled at once on the thread
///     pool against the published warm snapshot. On Linux and macOS the session listens on a Unix domain socket in
///     the operating system temp folder keyed by a SHA-256 hash of the consumer root,
///     and on the workspace socket at <c>.litespec/.serve.sock</c>; on Windows it
///     listens on the named pipe <c>\\.\pipe\litespec-serve-&lt;hash&gt;</c>. A startup
///     that finds a socket file replaces it when nothing answers and leaves a live
///     listener alone, and a clean shutdown deletes the socket files it bound. When
///     no session listens, the client call fails and the hook runs its cold path.
/// </summary>
/// <follows>litespec/core/agent#select-task-context</follows>
sealed class ServeIpcServer : IDisposable
{
    /// <summary>The connect timeout for a warm request, in milliseconds, after which the caller falls back to the cold path.</summary>
    internal const int ConnectTimeoutMs = 2000;

    /// <summary>The response timeout for a warm request, in milliseconds, after which the caller falls back to the cold path.</summary>
    internal const int IoTimeoutMs = 5000;

    /// <summary>
    ///     The response timeout for a warm tool call, in milliseconds. A tool call can run live
    ///     verify execution for a minute or more while a hook request answers from cache in
    ///     milliseconds, so it waits far longer than <see cref="IoTimeoutMs"/> instead of
    ///     timing out, retrying on the second endpoint, and running the call again locally.
    /// </summary>
    internal const int ToolCallIoTimeoutMs = 300000;

    /// <summary>The most connections one server handles at once; further connections close at once and their callers fall back.</summary>
    internal const int MaxConcurrentConnections = 64;

    /// <summary>The probe timeout for a socket file a startup finds, in milliseconds.</summary>
    const int ProbeTimeoutMs = 250;

    /// <summary>The warm model the requests answer from.</summary>
    readonly ServeModel state;

    /// <summary>Bounds concurrent connection handling to <see cref="MaxConcurrentConnections"/>.</summary>
    readonly SemaphoreSlim connectionGate = new(MaxConcurrentConnections, MaxConcurrentConnections);

    /// <summary>Guards the listener, pipe, thread and bound-path lists. Request handling never takes it.</summary>
    readonly object gate = new();

    /// <summary>The listening sockets, closed on dispose.</summary>
    readonly List<Socket> listeners = [];

    /// <summary>The waiting named pipes, closed on dispose.</summary>
    readonly List<NamedPipeServerStream> pipes = [];

    /// <summary>The socket files this server bound, deleted on dispose.</summary>
    readonly List<string> boundPaths = [];

    /// <summary>The accept threads.</summary>
    readonly List<Thread> threads = [];

    /// <summary>Whether dispose ran.</summary>
    volatile bool disposed;

    /// <summary>UTC ticks of the most recent IPC request handled by this server.</summary>
    long lastActivityTicks = DateTime.UtcNow.Ticks;

    /// <summary>Optional callback invoked when a client sends a <c>shutdown</c> IPC request.</summary>
    readonly Action? onShutdownRequested;

    /// <summary>Initializes a new instance of the <see cref="ServeIpcServer"/> class over the warm model.</summary>
    /// <param name="state">The warm model the requests answer from.</param>
    /// <param name="onShutdownRequested">Optional callback triggered by a graceful shutdown request.</param>
    ServeIpcServer(ServeModel state, Action? onShutdownRequested = null)
    {
        this.state = state;
        this.onShutdownRequested = onShutdownRequested;
    }

    /// <summary>Gets the UTC ticks of the most recent IPC request handled by this server.</summary>
    internal long LastActivityTicks => Interlocked.Read(ref lastActivityTicks);

    /// <summary>Starts a server over the warm model on every endpoint it can bind; a session with no endpoint still serves its standard input.</summary>
    /// <param name="state">The warm model the requests answer from.</param>
    /// <param name="onShutdownRequested">Optional callback triggered when a client requests shutdown.</param>
    /// <returns>The started server, or a server with no listener when every endpoint was taken or could not be bound.</returns>
    internal static ServeIpcServer Start(ServeModel state, Action? onShutdownRequested = null)
    {
        var server = new ServeIpcServer(state, onShutdownRequested);
        server.Listen();
        return server;
    }

    /// <summary>The endpoints a session for the root listens on, the primary endpoint first.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The distinct endpoint paths or pipe names in try order.</returns>
    internal static IReadOnlyList<string> SocketPathsFor(string root)
    {
        var primary = SocketPathFor(root);
        var workspace = WorkspaceSocketPathFor(root);
        return string.Equals(primary, workspace, StringComparison.Ordinal) ? [primary] : [primary, workspace];
    }

    /// <summary>The primary endpoint for the root: the temp folder socket keyed by a SHA-256 hash of the root, or the named pipe on Windows.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The endpoint path, or the full named pipe path on Windows.</returns>
    internal static string SocketPathFor(string root)
    {
        if (OperatingSystem.IsWindows())
        {
            return @"\\.\pipe\litespec-serve-" + HashOf(root, 12);
        }

        return Path.Combine(Path.GetTempPath(), $"litespec-serve-{HashOf(root, 16)}.sock");
    }

    /// <summary>The workspace endpoint for the root: <c>.litespec/.serve.sock</c>, or the named pipe on Windows.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The endpoint path, or the full named pipe path on Windows.</returns>
    internal static string WorkspaceSocketPathFor(string root)
    {
        if (OperatingSystem.IsWindows())
        {
            return @"\\.\pipe\litespec-serve-" + HashOf(root, 12);
        }

        return Path.Combine(FullPath(root), ".litespec", ".serve.sock");
    }

    /// <summary>The named pipe name for the root, without the device prefix.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The pipe name keyed by a SHA-256 hash of the root.</returns>
    static string PipeNameFor(string root) => "litespec-serve-" + HashOf(root, 12);

    /// <summary>Starts listening on every endpoint for the warm model root that is free.</summary>
    void Listen()
    {
        if (OperatingSystem.IsWindows())
        {
            var pipeName = PipeNameFor(state.Config.Root);
            StartThread(() => PipeLoop(pipeName));
            return;
        }

        foreach (var path in SocketPathsFor(state.Config.Root))
        {
            if (BindUnix(path) is { } listener)
            {
                lock (gate)
                {
                    listeners.Add(listener);
                    boundPaths.Add(path);
                }

                StartThread(() => AcceptLoop(listener));
            }
        }
    }

    /// <summary>Starts one background accept thread.</summary>
    /// <param name="body">The accept loop body.</param>
    void StartThread(ThreadStart body)
    {
        var thread = new Thread(body) { IsBackground = true, Name = "litespec-serve-ipc" };
        lock (gate)
        {
            threads.Add(thread);
        }

        thread.Start();
    }

    /// <summary>Binds one Unix domain socket endpoint, replacing a stale socket file and leaving a live listener alone.</summary>
    /// <param name="path">The socket file path.</param>
    /// <returns>The listening socket, or null when a live session owns the endpoint or it cannot be bound.</returns>
    static Socket? BindUnix(string path)
    {
        try
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(path));

            if (folder is { Length: > 0 })
            {
                Directory.CreateDirectory(folder);
            }

            if (File.Exists(path))
            {
                if (IsLiveUnix(path))
                {
                    return null;
                }

                File.Delete(path);
            }

            var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

            try
            {
                listener.Bind(new UnixDomainSocketEndPoint(path));
                listener.Listen(MaxConcurrentConnections);
            }
            catch
            {
                listener.Dispose();
                throw;
            }

            return listener;
        }
        catch (Exception exception) when (exception is SocketException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Whether a listener answers on the socket file: a live session owns it, a stale file answers nothing.</summary>
    /// <param name="path">The socket file path.</param>
    /// <returns>True when a connection completes or the endpoint stays busy, false when nothing listens.</returns>
    static bool IsLiveUnix(string path)
    {
        try
        {
            using var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            var pending = probe.BeginConnect(new UnixDomainSocketEndPoint(path), null, null);

            if (!pending.AsyncWaitHandle.WaitOne(ProbeTimeoutMs))
            {
                return true;
            }

            probe.EndConnect(pending);
            return true;
        }
        catch (Exception exception) when (exception is SocketException or IOException or NotSupportedException or ArgumentException or ObjectDisposedException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Accepts connections on one Unix socket until the server is disposed. Each accepted
    ///     connection runs on the thread pool, bounded by the connection semaphore, so a slow
    ///     request never blocks the accept loop or the connections behind it.
    /// </summary>
    /// <param name="listener">The listening socket.</param>
    void AcceptLoop(Socket listener)
    {
        while (!disposed)
        {
            Socket client;

            try
            {
                client = listener.Accept();
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException or IOException)
            {
                return;
            }

            bool acquired;

            try
            {
                acquired = connectionGate.Wait(0);
            }
            catch (ObjectDisposedException)
            {
                client.Dispose();
                return;
            }

            if (!acquired)
            {
                client.Dispose();
                continue;
            }

            _ = Task.Run(() =>
            {
                try
                {
                    using var stream = new NetworkStream(client, ownsSocket: true);
                    HandleConnection(stream);
                }
                catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException or InvalidOperationException or NullReferenceException)
                {
                    // A connection that fails mid-request answers nothing; the next connection still runs.
                }
                finally
                {
                    ReleaseConnectionGate();
                }
            });
        }
    }

    /// <summary>
    ///     Creates named pipe instances until the server is disposed. Each instance waits for
    ///     and handles its connection on the thread pool, bounded by the connection semaphore,
    ///     so pipe connections run concurrently like socket connections.
    /// </summary>
    /// <param name="pipeName">The pipe name without the device prefix.</param>
    void PipeLoop(string pipeName)
    {
        while (!disposed)
        {
            try
            {
                connectionGate.Wait();
            }
            catch (ObjectDisposedException)
            {
                return;
            }

            NamedPipeServerStream pipe;

            try
            {
                pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, MaxConcurrentConnections, PipeTransmissionMode.Byte, PipeOptions.None);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or ObjectDisposedException)
            {
                ReleaseConnectionGate();
                return;
            }

            lock (gate)
            {
                pipes.Add(pipe);
            }

            _ = Task.Run(() =>
            {
                try
                {
                    if (!disposed)
                    {
                        pipe.WaitForConnection();
                        HandleConnection(pipe);
                    }
                }
                catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException or NullReferenceException)
                {
                    // A connection that fails mid-request answers nothing; the next connection still runs.
                }
                finally
                {
                    lock (gate)
                    {
                        pipes.Remove(pipe);
                    }

                    pipe.Dispose();
                    ReleaseConnectionGate();
                }
            });
        }
    }

    /// <summary>Releases one connection slot, ignoring a server that is already disposed.</summary>
    void ReleaseConnectionGate()
    {
        try
        {
            connectionGate.Release();
        }
        catch (ObjectDisposedException)
        {
            // Dispose already closed the semaphore; the slot needs no release.
        }
    }

    /// <summary>Reads one request line from a connection, answers it, and closes the connection.</summary>
    /// <param name="stream">The connection stream.</param>
    void HandleConnection(Stream stream)
    {
        string? line;

        try
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            line = reader.ReadLine();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        var response = HandleRequestLine(line);

        try
        {
            using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.WriteLine(response);
            writer.Flush();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The caller timed out or went away; the cold path answers instead.
        }
    }

    /// <summary>Handles one warm request line against the warm model and projects the one-line JSON response.</summary>
    /// <param name="line">The request line, one JSON object.</param>
    /// <returns>The response line: ok, the exit code the hook would return cold, and the output text.</returns>
    string HandleRequestLine(string line)
    {
        JsonObject request;

        try
        {
            if (JsonNode.Parse(line) is not JsonObject parsed)
            {
                return Response(false, 2, "The warm request is not a JSON object.");
            }

            request = parsed;
        }
        catch (JsonException)
        {
            return Response(false, 2, "The warm request is not JSON.");
        }

        var op = StringOf(request["op"]);
        var paths = PathsOf(request["paths"]);
        Interlocked.Exchange(ref lastActivityTicks, DateTime.UtcNow.Ticks);

        try
        {
            if (op == "ping")
            {
                return Response(true, 0, $"pid={Environment.ProcessId}");
            }

            if (op == "shutdown")
            {
                onShutdownRequested?.Invoke();
                return Response(true, 0, "shutting down");
            }

            if (op == "tool-call")
            {
                return HandleToolCall(request);
            }

            if (op == "check")
            {
                return HandleCheckRequest(request);
            }

            state.EnsureFresh();

            if (state.ReloadError.Length > 0)
            {
                return Response(false, 2, $"Reload failed: {state.ReloadError}");
            }

            var snapshot = state.CurrentSnapshot;

            var (exitCode, output) = op switch
            {
                "post-edit" => paths.Count == 0
                    ? (0, "")
                    : HookCommand.WarmPostEditOutput(state.Config, snapshot.Model, snapshot.Findings, snapshot.Covered, paths[0]),
                "pre-stop" => HookCommand.WarmPreStopOutput(state.Config, snapshot.Model, snapshot.Findings, snapshot.Covered, paths),
                _ => (2, $"Unknown warm request op '{op}'."),
            };

            return Response(op is "post-edit" or "pre-stop", exitCode, output);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or FailFast or NullReferenceException)
        {
            return op == "tool-call" ? ToolCallResponse(false, true, exception.Message) : Response(false, 2, exception.Message);
        }
    }

    /// <summary>
    ///     Handles one tool-call request against the warm snapshot: calls the named MCP tool
    ///     and answers ok with the tool text and its error flag. An unknown tool answers not-ok
    ///     with the error flag set, so the client falls back to its local model.
    /// </summary>
    /// <param name="request">The request object, naming the tool and its arguments.</param>
    /// <returns>The response line: ok, isError, and the tool output text.</returns>
    string HandleToolCall(JsonObject request)
    {
        var tool = StringOf(request["tool"]);
        var args = request["args"] as JsonObject;
        var result = ServeTools.Call(state, tool, args);

        if (result is null)
        {
            return ToolCallResponse(false, true, $"Unknown tool '{tool}'.");
        }

        ToolResultOf(result, out var text, out var isError);
        return ToolCallResponse(true, isError, text);
    }

    /// <summary>
    ///     Handles one check request against the warm snapshot: verifies snapshot
    ///     freshness (rebuilding only when a watched change arrived, through the same
    ///     settle-window path the hook requests take), then renders the exact check
    ///     output and exit code the cold check would print for the named options.
    ///     A <c>--changed</c> scope and a <c>--no-semantic-compile</c> build are not
    ///     modes the published snapshot was built in, so those requests answer not-ok
    ///     and the caller runs its cold path, which reproduces them exactly. The same
    ///     not-ok fallback covers a request for another root, an unknown format, tier
    ///     or grouping, and a failed reload.
    /// </summary>
    /// <param name="request">The request object naming the root and the check options.</param>
    /// <returns>The response line: ok, the exit code the check returns, and the rendered output text.</returns>
    string HandleCheckRequest(JsonObject request)
    {
        var format = StringOf(request["format"]);

        if (format.Length == 0)
        {
            format = "text";
        }

        if (format is not ("text" or "json"))
        {
            return Response(false, 2, $"Unknown check format '{format}'.");
        }

        if (BoolOf(request["changed"]))
        {
            return Response(false, 2, "A changed-files scope needs a cold check build.");
        }

        if (BoolOf(request["noSemanticCompile"]))
        {
            return Response(false, 2, "A no-semantic-compile build needs a cold check build.");
        }

        var requestRoot = StringOf(request["root"]);

        if (requestRoot.Length > 0
            && !string.Equals(FullPath(requestRoot), FullPath(state.Config.Root), StringComparison.OrdinalIgnoreCase))
        {
            return Response(false, 2, "The check request names another consumer root.");
        }

        var tier = NullableStringOf(request["tier"]);
        var groupBy = NullableStringOf(request["groupBy"]);

        if ((tier is not null && tier is not ("G" or "S" or "P"))
            || (groupBy is not null && groupBy is not "root-cause"))
        {
            return Response(false, 2, "The check request names an unknown tier or grouping.");
        }

        var requestModule = NullableStringOf(request["module"]);
        if (state.OnlyModule is { Length: > 0 } daemonModule
            && (requestModule is null || !ModelOptions.ModuleMatches(requestModule, daemonModule)))
        {
            return Response(false, 2, $"Warm daemon is scoped to module '{daemonModule}'.");
        }

        state.EnsureFresh();

        if (state.ReloadError.Length > 0)
        {
            return Response(false, 2, $"Reload failed: {state.ReloadError}");
        }

        var snapshot = state.CurrentSnapshot;
        var answered = ModelCommand.TryWarmCheckOutput(
            snapshot.Config,
            snapshot.Model,
            snapshot.Findings,
            snapshot.Covered,
            BoolOf(request["release"]),
            format == "json",
            NullableStringOf(request["module"]),
            PathsOf(request["onlyPaths"]),
            tier,
            BoolOf(request["brief"]),
            groupBy,
            out var exitCode,
            out var output);

        return answered
            ? Response(true, exitCode, output)
            : Response(false, 2, "The warm snapshot cannot render this check; run the cold path.");
    }

    /// <summary>Sends one warm request to the session listening for the root, when one answers.</summary>
    /// <param name="root">The consumer root the session serves.</param>
    /// <param name="op">The warm operation: post-edit or pre-stop.</param>
    /// <param name="paths">The paths the operation reads, as the cold path names them.</param>
    /// <param name="exitCode">The exit code the warm session answered, when it answered.</param>
    /// <param name="output">The output text the warm session answered, when it answered.</param>
    /// <returns>True when a session answered ok; false when every endpoint failed, answered not-ok, or answered off-protocol, and the caller runs cold.</returns>
    internal static bool TryWarmRequest(string root, string op, IReadOnlyList<string> paths, out int exitCode, out string output)
    {
        exitCode = 2;
        output = "";

        var array = new JsonArray();

        foreach (var path in paths)
        {
            if (JsonValue.Create(path) is JsonNode value)
            {
                array.Add(value);
            }
        }

        var requestLine = new JsonObject { ["op"] = op, ["paths"] = array }.ToJsonString();

        foreach (var endpoint in SocketPathsFor(root))
        {
            string? line;

            try
            {
                line = Exchange(endpoint, requestLine, IoTimeoutMs);
            }
            catch (Exception exception) when (exception is IOException or SocketException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or ObjectDisposedException)
            {
                continue;
            }

            if (line is null)
            {
                continue;
            }

            try
            {
                if (JsonNode.Parse(line) is not JsonObject response)
                {
                    return false;
                }

                if (response["ok"] is not JsonValue okValue || !okValue.TryGetValue<bool>(out var ok) || !ok)
                {
                    return false;
                }

                exitCode = response["exitCode"] is JsonValue code && code.TryGetValue<int>(out var parsed) ? parsed : 2;
                output = StringOf(response["output"]);
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Probes whether a warm serve/daemon session is listening for <paramref name="root" />.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="info">Receives the daemon response info (such as <c>pid=...</c>).</param>
    /// <param name="endpointUsed">Receives the socket or pipe path that answered.</param>
    /// <returns>True when a live daemon answered; otherwise false.</returns>
    internal static bool TryPing(string root, out string info, out string endpointUsed)
    {
        info = string.Empty;
        endpointUsed = string.Empty;
        var requestLine = new JsonObject { ["op"] = "ping", ["root"] = FullPath(root) }.ToJsonString();

        foreach (var endpoint in SocketPathsFor(root))
        {
            try
            {
                var line = Exchange(endpoint, requestLine, ProbeTimeoutMs);
                if (line is not null
                    && JsonNode.Parse(line) is JsonObject response
                    && response["ok"] is JsonValue okVal
                    && okVal.TryGetValue<bool>(out var ok)
                    && ok)
                {
                    info = StringOf(response["output"]);
                    endpointUsed = endpoint;
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException or SocketException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or ObjectDisposedException or JsonException)
            {
                continue;
            }
        }

        return false;
    }

    /// <summary>Requests graceful shutdown of a running daemon for <paramref name="root" />.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <returns>True when a running daemon acknowledged shutdown; otherwise false.</returns>
    internal static bool TryShutdown(string root)
    {
        var requestLine = new JsonObject { ["op"] = "shutdown", ["root"] = FullPath(root) }.ToJsonString();

        foreach (var endpoint in SocketPathsFor(root))
        {
            try
            {
                var line = Exchange(endpoint, requestLine, ConnectTimeoutMs);
                if (line is not null
                    && JsonNode.Parse(line) is JsonObject response
                    && response["ok"] is JsonValue okVal
                    && okVal.TryGetValue<bool>(out var ok)
                    && ok)
                {
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException or SocketException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or ObjectDisposedException or JsonException)
            {
                continue;
            }
        }

        return false;
    }

    /// <summary>
    ///     Runs one check request against a warm serve session for the root.
    ///     The request fields name the check options (<c>release</c>, <c>format</c>,
    ///     <c>changed</c>, <c>changedBase</c>, <c>module</c>, <c>onlyPaths</c>, <c>tier</c>,
    ///     <c>brief</c>, <c>groupBy</c> and <c>noSemanticCompile</c>); this method adds the
    ///     <c>check</c> operation and the root. When no session listens, the connect is
    ///     refused at once, so a cold run pays only the failed connect; when every
    ///     endpoint fails, answers not-ok, answers off-protocol, or times out, the
    ///     caller runs its cold check path with no error of its own.
    /// </summary>
    /// <param name="root">The consumer root the session serves.</param>
    /// <param name="checkArgs">The check option fields, without the operation or the root.</param>
    /// <param name="exitCode">The exit code the warm session answered, when it answered ok.</param>
    /// <param name="output">The rendered output text the warm session answered, when it answered ok.</param>
    /// <returns>True when a session answered ok; false when the caller must run the cold check.</returns>
    internal static bool TryWarmCheck(string root, JsonObject checkArgs, out int exitCode, out string output)
    {
        exitCode = 2;
        output = "";

        var request = checkArgs.DeepClone().AsObject();
        request["op"] = "check";
        request["root"] = FullPath(root);
        var requestLine = request.ToJsonString();

        foreach (var endpoint in SocketPathsFor(root))
        {
            string? line;

            try
            {
                line = Exchange(endpoint, requestLine, IoTimeoutMs);
            }
            catch (Exception exception) when (exception is IOException or SocketException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or ObjectDisposedException)
            {
                continue;
            }

            if (line is null)
            {
                continue;
            }

            try
            {
                if (JsonNode.Parse(line) is not JsonObject response)
                {
                    continue;
                }

                if (response["ok"] is not JsonValue okValue || !okValue.TryGetValue<bool>(out var ok) || !ok)
                {
                    continue;
                }

                exitCode = response["exitCode"] is JsonValue code && code.TryGetValue<int>(out var parsed) ? parsed : 2;
                output = StringOf(response["output"]);
                return true;
            }
            catch (JsonException)
            {
                continue;
            }
        }

        return false;
    }

    /// <summary>
    ///     Calls one MCP tool for the root: over the warm IPC socket when a session answers,
    ///     else against a one-shot local warm model built for the call alone. See the verbose
    ///     overload for the fallback note.
    /// </summary>
    /// <param name="root">The consumer root the tool runs against.</param>
    /// <param name="toolName">The MCP tool name.</param>
    /// <param name="args">The tool arguments, or null when the call names none.</param>
    /// <param name="text">The tool output text, when a result was produced.</param>
    /// <param name="isError">Whether the tool reported an error.</param>
    /// <returns>True when a warm session or the local fallback produced a result; false when the consumer cannot be read or the local model cannot be built.</returns>
    internal static bool TryCallTool(string root, string toolName, JsonObject? args, out string text, out bool isError) =>
        TryCallTool(root, toolName, args, verbose: false, out text, out isError);

    /// <summary>
    ///     Calls one MCP tool for the root: over the warm IPC socket when a session answers,
    ///     else against a one-shot local warm model built for the call alone. When no session
    ///     answers and <paramref name="verbose"/> is true, the fallback writes one note to
    ///     standard error; without verbose the fallback is silent.
    /// </summary>
    /// <param name="root">The consumer root the tool runs against.</param>
    /// <param name="toolName">The MCP tool name.</param>
    /// <param name="args">The tool arguments, or null when the call names none.</param>
    /// <param name="verbose">Whether the local fallback states itself on standard error.</param>
    /// <param name="text">The tool output text, when a result was produced.</param>
    /// <param name="isError">Whether the tool reported an error.</param>
    /// <returns>True when a warm session or the local fallback produced a result; false when the consumer cannot be read or the local model cannot be built.</returns>
    internal static bool TryCallTool(string root, string toolName, JsonObject? args, bool verbose, out string text, out bool isError)
    {
        text = "";
        isError = false;

        var requestLine = new JsonObject
        {
            ["op"] = "tool-call",
            ["tool"] = toolName,
            ["args"] = args is null ? null : args.DeepClone(),
        }.ToJsonString();

        foreach (var endpoint in SocketPathsFor(root))
        {
            string? line;

            try
            {
                line = Exchange(endpoint, requestLine, ToolCallIoTimeoutMs);
            }
            catch (Exception exception) when (exception is IOException or SocketException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or ObjectDisposedException)
            {
                continue;
            }

            if (line is null)
            {
                continue;
            }

            try
            {
                if (JsonNode.Parse(line) is not JsonObject response)
                {
                    continue;
                }

                if (response["ok"] is not JsonValue okValue || !okValue.TryGetValue<bool>(out var ok) || !ok)
                {
                    continue;
                }

                text = StringOf(response["text"]);
                isError = BoolOf(response["isError"]);
                return true;
            }
            catch (JsonException)
            {
                continue;
            }
        }

        if (verbose)
        {
            CliHost.Error.WriteLine($"No warm serve session answers for '{FullPath(root)}'; running '{toolName}' against a one-shot local model.");
        }

        return CallToolLocally(root, toolName, args, out text, out isError);
    }

    /// <summary>Calls one tool against a one-shot local warm model for the root, disposed when the call returns.</summary>
    /// <param name="root">The consumer root, or a folder under it the consumer root is found from.</param>
    /// <param name="toolName">The MCP tool name.</param>
    /// <param name="args">The tool arguments, or null when the call names none.</param>
    /// <param name="text">The tool output text, when a result was produced.</param>
    /// <param name="isError">Whether the tool reported an error, or the local call failed.</param>
    /// <returns>True when the local model produced a result, including a tool error; false when the consumer cannot be read or the model cannot be built.</returns>
    static bool CallToolLocally(string root, string toolName, JsonObject? args, out string text, out bool isError)
    {
        text = "";
        isError = true;

        var config = ConsumerRoot.Open(root, json: false, out _);

        if (config is null)
        {
            return false;
        }

        try
        {
            using var local = new ServeModel(config);
            var result = ServeTools.Call(local, toolName, args);

            if (result is null)
            {
                text = $"Unknown tool '{toolName}'.";
                return true;
            }

            ToolResultOf(result, out text, out isError);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or FailFast)
        {
            text = exception.Message;
            return false;
        }
    }

    /// <summary>
    ///     Runs the <c>litespec serve call &lt;tool-name&gt; [--root &lt;dir&gt;] [--args &lt;json&gt;] [--verbose]</c>
    ///     bridge: prints the tool text on standard output and answers 0 on success, 1 when the
    ///     tool reported an error, and 2 on a usage error or an unreadable consumer.
    /// </summary>
    /// <param name="args">The arguments after <c>call</c>.</param>
    /// <returns>The exit code the serve command returns for the call.</returns>
    internal static int CallToolCli(string[] args)
    {
        var parsed = CliArgs.Parse(args, ["--verbose"], ["--root", "--args"], maxPositionals: 1);

        if (parsed.Help)
        {
            CliHost.Out.WriteLine(ServeCommand.Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, ServeCommand.Usage, json: false);
        }

        if (parsed.Positionals.Count == 0)
        {
            return CommandFailure.UsageError("Missing tool name.", ServeCommand.Usage, json: false);
        }

        var toolName = parsed.Positionals[0];
        JsonObject? callArgs = null;

        if (parsed.Value("--args") is { } argsJson)
        {
            JsonNode? node;

            try
            {
                node = JsonNode.Parse(argsJson);
            }
            catch (JsonException)
            {
                return CommandFailure.Fail("--args is not JSON.", json: false, code: 2);
            }

            if (node is not JsonObject parsedArgs)
            {
                if (argsJson.Trim() == "null")
                {
                    callArgs = null;
                }
                else
                {
                    return CommandFailure.Fail("--args must be a JSON object.", json: false, code: 2);
                }
            }
            else
            {
                callArgs = parsedArgs;
            }
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var answered = TryCallTool(config.Root, toolName, callArgs, parsed.Has("--verbose"), out var text, out var isError);

        if (!answered)
        {
            if (text.Length > 0)
            {
                CliHost.Error.WriteLine(text);
            }

            return 2;
        }

        CliHost.Out.Write(text);

        if (text.Length == 0 || !text.EndsWith('\n'))
        {
            CliHost.Out.WriteLine();
        }

        return isError ? 1 : 0;
    }

    /// <summary>Writes one request line to an endpoint and reads the one-line response, waiting up to the stated response timeout.</summary>
    /// <param name="endpoint">The socket path, or the full named pipe path on Windows.</param>
    /// <param name="requestLine">The request line.</param>
    /// <param name="ioTimeoutMs">The response timeout in milliseconds: the hook timeout for hook requests, the tool-call timeout for tool calls.</param>
    /// <returns>The response line, or null when the endpoint closed without answering.</returns>
    static string? Exchange(string endpoint, string requestLine, int ioTimeoutMs)
    {
        // The token bounds the whole exchange: connect time aside, a peer that never
        // answers (a Windows named pipe read waits forever without one, because a
        // pipe carries no socket receive timeout) times out here instead of hanging
        // the caller. Tool calls pass ToolCallIoTimeoutMs; hook requests pass IoTimeoutMs.
        using var timeout = new CancellationTokenSource(ioTimeoutMs);
        return ExchangeAsync(endpoint, requestLine, ioTimeoutMs, timeout.Token).GetAwaiter().GetResult();
    }

    /// <summary>Writes one request line to an endpoint and reads the one-line response, bound by the stated cancellation token.</summary>
    /// <param name="endpoint">The socket path, or the full named pipe path on Windows.</param>
    /// <param name="requestLine">The request line.</param>
    /// <param name="ioTimeoutMs">The send and receive timeout in milliseconds on a Unix socket.</param>
    /// <param name="token">The token that ends the exchange when the response timeout elapses.</param>
    /// <returns>The response line, or null when the endpoint closed without answering.</returns>
    static async Task<string?> ExchangeAsync(string endpoint, string requestLine, int ioTimeoutMs, CancellationToken token)
    {
        using var stream = Connect(endpoint, ioTimeoutMs);

        try
        {
            using (var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                await AwaitWithTimeoutAsync(writer.WriteLineAsync(requestLine, token), token).ConfigureAwait(false);
                await AwaitWithTimeoutAsync(writer.FlushAsync(token), token).ConfigureAwait(false);
            }

            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            return await AwaitWithTimeoutAsync(reader.ReadLineAsync(token).AsTask(), token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw new TimeoutException("The warm serve session did not answer in time.");
        }
    }

    /// <summary>Awaits one exchange operation, ending at the token even when the underlying stream ignores cancellation.</summary>
    /// <param name="operation">The write or read operation to await.</param>
    /// <param name="token">The token that ends the wait when the response timeout elapses.</param>
    /// <returns>The completed operation.</returns>
    static async Task AwaitWithTimeoutAsync(Task operation, CancellationToken token)
    {
        var completed = await Task.WhenAny(operation, Task.Delay(Timeout.InfiniteTimeSpan, token)).ConfigureAwait(false);

        if (completed != operation)
        {
            throw new OperationCanceledException(token);
        }

        await operation.ConfigureAwait(false);
    }

    /// <summary>Awaits one exchange read, ending at the token even when the underlying stream ignores cancellation.</summary>
    /// <param name="operation">The read operation to await.</param>
    /// <param name="token">The token that ends the wait when the response timeout elapses.</param>
    /// <returns>The line the read produced, or null when the endpoint closed without answering.</returns>
    static async Task<string?> AwaitWithTimeoutAsync(Task<string?> operation, CancellationToken token)
    {
        var completed = await Task.WhenAny(operation, Task.Delay(Timeout.InfiniteTimeSpan, token)).ConfigureAwait(false);

        if (completed != operation)
        {
            throw new OperationCanceledException(token);
        }

        return await operation.ConfigureAwait(false);
    }

    /// <summary>Connects to an endpoint with the warm connect timeout and the stated response timeout.</summary>
    /// <param name="endpoint">The socket path, or the full named pipe path on Windows.</param>
    /// <param name="ioTimeoutMs">The send and receive timeout in milliseconds on a Unix socket; a named pipe carries no socket timeout, so the exchange token bounds its reads and writes.</param>
    /// <returns>The connected stream.</returns>
    static Stream Connect(string endpoint, int ioTimeoutMs)
    {
        if (OperatingSystem.IsWindows())
        {
            var name = endpoint[(endpoint.LastIndexOf('\\') + 1)..];
            var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);

            try
            {
                pipe.Connect(ConnectTimeoutMs);
                return pipe;
            }
            catch
            {
                pipe.Dispose();
                throw;
            }
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

        try
        {
            var pending = socket.BeginConnect(new UnixDomainSocketEndPoint(endpoint), null, null);

            if (!pending.AsyncWaitHandle.WaitOne(ConnectTimeoutMs))
            {
                throw new TimeoutException("The warm serve socket did not connect in time.");
            }

            socket.EndConnect(pending);
            socket.SendTimeout = ioTimeoutMs;
            socket.ReceiveTimeout = ioTimeoutMs;
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Stops listening, closes the endpoints, and deletes the socket files this server bound.</summary>
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;

        List<Socket> socketListeners;
        List<NamedPipeServerStream> pipeListeners;
        List<Thread> running;
        List<string> files;

        lock (gate)
        {
            socketListeners = [.. listeners];
            listeners.Clear();
            pipeListeners = [.. pipes];
            pipes.Clear();
            running = [.. threads];
            threads.Clear();
            files = [.. boundPaths];
            boundPaths.Clear();
        }

        foreach (var listener in socketListeners)
        {
            listener.Dispose();
        }

        foreach (var pipe in pipeListeners)
        {
            pipe.Dispose();
        }

        foreach (var thread in running)
        {
            thread.Join(250);
        }

        foreach (var file in files)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A socket file that stays behind reads as stale at the next startup.
            }
        }

        connectionGate.Dispose();
    }

    /// <summary>One warm response line: ok, the exit code, and the output text.</summary>
    /// <param name="ok">Whether the warm session answered the operation.</param>
    /// <param name="exitCode">The exit code the hook returns for the answer.</param>
    /// <param name="output">The output text, lines joined by a newline.</param>
    /// <returns>The response as compact JSON on one line.</returns>
    static string Response(bool ok, int exitCode, string output) =>
        new JsonObject { ["ok"] = ok, ["exitCode"] = exitCode, ["output"] = output }.ToJsonString();

    /// <summary>One tool-call response line: ok, isError, and the tool output text.</summary>
    /// <param name="ok">Whether the warm session answered the tool call.</param>
    /// <param name="isError">Whether the tool reported an error.</param>
    /// <param name="text">The tool output text, lines joined by a newline.</param>
    /// <returns>The response as compact JSON on one line.</returns>
    static string ToolCallResponse(bool ok, bool isError, string text) =>
        new JsonObject { ["ok"] = ok, ["isError"] = isError, ["text"] = text }.ToJsonString();

    /// <summary>The text and error flag of one MCP tool result object.</summary>
    /// <param name="result">The tool result object the tool call produced.</param>
    /// <param name="text">The first content text, or empty when the result carries none.</param>
    /// <param name="isError">Whether the result carries the error flag true.</param>
    static void ToolResultOf(JsonObject result, out string text, out bool isError)
    {
        text = "";

        if (result["content"] is JsonArray content && content.Count > 0 && content[0] is JsonObject first)
        {
            text = StringOf(first["text"]);
        }

        isError = BoolOf(result["isError"]);
    }

    /// <summary>The string a JSON node carries, or empty when it carries none.</summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The string value, or empty.</returns>
    static string StringOf(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : "";

    /// <summary>The string a JSON node carries, or null when it carries none, so an absent option stays distinct from an empty one.</summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The string value, or null.</returns>
    static string? NullableStringOf(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>The boolean a JSON node carries, or false when it carries none.</summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The boolean value, or false.</returns>
    static bool BoolOf(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    /// <summary>The string entries of a JSON array node, in order.</summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The string entries.</returns>
    static List<string> PathsOf(JsonNode? node)
    {
        if (node is not JsonArray array)
        {
            return [];
        }

        var paths = new List<string>();

        foreach (var item in array)
        {
            if (item is JsonValue value && value.TryGetValue<string>(out var path) && path.Length > 0)
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    /// <summary>The first hex characters of the SHA-256 hash of the full consumer root.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="hexChars">How many hex characters to keep.</param>
    /// <returns>The hash prefix naming the endpoint for the root.</returns>
    static string HashOf(string root, int hexChars)
    {
        var full = FullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (full.Length == 0)
        {
            full = FullPath(root);
        }

        var hex = Convert.ToHexString(Sha256.Hash(Encoding.UTF8.GetBytes(full))).ToLowerInvariant();
        return hex[..hexChars];
    }

    /// <summary>The full form of a root path, or the path as given when it cannot be resolved.</summary>
    /// <param name="path">The path to resolve.</param>
    /// <returns>The full path.</returns>
    static string FullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }
}

/// <summary>The serve command part that runs one tool call through the warm IPC client.</summary>
#pragma warning disable SA1402 // The partial serve command hook lives beside its IPC client in this file by the wave contract.
public static partial class ServeCommand
{
    /// <summary>Runs the <c>litespec serve call</c> subcommand through the warm IPC client.</summary>
    /// <param name="args">The arguments after <c>call</c>.</param>
    /// <param name="exitCode">The exit code the IPC client answered.</param>
    static partial void RunCallToolCli(string[] args, ref int? exitCode) =>
        exitCode = ServeIpcServer.CallToolCli(args);
}
#pragma warning restore SA1402
