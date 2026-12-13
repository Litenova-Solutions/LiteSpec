using System.Globalization;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves <c>litespec model check --verbose</c> prints the Timings block, and the default and JSON outputs stay unchanged.</summary>
public sealed class ModelCheckTimingTests
{
    /// <summary>The load phase, compute phase, checks, and total labels the Timings block prints, in order.</summary>
    private static readonly string[] PhaseLabels = ["config", "records", "backend", "frontend", "otherReaders", "compute", "checks", "total"];

    /// <summary>A verbose check prints the Timings block after the summary, with every load phase, the total, and at most eight slowest checks.</summary>
    [Fact]
    public void VerboseCheckPrintsTimingsBlockAtTheEnd()
    {
        using var fixture = ModelFixture.Prepare("large");
        var result = TestCli.Run("model", "check", "--root", fixture.Path, "--verbose");

        Assert.Equal(0, result.Status);

        var lines = Lines(result.Stdout);
        var timings = Array.IndexOf(lines, "Timings:");
        var summary = Array.FindIndex(lines, line => line.Contains(" findings, ", StringComparison.Ordinal) && line.EndsWith(" covered.", StringComparison.Ordinal));

        Assert.True(timings > 0, "The Timings block prints.");
        Assert.True(summary >= 0 && summary < timings, "The Timings block prints after the summary line.");

        foreach (var label in PhaseLabels)
        {
            Assert.True(PhaseMs(lines, label) >= 0, $"The Timings block prints a millisecond value for {label}.");
        }

        Assert.True(PhaseMs(lines, "checks") >= 0, "The Timings block prints the checks milliseconds as a non-negative integer, parsed cleanly.");
        Assert.True(PhaseMs(lines, "total") >= 0, "The Timings block prints the total milliseconds as a non-negative integer, parsed cleanly.");

        var slowest = SlowestLines(lines);

        Assert.NotEmpty(slowest);
        Assert.True(slowest.Count <= 8, "At most eight slowest checks print.");

        foreach (var line in slowest)
        {
            Assert.EndsWith(" ms", line, StringComparison.Ordinal);
            Assert.Contains(": ", line, StringComparison.Ordinal);
        }

        var slowestMs = SlowestMs(slowest);

        for (var index = 1; index < slowestMs.Count; index++)
        {
            Assert.True(
                slowestMs[index - 1] >= slowestMs[index],
                $"The slowest checks are sorted slowest first: {slowestMs[index - 1]} ms must not precede a larger value, but {slowestMs[index]} ms follows it.");
        }
    }

    /// <summary>A check without --verbose prints no Timings block.</summary>
    [Fact]
    public void DefaultCheckOmitsTimingsBlock()
    {
        using var fixture = ModelFixture.Prepare("large");
        var result = TestCli.Run("model", "check", "--root", fixture.Path);

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Timings:", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>A verbose JSON check keeps the JSON output unchanged, with no Timings block and no timings field.</summary>
    [Fact]
    public void VerboseJsonCheckKeepsJsonSchema()
    {
        using var fixture = ModelFixture.Prepare("large");
        var result = TestCli.Run("model", "check", "--root", fixture.Path, "--verbose", "--format", "json");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Timings:", result.Stdout, StringComparison.Ordinal);

        var payload = JsonNode.Parse(result.Stdout)!.AsObject();

        Assert.NotNull(payload["findings"]);
        Assert.NotNull(payload["covered"]);
        Assert.NotNull(payload["backendReader"]);
        Assert.Null(payload["timings"]);
    }

    /// <summary>The output lines without their carriage returns.</summary>
    /// <param name="output">The check command output text.</param>
    /// <returns>The output split into lines.</returns>
    static string[] Lines(string output) =>
        output.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

    /// <summary>The millisecond value printed for one Timings phase label, or -1 when the label prints no such line.</summary>
    /// <param name="lines">The check output lines.</param>
    /// <param name="label">The phase label, such as records.</param>
    /// <returns>The phase milliseconds, or -1 when no line for the label ends in ms.</returns>
    static long PhaseMs(string[] lines, string label)
    {
        foreach (var line in lines)
        {
            var prefix = $"  {label}: ";

            if (line.StartsWith(prefix, StringComparison.Ordinal)
                && line.EndsWith(" ms", StringComparison.Ordinal)
                && long.TryParse(line[prefix.Length..^3], CultureInfo.InvariantCulture, out var ms))
            {
                return ms;
            }
        }

        return -1;
    }

    /// <summary>The millisecond values parsed from the slowest check lines, each of which must parse cleanly as a non-negative integer.</summary>
    /// <param name="slowest">The slowest check lines, without their leading spaces.</param>
    /// <returns>The parsed millisecond values, in printed order.</returns>
    static List<long> SlowestMs(List<string> slowest)
    {
        var values = new List<long>();

        foreach (var line in slowest)
        {
            var separator = line.LastIndexOf(": ", StringComparison.Ordinal);

            Assert.True(
                separator >= 0 && line.EndsWith(" ms", StringComparison.Ordinal),
                $"The slowest check line prints a name, a colon, and milliseconds: {line}");
            Assert.True(
                long.TryParse(line[(separator + 2)..^3], CultureInfo.InvariantCulture, out var ms),
                $"The slowest check milliseconds parse cleanly as an integer: {line}");
            Assert.True(ms >= 0, $"The slowest check milliseconds are non-negative: {line}");
            values.Add(ms);
        }

        return values;
    }

    /// <summary>The slowest check lines printed under the Timings block heading.</summary>
    /// <param name="lines">The check output lines.</param>
    /// <returns>The slowest check lines, without their leading spaces.</returns>
    static List<string> SlowestLines(string[] lines)
    {
        var heading = Array.IndexOf(lines, "  slowest checks:");
        var slowest = new List<string>();

        if (heading < 0)
        {
            return slowest;
        }

        for (var index = heading + 1; index < lines.Length; index++)
        {
            if (!lines[index].StartsWith("    ", StringComparison.Ordinal))
            {
                break;
            }

            slowest.Add(lines[index].Trim());
        }

        return slowest;
    }
}
