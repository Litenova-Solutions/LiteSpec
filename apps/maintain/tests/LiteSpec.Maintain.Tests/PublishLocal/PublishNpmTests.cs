using System.Text.Json.Nodes;
using LiteSpec.Maintain.Tests.Support;
using PublishNpmEdits = LiteSpec.Maintain.PublishLocal.PublishNpm;

namespace LiteSpec.Maintain.Tests.PublishLocal;

/// <summary>Tests for the npm packs behind <c>litespec-maintain publish-local</c>.</summary>
public sealed class PublishNpmTests
{
    /// <summary>TarballFileName strips the scope and adds the version.</summary>
    /// <param name="package">The npm package name.</param>
    /// <param name="version">The dev version the tarball carries.</param>
    /// <param name="expected">The tarball file name.</param>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Theory]
    [InlineData("@litespec/ui-svelte", "7.0.0-dev.42", "litespec-ui-svelte-7.0.0-dev.42.tgz")]
    [InlineData("@litespec/eslint-plugin", "7.0.0-dev.42", "litespec-eslint-plugin-7.0.0-dev.42.tgz")]
    public void TarballFileNameStripsTheScopeAndAddsTheVersion(string package, string version, string expected)
    {
        Assert.Equal(expected, PublishNpmEdits.TarballFileName(package, version));
    }

    /// <summary>TarballPath joins the npm feed and the tarball file name.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void TarballPathJoinsTheNpmFeedAndTheTarballFileName()
    {
        using var temp = new TempFolder("publish-npm");
        var npmFeed = Path.Combine(temp.Path, "feed", "npm");
        var expected = Path.Combine(npmFeed, "litespec-ui-svelte-7.0.0-dev.42.tgz");

        Assert.Equal(expected, PublishNpmEdits.TarballPath(npmFeed, "@litespec/ui-svelte", "7.0.0-dev.42"));
    }

    /// <summary>NpmFeedFor names the npm folder under the feed.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void NpmFeedForNamesTheNpmFolderUnderTheFeed()
    {
        using var temp = new TempFolder("publish-npm");
        var feed = Path.Combine(temp.Path, "local-feed");

        Assert.Equal(Path.Combine(feed, "npm"), PublishNpmEdits.NpmFeedFor(feed));
    }

    /// <summary>PackageDirectory maps each npm package to its folder in the checkout.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void PackageDirectoryMapsEachNpmPackageToItsFolder()
    {
        using var temp = new TempFolder("publish-npm");

        Assert.Equal(
            Path.Combine(temp.Path, "apps", "ui-svelte"),
            PublishNpmEdits.PackageDirectory(temp.Path, "@litespec/ui-svelte"));
        Assert.Equal(
            Path.Combine(temp.Path, "apps", "eslint-plugin"),
            PublishNpmEdits.PackageDirectory(temp.Path, "@litespec/eslint-plugin"));
    }

    /// <summary>PackageDirectory refuses a package the command does not pack.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void PackageDirectoryRefusesAPackageTheCommandDoesNotPack()
    {
        using var temp = new TempFolder("publish-npm");

        Assert.Throws<InvalidOperationException>(() => PublishNpmEdits.PackageDirectory(temp.Path, "@litespec/other"));
    }

    /// <summary>FileReference names a tarball under the feed by a file: relative path.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void FileReferenceNamesATarballByAFileRelativePath()
    {
        using var temp = new TempFolder("publish-npm");
        var consumer = Path.Combine(temp.Path, "consumer");
        var tarball = Path.Combine(consumer, ".agents", "local-feed", "npm", "litespec-ui-svelte-7.0.0-dev.42.tgz");

        Assert.Equal(
            "file:.agents/local-feed/npm/litespec-ui-svelte-7.0.0-dev.42.tgz",
            PublishNpmEdits.FileReference(consumer, tarball));
    }

    /// <summary>FileReference names a tarball from a nested package by its own relative path.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void FileReferenceNamesATarballFromANestedPackage()
    {
        using var temp = new TempFolder("publish-npm");
        var consumer = Path.Combine(temp.Path, "consumer");
        var packageDir = Path.Combine(consumer, "apps", "web");
        var tarball = Path.Combine(consumer, ".agents", "local-feed", "npm", "litespec-ui-svelte-7.0.0-dev.42.tgz");

        Assert.Equal(
            "file:../../.agents/local-feed/npm/litespec-ui-svelte-7.0.0-dev.42.tgz",
            PublishNpmEdits.FileReference(packageDir, tarball));
    }

    /// <summary>SetPackageVersion moves the stated version.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetPackageVersionMovesTheStatedVersion()
    {
        var (text, changed) = PublishNpmEdits.SetPackageVersion(
            """
            {
              "name": "@litespec/ui-svelte",
              "version": "7.0.0"
            }
            """,
            "7.0.0-dev.42");

        Assert.True(changed);
        Assert.Equal("7.0.0-dev.42", JsonNode.Parse(text)!["version"]!.GetValue<string>());
    }

    /// <summary>SetPackageVersion leaves a current version alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetPackageVersionLeavesACurrentVersionAlone()
    {
        const string text = """
            {
              "name": "@litespec/ui-svelte",
              "version": "7.0.0-dev.42"
            }
            """;

        var (updated, changed) = PublishNpmEdits.SetPackageVersion(text, "7.0.0-dev.42");

        Assert.False(changed);
        Assert.Equal(text, updated);
    }

    /// <summary>SetPackageVersion refuses text that is not valid JSON.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetPackageVersionRefusesTextThatIsNotValidJson()
    {
        Assert.Throws<InvalidOperationException>(() => PublishNpmEdits.SetPackageVersion("{broken\n", "7.0.0-dev.42"));
    }

    /// <summary>NamesNpmPackage finds a LiteSpec package in a dependency section.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void NamesNpmPackageFindsALiteSpecPackageInADependencySection()
    {
        Assert.True(PublishNpmEdits.NamesNpmPackage("""
            {
              "name": "consumer",
              "dependencies": { "@litespec/ui-svelte": "7.0.0" }
            }
            """));
        Assert.False(PublishNpmEdits.NamesNpmPackage("""
            {
              "name": "consumer",
              "dependencies": { "svelte": "5.57.2" }
            }
            """));
    }

    /// <summary>SetNpmReferences rewrites both packages to file: tarball paths.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetNpmReferencesRewritesBothPackagesToFileTarballPaths()
    {
        using var temp = new TempFolder("publish-npm");
        var consumer = Path.Combine(temp.Path, "consumer");
        var npmFeed = Path.Combine(consumer, ".agents", "local-feed", "npm");
        var tarballs = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["@litespec/ui-svelte"] = Path.Combine(npmFeed, "litespec-ui-svelte-7.0.0-dev.42.tgz"),
            ["@litespec/eslint-plugin"] = Path.Combine(npmFeed, "litespec-eslint-plugin-7.0.0-dev.42.tgz"),
        };
        const string text = """
            {
              "name": "consumer",
              "dependencies": {
                "@litespec/ui-svelte": "7.0.0",
                "svelte": "5.57.2"
              },
              "devDependencies": {
                "@litespec/eslint-plugin": "7.0.0"
              }
            }
            """;

        var (updated, changed) = PublishNpmEdits.SetNpmReferences(text, consumer, tarballs);

        Assert.True(changed);
        var root = JsonNode.Parse(updated)!.AsObject();
        Assert.Equal(
            "file:.agents/local-feed/npm/litespec-ui-svelte-7.0.0-dev.42.tgz",
            root["dependencies"]!["@litespec/ui-svelte"]!.GetValue<string>());
        Assert.Equal(
            "file:.agents/local-feed/npm/litespec-eslint-plugin-7.0.0-dev.42.tgz",
            root["devDependencies"]!["@litespec/eslint-plugin"]!.GetValue<string>());
        Assert.Equal("5.57.2", root["dependencies"]!["svelte"]!.GetValue<string>());
    }

    /// <summary>SetNpmReferences leaves a current file: reference alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetNpmReferencesLeavesACurrentFileReferenceAlone()
    {
        using var temp = new TempFolder("publish-npm");
        var consumer = Path.Combine(temp.Path, "consumer");
        var tarballs = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["@litespec/ui-svelte"] = Path.Combine(consumer, ".agents", "local-feed", "npm", "litespec-ui-svelte-7.0.0-dev.42.tgz"),
        };
        const string text = """
            {
              "name": "consumer",
              "dependencies": {
                "@litespec/ui-svelte": "file:.agents/local-feed/npm/litespec-ui-svelte-7.0.0-dev.42.tgz"
              }
            }
            """;

        var (updated, changed) = PublishNpmEdits.SetNpmReferences(text, consumer, tarballs);

        Assert.False(changed);
        Assert.Equal(text, updated);
    }

    /// <summary>SetNpmReferences leaves a package with no LiteSpec package alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetNpmReferencesLeavesAPackageWithNoLiteSpecPackageAlone()
    {
        using var temp = new TempFolder("publish-npm");
        var consumer = Path.Combine(temp.Path, "consumer");
        var tarballs = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["@litespec/ui-svelte"] = Path.Combine(consumer, ".agents", "local-feed", "npm", "litespec-ui-svelte-7.0.0-dev.42.tgz"),
        };
        const string text = """
            {
              "name": "consumer",
              "dependencies": {
                "svelte": "5.57.2"
              }
            }
            """;

        var (updated, changed) = PublishNpmEdits.SetNpmReferences(text, consumer, tarballs);

        Assert.False(changed);
        Assert.Equal(text, updated);
    }

    /// <summary>SetNpmReferences refuses text that is not valid JSON.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetNpmReferencesRefusesTextThatIsNotValidJson()
    {
        using var temp = new TempFolder("publish-npm");

        Assert.Throws<InvalidOperationException>(() => PublishNpmEdits.SetNpmReferences(
            "{broken\n",
            temp.Path,
            new Dictionary<string, string>(StringComparer.Ordinal)));
    }

    /// <summary>NpmPackageFiles finds every package.json but skips node_modules.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void NpmPackageFilesFindsEveryPackageJsonButSkipsNodeModules()
    {
        using var temp = new TempFolder("publish-npm");
        var root = Path.Combine(temp.Path, "consumer");
        var nested = Path.Combine(root, "apps", "web");
        var skipped = Path.Combine(root, "node_modules", "svelte");
        Directory.CreateDirectory(nested);
        Directory.CreateDirectory(skipped);
        File.WriteAllText(Path.Combine(root, "package.json"), """{ "name": "consumer" }""");
        File.WriteAllText(Path.Combine(nested, "package.json"), """{ "name": "web" }""");
        File.WriteAllText(Path.Combine(skipped, "package.json"), """{ "name": "svelte" }""");

        var found = PublishNpmEdits.NpmPackageFiles(root).OrderBy(path => path, StringComparer.Ordinal).ToList();

        Assert.Equal(2, found.Count);
        Assert.Contains(Path.Combine(root, "package.json"), found, StringComparer.Ordinal);
        Assert.Contains(Path.Combine(nested, "package.json"), found, StringComparer.Ordinal);
    }
}
