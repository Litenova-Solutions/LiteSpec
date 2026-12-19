using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;
using Xunit;

namespace LiteSpec.Cli.Tests.Schema;

/// <summary>Verifies the trimmed v7.0.0 <c>schemaVersion: 2</c> consumer project schema and <see cref="SyncTarget" /> lockdown.</summary>
public sealed class ProjectSchemaV2Tests
{
    private const string SchemaFile = "schemas/litespec-project.schema.yaml";

    /// <summary>A minimal schemaVersion 2 server config with postgresql+marten passes schema validation.</summary>
    [Fact(DisplayName = "Schema v2 accepts minimal server config with postgresql and marten")]
    public void AcceptsMinimalServerConfig()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: claimwick
            size: small
            shape: server
            stacks:
              - dotnet
              - svelte
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            stackConfig:
              dotnet:
                persistence:
                  provider: postgresql
                  orm: marten
            frontends:
              - name: web
                path: apps/web
                platform: svelte
                ui:
                  profile: application-balanced
            selectedExtensions: []
            """;

        var errors = ValidateYaml(yaml);
        Assert.Empty(errors);
    }

    /// <summary>A schemaVersion 2 config with sync targets or marks attribute is rejected.</summary>
    [Fact(DisplayName = "Schema v2 rejects legacy sync array and marks knob")]
    public void RejectsLegacySyncAndMarks()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: claimwick
            size: small
            shape: server
            stacks:
              - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            marks: attribute
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            sync:
              - kind: typed-ids
                stack: dotnet
                path: apps/api/src/Modules/Claimwick.{Module}
                namespace: Claimwick.{Module}
            """;

        var errors = ValidateYaml(yaml);
        Assert.NotEmpty(errors);
    }

    /// <summary>A minimal schemaVersion 2 server config without layers passes schema validation.</summary>
    [Fact(DisplayName = "Schema v2 accepts minimal server config without layers")]
    public void AcceptsMinimalServerConfigWithoutLayers()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: sample
            size: small
            shape: server
            stacks:
              - dotnet
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            """;

        var errors = ValidateYaml(yaml);
        Assert.Empty(errors);
    }

    /// <summary>A minimal project file without layers loads with every layer claimed as litespec.</summary>
    [Fact(DisplayName = "Consumer config without layers loads all four layers as litespec")]
    public void LoadsAllFourLayersWhenLayersIsOmitted()
    {
        using var temp = new TempFolder("project-schema");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: sample
            size: small
            shape: server
            stacks:
              - dotnet
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            """);

        var config = ConsumerConfig.Load(temp.Path);

        Assert.Equal(LayerClaims.All, config.Layers);
        Assert.True(config.Layers.Intent);
        Assert.True(config.Layers.Behavior);
        Assert.Equal(LayerPractice.LiteSpec, config.Layers.Implementation);
        Assert.Equal(LayerPractice.LiteSpec, config.Layers.Proof);
    }

    /// <summary>A schemaVersion 2 config that states layers with an own practice is rejected.</summary>
    [Fact(DisplayName = "Schema v2 rejects a stated own layer practice")]
    public void RejectsStatedOwnLayerPractice()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: sample
            size: small
            shape: server
            stacks:
              - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: own
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            """;

        var errors = ValidateYaml(yaml);
        Assert.NotEmpty(errors);
    }

    /// <summary>A schemaVersion 2 server config that states only part of layers is rejected.</summary>
    [Fact(DisplayName = "Schema v2 rejects stated layers with a missing factory layer")]
    public void RejectsStatedPartialLayersForAServer()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: sample
            size: small
            shape: server
            stacks:
              - dotnet
            layers:
              intent: litespec
              behavior: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            """;

        var errors = ValidateYaml(yaml);
        Assert.NotEmpty(errors);
    }

    /// <summary>A consumer config that states an own Implementation practice for a factory project reports a record problem.</summary>
    [Fact(DisplayName = "Consumer config with a stated own practice reports a problem")]
    public void ReportsAProblemForAStatedOwnPractice()
    {
        using var temp = new TempFolder("project-schema");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: sample
            size: small
            shape: server
            stacks:
              - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: own
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            """);

        var config = ConsumerConfig.Load(temp.Path);

        Assert.Equal(LayerPractice.Own, config.Layers.Implementation);
        Assert.Contains(config.Problems, problem => problem.Code == "record-invalid");
    }

    /// <summary>Schema v2 rejects mixed persistence pairs, own layer practice, wildcard structure extensions, and Modules/Hosts targets.</summary>
    [Fact(DisplayName = "Schema v2 rejects mixed persistence, own layers, and wildcard or Modules structure extensions")]
    public void RejectsMixedPersistenceOwnLayersAndWildcardExtensions()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: claimwick
            size: small
            shape: server
            stacks:
              - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: own
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            stackConfig:
              dotnet:
                persistence:
                  provider: sqlite
                  orm: marten
            structure:
              extensions:
                - path: apps/api/src/Modules/Extra
                  reason: Forbidden module target
                  files:
                    - '*.cs'
            selectedExtensions: []
            """;

        var errors = ValidateYaml(yaml);
        Assert.NotEmpty(errors);
    }

    /// <summary>Schema v2 accepts records-only shape without implementation or proof layers.</summary>
    [Fact(DisplayName = "Schema v2 accepts records-only shape")]
    public void AcceptsRecordsOnlyShape()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: claimwick
            size: small
            shape: records-only
            layers:
              intent: litespec
              behavior: litespec
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            """;

        var errors = ValidateYaml(yaml);
        Assert.Empty(errors);
    }

    /// <summary>A schemaVersion 2 records-only config without layers passes schema validation.</summary>
    [Fact(DisplayName = "Schema v2 accepts records-only config without layers")]
    public void AcceptsRecordsOnlyConfigWithoutLayers()
    {
        var yaml = """
            schemaVersion: 2
            project:
              name: sample
            size: small
            shape: records-only
            reviewedLiteSpecVersion: 7.0.0
            paths:
              behaviorDocs: .litespec/behavior
            selectedExtensions: []
            """;

        var errors = ValidateYaml(yaml);
        Assert.Empty(errors);
    }

    /// <summary>SyncTarget carries exactly the five convention-derived properties.</summary>
    [Fact(DisplayName = "SyncTarget carries five convention-derived properties")]
    public void SyncTargetHasFiveProperties()
    {
        var target = new SyncTarget("typed-ids", "dotnet", "apps/api/src/Modules/Claimwick.{Module}", "Claimwick.{Module}", "marten");
        Assert.Equal("typed-ids", target.Kind);
        Assert.Equal("dotnet", target.Stack);
        Assert.Equal("apps/api/src/Modules/Claimwick.{Module}", target.Path);
        Assert.Equal("Claimwick.{Module}", target.Namespace);
        Assert.Equal("marten", target.PersistenceDialect);
        Assert.True(SyncTarget.IsKnownKind("context-loaders"));
        Assert.False(SyncTarget.IsKnownKind("scope-lookups"));
    }

    /// <summary>Validates a YAML project document against <c>schemas/litespec-project.schema.yaml</c>.</summary>
    /// <param name="yaml">The YAML text.</param>
    /// <returns>The reported schema validation problems.</returns>
    private static List<string> ValidateYaml(string yaml)
    {
        var node = RecordText.Parse(yaml, true)!;
        var schema = RecordText.Read(LiteSpecHome.PathTo(SchemaFile));
        return JsonSchema.Problems(SchemaFile, node, "project.yaml", _ => schema);
    }
}
