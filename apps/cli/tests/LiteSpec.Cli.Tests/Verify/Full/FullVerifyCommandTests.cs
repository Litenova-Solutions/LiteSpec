using System.Net.Sockets;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Verify.Full;

/// <summary>Proves full verification runs every stage, continues past failures, and writes one report.</summary>
/// <proves>litespec/core/release#report-verification-exactly</proves>
[Collection("AuditBrowser")]
public sealed class FullVerifyCommandTests
{
    /// <summary>With browser routes and a UI address the UI audit stage runs the audit and passes on a clean audit.</summary>
    [Fact]
    public void UiAuditPassesWhenRoutesExistAndAuditIsClean()
    {
        using var temp = ModelFixture.Prepare("large");
        AddStrictVerifyBlock(temp.Path);
        AuditOptions? captured = null;
        AuditBrowser.Runner = (options, _, _, _) =>
        {
            captured = options;
            return Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["loans--light--390.png"]));
        };

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9", "--concurrency", "2");

            Assert.Equal(1, result.Status);
            var uiAudit = StageOf(ReportOf(temp.Path), "ui-audit");
            Assert.Equal("pass", uiAudit["status"]!.GetValue<string>());
            Assert.Equal(0, uiAudit["blockingCount"]!.GetValue<int>());
            Assert.Contains("UI audit passed across", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
            Assert.Contains("routes", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
            Assert.NotNull(captured);
            Assert.Equal(2, captured!.Concurrency);
            Assert.Equal("http://127.0.0.1:9", captured.BaseUrl);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>With browser routes and a UI address the UI audit stage fails when the audit reports findings.</summary>
    [Fact]
    public void UiAuditFailsWhenRoutesExistAndAuditReportsFindings()
    {
        using var temp = ModelFixture.Prepare("large");
        AddStrictVerifyBlock(temp.Path);
        AuditBrowser.Runner = (_, _, _, _) => Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run(
            [new AuditRawFinding("raw-text-leak", "main", "The page shows raw text 'undefined'.", "/loans", "light", 390)],
            ["loans--light--390.png"]));

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9", "--concurrency", "2");

            Assert.Equal(1, result.Status);
            var report = ReportOf(temp.Path);
            Assert.Equal("fail", report["status"]!.GetValue<string>());
            var uiAudit = StageOf(report, "ui-audit");
            Assert.Equal("fail", uiAudit["status"]!.GetValue<string>());
            Assert.Equal(1, uiAudit["blockingCount"]!.GetValue<int>());
            Assert.Contains("UI audit exited with 1", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
            Assert.Equal("skipped", StageOf(report, "filmstrip")["status"]!.GetValue<string>());
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>The verify.ui block forwards states, storage state, widths, schemes, and routes to the UI audit.</summary>
    [Fact]
    public void VerifyUiForwardsToTheUiAudit()
    {
        using var temp = ModelFixture.Prepare("large");
        File.WriteAllText(Path.Combine(temp.Path, "storage-state.json"), "{}");
        File.WriteAllText(Path.Combine(temp.Path, "routes.yaml"), "- path: /loans\n- path: /sign-in\n");
        AddStrictVerifyBlock(
            temp.Path,
            "  ui:",
            "    states:",
            "    - anonymous",
            "    - authenticated",
            "    storageState: storage-state.json",
            "    widths:",
            "    - 390",
            "    - 768",
            "    schemes:",
            "    - light",
            "    routes: routes.yaml");
        AuditOptions? captured = null;
        AuditBrowser.Runner = (options, _, _, _) =>
        {
            captured = options;
            return Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["loans--light--390.png"]));
        };

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9", "--concurrency", "2");

            var uiAudit = StageOf(ReportOf(temp.Path), "ui-audit");
            Assert.Equal("pass", uiAudit["status"]!.GetValue<string>());
            Assert.Equal(1, result.Status);
            Assert.NotNull(captured);
            Assert.Equal(["anonymous", "authenticated"], captured!.States);
            Assert.Equal([390, 768], captured.Widths);
            Assert.Equal(["light"], captured.Schemes);
            Assert.Equal(Path.Combine(temp.Path, "storage-state.json"), captured.StorageState);
            Assert.Equal(Path.Combine(temp.Path, "routes.yaml"), captured.RoutesFile);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>A parameterized route no cast entry resolves prints a warning instead of vanishing from the UI audit stage.</summary>
    [Fact]
    public void UnresolvedParameterizedRoutePrintsAWarning()
    {
        using var temp = ModelFixture.Prepare("large");
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "library-app.mystery");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "library-app.mystery.yaml"),
            """
            type: screen
            id: screen/library-app.mystery
            title: Mystery
            summary: A reader opens a mystery loan.
            route: /loans/{nonexistentRef}
            offers:
            - use-case/lending.read-loan
            serves:
            - step/borrow-and-return.review-loans
            job: The reader checks one loan.
            archetype: detail
            states:
            - name: loading
              shows: The loan facts show as placeholders while the loan loads.
            """);
        AuditBrowser.Runner = (_, _, _, _) =>
            Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["loans--light--390.png"]));

        try
        {
            var result = RunFullInProcess(temp.Path, "--ui-url", "http://127.0.0.1:9");

            Assert.Equal(1, CountOccurrences(result.Stderr, "route '/loans/{nonexistentRef}' was not audited"));
            Assert.Contains("was not audited", result.Stderr, StringComparison.Ordinal);
            var uiAudit = StageOf(ReportOf(temp.Path), "ui-audit");
            Assert.Contains("not audited", uiAudit["detail"]!.GetValue<string>(), StringComparison.Ordinal);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>Runs the full verification command and captures its output without the command dispatch.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="extra">The extra arguments after --root.</param>
    /// <returns>The exit code and the two output streams.</returns>
    internal static CliResult RunFull(string root, params string[] extra)
    {
        var args = new List<string> { "verify", "--full", "--root", root };
        args.AddRange(extra);
        return TestCli.Run(args);
    }

    /// <summary>Runs the full verification command inside this process, so a canned audit browser runner applies.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="extra">The extra arguments after --root.</param>
    /// <returns>The exit code and the two output streams.</returns>
    internal static CliResult RunFullInProcess(string root, params string[] extra)
    {
        var args = new List<string> { "verify", "--full", "--root", root };
        args.AddRange(extra);
        return TestCli.RunInProcess([.. args]);
    }

    /// <summary>Adds one refusal-codes sync target whose rendered file is missing, so the sync check reports drift.</summary>
    /// <param name="root">The fixture root.</param>
    internal static void AddSyncTarget(string root)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        File.AppendAllText(project, Environment.NewLine + "sync:\n- kind: refusal-codes\n  stack: dotnet\n  path: apps/gen\n  namespace: Library.{Module}\n");
    }

    /// <summary>Reads the full verification report of one consumer.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The report object.</returns>
    internal static JsonObject ReportOf(string root) =>
        JsonNode.Parse(File.ReadAllText(ReportPath(root)))!.AsObject();

    /// <summary>The full verification report path of one consumer.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The absolute report path.</returns>
    internal static string ReportPath(string root) => Path.Combine(root, ".litespec", "verify", "full-report.json");

    /// <summary>The stage entry with the given name.</summary>
    /// <param name="report">The report object.</param>
    /// <param name="name">The stage name.</param>
    /// <returns>The stage object.</returns>
    internal static JsonObject StageOf(JsonObject report, string name) =>
        report["stages"]!.AsArray().Select(stage => stage!.AsObject())
            .First(stage => stage["name"]!.GetValue<string>() == name);

    /// <summary>Adds one anonymous probe scenario to the borrow-copy use case.</summary>
    /// <param name="root">The fixture root.</param>
    internal static void AddAnonymousProbe(string root)
    {
        var page = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var scenario = $"""
            scenarios:
            - id: scenario/borrow-copy.borrowing-succeeds
              title: Added Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                request:
                  method: POST
                  path: /api/lending/borrow-copy
                expect:
                  status: 200
                  fields:
                  - path: /state
                    equals: lent
            """;
        File.AppendAllText(page, scenario + "\n");
    }

    /// <summary>Adds one anonymous POST probe with an object body to the borrow-copy use case.</summary>
    /// <param name="root">The fixture root.</param>
    internal static void AddPostProbe(string root)
    {
        var page = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var scenario = $"""
            scenarios:
            - id: scenario/borrow-copy.borrowing-post-succeeds
              title: Added Post Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                request:
                  method: POST
                  path: /api/lending/borrow-copy
                  body:
                    amount: 42.5
                expect:
                  status: 200
            """;
        File.AppendAllText(page, scenario + "\n");
    }

    /// <summary>Adds the verify block holding the given lines to the project file.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="lines">The verify block lines, indented under verify.</param>
    internal static void AddVerifyBlock(string root, params string[] lines)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        var block = string.Join(Environment.NewLine, lines);
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}{block}{Environment.NewLine}");
    }

    /// <summary>Adds the verify block the strict full run requires: a passing tests command, a passing persistence harness, and a UI address, plus any extra lines in the same block.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="extraLines">The extra verify block lines, indented under verify.</param>
    internal static void AddStrictVerifyBlock(string root, params string[] extraLines)
    {
        File.WriteAllText(Path.Combine(root, "harness.js"), "console.log(JSON.stringify({ file: 'snap.json', status: 'ok', message: '' }));\n");
        var snapshots = Path.Combine(root, ".litespec", "proof", "persistence-snapshots", "v1");
        Directory.CreateDirectory(snapshots);
        File.WriteAllText(Path.Combine(snapshots, "snap.json"), "{}\n");
        var lines = new List<string>
        {
            $"  tests: {YamlSingleQuote(NodeCommand("process.exit(0)"))}",
            "  persistence:",
            $"    command: {YamlSingleQuote("node harness.js")}",
            "  uiBaseUrl: http://127.0.0.1:9",
        };
        lines.AddRange(extraLines);
        AddVerifyBlock(root, [.. lines]);
    }

    /// <summary>Runs sync so the derived telemetry wiring file exists and matches before probes run.</summary>
    /// <param name="root">The fixture root.</param>
    internal static void RunSync(string root)
    {
        var result = TestCli.Run(["sync", "--root", root]);
        Assert.Equal(0, result.Status);
    }

    /// <summary>Writes a standalone document naming a file that exists nowhere, so the link check reports link-unknown.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    internal static void WriteBrokenLink(string root)
    {
        var path = Path.Combine(root, ".litespec", "shelf-plan-note.md");
        File.WriteAllText(path, "# Shelf Plan Note\n\nThe [shelf plan](shelves/plan.md) places every copy.\n");
    }

    /// <summary>Counts the occurrences of one value in a text.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The value to count.</param>
    /// <returns>The occurrence count.</returns>
    internal static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        int found;

        while ((found = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index = found + value.Length;
        }

        return count;
    }

    /// <summary>A node command line that runs the script, quoted for both the Windows shell and sh.</summary>
    /// <param name="script">The JavaScript to run.</param>
    /// <returns>The command line.</returns>
    internal static string NodeCommand(string script) => $"node -e \"{script}\"";

    /// <summary>Quotes one line as a YAML single-quoted scalar.</summary>
    /// <param name="value">The scalar text.</param>
    /// <returns>The quoted scalar.</returns>
    internal static string YamlSingleQuote(string value) => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";

    /// <summary>Finds a free local port for the unreachable case.</summary>
    /// <returns>The free port number.</returns>
    internal static int FreePort()
    {
        using var socket = new TcpListener(System.Net.IPAddress.Loopback, 0);
        socket.Start();
        var port = ((System.Net.IPEndPoint)socket.LocalEndpoint).Port;
        socket.Stop();
        return port;
    }
}
