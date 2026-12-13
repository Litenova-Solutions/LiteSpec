using LiteSpec.Maintain.Tests.Support;
using PublishLocalEdits = LiteSpec.Maintain.PublishLocal.PublishLocal;

namespace LiteSpec.Maintain.Tests.PublishLocal;

/// <summary>Tests for <c>litespec-maintain publish-local</c> with several consumers: the repeatable <c>--consumer</c>, the one pack copied to each feed, the corepack fallback, and the phase timings.</summary>
public sealed class PublishLocalMultiTests
{
    /// <summary>ExtractConsumers takes every --consumer value in order, in both spellings.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ExtractConsumersTakesEveryConsumerValueInOrder()
    {
        var (consumers, remaining, error) = PublishLocalEdits.ExtractConsumers(
            ["--consumer", "first", "--fast", "--consumer=second", "--consumer", "third"]);

        Assert.Null(error);
        Assert.Equal(["first", "second", "third"], consumers);
        Assert.Equal(["--fast"], remaining);
    }

    /// <summary>ExtractConsumers keeps the value of --feed and --from-ci beside its option.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ExtractConsumersKeepsOtherOptionValuesBesideTheirOptions()
    {
        var (consumers, remaining, error) = PublishLocalEdits.ExtractConsumers(
            ["--feed", "feeddir", "--consumer", "only", "--from-ci", "42"]);

        Assert.Null(error);
        Assert.Equal(["only"], consumers);
        Assert.Equal(["--feed", "feeddir", "--from-ci", "42"], remaining);
    }

    /// <summary>ExtractConsumers refuses a --consumer with no value.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ExtractConsumersRefusesAConsumerWithNoValue()
    {
        var (consumers, remaining, error) = PublishLocalEdits.ExtractConsumers(["--consumer", "first", "--consumer"]);
        var (beforeFlag, flagRemaining, flagError) = PublishLocalEdits.ExtractConsumers(["--consumer", "--fast"]);

        Assert.Equal(["first"], consumers);
        Assert.Empty(remaining);
        Assert.Equal("Option --consumer needs a value.", error);
        Assert.Empty(beforeFlag);
        Assert.Equal(["--fast"], flagRemaining);
        Assert.Equal("Option --consumer needs a value.", flagError);
    }

    /// <summary>ExtractConsumers takes an empty --consumer= value so the command refuses it.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ExtractConsumersTakesAnEmptyConsumerValue()
    {
        var (consumers, _, error) = PublishLocalEdits.ExtractConsumers(["--consumer="]);

        Assert.Null(error);
        Assert.Equal([""], consumers);
    }

    /// <summary>ExtractConsumers leaves an unknown option in the remaining arguments for the shared parser to refuse.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ExtractConsumersLeavesUnknownOptionsInTheRemainingArguments()
    {
        var (consumers, remaining, error) = PublishLocalEdits.ExtractConsumers(["--consumer", "only", "--bogus"]);

        Assert.Null(error);
        Assert.Equal(["only"], consumers);
        Assert.Equal(["--bogus"], remaining);
    }

    /// <summary>Repeated --consumer with --help prints the usage and exits zero, naming the repeat.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void RepeatedConsumerWithHelpPrintsTheUsage()
    {
        var result = Cli.Run("publish-local", "--consumer", "first", "--consumer", "second", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("[--consumer <path> ...]", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("corepack", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("consumer-restore", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Repeated --consumer is not refused as a repeated option; the first missing consumer is refused.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void RepeatedConsumerIsNotRefusedAsARepeatedOption()
    {
        var result = Cli.Run("publish-local", "--consumer", "no-such-first", "--consumer", "no-such-second");

        Assert.Equal(2, result.Status);
        Assert.Contains("does not exist", result.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("is repeated", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>A repeated --consumer with no value on the last one is a usage error.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void RepeatedConsumerWithNoValueOnTheLastOneIsRefused()
    {
        var result = Cli.Run("publish-local", "--consumer", "some-consumer", "--consumer");

        Assert.Equal(2, result.Status);
        Assert.Contains("Option --consumer needs a value.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>The second consumer is refused when it holds no .litespec/project.yaml.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void TheSecondConsumerIsRefusedWhenItHoldsNoProjectFile()
    {
        using var temp = new TempFolder("publish-local-multi");
        var first = Path.Combine(temp.Path, "first");
        var second = Path.Combine(temp.Path, "second");
        Directory.CreateDirectory(Path.Combine(first, ".litespec"));
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(first, ".litespec", "project.yaml"), "name: first\n");

        var result = Cli.Run("publish-local", "--consumer", first, "--consumer", second);

        Assert.Equal(2, result.Status);
        Assert.Contains("holds no .litespec/project.yaml", result.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("is repeated", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>CopyFeedPackages copies the packed NuGet packages and npm tarballs to the other feed, and no others.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void CopyFeedPackagesCopiesThePackedPackagesToTheOtherFeed()
    {
        using var temp = new TempFolder("publish-local-multi");
        var source = Path.Combine(temp.Path, "first", ".agents", "local-feed");
        var target = Path.Combine(temp.Path, "second", ".agents", "local-feed");
        var sourceNpm = Path.Combine(source, "npm");
        Directory.CreateDirectory(sourceNpm);
        File.WriteAllText(Path.Combine(source, "LiteSpec.Cli.7.0.0-dev.42.nupkg"), "cli");
        File.WriteAllText(Path.Combine(source, "LiteSpec.Analyzers.7.0.0-dev.42.nupkg"), "analyzers");
        File.WriteAllText(Path.Combine(source, "Other.1.0.0.nupkg"), "other");
        File.WriteAllText(Path.Combine(sourceNpm, "litespec-eslint-plugin-7.0.0-dev.42.tgz"), "npm");

        var copied = PublishLocalEdits.CopyFeedPackages(
            source,
            target,
            ["LiteSpec.Cli.7.0.0-dev.42.nupkg", "LiteSpec.Analyzers.7.0.0-dev.42.nupkg"],
            ["litespec-eslint-plugin-7.0.0-dev.42.tgz"]);

        Assert.Equal(
            ["LiteSpec.Cli.7.0.0-dev.42.nupkg", "LiteSpec.Analyzers.7.0.0-dev.42.nupkg", "litespec-eslint-plugin-7.0.0-dev.42.tgz"],
            copied);
        Assert.Equal("cli", File.ReadAllText(Path.Combine(target, "LiteSpec.Cli.7.0.0-dev.42.nupkg")));
        Assert.Equal("npm", File.ReadAllText(Path.Combine(target, "npm", "litespec-eslint-plugin-7.0.0-dev.42.tgz")));
        Assert.False(File.Exists(Path.Combine(target, "Other.1.0.0.nupkg")));
    }

    /// <summary>CopyFeedPackages copies nothing when both feeds are the same folder.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void CopyFeedPackagesCopiesNothingIntoTheSameFeed()
    {
        using var temp = new TempFolder("publish-local-multi");
        var feed = Path.Combine(temp.Path, "local-feed");
        Directory.CreateDirectory(feed);
        File.WriteAllText(Path.Combine(feed, "LiteSpec.Cli.7.0.0-dev.42.nupkg"), "cli");

        var copied = PublishLocalEdits.CopyFeedPackages(feed, feed, ["LiteSpec.Cli.7.0.0-dev.42.nupkg"], []);

        Assert.Empty(copied);
        Assert.Equal("cli", File.ReadAllText(Path.Combine(feed, "LiteSpec.Cli.7.0.0-dev.42.nupkg")));
    }

    /// <summary>CopyFeedPackages refuses a packed package the source feed does not hold.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void CopyFeedPackagesRefusesAPackageTheSourceFeedDoesNotHold()
    {
        using var temp = new TempFolder("publish-local-multi");
        var source = Path.Combine(temp.Path, "source-feed");
        var target = Path.Combine(temp.Path, "target-feed");
        Directory.CreateDirectory(source);

        Assert.ThrowsAny<IOException>(() => PublishLocalEdits.CopyFeedPackages(source, target, ["missing.1.0.0.nupkg"], []));
    }

    /// <summary>PnpmLaunch runs pnpm itself when pnpm is on the PATH.</summary>
    /// <param name="pnpmOnPath">Whether pnpm is on the PATH.</param>
    /// <param name="corepackOnPath">Whether corepack is on the PATH.</param>
    /// <param name="expectedFile">The program the launch starts.</param>
    /// <param name="expectedPrefix">The arguments before the pnpm arguments.</param>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Theory]
    [InlineData(true, true, "pnpm", new string[0])]
    [InlineData(true, false, "pnpm", new string[0])]
    [InlineData(false, true, "corepack", new[] { "pnpm" })]
    [InlineData(false, false, "pnpm", new string[0])]
    public void PnpmLaunchFallsBackToCorepackOnlyWhenPnpmIsAbsent(bool pnpmOnPath, bool corepackOnPath, string expectedFile, string[] expectedPrefix)
    {
        var launch = PublishLocalEdits.PnpmLaunch(pnpmOnPath, corepackOnPath);

        Assert.Equal(expectedFile, launch.File);
        Assert.Equal(expectedPrefix, launch.Prefix);
    }

    /// <summary>IsOnPath finds an executable program in a folder, misses a non-executable file on Unix and a program that is not there; PathFolders splits the PATH value.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void IsOnPathFindsAProgramInAFolder()
    {
        using var temp = new TempFolder("publish-local-multi");
        var bin = Path.Combine(temp.Path, "bin");
        var other = Path.Combine(temp.Path, "other");
        Directory.CreateDirectory(bin);
        Directory.CreateDirectory(other);
        var corepack = Path.Combine(bin, "corepack");
        File.WriteAllText(corepack, "");

        if (OperatingSystem.IsWindows())
        {
            Assert.True(PublishLocalEdits.IsOnPath("corepack", [other, bin]));
        }
        else
        {
            // A file with no execute permission bit is not a program on Unix, so it does not count as on the PATH.
            Assert.False(PublishLocalEdits.IsOnPath("corepack", [other, bin]));

            File.SetUnixFileMode(
                corepack,
                File.GetUnixFileMode(corepack) | UnixFileMode.UserExecute);

            Assert.True(PublishLocalEdits.IsOnPath("corepack", [other, bin]));
        }

        Assert.False(PublishLocalEdits.IsOnPath("pnpm", [other, bin]));
        Assert.False(PublishLocalEdits.IsOnPath("corepack", []));
        Assert.Equal([other, bin], PublishLocalEdits.PathFolders(other + Path.PathSeparator + bin + Path.PathSeparator));
        Assert.Empty(PublishLocalEdits.PathFolders(null));
    }

    /// <summary>FormatTimings prints every phase in run order with the total last.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void FormatTimingsPrintsEveryPhaseInRunOrder()
    {
        Assert.Equal(
            string.Join(
                Environment.NewLine,
                ["Timings:", "fe-reader: 12 ms", "nuget-pack: 340 ms", "npm-pack: 56 ms", "consumer-restore: 78 ms", "total: 500 ms"]),
            PublishLocalEdits.FormatTimings(12, 340, 56, 78, 500));
    }
}
