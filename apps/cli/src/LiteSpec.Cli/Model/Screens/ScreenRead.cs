using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Screens;

/// <summary>What the screen read found: route screens and file comments.</summary>
sealed record ScreenRead(
    IReadOnlyList<CodeScreen> Screens,
    IReadOnlyList<CodeComment> Comments)
{
    /// <summary>Gets the browser tests every frontend reader found.</summary>
    public IReadOnlyList<CodeBrowserTest> BrowserTests { get; init; } = [];

    /// <summary>Gets the Vitest unit and component tests every frontend reader found.</summary>
    public IReadOnlyList<VitestTestFact> VitestTests { get; init; } = [];

    /// <summary>Gets the query invalidations every frontend reader found.</summary>
    public IReadOnlyList<InvalidationFact> Invalidations { get; init; } = [];

    /// <summary>Gets the refusal switches every frontend reader found.</summary>
    public IReadOnlyList<RefusalSwitchFact> RefusalSwitches { get; init; } = [];

    /// <summary>Gets the route prefetch calls every frontend reader found.</summary>
    public IReadOnlyList<PrefetchFact> PrefetchCatches { get; init; } = [];

    /// <summary>Gets the parsed tsconfig strict flags keyed by frontend name.</summary>
    public IReadOnlyDictionary<string, TsConfigFlagsFact> TsConfigFlags { get; init; } = new Dictionary<string, TsConfigFlagsFact>(StringComparer.Ordinal);

    /// <summary>Gets findings the readers themselves produced, such as <c>reader-missing</c>.</summary>
    public IReadOnlyList<Finding> Findings { get; init; } = [];

    /// <summary>Gets a value indicating whether the TypeScript reader's handshake matched, so it is qualified.</summary>
    public bool TypeScriptQualified { get; init; }
}
