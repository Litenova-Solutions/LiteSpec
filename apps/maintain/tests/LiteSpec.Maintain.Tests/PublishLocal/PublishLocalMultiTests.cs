using System.Text.Json.Nodes;
using LiteSpec.Maintain.Tests.Support;
using PublishLocalEdits = LiteSpec.Maintain.PublishLocal.PublishLocal;
using PublishNpmEdits = LiteSpec.Maintain.PublishLocal.PublishNpm;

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

    /// <summary>SetWorkspaceReferences rewrites the overrides entry and preserves comments, indentation, and unrelated lines.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetWorkspaceReferencesRewritesTheOverrideAndPreservesComments()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string text = """
            # the consumer workspace
            overrides:
              # the lint plugin pin
              '@litespec/eslint-plugin': 'file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.1.tgz' # local pin
              react: 18.0.0
            packages:
              - apps/*
            """;
        const string expected = """
            # the consumer workspace
            overrides:
              # the lint plugin pin
              '@litespec/eslint-plugin': 'file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz' # local pin
              react: 18.0.0
            packages:
              - apps/*
            """;

        var (updated, changed) = PublishNpmEdits.SetWorkspaceReferences(text, consumer, LintTarballs(consumer));

        Assert.True(changed);
        Assert.Equal(expected, updated);
    }

    /// <summary>SetWorkspaceReferences rewrites an entry nested under pnpm overrides.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetWorkspaceReferencesRewritesANestedPnpmOverridesEntry()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string text = """
            pnpm:
              overrides:
                "@litespec/eslint-plugin": "file:.agents/local-feed/npm/litespec-eslint-plugin-old.tgz"
            onlyBuiltDependencies: []
            """;
        const string expected = """
            pnpm:
              overrides:
                "@litespec/eslint-plugin": "file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz"
            onlyBuiltDependencies: []
            """;

        var (updated, changed) = PublishNpmEdits.SetWorkspaceReferences(text, consumer, LintTarballs(consumer));

        Assert.True(changed);
        Assert.Equal(expected, updated);
    }

    /// <summary>SetWorkspaceReferences rewrites an entry in a one-line flow overrides map.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetWorkspaceReferencesRewritesAFlowOverridesEntry()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string text = """overrides: { "@litespec/eslint-plugin": "file:old.tgz", "react": "18.0.0" }""";
        const string expected = """overrides: { "@litespec/eslint-plugin": "file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz", "react": "18.0.0" }""";

        var (updated, changed) = PublishNpmEdits.SetWorkspaceReferences(text, consumer, LintTarballs(consumer));

        Assert.True(changed);
        Assert.Equal(expected, updated);
    }

    /// <summary>SetWorkspaceReferences rewrites an unquoted entry.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetWorkspaceReferencesRewritesAnUnquotedEntry()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string text = """
            overrides:
              @litespec/eslint-plugin: file:old.tgz
            """;
        const string expected = """
            overrides:
              @litespec/eslint-plugin: file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz
            """;

        var (updated, changed) = PublishNpmEdits.SetWorkspaceReferences(text, consumer, LintTarballs(consumer));

        Assert.True(changed);
        Assert.Equal(expected, updated);
    }

    /// <summary>SetWorkspaceReferences leaves a file without a file: override for the package untouched.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetWorkspaceReferencesLeavesFilesWithoutAFileOverrideUntouched()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");

        const string noOverrides = """
            packages:
              - apps/*
            """;
        var (first, firstChanged) = PublishNpmEdits.SetWorkspaceReferences(noOverrides, consumer, LintTarballs(consumer));

        Assert.False(firstChanged);
        Assert.Equal(noOverrides, first);

        const string otherOnly = """
            overrides:
              react: 18.0.0
            """;
        var (second, secondChanged) = PublishNpmEdits.SetWorkspaceReferences(otherOnly, consumer, LintTarballs(consumer));

        Assert.False(secondChanged);
        Assert.Equal(otherOnly, second);

        const string versionPin = """
            overrides:
              '@litespec/eslint-plugin': '^7.0.0'
            """;
        var (third, thirdChanged) = PublishNpmEdits.SetWorkspaceReferences(versionPin, consumer, LintTarballs(consumer));

        Assert.False(thirdChanged);
        Assert.Equal(versionPin, third);
    }

    /// <summary>SetWorkspaceReferences leaves a current file: override alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetWorkspaceReferencesLeavesACurrentOverrideAlone()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string text = """
            overrides:
              '@litespec/eslint-plugin': 'file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz'
            """;

        var (updated, changed) = PublishNpmEdits.SetWorkspaceReferences(text, consumer, LintTarballs(consumer));

        Assert.False(changed);
        Assert.Equal(text, updated);
    }

    /// <summary>SetWorkspaceReferences preserves CRLF line endings.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetWorkspaceReferencesPreservesCrlfLineEndings()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        var text = string.Join("\r\n", ["overrides:", "  '@litespec/eslint-plugin': 'file:old.tgz'", "react: 18.0.0"]) + "\r\n";
        var expected = string.Join("\r\n", ["overrides:", "  '@litespec/eslint-plugin': 'file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz'", "react: 18.0.0"]) + "\r\n";

        var (updated, changed) = PublishNpmEdits.SetWorkspaceReferences(text, consumer, LintTarballs(consumer));

        Assert.True(changed);
        Assert.Equal(expected, updated);
    }

    /// <summary>NamesWorkspaceOverride finds a file: pin and misses a version pin and a file with no overrides.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void NamesWorkspaceOverrideFindsOnlyFilePins()
    {
        Assert.True(PublishNpmEdits.NamesWorkspaceOverride("""
            overrides:
              '@litespec/eslint-plugin': 'file:old.tgz'
            """));
        Assert.False(PublishNpmEdits.NamesWorkspaceOverride("""
            overrides:
              '@litespec/eslint-plugin': '^7.0.0'
            """));
        Assert.False(PublishNpmEdits.NamesWorkspaceOverride("packages:\n  - apps/*\n"));
    }

    /// <summary>SetNpmReferences rewrites a pnpm overrides file: pin in package.json and leaves a version pin alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetNpmReferencesRewritesAPnpmOverridesFilePin()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string text = """
            {
              "name": "consumer",
              "pnpm": {
                "overrides": {
                  "@litespec/eslint-plugin": "file:old.tgz",
                  "react": "18.0.0"
                }
              }
            }
            """;

        var (updated, changed) = PublishNpmEdits.SetNpmReferences(text, consumer, LintTarballs(consumer));

        Assert.True(changed);
        var overrides = JsonNode.Parse(updated)!.AsObject()["pnpm"]!.AsObject()["overrides"]!.AsObject();
        Assert.Equal(
            "file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz",
            overrides["@litespec/eslint-plugin"]!.GetValue<string>());
        Assert.Equal("18.0.0", overrides["react"]!.GetValue<string>());

        const string versionPin = """{ "pnpm": { "overrides": { "@litespec/eslint-plugin": "^7.0.0" } } }""";
        var (second, secondChanged) = PublishNpmEdits.SetNpmReferences(versionPin, consumer, LintTarballs(consumer));

        Assert.False(secondChanged);
        Assert.Equal(versionPin, second);
    }

    /// <summary>Repeated --consumer with --sync-reviewed and --help prints the usage and exits zero.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void RepeatedConsumerWithSyncReviewedHelpPrintsTheUsage()
    {
        var result = Cli.Run("publish-local", "--consumer", "first", "--consumer", "second", "--sync-reviewed", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("--sync-reviewed", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("reviewedLiteSpecVersion", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>SetUiAuditWorkspaceReferences rewrites the ui-audit override and preserves comments and unrelated lines.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetUiAuditWorkspaceReferencesRewritesTheOverride()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string text = """
            # the consumer workspace
            overrides:
              # the audit pin
              '@litespec/ui-audit': 'file:.agents/local-feed/npm/litespec-ui-audit-7.0.0-dev.1.tgz' # local pin
              react: 18.0.0
            packages:
              - apps/*
            """;
        const string expected = """
            # the consumer workspace
            overrides:
              # the audit pin
              '@litespec/ui-audit': 'file:.agents/local-feed/npm/litespec-ui-audit-7.0.0-dev.42.tgz' # local pin
              react: 18.0.0
            packages:
              - apps/*
            """;

        var (updated, changed) = PublishLocalEdits.SetUiAuditWorkspaceReferences(text, consumer, UiAuditTarball(consumer));

        Assert.True(changed);
        Assert.Equal(expected, updated);
    }

    /// <summary>SetUiAuditWorkspaceReferences rewrites an entry nested under pnpm overrides and in a flow map.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetUiAuditWorkspaceReferencesRewritesNestedAndFlowEntries()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string nested = """
            pnpm:
              overrides:
                "@litespec/ui-audit": "file:.agents/local-feed/npm/litespec-ui-audit-old.tgz"
            onlyBuiltDependencies: []
            """;
        const string nestedExpected = """
            pnpm:
              overrides:
                "@litespec/ui-audit": "file:.agents/local-feed/npm/litespec-ui-audit-7.0.0-dev.42.tgz"
            onlyBuiltDependencies: []
            """;

        var (nestedUpdated, nestedChanged) = PublishLocalEdits.SetUiAuditWorkspaceReferences(nested, consumer, UiAuditTarball(consumer));

        Assert.True(nestedChanged);
        Assert.Equal(nestedExpected, nestedUpdated);

        const string flow = """overrides: { "@litespec/ui-audit": "file:old.tgz", "react": "18.0.0" }""";
        const string flowExpected = """overrides: { "@litespec/ui-audit": "file:.agents/local-feed/npm/litespec-ui-audit-7.0.0-dev.42.tgz", "react": "18.0.0" }""";

        var (flowUpdated, flowChanged) = PublishLocalEdits.SetUiAuditWorkspaceReferences(flow, consumer, UiAuditTarball(consumer));

        Assert.True(flowChanged);
        Assert.Equal(flowExpected, flowUpdated);
    }

    /// <summary>SetUiAuditWorkspaceReferences leaves a version pin and a current file: pin alone; NamesUiAuditWorkspaceOverride finds only file pins.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetUiAuditWorkspaceReferencesLeavesVersionAndCurrentPinsAlone()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        const string versionPin = """
            overrides:
              '@litespec/ui-audit': '^7.0.0'
            """;

        var (versionUpdated, versionChanged) = PublishLocalEdits.SetUiAuditWorkspaceReferences(versionPin, consumer, UiAuditTarball(consumer));

        Assert.False(versionChanged);
        Assert.Equal(versionPin, versionUpdated);
        Assert.False(PublishLocalEdits.NamesUiAuditWorkspaceOverride(versionPin));

        const string current = """
            overrides:
              '@litespec/ui-audit': 'file:.agents/local-feed/npm/litespec-ui-audit-7.0.0-dev.42.tgz'
            """;

        var (currentUpdated, currentChanged) = PublishLocalEdits.SetUiAuditWorkspaceReferences(current, consumer, UiAuditTarball(consumer));

        Assert.False(currentChanged);
        Assert.Equal(current, currentUpdated);
        Assert.True(PublishLocalEdits.NamesUiAuditWorkspaceOverride(current));
        Assert.False(PublishLocalEdits.NamesUiAuditWorkspaceOverride("packages:\n  - apps/*\n"));
    }

    /// <summary>SetUiAuditWorkspaceReferences preserves CRLF line endings.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetUiAuditWorkspaceReferencesPreservesCrlfLineEndings()
    {
        using var temp = new TempFolder("publish-local-multi");
        var consumer = Path.Combine(temp.Path, "consumer");
        var text = string.Join("\r\n", ["overrides:", "  '@litespec/ui-audit': 'file:old.tgz'", "react: 18.0.0"]) + "\r\n";
        var expected = string.Join("\r\n", ["overrides:", "  '@litespec/ui-audit': 'file:.agents/local-feed/npm/litespec-ui-audit-7.0.0-dev.42.tgz'", "react: 18.0.0"]) + "\r\n";

        var (updated, changed) = PublishLocalEdits.SetUiAuditWorkspaceReferences(text, consumer, UiAuditTarball(consumer));

        Assert.True(changed);
        Assert.Equal(expected, updated);
    }

    /// <summary>The tarballs a workspace test packs the lint plugin at, under the consumer feed.</summary>
    /// <param name="consumer">The consumer folder the tarball path is relative to.</param>
    /// <returns>The tarball by package for the lint plugin.</returns>
    static Dictionary<string, string> LintTarballs(string consumer) => new(StringComparer.Ordinal)
    {
        ["@litespec/eslint-plugin"] = Path.Combine(consumer, ".agents", "local-feed", "npm", "litespec-eslint-plugin-7.0.0-dev.42.tgz"),
    };

    /// <summary>The absolute ui-audit tarball path under the consumer feed a workspace test states.</summary>
    /// <param name="consumer">The consumer folder the tarball path is relative to.</param>
    /// <returns>The absolute ui-audit tarball path.</returns>
    static string UiAuditTarball(string consumer) =>
        Path.Combine(consumer, ".agents", "local-feed", "npm", "litespec-ui-audit-7.0.0-dev.42.tgz");
}
