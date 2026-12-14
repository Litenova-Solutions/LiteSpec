// The shared-fixture tests and the rebuild tests share one file; xUnit runs each class as its own collection.
#pragma warning disable SA1402

using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using static LiteSpec.Cli.Tests.Serve.ServeTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves serve rebuilds its warm model on watched changes and caps oversized output.</summary>
public sealed class ServeExtraTests : IClassFixture<ServeTests.ServeFixture>
{
    /// <summary>The shared warm model over the small fixture.</summary>
    readonly ServeModel state;

    /// <summary>Initializes a new instance of the <see cref="ServeExtraTests"/> class with the shared small fixture.</summary>
    /// <param name="fixture">The small fixture, prepared once for the class.</param>
    public ServeExtraTests(ServeTests.ServeFixture fixture) => state = fixture.State;

    /// <summary>Runs one serve session over the small fixture and returns the response lines.</summary>
    /// <param name="lines">The JSON-RPC request lines, one message per line.</param>
    /// <returns>The response lines in order.</returns>
    IReadOnlyList<string> Serve(params string[] lines)
    {
        using var input = new StringReader(string.Join("\n", lines));
        using var output = new StringWriter();
        var exit = ServeCommand.RunSession(input, output, state);
        Assert.Equal(0, exit);
        return output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>A notification answers nothing.</summary>
    [Fact]
    public void InitializedNotificationAnswersNothing()
    {
        var responses = Serve(
            Request(1, "initialize", """{"protocolVersion":"2024-11-05","capabilities":{}}"""),
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            Request(2, "ping"));

        Assert.Equal(2, responses.Count);
    }

    /// <summary>A project with no frontends watches no frontend root.</summary>
    [Fact]
    public void WatchedRootsIncludeNoFrontendRootWithoutFrontends()
    {
        var routes = Path.Combine("src", "routes");

        Assert.DoesNotContain(state.WatchedRoots(), root => root.Contains(routes, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Capping leaves lines that fit unchanged, with no cut footer.</summary>
    [Fact]
    public void CapItemsLeavesFittingLinesUnchanged()
    {
        var lines = new List<string> { "one", "two" };
        var capped = ServeTools.CapItems(lines, 40000);

        var expected = new StringBuilder();

        foreach (var line in lines)
        {
            expected.AppendLine(line);
        }

        Assert.Equal(expected.ToString(), capped);
        Assert.DoesNotContain("[cut:", capped, StringComparison.Ordinal);
    }

    /// <summary>Lines that fill the cap exactly stay unchanged: the boundary is inclusive.</summary>
    [Fact]
    public void CapItemsLeavesExactCapUnchanged()
    {
        var lines = Enumerable.Range(0, 10).Select(index => $"line-{index:0000}").ToList();
        var full = new StringBuilder();

        foreach (var line in lines)
        {
            full.AppendLine(line);
        }

        var capped = ServeTools.CapItems(lines, full.Length);

        Assert.Equal(full.ToString(), capped);
    }

    /// <summary>One character over the cap cuts items and states the hidden count in the footer.</summary>
    [Fact]
    public void CapItemsOneOverCapStatesHiddenCount()
    {
        var lines = Enumerable.Range(0, 10).Select(index => $"line-{index:0000}").ToList();
        lines[^1] += "x";
        var full = new StringBuilder();

        foreach (var line in lines)
        {
            full.AppendLine(line);
        }

        var cap = full.Length - 1;
        var capped = ServeTools.CapItems(lines, cap);

        Assert.True(capped.Length <= cap);
        Assert.DoesNotContain("line-0009x", capped, StringComparison.Ordinal);
        var footer = Regex.Match(capped, @"\[cut: (\d+) of 10 items not shown\]$");
        Assert.True(footer.Success, capped);
        var hidden = int.Parse(footer.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var kept = lines.Count(line => capped.Contains(line, StringComparison.Ordinal));
        Assert.Equal(lines.Count, kept + hidden);
    }

    /// <summary>A large output keeps the longest fitting head and names every hidden item in the footer.</summary>
    [Fact]
    public void CapItemsFooterNamesRemainingItemCount()
    {
        var lines = Enumerable.Range(0, 30).Select(index => $"line-{index:00}").ToList();
        var capped = ServeTools.CapItems(lines, 100);

        Assert.True(capped.Length <= 100);
        var footer = Regex.Match(capped, @"\[cut: (\d+) of 30 items not shown\]$");
        Assert.True(footer.Success, capped);
        var hidden = int.Parse(footer.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var kept = lines.Count(line => capped.Contains(line, StringComparison.Ordinal));
        Assert.Equal(lines.Count, kept + hidden);
        Assert.True(hidden > 0);
    }

    /// <summary>The output cap is 40,000 characters and every capped tool stays inside it.</summary>
    [Fact]
    public void OutputCapBoundsCheckImpactAndVerifySlice()
    {
        Assert.Equal(40000, ServeTools.OutputCap);

        var (check, _) = ServeTools.CheckText(state, []);
        var (impact, _) = ServeTools.ImpactText(state, BorrowId);
        var (slice, _) = ServeTools.VerifySliceText(state, BorrowId);

        Assert.True(check.Length <= ServeTools.OutputCap);
        Assert.True(impact.Length <= ServeTools.OutputCap);
        Assert.True(slice.Length <= ServeTools.OutputCap);
    }
}

/// <summary>Proves serve watches the frontend roots and rebuilds its warm model on watched changes inside the settle window, and drops the cached judgment bundle on rebuild.</summary>
public sealed class ServeRebuildTests
{
    /// <summary>Every configured frontend root is a watched root, so a frontend edit marks the model dirty.</summary>
    [Fact]
    public void WatchedRootsIncludeEveryFrontendRoot()
    {
        using var prepared = Model.ModelFixture.Prepare("large");
        using var state = OpenState(prepared);
        var frontend = Assert.Single(state.Config.Frontends);
        var roots = state.WatchedRoots();

        Assert.Contains(Path.GetFullPath(frontend.RoutesRoot), roots);
        Assert.Contains(Path.GetFullPath(frontend.ModulesRoot), roots);
        Assert.Contains(Path.GetFullPath(frontend.FrameRoot), roots);
    }

    /// <summary>The parent of a frontend client generated folder is a watched root beside the folder itself.</summary>
    [Fact]
    public void WatchedRootsIncludeClientGeneratedFolderAndParent()
    {
        using var prepared = Model.ModelFixture.Prepare("large");
        var project = Path.Combine(prepared.Path, ".litespec", "project.yaml");
        var text = File.ReadAllText(project);
        Assert.Contains("platform: svelte", text, StringComparison.Ordinal);
        File.WriteAllText(project, text.Replace(
            "platform: svelte",
            "platform: svelte\n  client:\n    contract: apps/catalog/api/openapi.yaml\n    generated: apps/catalog/src/lib/client",
            StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(prepared.Path, "apps", "catalog", "src", "lib", "client"));

        using var state = OpenState(prepared);
        var frontend = Assert.Single(state.Config.Frontends);
        Assert.NotNull(frontend.Client);
        var roots = state.WatchedRoots();

        Assert.Contains(Path.GetFullPath(frontend.Client!.Generated), roots);
        Assert.Contains(Path.GetDirectoryName(Path.GetFullPath(frontend.Client.Generated))!, roots);
    }

    /// <summary>A file written under a frontend routes root rebuilds the warm model.</summary>
    [Fact]
    public void FrontendRouteEditRebuildsWarmModel()
    {
        using var prepared = Model.ModelFixture.Prepare("large");
        using var state = OpenState(prepared);
        var frontend = Assert.Single(state.Config.Frontends);
        var before = state.Model;
        File.WriteAllText(Path.Combine(frontend.RoutesRoot, "watch-probe.svelte"), "<p>probe</p>\n");

        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (ReferenceEquals(before, state.Model) && DateTime.UtcNow < deadline)
        {
            state.EnsureFresh();

            if (ReferenceEquals(before, state.Model))
            {
                Thread.Sleep(50);
            }
        }

        Assert.NotSame(before, state.Model);
    }

    /// <summary>A call inside the settle window waits and rebuilds, so it never reads the pre-edit model.</summary>
    [Fact]
    public void ImmediatePostEditCallRebuildsAfterSettleWait()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);
        Assert.Equal("Borrow copy", BorrowTitle(state));

        RetitleBorrow(prepared.Path, "Borrow copy promptly");
        state.MarkDirty();
        var watch = Stopwatch.StartNew();
        state.EnsureFresh();
        watch.Stop();

        Assert.Equal("Borrow copy promptly", BorrowTitle(state));
        Assert.True(watch.ElapsedMilliseconds >= 150, $"EnsureFresh returned after {watch.ElapsedMilliseconds} ms without waiting out the settle window.");
    }

    /// <summary>A change already past the settle window rebuilds on the next call.</summary>
    [Fact]
    public void SettledChangeRebuildsOnNextCall()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);

        RetitleBorrow(prepared.Path, "Borrow copy after settle");
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));
        state.EnsureFresh();

        Assert.Equal("Borrow copy after settle", BorrowTitle(state));
        Assert.False(state.IsDirty);
    }

    /// <summary>A change timestamp in the future waits at most one settle window, never the full remaining time.</summary>
    [Fact]
    public void FutureChangeTimestampWaitIsCappedAtSettle()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);

        RetitleBorrow(prepared.Path, "Borrow copy soon");
        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(5));
        var watch = Stopwatch.StartNew();
        state.EnsureFresh();
        watch.Stop();

        Assert.Equal("Borrow copy soon", BorrowTitle(state));
        Assert.True(watch.ElapsedMilliseconds < 15000, $"EnsureFresh waited {watch.ElapsedMilliseconds} ms for a future change timestamp.");
    }

    /// <summary>Task packets reuse the loaded judgment bundle until a rebuild drops it.</summary>
    [Fact]
    public void JudgmentBundleIsCachedUntilRebuild()
    {
        using var prepared = Model.ModelFixture.Prepare("small");
        using var state = OpenState(prepared);

        var (first, firstError) = ServeTools.TaskPacketText(state, BorrowId);
        Assert.False(firstError);
        Assert.Contains("Judgment provisions", first, StringComparison.Ordinal);
        var catalog = state.JudgmentCatalog;
        var manifest = state.JudgmentManifest;
        var conventions = state.JudgmentConventions;
        var waivers = state.JudgmentWaivers;
        Assert.NotNull(catalog);
        Assert.NotNull(manifest);

        var (second, secondError) = ServeTools.TaskPacketText(state, BorrowId);
        Assert.False(secondError);
        Assert.Same(catalog, state.JudgmentCatalog);
        Assert.Same(manifest, state.JudgmentManifest);
        Assert.Same(conventions, state.JudgmentConventions);
        Assert.Same(waivers, state.JudgmentWaivers);

        state.MarkDirtyAt(DateTime.UtcNow.AddMinutes(-10));
        state.EnsureFresh();
        Assert.Null(state.JudgmentCatalog);
        Assert.Null(state.JudgmentManifest);

        var (third, thirdError) = ServeTools.TaskPacketText(state, BorrowId);
        Assert.False(thirdError);
        Assert.NotNull(state.JudgmentCatalog);
        Assert.NotSame(catalog, state.JudgmentCatalog);
    }
}
