using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Init;

/// <summary>Tests for the retired <c>litespec init --skill</c> options and the retired CLAUDE.md notice.</summary>
public sealed class InitSkillTests
{
    /// <summary>Init with a retired skill option is a usage error and writes no project.</summary>
    /// <param name="option">The retired option form.</param>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Theory(DisplayName = "init with a retired skill option is a usage error")]
    [InlineData("--skill")]
    [InlineData("--skill-global")]
    public void InitWithARetiredSkillOptionIsAUsageError(string option)
    {
        using var consumer = TestCli.Temp("init-retired-skill-option");
        string[] args = option == "--skill"
            ? ["init", "--preset", "records", "--size", "small", "--root", consumer.Path, "--skill", "agents"]
            : ["init", "--preset", "records", "--size", "small", "--root", consumer.Path, "--skill-global"];

        var result = TestCli.Run(args);

        Assert.Equal(2, result.Status);
        Assert.False(File.Exists(Path.Combine(consumer.Path, ".litespec", "project.yaml")));
        Assert.False(File.Exists(Path.Combine(consumer.Path, "AGENTS.md")));
    }

    /// <summary>Init without a skill option prints the check as its next step and names no skill install command.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "init without a skill option prints the check as its next step")]
    public void InitWithoutSkillOptionPrintsTheCheckAsNextStep()
    {
        using var consumer = TestCli.Temp("init-next-step");

        var result = TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Next step: dotnet litespec check", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("skill add", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Init prints no CLAUDE.md notice when the root holds a CLAUDE.md that does not import AGENTS.md.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "init stays quiet about a CLAUDE.md that does not import AGENTS.md")]
    public void InitStaysQuietAboutClaudeWithoutImport()
    {
        using var consumer = TestCli.Temp("init-claude-quiet");
        File.WriteAllText(Path.Combine(consumer.Path, "CLAUDE.md"), "# Claude\n\nOur notes.\n");

        var result = TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("does not import AGENTS.md", result.Stdout, StringComparison.Ordinal);
    }
}
