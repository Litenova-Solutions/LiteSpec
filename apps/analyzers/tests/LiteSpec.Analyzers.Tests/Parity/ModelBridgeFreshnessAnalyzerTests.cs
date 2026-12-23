using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using LiteSpec.Analyzers.Rules.Parity;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Parity;

/// <summary>Tests for LS5020, the synced model bridge freshness rule.</summary>
public sealed class ModelBridgeFreshnessAnalyzerTests
{
    /// <summary>The project file record path.</summary>
    private const string ProjectPath = ".litespec/project.yaml";

    /// <summary>The project file record text.</summary>
    private const string ProjectContent = "id: project/shop\n";

    /// <summary>The use-case record path below the records root.</summary>
    private const string RecordPath = ".litespec/behavior/modules/shop/use-cases/create.yaml";

    /// <summary>The use-case record text.</summary>
    private const string RecordContent = "id: use-case/shop.create-todo-list\n";

    /// <summary>LS5020 reports a missing model bridge when a project file is present.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 reports a missing model bridge when a project file is present")]
    public Task ReportsAMissingModelBridgeWhenAProjectFileIsPresent() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5020:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(ProjectPath, ProjectContent), (RecordPath, RecordContent)]);

    /// <summary>LS5020 stays silent when no project file is present.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 stays silent when no project file is present")]
    public Task StaysSilentWhenNoProjectFileIsPresent() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(RecordPath, RecordContent),
             (".litespec/generated/litespec-model.json", Bridge(2, "stale-hash"))]);

    /// <summary>LS5020 accepts a fresh Bridge v2 model bridge.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 accepts a fresh Bridge v2 model bridge")]
    public Task AcceptsAFreshBridgeV2ModelBridge() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(ProjectPath, ProjectContent),
             (RecordPath, RecordContent),
             (".litespec/generated/litespec-model.json", Bridge(2, FreshHash()))]);

    /// <summary>LS5020 reports a stale model bridge hash.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 reports a stale model bridge hash")]
    public Task ReportsAStaleModelBridgeHash() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5020:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(ProjectPath, ProjectContent),
             (RecordPath, RecordContent),
             (".litespec/generated/litespec-model.json", Bridge(2, RecordsHash(
                 (ProjectPath, ProjectContent),
                 (RecordPath, RecordContent + "title: Changed\n"))))]);

    /// <summary>LS5020 reports a Bridge v1 model bridge as outdated.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 reports a Bridge v1 model bridge as outdated")]
    public Task ReportsABridgeV1ModelBridgeAsOutdated() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5020:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(ProjectPath, ProjectContent),
             (RecordPath, RecordContent),
             (".litespec/generated/litespec-model.json", Bridge(1, FreshHash()))]);

    /// <summary>LS5020 reports a model bridge without a records hash.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 reports a model bridge without a records hash")]
    public Task ReportsAModelBridgeWithoutARecordsHash() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                {|LS5020:|}using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(ProjectPath, ProjectContent),
             (RecordPath, RecordContent),
             (".litespec/generated/litespec-model.json", Bridge(2, string.Empty))]);

    /// <summary>LS5020 ignores record files below the generated folder when hashing.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 ignores record files below the generated folder when hashing")]
    public Task IgnoresRecordFilesBelowTheGeneratedFolderWhenHashing() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(ProjectPath, ProjectContent),
             (RecordPath, RecordContent),
             (".litespec/generated/notes.yaml", "id: generated/notes\n"),
             (".litespec/generated/litespec-model.json", Bridge(2, FreshHash()))]);

    /// <summary>LS5020 accepts a bridge hash over paths below the records root excluding the model folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "LS5020 accepts a bridge hash over paths below the records root excluding the model folder")]
    public Task AcceptsABridgeHashOverRelativePathsExcludingTheModelFolder() =>
        Verify.AnalyzerWithRecordsAsync<ModelBridgeFreshnessAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Shop.Loans;

                internal sealed class Placeholder
                {
                }
                """)],
            [(ProjectPath, ProjectContent),
             (RecordPath, RecordContent),
             (".litespec/model/notes.yaml", "id: model/notes\n"),
             (".litespec/generated/litespec-model.json", Bridge(2, RecordsHash(
                 ("project.yaml", ProjectContent),
                 ("behavior/modules/shop/use-cases/create.yaml", RecordContent))))]);

    /// <summary>Computes the fresh records hash over the project and use-case records.</summary>
    /// <returns>The renderer-contract records hash.</returns>
    private static string FreshHash() => RecordsHash((ProjectPath, ProjectContent), (RecordPath, RecordContent));

    /// <summary>Builds a minimal litespec-model.json payload with a schema version and records hash.</summary>
    /// <param name="schemaVersion">The bridge schema version.</param>
    /// <param name="recordsHash">The recorded records hash.</param>
    /// <returns>The model bridge JSON document text.</returns>
    private static string Bridge(int schemaVersion, string recordsHash) =>
        $$"""
        {
          "schemaVersion": {{schemaVersion}},
          "recordsHash": "{{recordsHash}}",
          "modules": ["shop"],
          "useCases": [],
          "events": [],
          "reactions": []
        }
        """;

    /// <summary>Computes the deterministic SHA-256 records hash matching the bridge contract.</summary>
    /// <param name="records">The relative path and content pairs to hash.</param>
    /// <returns>The lowercase hex SHA-256 digest.</returns>
    private static string RecordsHash(params (string RelativePath, string Content)[] records)
    {
        using var stream = new MemoryStream();
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        foreach (var entry in records.OrderBy(record => record.RelativePath, StringComparer.Ordinal))
        {
            var relative = utf8.GetBytes(entry.RelativePath + "\n");
            stream.Write(relative, 0, relative.Length);
            var body = utf8.GetBytes(entry.Content.Replace("\r\n", "\n"));
            stream.Write(body, 0, body.Length);
            stream.WriteByte(0);
        }

        var digest = SHA256.HashData(stream.ToArray());
        var builder = new StringBuilder(digest.Length * 2);
        foreach (var value in digest)
        {
            builder.Append(value.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }
}
