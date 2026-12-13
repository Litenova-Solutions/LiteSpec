using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Hook;
using LiteSpec.Cli.Model.Consumer;

namespace LiteSpec.Cli.Serve;

/// <summary>
///     The local IPC endpoint a warm serve session listens on, and the client side the
///     hook commands use to reach it: one JSON line in and one JSON line out per
///     connection. On Linux and macOS the session listens on a Unix domain socket in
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

    /// <summary>The probe timeout for a socket file a startup finds, in milliseconds.</summary>
    const int ProbeTimeoutMs = 250;

    /// <summary>The warm model the requests answer from.</summary>
    readonly ServeModel state;

    /// <summary>Serializes request handling, because the warm model rebuild is not reentrant.</summary>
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

    /// <summary>Initializes a new instance of the <see cref="ServeIpcServer"/> class over the warm model.</summary>
    /// <param name="state">The warm model the requests answer from.</param>
    ServeIpcServer(ServeModel state) => this.state = state;

    /// <summary>Starts a server over the warm model on every endpoint it can bind; a session with no endpoint still serves its standard input.</summary>
    /// <param name="state">The warm model the requests answer from.</param>
    /// <returns>The started server, or a server with no listener when every endpoint was taken or could not be bound.</returns>
    internal static ServeIpcServer Start(ServeModel state)
    {
        var server = new ServeIpcServer(state);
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
                listener.Listen(4);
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

    /// <summary>Accepts connections on one Unix socket until the server is disposed, handing each to the request handler.</summary>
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

            try
            {
                using var stream = new NetworkStream(client, ownsSocket: true);
                HandleConnection(stream);
            }
            catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException or InvalidOperationException)
            {
                // A connection that fails mid-request answers nothing; the next connection still runs.
            }
        }
    }

    /// <summary>Waits for named pipe connections until the server is disposed, handing each to the request handler.</summary>
    /// <param name="pipeName">The pipe name without the device prefix.</param>
    void PipeLoop(string pipeName)
    {
        while (!disposed)
        {
            NamedPipeServerStream pipe;

            try
            {
                pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.None);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or ObjectDisposedException)
            {
                return;
            }

            lock (gate)
            {
                pipes.Add(pipe);
            }

            try
            {
                pipe.WaitForConnection();
                HandleConnection(pipe);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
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
            }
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

        try
        {
            lock (gate)
            {
                state.EnsureFresh();

                var (exitCode, output) = op switch
                {
                    "post-edit" => paths.Count == 0
                        ? (0, "")
                        : HookCommand.WarmPostEditOutput(state.Config, state.Model, state.Findings, state.Covered, paths[0]),
                    "pre-stop" => HookCommand.WarmPreStopOutput(state.Config, state.Model, state.Findings, state.Covered, paths),
                    _ => (2, $"Unknown warm request op '{op}'."),
                };

                return Response(op is "post-edit" or "pre-stop", exitCode, output);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or FailFast)
        {
            return Response(false, 2, exception.Message);
        }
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
                line = Exchange(endpoint, requestLine);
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

    /// <summary>Writes one request line to an endpoint and reads the one-line response.</summary>
    /// <param name="endpoint">The socket path, or the full named pipe path on Windows.</param>
    /// <param name="requestLine">The request line.</param>
    /// <returns>The response line, or null when the endpoint closed without answering.</returns>
    static string? Exchange(string endpoint, string requestLine)
    {
        using var stream = Connect(endpoint);

        using (var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.WriteLine(requestLine);
            writer.Flush();
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        return reader.ReadLine();
    }

    /// <summary>Connects to an endpoint with the warm connect timeout.</summary>
    /// <param name="endpoint">The socket path, or the full named pipe path on Windows.</param>
    /// <returns>The connected stream.</returns>
    static Stream Connect(string endpoint)
    {
        if (OperatingSystem.IsWindows())
        {
            var name = endpoint[(endpoint.LastIndexOf('\\') + 1)..];
            var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.None);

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
            socket.SendTimeout = IoTimeoutMs;
            socket.ReceiveTimeout = IoTimeoutMs;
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
    }

    /// <summary>One warm response line: ok, the exit code, and the output text.</summary>
    /// <param name="ok">Whether the warm session answered the operation.</param>
    /// <param name="exitCode">The exit code the hook returns for the answer.</param>
    /// <param name="output">The output text, lines joined by a newline.</param>
    /// <returns>The response as compact JSON on one line.</returns>
    static string Response(bool ok, int exitCode, string output) =>
        new JsonObject { ["ok"] = ok, ["exitCode"] = exitCode, ["output"] = output }.ToJsonString();

    /// <summary>The string a JSON node carries, or empty when it carries none.</summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The string value, or empty.</returns>
    static string StringOf(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : "";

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
