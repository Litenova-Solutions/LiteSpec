using System.Diagnostics;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves <c>litespec check --since</c> blocks the findings the base lacks, and that <c>--staged</c> is rejected.</summary>
public sealed class ModelCheckSinceTests
{
    /// <summary>Writes a test-results file holding no tests and commits it with the fixture, so no test-results finding differs between the base and the working tree.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    internal static void WriteEmptyTestResults(string root)
    {
        var folder = Path.Combine(root, "TestResults");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "results.trx"),
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n"
            + "<TestRun name=\"since-fixture\" xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\">\n"
            + "  <Results>\n"
            + "  </Results>\n"
            + "  <ResultSummary outcome=\"Completed\">\n"
            + "    <Counters total=\"0\" executed=\"0\" passed=\"0\" failed=\"0\" />\n"
            + "  </ResultSummary>\n"
            + "</TestRun>\n");
    }

    /// <summary>A staged check is rejected as an unknown option.</summary>
    /// <proves>litespec/core/language#name-commands-as-verbs-and-flags-by-what-they-set</proves>
    [Fact]
    public void CheckStagedIsRejected()
    {
        using var fixture = ModelFixture.Prepare("large");
        var result = TestCli.Run("check", "--root", fixture.Path, "--staged");

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown option '--staged'.", result.Output);
    }

    /// <summary>
    ///     A since check reads the same base when the root runs through a symbolic link, as a macOS
    ///     temporary folder does through /var: git names the repository by its resolved path, and the
    ///     base archive still meets the records under the root as given.
    /// </summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void CheckSinceReadsARootReachedThroughASymbolicLink()
    {
        using var fixture = ModelFixture.Prepare("large");
        using var links = TestCli.Temp("since-link");

        ModelCheckSinceSupport.CommitAll(fixture.Path);
        ModelCheckSinceSupport.ApplyOverlay(fixture.Path, "write-undeclared");

        var linked = Path.Combine(links.Path, "consumer");

        // A symbolic link on Windows needs a privilege a test run does not hold; a junction does not.
        if (OperatingSystem.IsWindows())
        {
            using var junction = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", linked, fixture.Path])
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            })!;
            junction.StandardOutput.ReadToEnd();
            junction.WaitForExit();
            Assert.Equal(0, junction.ExitCode);
        }
        else
        {
            Directory.CreateSymbolicLink(linked, fixture.Path);
        }

        var since = TestCli.Run("check", "--root", linked, "--since", "HEAD");

        Assert.Equal(1, since.Status);
        Assert.Contains("write-undeclared", since.Output);
        Assert.DoesNotContain("[S unchanged] [write-undeclared]", since.Output);
    }

    /// <summary>A since check blocks on new findings and reports the findings the base already holds as unchanged.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void CheckSinceBlocksOnlyNewFindings()
    {
        using var fixture = ModelFixture.Prepare("large");

        ModelCheckSinceSupport.CommitAll(fixture.Path);
        ModelCheckSinceSupport.ApplyOverlay(fixture.Path, "paging-undeclared");
        ModelCheckSinceSupport.CommitWork(fixture.Path, "paging break");
        ModelCheckSinceSupport.ApplyOverlay(fixture.Path, "write-undeclared");

        var since = TestCli.Run("check", "--root", fixture.Path, "--since", "HEAD");

        Assert.Equal(1, since.Status);
        Assert.Contains("Since HEAD:", since.Output);
        Assert.Contains(" new findings.", since.Output);
        Assert.Contains("paging-undeclared", since.Output);
        Assert.Contains("write-undeclared", since.Output);
        Assert.Contains("[G unchanged]", since.Output);

        var json = TestCli.Run("check", "--root", fixture.Path, "--since", "HEAD", "--format", "json");
        var (pagingOutcome, pagingReason) = ModelCheckSinceSupport.OutcomeOf(json.Stdout, "paging-undeclared");
        var (writeOutcome, _) = ModelCheckSinceSupport.OutcomeOf(json.Stdout, "write-undeclared");

        Assert.Equal(1, json.Status);
        Assert.Contains("\"scope\"", json.Output);
        Assert.Contains("\"since\"", json.Output);
        Assert.True(ModelCheckSinceSupport.NewFindingsOf(json.Stdout) >= 1);
        Assert.Equal("reported", pagingOutcome);
        Assert.Equal("unchanged", pagingReason);
        Assert.Equal("blocking", writeOutcome);

        var full = TestCli.Run("check", "--root", fixture.Path, "--format", "json");
        var (fullPaging, _) = ModelCheckSinceSupport.OutcomeOf(full.Stdout, "paging-undeclared");

        Assert.Equal(1, full.Status);
        Assert.Equal("blocking", fullPaging);
    }

    /// <summary>A since check on a clean tree reports everything and exits 0.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void CheckSinceWithNothingChangedExits0()
    {
        using var fixture = ModelFixture.Prepare("large", "write-undeclared");
        WriteEmptyTestResults(fixture.Path);

        ModelCheckSinceSupport.CommitAll(fixture.Path);

        var since = TestCli.Run("check", "--root", fixture.Path, "--since", "HEAD");

        // When the trees differ, the message names what git sees as changed, so a
        // difference that appears on one operating system only can be read from the log.
        Assert.True(
            since.Output.Contains("Since HEAD: 0 new findings.", StringComparison.Ordinal),
            $"{since.Output}\ngit status after the check:\n{ModelCheckSinceSupport.RunGit(fixture.Path, "status", "--porcelain", "--untracked-files=all")}");
        Assert.Equal(0, since.Status);
        Assert.Contains("write-undeclared", since.Output);
    }

}
