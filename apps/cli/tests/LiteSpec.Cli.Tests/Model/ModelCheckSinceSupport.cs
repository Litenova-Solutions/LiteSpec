using System.Diagnostics;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Shared git and JSON helpers for the model check --since cases.</summary>
static class ModelCheckSinceSupport
{
    /// <summary>Copies a broken overlay over the prepared fixture, like the shared fixture does.</summary>
    /// <param name="target">The prepared fixture folder to copy over.</param>
    /// <param name="overlayName">The overlay folder name under the fixtures.</param>
    internal static void ApplyOverlay(string target, string overlayName)
    {
        var overlay = TestCli.Fixture($"Model/broken/{overlayName}");

        foreach (var file in Directory.GetFiles(overlay, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(overlay, file);

            if (relative == "DELETES.txt")
            {
                continue;
            }

            var destination = Path.Combine(target, relative);

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }

    /// <summary>Runs git in the folder and returns its standard output, throwing when it fails.</summary>
    /// <param name="workdir">The folder to run git in.</param>
    /// <param name="args">The git arguments.</param>
    /// <returns>The git standard output.</returns>
    internal static string RunGit(string workdir, params string[] args)
    {
        var start = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workdir,
        };

        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(TimeSpan.FromMinutes(2)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"git {string.Join(' ', args)} did not finish in two minutes.");
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {stderr.Result}");
        }

        return stdout.Result;
    }

    /// <summary>Commits the whole fixture so the index starts clean.</summary>
    /// <param name="path">The fixture folder to commit.</param>
    internal static void CommitAll(string path)
    {
        RunGit(path, "-c", "init.defaultBranch=main", "init");
        RunGit(path, "add", "-A");
        RunGit(
            path, "-c", "user.name=Test", "-c", "user.email=test@example.com",
            "-c", "commit.gpgsign=false", "commit", "-m", "init");
    }

    /// <summary>Commits the working tree on top of the fixture commit.</summary>
    /// <param name="path">The fixture folder to commit.</param>
    /// <param name="message">The commit message.</param>
    internal static void CommitWork(string path, string message)
    {
        RunGit(path, "add", "-A");
        RunGit(
            path, "-c", "user.name=Test", "-c", "user.email=test@example.com",
            "-c", "commit.gpgsign=false", "commit", "-m", message);
    }

    /// <summary>Reads one finding's outcome and reason from the check JSON.</summary>
    /// <param name="stdout">The check command JSON output.</param>
    /// <param name="code">The finding code to read.</param>
    /// <returns>The finding outcome and reason, each null when absent.</returns>
    internal static (string? Outcome, string? Reason) OutcomeOf(string stdout, string code)
    {
        using var document = System.Text.Json.JsonDocument.Parse(stdout);

        foreach (var finding in document.RootElement.GetProperty("findings").EnumerateArray())
        {
            if (finding.GetProperty("code").GetString() == code)
            {
                var reason = finding.GetProperty("reason");

                return (
                    finding.GetProperty("outcome").GetString(),
                    reason.ValueKind == System.Text.Json.JsonValueKind.Null ? null : reason.GetString());
            }
        }

        throw new InvalidOperationException($"No finding carries '{code}'.");
    }

    /// <summary>Reads one finding's outcome and reason from the check JSON by code and subject.</summary>
    /// <param name="stdout">The check command JSON output.</param>
    /// <param name="code">The finding code to read.</param>
    /// <param name="subject">The finding subject to read.</param>
    /// <returns>The finding outcome and reason, each null when absent.</returns>
    internal static (string? Outcome, string? Reason) OutcomeOfSubject(string stdout, string code, string subject)
    {
        using var document = System.Text.Json.JsonDocument.Parse(stdout);

        foreach (var finding in document.RootElement.GetProperty("findings").EnumerateArray())
        {
            if (finding.GetProperty("code").GetString() == code
                && finding.GetProperty("subject").GetString() == subject)
            {
                var reason = finding.GetProperty("reason");

                return (
                    finding.GetProperty("outcome").GetString(),
                    reason.ValueKind == System.Text.Json.JsonValueKind.Null ? null : reason.GetString());
            }
        }

        throw new InvalidOperationException($"No finding carries '{code}' on '{subject}'.");
    }

    /// <summary>Reads the new since finding count from the check JSON.</summary>
    /// <param name="stdout">The check command JSON output.</param>
    /// <returns>The new finding count.</returns>
    internal static int NewFindingsOf(string stdout)
    {
        using var document = System.Text.Json.JsonDocument.Parse(stdout);

        return document.RootElement.GetProperty("newFindings").GetInt32();
    }

    /// <summary>Reads the base error from the check JSON.</summary>
    /// <param name="stdout">The check command JSON output.</param>
    /// <returns>The base error text.</returns>
    internal static string BaseErrorOf(string stdout)
    {
        using var document = System.Text.Json.JsonDocument.Parse(stdout);

        return document.RootElement.GetProperty("baseError").GetString()!;
    }

    /// <summary>Removes the permission block carrying the id from the lending permissions page.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    /// <param name="id">The permission id of the block to remove.</param>
    internal static void RemovePermission(string root, string id)
    {
        var file = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "permissions.yaml");
        var lines = File.ReadAllLines(file).ToList();
        var at = lines.FindIndex(line => line.Contains(id, StringComparison.Ordinal));

        if (at < 0)
        {
            throw new InvalidOperationException($"'{file}' holds no '{id}'.");
        }

        var start = at;

        while (start > 0 && !lines[start].StartsWith("- type:", StringComparison.Ordinal))
        {
            start--;
        }

        var end = at + 1;

        while (end < lines.Count && lines[end].StartsWith("  ", StringComparison.Ordinal))
        {
            end++;
        }

        lines.RemoveRange(start, end - start);
        File.WriteAllLines(file, lines);
    }
}
