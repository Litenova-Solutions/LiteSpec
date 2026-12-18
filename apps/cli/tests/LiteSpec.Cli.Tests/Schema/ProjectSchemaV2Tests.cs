using LiteSpec.Cli.Model.Configuration;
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
