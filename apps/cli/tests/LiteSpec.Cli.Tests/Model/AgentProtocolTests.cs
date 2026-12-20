using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves <c>litespec sync</c> writes the single generated region and <c>litespec check</c> reports a missing or drifted one.</summary>
public sealed class AgentProtocolTests
{
    /// <summary>Sync inserts the region into an agent context that holds none, and the check passes on it.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact]
    public void SyncInsertsTheRegionAndTheCheckPasses()
    {
        using var fixture = PrepareSynced();
        var agents = Path.Combine(fixture.Path, "AGENTS.md");
        File.WriteAllText(agents, "# Notes\n\nOur notes.\n");

        var synced = TestCli.Run("sync", "--root", fixture.Path);
        Assert.True(synced.Status == 0, synced.Output);
        Assert.Contains("AGENTS.md", synced.Stdout, StringComparison.Ordinal);

        var text = File.ReadAllText(agents);
        Assert.Contains("<!-- generated:litespec -->", text, StringComparison.Ordinal);
        Assert.Contains("<!-- /generated:litespec -->", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__LITESPEC_VERSION__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__SIZE__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__SHAPE__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__STACKS__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__EXTENSIONS__", text, StringComparison.Ordinal);
        Assert.DoesNotContain("__PERSISTENCE_EXTENSIONS__", text, StringComparison.Ordinal);

        var checkedResult = TestCli.Run("check", "--root", fixture.Path);
        Assert.True(checkedResult.Status == 0, checkedResult.Output);
        Assert.DoesNotContain("agent-protocol-drift", checkedResult.Output, StringComparison.Ordinal);
    }

    /// <summary>Check blocks on a missing region, and sync inserts it after the first heading.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact]
    public void CheckReportsAMissingRegionAndSyncInsertsIt()
    {
        using var fixture = PrepareSynced();
        var agents = Path.Combine(fixture.Path, "AGENTS.md");
        File.WriteAllText(agents, "# Notes\n\nOur notes.\n");

        var missing = TestCli.Run("check", "--root", fixture.Path);
        Assert.Equal(1, missing.Status);
        Assert.Contains("[agent-protocol-missing]", missing.Output, StringComparison.Ordinal);
        Assert.Contains("agent-protocol-missing (level G)", missing.Output, StringComparison.Ordinal);

        var synced = TestCli.Run("sync", "--root", fixture.Path);
        Assert.True(synced.Status == 0, synced.Output);

        var text = File.ReadAllText(agents);
        Assert.Contains("# Notes\n", text, StringComparison.Ordinal);
        Assert.Contains("Our notes.\n", text, StringComparison.Ordinal);
        Assert.Contains("<!-- generated:litespec -->", text, StringComparison.Ordinal);
        Assert.True(
            text.IndexOf("# Notes\n", StringComparison.Ordinal) < text.IndexOf("<!-- generated:litespec -->", StringComparison.Ordinal)
            && text.IndexOf("<!-- /generated:litespec -->", StringComparison.Ordinal) < text.IndexOf("Our notes.\n", StringComparison.Ordinal));

        var checkedResult = TestCli.Run("check", "--root", fixture.Path);
        Assert.True(checkedResult.Status == 0, checkedResult.Output);
    }

    /// <summary>Check blocks on drift after a hand edit inside the region, and sync rewrites it.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact]
    public void CheckReportsDriftAndSyncRewritesIt()
    {
        using var fixture = PrepareSynced();
        File.WriteAllText(Path.Combine(fixture.Path, "AGENTS.md"), "# Notes\n\nOur notes.\n");
        Assert.True(TestCli.Run("sync", "--root", fixture.Path).Status == 0);

        var agents = Path.Combine(fixture.Path, "AGENTS.md");
        var text = File.ReadAllText(agents);
        File.WriteAllText(
            agents,
            text.Replace("<!-- generated:litespec -->\n", "<!-- generated:litespec -->\ndrift\n", StringComparison.Ordinal));

        var drifted = TestCli.Run("check", "--root", fixture.Path);
        Assert.Equal(1, drifted.Status);
        Assert.Contains("[agent-protocol-drift]", drifted.Output, StringComparison.Ordinal);
        Assert.Contains("agent-protocol-drift (level G)", drifted.Output, StringComparison.Ordinal);

        var rewritten = TestCli.Run("sync", "--root", fixture.Path);
        Assert.True(rewritten.Status == 0, rewritten.Output);
        Assert.DoesNotContain("drift\n", File.ReadAllText(agents), StringComparison.Ordinal);

        var checkedResult = TestCli.Run("check", "--root", fixture.Path);
        Assert.True(checkedResult.Status == 0, checkedResult.Output);
    }

    /// <summary>A region rendered by another install of the release, with its own version spelling, does not drift.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact]
    public void RegionFromAnotherInstallDoesNotDrift()
    {
        using var fixture = PrepareSynced();
        File.WriteAllText(Path.Combine(fixture.Path, "AGENTS.md"), "# Notes\n\nOur notes.\n");
        Assert.True(TestCli.Run("sync", "--root", fixture.Path).Status == 0);

        var agents = Path.Combine(fixture.Path, "AGENTS.md");
        var lines = File.ReadAllText(agents).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            if (lines[index].StartsWith("This project follows LiteSpec ", StringComparison.Ordinal))
            {
                var colon = lines[index].IndexOf(':', StringComparison.Ordinal);
                lines[index] = "This project follows LiteSpec 7.0.0-dev.20990101000000" + lines[index][colon..];
            }
        }

        File.WriteAllText(agents, string.Join('\n', lines));

        var result = TestCli.Run("check", "--root", fixture.Path);
        Assert.True(result.Status == 0, result.Output);
        Assert.DoesNotContain("agent-protocol-drift", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Sync leaves a current region alone on the next run.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact]
    public void SyncLeavesACurrentRegionAlone()
    {
        using var fixture = PrepareSynced();
        File.WriteAllText(Path.Combine(fixture.Path, "AGENTS.md"), "# Notes\n\nOur notes.\n");
        var first = TestCli.Run("sync", "--root", fixture.Path);
        Assert.True(first.Status == 0, first.Output);
        var agents = Path.Combine(fixture.Path, "AGENTS.md");
        var afterFirst = File.ReadAllText(agents);

        var second = TestCli.Run("sync", "--root", fixture.Path);
        Assert.True(second.Status == 0, second.Output);
        Assert.Equal(afterFirst, File.ReadAllText(agents));
        Assert.DoesNotContain("AGENTS.md", second.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Check stays clean when the project holds no agent context at all.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact]
    public void CheckStaysCleanWithoutAnAgentContext()
    {
        using var fixture = PrepareSynced();
        Assert.False(File.Exists(Path.Combine(fixture.Path, "AGENTS.md")));

        var result = TestCli.Run("check", "--root", fixture.Path);
        Assert.True(result.Status == 0, result.Output);
        Assert.DoesNotContain("agent-protocol-drift", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Prepares the small fixture, removes the hand-written files that v7 sync renders as sealed generated files under Definitions and Inputs folders, and syncs so every generated file stands.</summary>
    /// <returns>The prepared fixture folder.</returns>
    static TempFolder PrepareSynced()
    {
        var fixture = ModelFixture.Prepare("small");
        var modules = Path.Combine(fixture.Path, "apps", "api", "src", "Modules");
        foreach (var file in Directory.GetFiles(modules, "*.cs", SearchOption.AllDirectories))
        {
            var segments = file.Split(Path.DirectorySeparatorChar);
            if (!file.EndsWith(".generated.cs", StringComparison.Ordinal)
                && (segments.Contains("Definitions") || segments.Contains("Inputs")))
            {
                File.Delete(file);
            }
        }

        var synced = TestCli.Run("sync", "--root", fixture.Path);
        Assert.True(synced.Status == 0, synced.Output);
        return fixture;
    }
}
