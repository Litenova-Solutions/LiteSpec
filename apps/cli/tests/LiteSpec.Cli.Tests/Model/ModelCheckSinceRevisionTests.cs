using System.Diagnostics;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves <c>litespec check --since</c> ignores tool output, and unknown revisions block every finding or none on a clean tree.</summary>
public sealed class ModelCheckSinceRevisionTests
{
    /// <summary>Files the tool writes under <c>.litespec/model</c> while it builds introduce no new since findings.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void CheckSinceIgnoresTheToolOutputFolder()
    {
        using var fixture = ModelFixture.Prepare("large", "write-undeclared");
        ModelCheckSinceTests.WriteEmptyTestResults(fixture.Path);

        ModelCheckSinceSupport.CommitAll(fixture.Path);

        var cache = Path.Combine(fixture.Path, ".litespec/model", "frontend-facts");
        Directory.CreateDirectory(cache);
        File.WriteAllText(Path.Combine(cache, "svelte-cached.json"), "{}");

        var since = TestCli.Run("check", "--root", fixture.Path, "--since", "HEAD");

        Assert.Contains("Since HEAD: 0 new findings.", since.Output);
        Assert.Equal(0, since.Status);
    }

    /// <summary>A since check whose base cannot be built blocks every finding and says why.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void CheckSinceWithUnknownRevisionBlocksEveryFinding()
    {
        using var fixture = ModelFixture.Prepare("large", "write-undeclared");

        ModelCheckSinceSupport.CommitAll(fixture.Path);

        var since = TestCli.Run("check", "--root", fixture.Path, "--since", "no-such-ref");

        Assert.Equal(1, since.Status);
        Assert.Contains("no-such-ref", since.Output);
        Assert.Contains("Every finding blocks.", since.Output);
        Assert.Contains("[S] [write-undeclared]", since.Output);

        var json = TestCli.Run("check", "--root", fixture.Path, "--since", "no-such-ref", "--format", "json");
        var (outcome, reason) = ModelCheckSinceSupport.OutcomeOf(json.Stdout, "write-undeclared");

        Assert.Equal(1, json.Status);
        Assert.Equal("blocking", outcome);
        Assert.Null(reason);
        Assert.Contains("no-such-ref", ModelCheckSinceSupport.BaseErrorOf(json.Stdout));
    }

    /// <summary>With no finding to block, an unreadable base still says why and exits 0.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void CheckSinceWithUnknownRevisionOnACleanTreeExits0()
    {
        using var fixture = ModelFixture.Prepare("large");
        ModelCheckSinceTests.WriteEmptyTestResults(fixture.Path);

        ModelCheckSinceSupport.CommitAll(fixture.Path);

        var since = TestCli.Run("check", "--root", fixture.Path, "--since", "no-such-ref");

        Assert.Equal(0, since.Status);
        Assert.Contains("no-such-ref", since.Output);
        Assert.Contains("Every finding blocks.", since.Output);
    }

    /// <summary>A since check blocks the use-case finding a deleted permission leaves two links away.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void CheckSinceBlocksAUseCaseBrokenByAPermissionDelete()
    {
        using var fixture = ModelFixture.Prepare("large");

        ModelCheckSinceSupport.CommitAll(fixture.Path);
        ModelCheckSinceSupport.RemovePermission(fixture.Path, "permission/borrow-copy");

        var since = TestCli.Run("check", "--root", fixture.Path, "--since", "HEAD", "--format", "json");

        Assert.Equal(1, since.Status);
        var (outcome, reason) = ModelCheckSinceSupport.OutcomeOfSubject(since.Stdout, "reference-unknown", "use-case/lending.borrow-copy");

        Assert.Equal("blocking", outcome);
        Assert.Null(reason);

        var text = TestCli.Run("check", "--root", fixture.Path, "--since", "HEAD");

        Assert.Equal(1, text.Status);
        Assert.Contains("[reference-unknown]", text.Output);
    }

}
