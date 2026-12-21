using System.Text.Json.Nodes;
using LiteSpec.Maintain.Tests.Support;
using PublishLocalEdits = LiteSpec.Maintain.PublishLocal.PublishLocal;
using PublishNpmEdits = LiteSpec.Maintain.PublishLocal.PublishNpm;

namespace LiteSpec.Maintain.Tests.PublishLocal;

/// <summary>Tests for the file edits behind <c>litespec-maintain publish-local</c>.</summary>
public sealed class PublishLocalTests
{
    /// <summary>DevVersion stamps the release with the UTC timestamp.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void DevVersionStampsTheReleaseWithTheUtcTimestamp()
    {
        Assert.Equal(
            "7.0.0-dev.20261124090000",
            PublishLocalEdits.DevVersion("7.0.0", new DateTime(2026, 11, 24, 9, 0, 0, DateTimeKind.Utc)));
    }

    /// <summary>CiDevVersion names the CI build from the run number.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void CiDevVersionNamesTheCiBuildFromTheRunNumber()
    {
        Assert.Equal("7.0.0-dev.42", PublishLocalEdits.CiDevVersion("7.0.0", "42"));
    }

    /// <summary>IsRunNumber accepts a positive whole number and refuses the rest.</summary>
    /// <param name="value">The option value.</param>
    /// <param name="expected">Whether the value names a CI run.</param>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Theory]
    [InlineData("1", true)]
    [InlineData("42", true)]
    [InlineData("", false)]
    [InlineData("0", false)]
    [InlineData("00", false)]
    [InlineData("-1", false)]
    [InlineData("4a", false)]
    [InlineData("4.2", false)]
    [InlineData(" 42", false)]
    public void IsRunNumberAcceptsAPositiveWholeNumberAndRefusesTheRest(string value, bool expected)
    {
        Assert.Equal(expected, PublishLocalEdits.IsRunNumber(value));
    }

    /// <summary>FeedValueFor names a feed under the consumer by its relative path.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void FeedValueForNamesAFeedUnderTheConsumerByItsRelativePath()
    {
        using var temp = new TempFolder("publish-local");
        var consumer = Path.Combine(temp.Path, "consumer");
        var feed = Path.Combine(consumer, ".agents", "local-feed");

        Assert.Equal(".agents/local-feed", PublishLocalEdits.FeedValueFor(feed, consumer));
    }

    /// <summary>EnsureFeedSource creates the config when the consumer holds none.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void EnsureFeedSourceCreatesTheConfigWhenTheConsumerHoldsNone()
    {
        var (text, changed) = PublishLocalEdits.EnsureFeedSource(null, ".agents/local-feed");

        Assert.True(changed);
        Assert.Equal(
            """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="litespec-local" value=".agents/local-feed" />
              </packageSources>
            </configuration>

            """,
            text);
    }

    /// <summary>EnsureFeedSource adds the source beside the other sources.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void EnsureFeedSourceAddsTheSourceBesideTheOtherSources()
    {
        var config = """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
              </packageSources>
            </configuration>

            """;

        var (text, changed) = PublishLocalEdits.EnsureFeedSource(config, ".agents/local-feed");

        Assert.True(changed);
        Assert.Equal(
            """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
                <add key="litespec-local" value=".agents/local-feed" />
              </packageSources>
            </configuration>

            """,
            text);
    }

    /// <summary>EnsureFeedSource moves an existing source to the feed.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void EnsureFeedSourceMovesAnExistingSourceToTheFeed()
    {
        var config = """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
                <add key="litespec-local" value="old/feed" />
              </packageSources>
            </configuration>

            """;

        var (text, changed) = PublishLocalEdits.EnsureFeedSource(config, ".agents/local-feed");

        Assert.True(changed);
        Assert.Equal(
            """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
                <add key="litespec-local" value=".agents/local-feed" />
              </packageSources>
            </configuration>

            """,
            text);
    }

    /// <summary>EnsureFeedSource leaves a current source alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void EnsureFeedSourceLeavesACurrentSourceAlone()
    {
        var config = """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="litespec-local" value=".agents/local-feed" />
              </packageSources>
            </configuration>

            """;

        var (text, changed) = PublishLocalEdits.EnsureFeedSource(config, ".agents/local-feed");

        Assert.False(changed);
        Assert.Equal(config, text);
    }

    /// <summary>EnsureFeedSource refuses a config with no configuration element.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void EnsureFeedSourceRefusesAConfigWithNoConfigurationElement()
    {
        Assert.Throws<InvalidOperationException>(() => PublishLocalEdits.EnsureFeedSource("not xml\n", ".agents/local-feed"));
    }

    /// <summary>SetToolVersion creates the manifest when the consumer holds none.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetToolVersionCreatesTheManifestWhenTheConsumerHoldsNone()
    {
        var (text, changed) = PublishLocalEdits.SetToolVersion(null, "7.0.0-dev.20261124090000");

        Assert.True(changed);
        Assert.Equal(
            """
            {
              "version": 1,
              "isRoot": true,
              "tools": {
                "LiteSpec.Cli": {
                  "version": "7.0.0-dev.20261124090000",
                  "commands": ["litespec"]
                }
              }
            }

            """,
            text);
    }

    /// <summary>SetToolVersion replaces only the pinned version.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetToolVersionReplacesOnlyThePinnedVersion()
    {
        var manifest = """
            {
              "version": 1,
              "isRoot": true,
              "tools": {
                "LiteSpec.Cli": {
                  "version": "7.0.0",
                  "commands": ["litespec"]
                }
              }
            }

            """;

        var (text, changed) = PublishLocalEdits.SetToolVersion(manifest, "7.0.0-dev.20261124090000");

        Assert.True(changed);
        Assert.Equal(manifest.Replace("7.0.0", "7.0.0-dev.20261124090000", StringComparison.Ordinal), text);
    }

    /// <summary>SetToolVersion leaves a current manifest alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetToolVersionLeavesACurrentManifestAlone()
    {
        var manifest = PublishLocalEdits.ToolManifest("7.0.0-dev.20261124090000");

        var (text, changed) = PublishLocalEdits.SetToolVersion(manifest, "7.0.0-dev.20261124090000");

        Assert.False(changed);
        Assert.Equal(manifest, text);
    }

    /// <summary>SetToolVersion adds the entry when the manifest holds other tools.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetToolVersionAddsTheEntryWhenTheManifestHoldsOtherTools()
    {
        var manifest = """
            {
              "version": 1,
              "isRoot": true,
              "tools": {
                "other.tool": {
                  "version": "1.2.3",
                  "commands": ["other"]
                }
              }
            }

            """;

        var (text, changed) = PublishLocalEdits.SetToolVersion(manifest, "7.0.0-dev.20261124090000");

        Assert.True(changed);
        Assert.Contains("\"LiteSpec.Cli\"", text, StringComparison.Ordinal);
        Assert.Contains("\"7.0.0-dev.20261124090000\"", text, StringComparison.Ordinal);
        Assert.Contains("\"other.tool\"", text, StringComparison.Ordinal);
    }

    /// <summary>SetToolVersion refuses a manifest that is not valid JSON.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetToolVersionRefusesAManifestThatIsNotValidJson()
    {
        Assert.Throws<InvalidOperationException>(() => PublishLocalEdits.SetToolVersion("{broken\n", "7.0.0-dev.20261124090000"));
    }

    /// <summary>AnalyzerVersionIn reads the version from central and direct references.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void AnalyzerVersionInReadsTheVersionFromCentralAndDirectReferences()
    {
        Assert.Equal(
            "7.0.0",
            PublishLocalEdits.AnalyzerVersionIn("""
                <Project>
                  <ItemGroup>
                    <PackageVersion Include="LiteSpec.Analyzers" Version="7.0.0" />
                  </ItemGroup>
                </Project>

                """));
        Assert.Equal(
            "7.0.0",
            PublishLocalEdits.AnalyzerVersionIn("""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Version="7.0.0" Include="LiteSpec.Analyzers" />
                  </ItemGroup>
                </Project>

                """));
        Assert.Equal(
            "7.0.0",
            PublishLocalEdits.AnalyzerVersionIn("""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="LiteSpec.Analyzers">
                      <Version>7.0.0</Version>
                    </PackageReference>
                  </ItemGroup>
                </Project>

                """));
        Assert.Null(PublishLocalEdits.AnalyzerVersionIn("""
            <Project>
              <ItemGroup>
                <PackageVersion Include="YamlDotNet" Version="18.1.0" />
              </ItemGroup>
            </Project>

            """));
    }

    /// <summary>SetAnalyzerVersion moves every stated analyzer version.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetAnalyzerVersionMovesEveryStatedAnalyzerVersion()
    {
        var props = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="YamlDotNet" Version="18.1.0" />
                <PackageVersion Include="LiteSpec.Analyzers" Version="7.0.0" />
              </ItemGroup>
            </Project>

            """;

        var (text, changed) = PublishLocalEdits.SetAnalyzerVersion(props, "7.0.0-dev.20261124090000");

        Assert.Equal(1, changed);
        Assert.Contains("<PackageVersion Include=\"LiteSpec.Analyzers\" Version=\"7.0.0-dev.20261124090000\" />", text, StringComparison.Ordinal);
        Assert.Contains("<PackageVersion Include=\"YamlDotNet\" Version=\"18.1.0\" />", text, StringComparison.Ordinal);
    }

    /// <summary>SetAnalyzerVersion leaves a current version alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetAnalyzerVersionLeavesACurrentVersionAlone()
    {
        var props = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="LiteSpec.Analyzers" Version="7.0.0-dev.20261124090000" />
              </ItemGroup>
            </Project>

            """;

        var (text, changed) = PublishLocalEdits.SetAnalyzerVersion(props, "7.0.0-dev.20261124090000");

        Assert.Equal(0, changed);
        Assert.Equal(props, text);
    }

    /// <summary>LiteSpecPackageVersionIn reads the first LiteSpec package version in a file.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void LiteSpecPackageVersionInReadsTheFirstLiteSpecPackageVersion()
    {
        Assert.Equal(
            "7.0.0",
            PublishLocalEdits.LiteSpecPackageVersionIn("""
                <Project>
                  <ItemGroup>
                    <PackageVersion Include="YamlDotNet" Version="18.1.0" />
                    <PackageVersion Include="LiteSpec.Model" Version="7.0.0" />
                  </ItemGroup>
                </Project>

                """));
        Assert.Null(PublishLocalEdits.LiteSpecPackageVersionIn("""
            <Project>
              <ItemGroup>
                <PackageVersion Include="YamlDotNet" Version="18.1.0" />
              </ItemGroup>
            </Project>

            """));
    }

    /// <summary>SetLiteSpecPackageVersions moves every LiteSpec package version and leaves third-party versions alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetLiteSpecPackageVersionsMovesEveryLiteSpecPackageVersion()
    {
        var props = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="YamlDotNet" Version="18.1.0" />
                <PackageVersion Include="LiteSpec.Analyzers" Version="7.0.0" />
                <PackageVersion Include="LiteSpec.Model" Version="6.0.0" />
              </ItemGroup>
            </Project>

            """;

        var (text, changed) = PublishLocalEdits.SetLiteSpecPackageVersions(props, "7.0.0-dev.20261124090000");

        Assert.Equal(2, changed);
        Assert.Contains("<PackageVersion Include=\"LiteSpec.Analyzers\" Version=\"7.0.0-dev.20261124090000\" />", text, StringComparison.Ordinal);
        Assert.Contains("<PackageVersion Include=\"LiteSpec.Model\" Version=\"7.0.0-dev.20261124090000\" />", text, StringComparison.Ordinal);
        Assert.Contains("<PackageVersion Include=\"YamlDotNet\" Version=\"18.1.0\" />", text, StringComparison.Ordinal);
    }

    /// <summary>SetLiteSpecPackageVersions moves a LiteSpec package version stated as a child element.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetLiteSpecPackageVersionsMovesAChildElementVersion()
    {
        var project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="LiteSpec.Model">
                  <Version>6.0.0</Version>
                </PackageReference>
              </ItemGroup>
            </Project>

            """;

        var (text, changed) = PublishLocalEdits.SetLiteSpecPackageVersions(project, "7.0.0-dev.42");

        Assert.Equal(1, changed);
        Assert.Contains("<Version>7.0.0-dev.42</Version>", text, StringComparison.Ordinal);
    }

    /// <summary>PinLiteSpecReferences rewrites central package files and direct project references under a consumer.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void PinLiteSpecReferencesRewritesCentralAndDirectReferences()
    {
        using var temp = new TempFolder("publish-local");
        var consumer = Path.Combine(temp.Path, "consumer");
        var central = Path.Combine(consumer, "apps", "api", "Directory.Packages.props");
        var direct = Path.Combine(consumer, "apps", "api", "src", "Sample.csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(central)!);
        Directory.CreateDirectory(Path.GetDirectoryName(direct)!);
        File.WriteAllText(
            central,
            """
            <Project>
              <ItemGroup>
                <PackageVersion Include="LiteSpec.Model" Version="6.0.0" />
              </ItemGroup>
            </Project>

            """);
        File.WriteAllText(
            direct,
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="LiteSpec.Analyzers" Version="6.0.0" />
              </ItemGroup>
            </Project>

            """);

        var pinned = PublishLocalEdits.PinLiteSpecReferences(consumer, "7.0.0-dev.42");

        Assert.Equal(2, pinned.Count);
        Assert.Contains(pinned, entry => entry.File == central && entry.Changed == 1 && entry.Text.Contains("7.0.0-dev.42", StringComparison.Ordinal));
        Assert.Contains(pinned, entry => entry.File == direct && entry.Changed == 1 && entry.Text.Contains("7.0.0-dev.42", StringComparison.Ordinal));
    }

    /// <summary>ReviewedVersionIn reads the stated reviewed version, plain or quoted, and misses a file that states none.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ReviewedVersionInReadsTheStatedVersion()
    {
        Assert.Equal("6.2.0", PublishLocalEdits.ReviewedVersionIn("reviewedLiteSpecVersion: 6.2.0\n"));
        Assert.Equal("6.2.0", PublishLocalEdits.ReviewedVersionIn("reviewedLiteSpecVersion: \"6.2.0\"\n"));
        Assert.Equal(
            "7.0.0",
            PublishLocalEdits.ReviewedVersionIn("# reviewedLiteSpecVersion: 1.0.0\nreviewedLiteSpecVersion: 7.0.0\n"));
        Assert.Null(PublishLocalEdits.ReviewedVersionIn("schemaVersion: 2\n"));
    }

    /// <summary>IsOlderReviewedVersion compares release bases and refuses a version with no numeric base.</summary>
    /// <param name="current">The stated reviewed version.</param>
    /// <param name="baseVersion">The release base version.</param>
    /// <param name="expected">Whether the stated version is older.</param>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Theory]
    [InlineData("6.1.0", "7.0.0", true)]
    [InlineData("7.0.0", "7.0.0", false)]
    [InlineData("7.0.0-dev.42", "7.0.0", false)]
    [InlineData("7.0.0-rc.1", "7.0.0", false)]
    [InlineData("8.0.0", "7.0.0", false)]
    [InlineData("garbage", "7.0.0", false)]
    public void IsOlderReviewedVersionComparesReleaseBases(string current, string baseVersion, bool expected)
    {
        Assert.Equal(expected, PublishLocalEdits.IsOlderReviewedVersion(current, baseVersion));
    }

    /// <summary>SetReviewedVersion moves an older stated version to the release base and keeps the rest of the line.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetReviewedVersionMovesAnOlderStatedVersionToTheReleaseBase()
    {
        const string text = """
            schemaVersion: 2
            reviewedLiteSpecVersion: 6.2.0 # reviewed last release
            paths:
              behaviorDocs: .litespec/behavior

            """;

        var (updated, changed) = PublishLocalEdits.SetReviewedVersion(text, "7.0.0", syncReviewed: false);

        Assert.True(changed);
        Assert.Equal(text.Replace("6.2.0", "7.0.0", StringComparison.Ordinal), updated);
    }

    /// <summary>SetReviewedVersion leaves an equal, suffixed or newer stated version alone without a sync.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetReviewedVersionLeavesANotOlderStatedVersionAlone()
    {
        foreach (var stated in new[] { "7.0.0", "7.0.0-dev.42", "7.0.0-rc.1", "8.0.0" })
        {
            var text = $"reviewedLiteSpecVersion: {stated}\n";

            var (updated, changed) = PublishLocalEdits.SetReviewedVersion(text, "7.0.0", syncReviewed: false);

            Assert.False(changed, stated);
            Assert.Equal(text, updated);
        }
    }

    /// <summary>SetReviewedVersion with a sync moves any stated version to the release base.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetReviewedVersionWithASyncMovesAnyStatedVersion()
    {
        foreach (var stated in new[] { "7.0.0-dev.42", "8.0.0" })
        {
            var text = $"reviewedLiteSpecVersion: {stated}\n";

            var (updated, changed) = PublishLocalEdits.SetReviewedVersion(text, "7.0.0", syncReviewed: true);

            Assert.True(changed, stated);
            Assert.Equal("reviewedLiteSpecVersion: 7.0.0\n", updated);
        }
    }

    /// <summary>SetReviewedVersion never writes a dev version, even when the release text carries one.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetReviewedVersionNeverWritesADevVersion()
    {
        const string text = "reviewedLiteSpecVersion: 6.0.0\n";

        var (updated, changed) = PublishLocalEdits.SetReviewedVersion(text, "7.0.0-dev.20261124090000", syncReviewed: false);

        Assert.True(changed);
        Assert.Equal("reviewedLiteSpecVersion: 7.0.0\n", updated);
        Assert.DoesNotContain("-dev.", updated, StringComparison.Ordinal);
    }

    /// <summary>SetReviewedVersion keeps a quoted stated version quoted.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetReviewedVersionKeepsAQuotedStatedVersionQuoted()
    {
        const string text = "reviewedLiteSpecVersion: \"6.0.0\"\n";

        var (updated, changed) = PublishLocalEdits.SetReviewedVersion(text, "7.0.0", syncReviewed: false);

        Assert.True(changed);
        Assert.Equal("reviewedLiteSpecVersion: \"7.0.0\"\n", updated);
    }

    /// <summary>SetReviewedVersion leaves a project file with no stated version or a base with no numeric release alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetReviewedVersionLeavesFilesWithoutAStatedVersionAlone()
    {
        const string noVersion = "schemaVersion: 2\n";
        var (first, firstChanged) = PublishLocalEdits.SetReviewedVersion(noVersion, "7.0.0", syncReviewed: true);

        Assert.False(firstChanged);
        Assert.Equal(noVersion, first);

        const string stated = "reviewedLiteSpecVersion: 6.0.0\n";
        var (second, secondChanged) = PublishLocalEdits.SetReviewedVersion(stated, "not-a-version", syncReviewed: true);

        Assert.False(secondChanged);
        Assert.Equal(stated, second);
    }

    /// <summary>NamesUiAuditPackage finds the ui-audit package in a dependency section and a file: override.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void NamesUiAuditPackageFindsTheUiAuditPackage()
    {
        Assert.True(PublishLocalEdits.NamesUiAuditPackage("""
            {
              "name": "web",
              "dependencies": { "@litespec/ui-audit": "file:old.tgz" }
            }
            """));
        Assert.True(PublishLocalEdits.NamesUiAuditPackage("""
            {
              "name": "web",
              "pnpm": { "overrides": { "@litespec/ui-audit": "file:old.tgz" } }
            }
            """));
        Assert.False(PublishLocalEdits.NamesUiAuditPackage("""
            {
              "name": "web",
              "dependencies": { "svelte": "5.57.2" }
            }
            """));
        Assert.False(PublishLocalEdits.NamesUiAuditPackage("""
            {
              "name": "web",
              "pnpm": { "overrides": { "@litespec/ui-audit": "^7.0.0" } }
            }
            """));
    }

    /// <summary>NamesUiAuditPackage refuses text that is not valid JSON.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void NamesUiAuditPackageRefusesInvalidJson()
    {
        Assert.Throws<InvalidOperationException>(() => PublishLocalEdits.NamesUiAuditPackage("{broken\n"));
    }

    /// <summary>SetNpmReferences rewrites a frontend ui-audit dependency to its file: tarball path.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void SetNpmReferencesRewritesAFrontendUiAuditDependency()
    {
        using var temp = new TempFolder("publish-local");
        var consumer = Path.Combine(temp.Path, "consumer");
        var packageDir = Path.Combine(consumer, "apps", "web");
        var tarballs = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PublishLocalEdits.UiAuditPackage] = Path.Combine(consumer, ".agents", "local-feed", "npm", "litespec-ui-audit-7.0.0-dev.42.tgz"),
        };
        const string text = """
            {
              "name": "web",
              "dependencies": {
                "@litespec/ui-audit": "file:../../old/litespec-ui-audit-7.0.0-dev.1.tgz",
                "svelte": "5.57.2"
              }
            }
            """;

        var (updated, changed) = PublishNpmEdits.SetNpmReferences(text, packageDir, tarballs);

        Assert.True(changed);
        var root = JsonNode.Parse(updated)!.AsObject();
        Assert.Equal(
            "file:../../.agents/local-feed/npm/litespec-ui-audit-7.0.0-dev.42.tgz",
            root["dependencies"]!["@litespec/ui-audit"]!.GetValue<string>());
        Assert.Equal("5.57.2", root["dependencies"]!["svelte"]!.GetValue<string>());
    }

    /// <summary>ClearEslintCaches deletes the cache in the consumer root and in a matched package folder.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ClearEslintCachesDeletesCachesInTheConsumerRootAndAMatchedPackageFolder()
    {
        using var temp = new TempFolder("publish-local");
        var consumer = Path.Combine(temp.Path, "consumer");
        var webDir = Path.Combine(consumer, "apps", "web");
        var apiDir = Path.Combine(consumer, "apps", "api");
        Directory.CreateDirectory(webDir);
        Directory.CreateDirectory(apiDir);
        var rootCache = Path.Combine(consumer, ".eslintcache");
        var webCache = Path.Combine(webDir, ".eslintcache");
        var apiCache = Path.Combine(apiDir, ".eslintcache");
        File.WriteAllText(rootCache, "stale\n");
        File.WriteAllText(webCache, "stale\n");
        File.WriteAllText(apiCache, "stale\n");
        var npmFiles = new[]
        {
            Path.Combine(consumer, "package.json"),
            Path.Combine(webDir, "package.json"),
            Path.Combine(consumer, PublishNpmEdits.WorkspaceFile),
        };

        var removed = PublishNpmEdits.ClearEslintCaches(consumer, npmFiles);

        Assert.Equal([rootCache, webCache], removed);
        Assert.False(File.Exists(rootCache));
        Assert.False(File.Exists(webCache));
        Assert.True(File.Exists(apiCache));
    }

    /// <summary>ClearEslintCaches leaves a cache inside node_modules alone.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ClearEslintCachesLeavesCachesInsideNodeModulesAlone()
    {
        using var temp = new TempFolder("publish-local");
        var consumer = Path.Combine(temp.Path, "consumer");
        var installedDir = Path.Combine(consumer, "node_modules", "some-package");
        Directory.CreateDirectory(installedDir);
        var installedCache = Path.Combine(installedDir, ".eslintcache");
        File.WriteAllText(installedCache, "stale\n");

        var removed = PublishNpmEdits.ClearEslintCaches(consumer, [Path.Combine(installedDir, "package.json")]);

        Assert.Empty(removed);
        Assert.True(File.Exists(installedCache));
    }

    /// <summary>ClearEslintCaches returns an empty list when no cache exists.</summary>
    /// <proves>litespec/core/release#run-one-litespec-build</proves>
    [Fact]
    public void ClearEslintCachesReturnsEmptyWhenNoCacheExists()
    {
        using var temp = new TempFolder("publish-local");
        var consumer = Path.Combine(temp.Path, "consumer");
        var webDir = Path.Combine(consumer, "apps", "web");
        Directory.CreateDirectory(webDir);

        var removed = PublishNpmEdits.ClearEslintCaches(consumer, [Path.Combine(webDir, "package.json")]);

        Assert.Empty(removed);
        Assert.Empty(PublishNpmEdits.ClearEslintCaches(consumer, []));
    }
}
