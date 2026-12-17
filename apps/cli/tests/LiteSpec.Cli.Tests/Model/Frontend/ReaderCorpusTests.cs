using System.Text.Json;
using LiteSpec.Cli.Model.Readers.Frontend;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Frontend;

/// <summary>
///     Runs every golden corpus case of the TypeScript reader through its bundle,
///     concurrently, and compares each response with the expected facts. The bundle is built by
///     <c>pnpm --dir apps/cli/fe-reader install</c> and <c>build</c> before the
///     test run. In a source checkout a missing bundle fails the test instead of
///     passing without running any case. Standard output and standard error are
///     drained while the request is written to standard input, and a failure
///     names the exit code and the captured error text.
/// </summary>
public sealed class ReaderCorpusTests
{
    /// <summary>Every Corpus Case Matches Its Expected Facts.</summary>
    /// <returns>The completed test.</returns>
    /// <proves>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</proves>
    [Fact]
    public async Task EveryCorpusCaseMatchesItsExpectedFacts()
    {
        var bundle = Path.Combine(TestCli.Repository, "apps", "cli", "fe-reader", "dist", "litespec-fe-reader.mjs");
        var corpus = Path.Combine(TestCli.Repository, "apps", "cli", "fe-reader", "corpus");

        if (!File.Exists(bundle))
        {
            var packageJson = Path.Combine(TestCli.Repository, "apps", "cli", "fe-reader", "package.json");
            Assert.True(
                !File.Exists(packageJson),
                $"The TypeScript reader bundle {bundle} is missing. Build apps/cli/fe-reader first (install its dependencies, then run its build script), then rerun this test.");

            return;
        }

        Assert.True(Directory.Exists(corpus), $"The corpus folder {corpus} is missing.");
        var node = NodeFrontendReader.FindNode() ?? throw new InvalidOperationException("Node.js is not on the path, so the reader cannot run.");

        var cases = Directory.EnumerateDirectories(corpus)
            .Where(folder => File.Exists(Path.Combine(folder, "request.json"))
                && File.Exists(Path.Combine(folder, "expected.json")))
            .OrderBy(folder => folder, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(cases);

        await Task.WhenAll(cases.Select(folder => Task.Run(() => RunCase(folder))));

        async Task RunCase(string folder)
        {
            var request = File.ReadAllText(Path.Combine(folder, "request.json"))
                .Replace("{case}", folder.Replace(Path.DirectorySeparatorChar, '/'), StringComparison.Ordinal);
            var expected = File.ReadAllText(Path.Combine(folder, "expected.json"))
                .Replace("{case}", folder.Replace(Path.DirectorySeparatorChar, '/'), StringComparison.Ordinal);

            var start = new System.Diagnostics.ProcessStartInfo(node)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = folder,
            };

            start.ArgumentList.Add(bundle);

            using var process = System.Diagnostics.Process.Start(start)!;

            // Drain both streams before writing the request. Reading one stream to
            // its end while the child writes the other fills a pipe buffer, blocks
            // the child, and never reaches the end of either stream.
            var outputTask = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            string? stdinWriteError = null;

            try
            {
                process.StandardInput.Write(request);
            }
            catch (IOException exception)
            {
                stdinWriteError = exception.Message;
            }

            try
            {
                process.StandardInput.Close();
            }
            catch (IOException exception)
            {
                stdinWriteError ??= exception.Message;
            }

            var exited = process.WaitForExit((int)TimeSpan.FromMinutes(2).TotalMilliseconds);

            if (!exited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // The process exited between the wait and the kill.
                }

                exited = process.WaitForExit((int)TimeSpan.FromSeconds(30).TotalMilliseconds);
            }

            // Bound the drain: a descendant that survives the kill can keep a
            // pipe open, and ReadToEndAsync would otherwise wait for it forever.
            var drained = Task.WhenAll(outputTask, errorTask);
            var drainCompleted = false;

            try
            {
                await drained.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                drainCompleted = true;
            }
            catch (TimeoutException)
            {
                // Fall through and report the exit status below.
            }

            var output = outputTask.IsCompleted ? await outputTask : "";
            var error = errorTask.IsCompleted ? await errorTask : "";
            var stdinDetail = stdinWriteError is null ? "" : $" stdin write failed: {stdinWriteError}";
            var exitStatus = process.HasExited ? process.ExitCode : -1;

            if (!exited)
            {
                Assert.Fail(
                    $"{folder}: the reader did not exit within two minutes (exitCode={exitStatus}, hasExited={process.HasExited}, drainCompleted={drainCompleted}). stderr: {error} stdout: {output}{stdinDetail}");
            }

            if (!drainCompleted)
            {
                Assert.Fail(
                    $"{folder}: the reader exited (exitCode={exitStatus}) but its output pipes did not close within five seconds. stderr: {error} stdout: {output}{stdinDetail}");
            }

            Assert.True(
                process.ExitCode == 0 && stdinWriteError is null,
                $"{folder}: exitCode={process.ExitCode} stderr: {error} stdout: {output}{stdinDetail}");

            using var actualJson = JsonDocument.Parse(output);
            using var expectedJson = JsonDocument.Parse(expected);

            Assert.True(
                FactsEqual(expectedJson.RootElement, actualJson.RootElement),
                $"{folder}\nExpected: {expectedJson.RootElement}\nActual: {actualJson.RootElement}");
        }
    }

    static bool FactsEqual(JsonElement expected, JsonElement actual)
    {
        if (expected.ValueKind != JsonValueKind.Object || actual.ValueKind != JsonValueKind.Object)
        {
            return JsonEqual(expected, actual);
        }

        var expectedProps = expected.EnumerateObject()
            .Where(property => property.Name is not ("typescript" or "svelte"))
            .ToList();
        var actualProps = actual.EnumerateObject()
            .Where(property => property.Name is not ("typescript" or "svelte"))
            .ToList();

        return expectedProps.All(property =>
                actual.TryGetProperty(property.Name, out var value) && JsonEqual(property.Value, value))
            && actualProps.All(property => expected.TryGetProperty(property.Name, out _));
    }

    static bool JsonEqual(JsonElement expected, JsonElement actual)
    {
        if (expected.ValueKind != actual.ValueKind)
        {
            return false;
        }

        return expected.ValueKind switch
        {
            JsonValueKind.Object => expected.EnumerateObject().All(property =>
                actual.TryGetProperty(property.Name, out var value) && JsonEqual(property.Value, value))
                && actual.EnumerateObject().All(property => expected.TryGetProperty(property.Name, out _)),
            JsonValueKind.Array => expected.GetArrayLength() == actual.GetArrayLength()
                && expected.EnumerateArray().Zip(actual.EnumerateArray()).All(pair => JsonEqual(pair.First, pair.Second)),
            JsonValueKind.String => expected.GetString() == actual.GetString(),
            JsonValueKind.Number => expected.GetRawText() == actual.GetRawText(),
            _ => true,
        };
    }
}
