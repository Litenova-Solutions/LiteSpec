using System.Text.Json.Nodes;
using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;
using LiteSpec.Standards;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Shipped record schema cases: refusal category, index entries, file storage, and setting rollout.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>Reads the shipped record schema definitions from the real repository.</summary>
    /// <returns>The <c>$defs</c> object of the shipped record schema.</returns>
    static JsonObject ShippedDefs()
    {
        var schema = Path.Combine(Cli.Repository, "schemas", "record.schema.yaml");
        var root = (JsonObject)RecordText.Read(schema)!;
        return (JsonObject)root["$defs"]!;
    }

    /// <summary>Reads the required property names of one shipped definition.</summary>
    /// <param name="definition">The definition object to read.</param>
    /// <returns>The required property names, or an empty list when the definition requires none.</returns>
    static string[] RequiredOf(JsonObject definition) =>
        definition["required"] is JsonArray required
            ? required.Select(item => item!.GetValue<string>()).ToArray()
            : [];

    /// <summary>Reads the property names of one shipped definition.</summary>
    /// <param name="definition">The definition object to read.</param>
    /// <returns>The declared property names.</returns>
    static string[] PropertiesOf(JsonObject definition) =>
        ((JsonObject)definition["properties"]!).Select(pair => pair.Key).ToArray();

    /// <summary>The shipped refusal entry requires its category, and its status derives from the category.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "shipped refusal entry requires category")]
    public void ShippedRefusalEntryRequiresCategory()
    {
        var refusal = (JsonObject)ShippedDefs()["refusalEntry"]!;

        Assert.Contains("category", RequiredOf(refusal));
        var categories = ((JsonObject)refusal["properties"]!)["category"]!["enum"]!.AsArray()
            .Select(item => item!.GetValue<string>())
            .ToArray();
        Assert.Equal(
            ["not-found", "conflict", "forbidden", "invalid-input", "precondition", "gone", "rate-limited", "unavailable"],
            categories);
        var statuses = ((JsonObject)refusal["properties"]!)["status"]!["enum"]!.AsArray()
            .Select(item => item!.GetValue<int>())
            .ToArray();
        Assert.Contains(404, statuses);
        Assert.DoesNotContain(500, statuses);
    }

    /// <summary>The shipped index entry requires its refusal link annotation and, for a unique index, its refusal.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "shipped index entry links its refusal")]
    public void ShippedIndexEntryLinksItsRefusal()
    {
        var index = (JsonObject)ShippedDefs()["indexEntry"]!;

        Assert.Contains("name", RequiredOf(index));
        Assert.Contains("fields", RequiredOf(index));
        var refusal = (JsonObject)((JsonObject)index["properties"]!)["refusal"]!;
        Assert.Equal("is refused as", refusal["x-reads-as"]!.GetValue<string>());
        Assert.Equal("is the refusal for", refusal["x-read-back-as"]!.GetValue<string>());
        var guarded = index["allOf"]!.AsArray()
            .OfType<JsonObject>()
            .Any(branch => RequiredOf((JsonObject)branch["then"]!).Contains("refusal"));
        Assert.True(guarded, "A unique index must require its refusal.");
    }

    /// <summary>The shipped file storage definition carries its path, scan, and retention fields.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "shipped file storage shape")]
    public void ShippedFileStorageShape()
    {
        var storage = (JsonObject)ShippedDefs()["fileStorage"]!;

        Assert.False(storage["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(["tenantScopedPath", "scanRequired", "retentionDays"], PropertiesOf(storage));
    }

    /// <summary>The shipped setting rollout definition requires its kind and carries its rollout fields.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "shipped setting rollout shape")]
    public void ShippedSettingRolloutShape()
    {
        var rollout = (JsonObject)ShippedDefs()["settingRollout"]!;

        Assert.Contains("kind", RequiredOf(rollout));
        Assert.Equal(["kind", "defaultEnabled", "expiresOn", "owner"], PropertiesOf(rollout));
    }

    const string IndexSchemaHead =
        "oneOf:\n- $ref: '#/$defs/aggregatePage'\n$defs:\n" +
        "  aggregatePage:\n    type: object\n    properties:\n      type:\n        const: aggregate\n" +
        "      indexes:\n        type: array\n        items:\n          $ref: '#/$defs/indexEntry'\n" +
        "  indexEntry:\n    type: object\n    properties:\n      name:\n        type: string\n      refusal:\n        $ref: '#/$defs/refusalId'\n";

    const string IndexSchemaTail =
        "  refusalId:\n    type: string\n";

    /// <summary>An index refusal link without its read annotations.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "index refusal link without annotation")]
    public void IndexRefusalLinkWithoutAnnotation()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "schemas/record.schema.yaml", IndexSchemaHead + IndexSchemaTail);

        var result = StandardsValidator.Validate(temp.Path);

        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == MaintainerDiagnostics.Codes.LinkAnnotationMissing
                && diagnostic.Message.Contains("indexes.refusal", StringComparison.Ordinal));
    }

    /// <summary>An index refusal link with its read annotations reports no missing annotation.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "index refusal link with annotation")]
    public void IndexRefusalLinkWithAnnotation()
    {
        const string annotated =
            "        x-reads-as: is refused as\n        x-read-back-as: is the refusal for\n";
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "schemas/record.schema.yaml", IndexSchemaHead + annotated + IndexSchemaTail);

        var result = StandardsValidator.Validate(temp.Path);

        Assert.DoesNotContain(
            result.Diagnostics,
            diagnostic => diagnostic.Code == MaintainerDiagnostics.Codes.LinkAnnotationMissing);
    }
}
