using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves shared provision citations resolve against the release the tool carries.</summary>
public sealed class SharedCitationTests
{
    /// <summary>The version the throwaway home pins and the fixture reviews, so the release check passes.</summary>
    const string PinnedVersion = "9.9.9";

    /// <summary>A new-form citation that the carried release holds exits 0, after sync stamps the generated files with the carried release.</summary>
    /// <proves>litespec/core/language#resolve-every-identifier-citation</proves>
    [Fact]
    public void SharedCitationThatResolvesPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        using var home = WriteFixtureHome();
        PinReviewedVersion(temp.Path);
        AppendCitation(temp.Path, "litespec/core/principles#keep-one-authored-source");
        var sync = TestCli.Run(
            ["sync", "--root", temp.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });
        Assert.True(sync.Status == 0, sync.Output);
        var result = TestCli.Run(
            ["check", "--root", temp.Path, "--format", "json"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });
        Assert.True(result.Status == 0, result.Output);
    }

    /// <summary>A new-form citation that the carried release lacks exits 1 with reference-unknown.</summary>
    /// <proves>litespec/core/language#resolve-every-identifier-citation</proves>
    [Fact]
    public void SharedCitationWithoutAProvisionReportsReferenceUnresolved()
    {
        using var temp = ModelFixture.Prepare("small");
        using var home = WriteFixtureHome();
        PinReviewedVersion(temp.Path);
        AppendCitation(temp.Path, "litespec/core/principles#no-such-provision");
        var result = TestCli.Run(
            ["check", "--root", temp.Path, "--format", "json"],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });
        Assert.Equal(1, result.Status);
        Assert.Contains("reference-unknown", result.Output);
    }

    static TempFolder WriteFixtureHome()
    {
        var home = TestCli.Temp("model-home");
        var manifest = (JsonObject)RecordText.Read(Path.Combine(TestCli.Repository, "litespec.manifest.yaml"))!;
        manifest["version"] = PinnedVersion;
        File.WriteAllText(Path.Combine(home.Path, "litespec.manifest.yaml"), manifest.ToJsonString() + "\n");
        var schemas = Path.Combine(home.Path, "schemas");
        Directory.CreateDirectory(schemas);
        foreach (var schema in Directory.GetFiles(Path.Combine(TestCli.Repository, "schemas")))
        {
            File.Copy(schema, Path.Combine(schemas, Path.GetFileName(schema)));
        }

        var folder = Path.Combine(home.Path, "docs", "core");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "principles.md"), PinnedPage);
        File.WriteAllText(Path.Combine(folder, "backend-application.md"), PinnedWaiverTarget);
        File.WriteAllText(Path.Combine(folder, "model.md"), PinnedModelPage);
        return home;
    }

    static void PinReviewedVersion(string root)
    {
        var file = Path.Combine(root, ".litespec", "project.yaml");
        var project = (JsonObject)RecordText.Read(file)!;
        project["reviewedLiteSpecVersion"] = PinnedVersion;
        File.WriteAllText(file, project.ToJsonString() + "\n");
    }

    static void AppendCitation(string root, string citation)
    {
        var relative = Path.Combine(".litespec", "product.yaml");
        var record = (JsonObject)JsonNode.Parse(YamlText.Parse(File.ReadAllText(Path.Combine(root, relative))).ToJson())!;
        record["summary"] = record["summary"]!.GetValue<string>() + $" See {citation}.";
        File.WriteAllText(Path.Combine(root, relative), RecordFile.Write(record));
    }

    const string PinnedPage = """
        # Principles

        ## Standards

        ### Keep One Authored Source

        Each fact has one authored source.
        """;

    /// <summary>The provision the fixture's exception cites, so pinning stays complete.</summary>
    const string PinnedWaiverTarget = """
        # Application Layer

        ## Standards

        ### Enforce target authorization in the pipeline

        Authorization runs once per command.
        """;

    /// <summary>The sync provision generated wiring files cite, so pinning stays complete.</summary>
    const string PinnedModelPage = """
        # Model

        ## Standards

        ### Sync Record-Determined Code From the Records

        Generated files follow the records.
        """;
}
