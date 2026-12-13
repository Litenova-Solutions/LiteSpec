using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Verify.Full;

/// <summary>
///     The JSON report one full verification run writes: the overall status and one entry per
///     stage, under .litespec/verify/full-report.json.
/// </summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
internal static class FullVerifyReport
{
    /// <summary>The report file path under the consumer root.</summary>
    public const string RelativePath = ".litespec/verify/full-report.json";

    /// <summary>The stage status when every blocking check of the stage passed.</summary>
    public const string Passed = "pass";

    /// <summary>The stage status when the stage found a blocking failure.</summary>
    public const string Failed = "fail";

    /// <summary>The stage status when the stage did not run, with the reason in its detail.</summary>
    public const string Skipped = "skipped";

    /// <summary>One stage of a full verification run: its name, status, duration, blocking count and detail.</summary>
    /// <param name="Name">The stage name, such as model-check.</param>
    /// <param name="Status">The stage status: pass, fail, or skipped.</param>
    /// <param name="DurationMs">The stage duration in milliseconds.</param>
    /// <param name="BlockingCount">The number of blocking failures the stage found.</param>
    /// <param name="Detail">One line naming the stage outcome or the reason it was skipped.</param>
    public sealed record StageResult(string Name, string Status, long DurationMs, int BlockingCount, string Detail);

    /// <summary>The overall status of a run: fail when any stage failed, otherwise pass.</summary>
    /// <param name="stages">The stage results in run order.</param>
    /// <returns>The overall status.</returns>
    public static string OverallStatus(IReadOnlyList<StageResult> stages) =>
        stages.Any(stage => stage.Status == Failed) ? Failed : Passed;

    /// <summary>The exit code of a run: 1 when any stage failed, otherwise 0.</summary>
    /// <param name="stages">The stage results in run order.</param>
    /// <returns>The exit code.</returns>
    public static int ExitCode(IReadOnlyList<StageResult> stages) =>
        stages.Any(stage => stage.Status == Failed) ? 1 : 0;

    /// <summary>The report as JSON: the overall status and each stage entry.</summary>
    /// <param name="stages">The stage results in run order.</param>
    /// <returns>The report object.</returns>
    public static JsonObject AsJson(IReadOnlyList<StageResult> stages) => new()
    {
        ["status"] = OverallStatus(stages),
        ["stages"] = new JsonArray([.. stages.Select(stage => (JsonNode?)new JsonObject
        {
            ["name"] = stage.Name,
            ["status"] = stage.Status,
            ["durationMs"] = stage.DurationMs,
            ["blockingCount"] = stage.BlockingCount,
            ["detail"] = stage.Detail,
        })]),
    };

    /// <summary>Writes the full verification report and returns its absolute path.</summary>
    /// <param name="config">The consumer configuration holding the root.</param>
    /// <param name="stages">The stage results in run order.</param>
    /// <returns>The absolute report path.</returns>
    public static string Write(ConsumerConfig config, IReadOnlyList<StageResult> stages)
    {
        var absolute = Path.Combine(config.Root, ".litespec", "verify", "full-report.json");

        try
        {
            if (Path.GetDirectoryName(absolute) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(absolute, CliJson.Serialize(AsJson(stages)), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            CliHost.Error.WriteLine($"Cannot write '{PathText.Relative(config.Root, absolute)}': {exception.Message}");
        }

        return absolute;
    }
}
