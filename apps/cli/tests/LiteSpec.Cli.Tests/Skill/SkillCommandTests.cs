using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Skill;

/// <summary>Tests for the retired top-level <c>litespec skill</c> command: sync owns the skill copy now.</summary>
public sealed class SkillCommandTests
{
    /// <summary>The retired skill command is an unknown command.</summary>
    /// <param name="args">The command arguments under the retired name.</param>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Theory(DisplayName = "the retired skill command is an unknown command")]
    [InlineData("skill")]
    [InlineData("skill add")]
    public void TheRetiredSkillCommandIsUnknown(string args)
    {
        var result = TestCli.Run(args.Split(' '));

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown command 'skill'.", result.Output, StringComparison.Ordinal);
    }
}
