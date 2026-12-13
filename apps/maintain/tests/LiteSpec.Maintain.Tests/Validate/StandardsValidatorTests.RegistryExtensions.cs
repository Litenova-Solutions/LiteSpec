using System.Text.RegularExpressions;
using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>UI Registry extension ownership cases: a manifest extension lists the items it owns, and each item names its extension.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>The finding codes the extension ownership checks report.</summary>
    static readonly string[] ExtensionFindingCodes =
    [
        MaintainerDiagnostics.Codes.RegistryExtensionDependency,
        MaintainerDiagnostics.Codes.RegistryExtensionListing,
        MaintainerDiagnostics.Codes.RegistryExtensionUnknown,
    ];

    /// <summary>The meta object of a block item that names an extension.</summary>
    /// <param name="extension">The extension name the item names in its meta object.</param>
    /// <returns>The meta JSON: a complete block meta with the extension field added.</returns>
    static string ExtensionMeta(string extension) => ValidBlockMeta[..^1] + ", \"extension\": \"" + extension + "\"}";

    /// <summary>A manifest that declares the sample project extension and lists the given UI Registry items.</summary>
    /// <param name="items">The item names the extension lists, as a JSON array.</param>
    /// <returns>The manifest JSON.</returns>
    static string SampleExtensionItemsManifest(string items) =>
        "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"project\",\"registryItems\":" + items + "}}}";

    /// <summary>The finding codes of the whole validation run, for the extension cases that check the codes they expect and no others.</summary>
    /// <param name="mutate">Changes the fixture before the run.</param>
    /// <returns>Every diagnostic code the run reports.</returns>
    static HashSet<string> DiagnosticCodes(Action<string> mutate)
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        mutate(temp.Path);
        var result = StandardsValidator.Validate(temp.Path);
        return result.Diagnostics.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The extension ownership codes a run reports, sorted, so a case compares them exactly.</summary>
    /// <param name="mutate">Changes the fixture before the run.</param>
    /// <returns>The distinct extension ownership codes, in ordinal order.</returns>
    static string[] ExtensionFindings(Action<string> mutate) =>
        DiagnosticCodes(mutate).Where(code => ExtensionFindingCodes.Contains(code)).Order(StringComparer.Ordinal).ToArray();

    /// <summary>Writes one sample extension item, its file, and the registry that holds it.</summary>
    /// <param name="root">The fixture folder.</param>
    /// <param name="name">The item name.</param>
    /// <param name="meta">The meta object JSON.</param>
    /// <param name="registryDependencies">The registryDependencies array JSON, when the item declares it.</param>
    static void WriteSampleItem(string root, string name, string meta, string? registryDependencies = null)
    {
        var file = "registry/blocks/" + name + ".svelte";
        StandardsFixture.Write(root, file, "<div>" + name + " block.</div>\n");
        WriteRegistry(root, RegistryDocument(RegistryItem(
            name,
            "[" + RegistryFile(file, "src/lib/components/blocks/" + name + ".svelte") + "]",
            registryDependencies: registryDependencies,
            meta: meta)));
    }

    /// <summary>An extension item its extension lists, with no other finding of the ownership checks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "extension item that its extension lists")]
    public void ExtensionItemThatItsExtensionLists() =>
        Assert.Empty(ExtensionFindings(root =>
        {
            StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionItemsManifest("[\"litespec-sample-ext\"]"));
            WriteSampleItem(root, "litespec-sample-ext", ExtensionMeta("sample"));
        }));

    /// <summary>An item naming an extension the manifest does not declare.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "item naming an extension the manifest does not declare")]
    public void ItemNamingUndeclaredExtension() =>
        Assert.Equal(
            [MaintainerDiagnostics.Codes.RegistryExtensionUnknown],
            ExtensionFindings(root => WriteSampleItem(root, "litespec-sample-ext", ExtensionMeta("sample"))));

    /// <summary>A core item that its extension lists, which names no extension.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "extension lists an item that names no extension")]
    public void ExtensionListsCoreItem() =>
        Assert.Equal(
            [MaintainerDiagnostics.Codes.RegistryExtensionListing],
            ExtensionFindings(root =>
            {
                StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionItemsManifest("[\"litespec-sample-core\"]"));
                WriteSampleItem(root, "litespec-sample-core", ValidBlockMeta);
            }));

    /// <summary>An extension that lists a name the registry does not hold, beside the item it owns.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "extension lists a name the registry does not hold")]
    public void ExtensionListsMissingItem() =>
        Assert.Equal(
            [MaintainerDiagnostics.Codes.RegistryExtensionListing],
            ExtensionFindings(root =>
            {
                StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionItemsManifest("[\"litespec-sample-ext\", \"litespec-sample-gone\"]"));
                WriteSampleItem(root, "litespec-sample-ext", ExtensionMeta("sample"));
            }));

    /// <summary>An item that names its extension while the extension's registryItems leave it out.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "item its extension does not list")]
    public void ItemNotListedByItsExtension() =>
        Assert.Equal(
            [MaintainerDiagnostics.Codes.RegistryExtensionListing],
            ExtensionFindings(root =>
            {
                StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionItemsManifest("[]"));
                WriteSampleItem(root, "litespec-sample-ext", ExtensionMeta("sample"));
            }));

    /// <summary>A core item that depends on an extension item, which the core may never need.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "core item that depends on an extension item")]
    public void CoreItemDependsOnExtensionItem() =>
        Assert.Equal(
            [MaintainerDiagnostics.Codes.RegistryExtensionDependency],
            ExtensionFindings(root =>
            {
                StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionItemsManifest("[\"litespec-sample-ext\"]"));
                WriteSampleItem(root, "litespec-sample-ext", ExtensionMeta("sample"));
                StandardsFixture.Write(root, "registry/blocks/litespec-sample-core.svelte", "<div>Core block.</div>\n");
                WriteRegistry(root, RegistryDocument(
                    RegistryItem("litespec-sample-ext", "[" + RegistryFile("registry/blocks/litespec-sample-ext.svelte", "src/lib/components/blocks/litespec-sample-ext.svelte") + "]", meta: ExtensionMeta("sample")),
                    RegistryItem("litespec-sample-core", "[" + RegistryFile("registry/blocks/litespec-sample-core.svelte", "src/lib/components/blocks/litespec-sample-core.svelte") + "]", registryDependencies: "[\"litespec-sample-ext\"]")));
            }));

    /// <summary>An extension item that depends on an item of another extension.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "extension item that depends on another extension's item")]
    public void ExtensionItemDependsOnOtherExtensionItem() =>
        Assert.Equal(
            [MaintainerDiagnostics.Codes.RegistryExtensionDependency],
            ExtensionFindings(root =>
            {
                StandardsFixture.Write(root, "litespec.manifest.yaml",
                    "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"project\",\"registryItems\":[\"litespec-sample-ext\"]},"
                    + "\"other\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"project\",\"registryItems\":[\"litespec-other-ext\"]}}}");
                StandardsFixture.Write(root, "registry/blocks/litespec-sample-ext.svelte", "<div>Sample block.</div>\n");
                StandardsFixture.Write(root, "registry/blocks/litespec-other-ext.svelte", "<div>Other block.</div>\n");
                WriteRegistry(root, RegistryDocument(
                    RegistryItem("litespec-other-ext", "[" + RegistryFile("registry/blocks/litespec-other-ext.svelte", "src/lib/components/blocks/litespec-other-ext.svelte") + "]", meta: ExtensionMeta("other")),
                    RegistryItem("litespec-sample-ext", "[" + RegistryFile("registry/blocks/litespec-sample-ext.svelte", "src/lib/components/blocks/litespec-sample-ext.svelte") + "]", registryDependencies: "[\"litespec-other-ext\"]", meta: ExtensionMeta("sample"))));
            }));

    /// <summary>An extension item that depends on a core item and on an item of its own extension, which both pass.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "extension item that depends on core and on its own extension")]
    public void ExtensionItemDependsOnCoreAndOwnExtension() =>
        Assert.Empty(ExtensionFindings(root =>
        {
            StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionItemsManifest("[\"litespec-sample-ext\", \"litespec-sample-own\"]"));
            StandardsFixture.Write(root, "registry/blocks/litespec-sample-core.svelte", "<div>Core block.</div>\n");
            StandardsFixture.Write(root, "registry/blocks/litespec-sample-own.svelte", "<div>Own block.</div>\n");
            StandardsFixture.Write(root, "registry/blocks/litespec-sample-ext.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(
                RegistryItem("litespec-sample-core", "[" + RegistryFile("registry/blocks/litespec-sample-core.svelte", "src/lib/components/blocks/litespec-sample-core.svelte") + "]"),
                RegistryItem("litespec-sample-own", "[" + RegistryFile("registry/blocks/litespec-sample-own.svelte", "src/lib/components/blocks/litespec-sample-own.svelte") + "]", meta: ExtensionMeta("sample")),
                RegistryItem("litespec-sample-ext", "[" + RegistryFile("registry/blocks/litespec-sample-ext.svelte", "src/lib/components/blocks/litespec-sample-ext.svelte") + "]", registryDependencies: "[\"litespec-sample-core\", \"litespec-sample-own\"]", meta: ExtensionMeta("sample"))));
        }));

    /// <summary>The shipped manifest with one extension listing an item, read from the real repository.</summary>
    /// <param name="extension">The extension block to add the item list to: its id and its path line.</param>
    /// <param name="path">The extension page path the block names.</param>
    /// <returns>The manifest text.</returns>
    static string ShippedManifestListing(string extension, string path) =>
        Regex.Replace(
            File.ReadAllText(Path.Combine(Cli.Repository, "litespec.manifest.yaml")),
            $@"(  {Regex.Escape(extension)}:\r?\n    path: {Regex.Escape(path)}\r?\n)",
            "$1    registryItems:\n    - litespec-sample-ext\n");

    /// <summary>A registry item listed by a local extension fails the manifest schema, which allows the list on project extensions only.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "local extension listing registry items")]
    public void LocalExtensionListingRegistryItems()
    {
        var codes = DiagnosticCodes(root =>
        {
            StandardsFixture.Write(root, "schemas/litespec-manifest.schema.yaml", File.ReadAllText(Path.Combine(Cli.Repository, "schemas", "litespec-manifest.schema.yaml")));
            StandardsFixture.Write(root, "litespec.manifest.yaml", ShippedManifestListing("realtime", "docs/ext/realtime.md"));
        });
        Assert.Contains(MaintainerDiagnostics.Codes.SchemaInvalid, codes);
    }

    /// <summary>A registry item listed by a project extension passes the manifest schema.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "project extension listing registry items passes the schema")]
    public void ProjectExtensionListingRegistryItemsPassesSchema()
    {
        var codes = DiagnosticCodes(root =>
        {
            StandardsFixture.Write(root, "schemas/litespec-manifest.schema.yaml", File.ReadAllText(Path.Combine(Cli.Repository, "schemas", "litespec-manifest.schema.yaml")));
            StandardsFixture.Write(root, "litespec.manifest.yaml", ShippedManifestListing("delivery", "docs/ext/delivery.md"));
        });
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.SchemaInvalid, codes);
    }
}
