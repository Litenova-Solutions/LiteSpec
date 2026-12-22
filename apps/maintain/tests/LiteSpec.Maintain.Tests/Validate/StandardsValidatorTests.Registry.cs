using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Published registry and synced skill cases, each asserting its diagnostic codes.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>Builds a registry payload naming the given item objects.</summary>
    /// <param name="items">The item JSON objects.</param>
    /// <returns>The registry JSON.</returns>
    static string RegistryDocument(params string[] items) =>
        $$"""{"name": "litespec", "items": [{{string.Join(", ", items)}}]}""";

    /// <summary>A complete meta object of a block item: its provenance and every usage contract field.</summary>
    const string ValidBlockMeta = """{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}""";

    /// <summary>Builds one registry item object.</summary>
    /// <param name="name">The item name.</param>
    /// <param name="files">The files array JSON.</param>
    /// <param name="dependencies">The dependencies array JSON, when the item declares it.</param>
    /// <param name="registryDependencies">The registryDependencies array JSON, when the item declares it.</param>
    /// <param name="meta">The meta object JSON; a complete block meta when omitted.</param>
    /// <returns>The item JSON.</returns>
    static string RegistryItem(string name, string files, string? dependencies = null, string? registryDependencies = null, string? meta = null) =>
        "{\"name\": \"" + name + "\", \"type\": \"registry:block\""
        + (dependencies is null ? "" : ", \"dependencies\": " + dependencies)
        + (registryDependencies is null ? "" : ", \"registryDependencies\": " + registryDependencies)
        + ", \"files\": " + files
        + ", \"meta\": " + (meta ?? ValidBlockMeta) + "}";

    /// <summary>Builds one registry file entry object.</summary>
    /// <param name="path">The registry-relative block path.</param>
    /// <param name="target">The consumer target path.</param>
    /// <returns>The file entry JSON.</returns>
    static string RegistryFile(string path, string target) =>
        "{\"path\": \"" + path + "\", \"target\": \"" + target + "\"}";

    /// <summary>Registry item naming a block file the checkout holds.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item naming a block file the checkout holds")]
    public void RegistryItemNamingABlockFileTheCheckoutHolds() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, """{"name": "litespec", "items": [{"name": "litespec-sample", "type": "registry:block", "files": [{"path": "registry/blocks/Sample.svelte", "target": "src/lib/components/blocks/Sample.svelte"}], "meta": {"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}}]}""");
        },
        []);

    /// <summary>Registry item naming a block file the checkout lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item naming a block file the checkout lacks")]
    public void RegistryItemNamingABlockFileTheCheckoutLacks() => Check(
        root => WriteRegistry(root, """{"name": "litespec", "items": [{"name": "litespec-sample", "type": "registry:block", "files": [{"path": "registry/blocks/Missing.svelte", "target": "src/lib/components/blocks/Missing.svelte"}], "meta": {"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}}]}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry payload that is not valid JSON.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry payload that is not valid JSON")]
    public void RegistryPayloadThatIsNotValidJson() => Check(
        root => WriteRegistry(root, "{broken\n"),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Synced Svelte skill carrying its release markers.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "synced Svelte skill carrying its release markers")]
    public void SvelteSkillCarryingItsReleaseMarkers() => Check(
        root => StandardsFixture.Write(root, "templates/skill/litespec-svelte-design/SKILL.md", "---\nname: litespec-svelte-design\ndescription: Sample skill.\nmetadata:\n  generated-by: litespec\n__LITESPEC_RELEASE_METADATA__\n---\n\n# Sample Skill\n\nSample design rules.\n"),
        []);

    /// <summary>Synced Svelte skill missing its release markers.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "synced Svelte skill missing its release markers")]
    public void SvelteSkillMissingItsReleaseMarkers() => Check(
        root => StandardsFixture.Write(root, "templates/skill/litespec-svelte-design/SKILL.md", "# Sample Skill\n\nSample design rules.\n"),
        [MaintainerDiagnostics.Codes.TemplateSchema]);

    /// <summary>Block file on disk that no registry item registers.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file on disk that no registry item registers")]
    public void BlockFileNoRegistryItemRegisters() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            StandardsFixture.Write(root, "registry/blocks/Orphan.svelte", "<div>Orphan block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry naming one block file in two items.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry naming one block file in two items")]
    public void RegistryNamingOneBlockFileTwice() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(
                RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]"),
                RegistryItem("litespec-sample-copy", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry naming one item name twice.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry naming one item name twice")]
    public void RegistryNamingOneItemTwice() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            StandardsFixture.Write(root, "registry/blocks/Other.svelte", "<div>Other block.</div>\n");
            WriteRegistry(root, RegistryDocument(
                RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]"),
                RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Other.svelte", "src/lib/components/blocks/Other.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry item naming no files.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item naming no files")]
    public void RegistryItemNamingNoFiles() => Check(
        root => WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[]"))),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry item with no name.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item with no name")]
    public void RegistryItemWithNoName() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, """{"name": "litespec", "items": [{"type": "registry:block", "files": [{"path": "registry/blocks/Sample.svelte", "target": "src/lib/components/blocks/Sample.svelte"}], "meta": {"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}}]}""");
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry payload with no items array.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry payload with no items array")]
    public void RegistryPayloadWithNoItemsArray() => Check(
        root => WriteRegistry(root, "{}\n"),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry item whose dependencies are no string array.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item whose dependencies are no string array")]
    public void RegistryItemWithMalformedDependencies() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]", dependencies: "\"left-pad\"")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry item whose declared imports match the imports of its files.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item whose declared imports match the imports of its files")]
    public void RegistryItemWhoseDeclaredImportsMatchItsFiles() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport {\ncreateTable,\n} from '@tanstack/table-core';\nimport SampleIcon from '@lucide/svelte/icons/sample';\nimport { Button } from '#lib/components/ui/button/index.js';\nimport { cn } from '#lib/utils.js';\nimport type { Snippet } from 'svelte';\nimport { helperText } from './helper.js';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem(
                "litespec-sample",
                "[" + RegistryFile("registry/blocks/helper.ts", "src/lib/components/blocks/helper.ts") + ", " + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]",
                dependencies: """["@tanstack/table-core", "@lucide/svelte"]""",
                registryDependencies: """["button"]""")));
        },
        []);

    /// <summary>Block file importing a package its item does not declare.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file importing a package its item does not declare")]
    public void BlockFileImportingUndeclaredPackage() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport leftPad from 'left-pad';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry item declaring a package no file in the item imports.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item declaring a package no file in the item imports")]
    public void RegistryItemDeclaringUnusedPackage() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]", dependencies: """["@lucide/svelte"]""")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block file importing a registry primitive its item does not declare.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file importing a registry primitive its item does not declare")]
    public void BlockFileImportingUndeclaredPrimitive() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport { Button } from '#lib/components/ui/button/index.js';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry item declaring a registry primitive no file in the item imports.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item declaring a registry primitive no file in the item imports")]
    public void RegistryItemDeclaringUnusedPrimitive() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]", registryDependencies: """["button"]""")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block file importing a peer registry item it declares.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file importing a peer registry item it declares")]
    public void BlockFileImportingDeclaredPeerItem() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport type { helperText } from './helper.js';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(
                RegistryItem("litespec-helper", "[" + RegistryFile("registry/blocks/helper.ts", "src/lib/components/blocks/helper.ts") + "]"),
                RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]", registryDependencies: """["litespec-helper"]""")));
        },
        []);

    /// <summary>Block file importing a later file of a multi-file peer registry item it declares.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file importing a later file of a multi-file peer item it declares")]
    public void BlockFileImportingLaterFileOfMultiFilePeerItem() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            StandardsFixture.Write(root, "registry/blocks/Widget.svelte", "<div>Sample widget.</div>\n");
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport type { helperText } from './Widget.svelte';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(
                RegistryItem("litespec-helper", "[" + RegistryFile("registry/blocks/helper.ts", "src/lib/components/blocks/helper.ts") + ", " + RegistryFile("registry/blocks/Widget.svelte", "src/lib/components/blocks/Widget.svelte") + "]"),
                RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]", registryDependencies: """["litespec-helper"]""")));
        },
        []);

    /// <summary>Block file importing a peer registry item it does not declare.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file importing a peer registry item it does not declare")]
    public void BlockFileImportingUndeclaredPeerItem() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport type { helperText } from './helper.js';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(
                RegistryItem("litespec-helper", "[" + RegistryFile("registry/blocks/helper.ts", "src/lib/components/blocks/helper.ts") + "]"),
                RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block file importing a relative file no registry item registers.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file importing a relative file no registry item registers")]
    public void BlockFileImportingUnregisteredFile() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport { ghostText } from './ghost.js';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Scoped package subpath import matching its package declaration.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "scoped package subpath import matching its package declaration")]
    public void ScopedPackageSubpathMatchingItsDeclaration() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<script lang=\"ts\">\nimport { Widget } from '@acme/widgets/button';\n</script>\n\n<div>Sample block.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]", dependencies: """["@acme/widgets"]""")));
        },
        []);

    /// <summary>Block file naming a consumer product.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file naming a consumer product")]
    public void BlockFileNamingAConsumerProduct() => Check(
        root =>
        {
            // Spelled in two parts so this file names no consumer product itself.
            var consumer = "Lite" + "Count";
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>" + consumer + " sales.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block file naming a jurisdiction-specific code.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file naming a jurisdiction-specific code")]
    public void BlockFileNamingAJurisdictionCode() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>box " + "5" + "g" + " total.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block file whose words only resemble a consumer term.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block file whose words only resemble a consumer term")]
    public void BlockFileWithResemblingNonConsumerWords() => Check(
        root =>
        {
            var consumer = "Lite" + "Count";
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>" + consumer + "s and 15g widgets.</div>\n");
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        []);

    /// <summary>Starter block copy matching its registry block.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "starter block copy matching its registry block")]
    public void StarterCopyMatchingItsBlock() => Check(
        root =>
        {
            StandardsFixture.WriteBootstrapProject(root);
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/lib/components/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteStarterCopiesForTemplates(root);
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        []);

    /// <summary>Starter block copy differing from its registry block.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "starter block copy differing from its registry block")]
    public void StarterCopyDifferingFromItsBlock() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/lib/components/blocks/Sample.svelte", "<div>Stale sample block.</div>\n");
            WriteStarterCopiesForTemplates(root);
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Starter block copy with no registry block.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "starter block copy with no registry block")]
    public void StarterCopyWithNoRegistryBlock() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/lib/components/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/lib/components/blocks/Orphan.svelte", "<div>Orphan block.</div>\n");
            WriteStarterCopiesForTemplates(root);
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Starter block copy whose only difference is its line endings.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "starter block copy whose only difference is its line endings")]
    public void StarterCopyWithWindowsLineEndings() => Check(
        root =>
        {
            StandardsFixture.WriteBootstrapProject(root);
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            var starterDirectory = Path.Combine(root, "templates/bootstrap/dotnet-svelte/apps/web/src/lib/components/blocks");
            Directory.CreateDirectory(starterDirectory);
            File.WriteAllText(Path.Combine(starterDirectory, "Sample.svelte"), "<div>Sample block.</div>\r\n");
            WriteStarterCopiesForTemplates(root);
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        []);

    /// <summary>Core UI Registry item with no starter copy, where the starter copies folder holds the page template copies.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "core UI Registry item with no starter copy")]
    public void CoreItemWithNoStarterCopy() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteStarterCopiesForTemplates(root);
            WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]")));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Extension UI Registry item with no starter copy, where the starter copies folder holds the page template copies.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "extension UI Registry item with no starter copy")]
    public void ExtensionItemWithNoStarterCopy()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "litespec.manifest.yaml", SampleExtensionItemsManifest("[\"litespec-sample-ext\"]"));
        WriteStarterCopiesForTemplates(temp.Path);
        WriteSampleItem(temp.Path, "litespec-sample-ext", ExtensionMeta("sample"));
        var result = StandardsValidator.Validate(temp.Path);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Message.Contains("starter UI Registry item copy is missing", StringComparison.Ordinal));
    }

    /// <summary>Starter token block matching the UI Registry Preview token block.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "starter token block matching the preview token block")]
    public void StarterTokenBlockMatchingThePreviewBlock() => Check(
        root =>
        {
            StandardsFixture.WriteBootstrapProject(root);
            StandardsFixture.Write(root, "apps/registry/src/app.css", "@import \"tailwindcss\";\n/* litespec-tokens:start */\n:root { --page-gutter: 1rem; }\n/* litespec-tokens:end */\n");
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/app.css", "@import \"tailwindcss\";\n.brand { color: red; }\n/* litespec-tokens:start */\n:root { --page-gutter: 1rem; }\n/* litespec-tokens:end */\n");
        },
        []);

    /// <summary>Starter token block differing from the UI Registry Preview token block.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "starter token block differing from the preview token block")]
    public void StarterTokenBlockDifferingFromThePreviewBlock() => Check(
        root =>
        {
            StandardsFixture.Write(root, "apps/registry/src/app.css", "/* litespec-tokens:start */\n:root { --page-gutter: 1rem; }\n/* litespec-tokens:end */\n");
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/app.css", "/* litespec-tokens:start */\n:root { --page-gutter: 2rem; }\n/* litespec-tokens:end */\n");
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Starter stylesheet with no token block.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "starter stylesheet with no token block")]
    public void StarterStylesheetWithNoTokenBlock() => Check(
        root =>
        {
            StandardsFixture.Write(root, "apps/registry/src/app.css", "/* litespec-tokens:start */\n:root { --page-gutter: 1rem; }\n/* litespec-tokens:end */\n");
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/app.css", "@import \"tailwindcss\";\n");
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Writes one block file and one registry document whose only item carries the given meta object JSON.</summary>
    /// <param name="meta">The meta object JSON.</param>
    /// <returns>The fixture writer.</returns>
    static Action<string> BlockItemWithMeta(string meta) => root =>
    {
        StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
        WriteRegistry(root, RegistryDocument(RegistryItem("litespec-sample", "[" + RegistryFile("registry/blocks/Sample.svelte", "src/lib/components/blocks/Sample.svelte") + "]", meta: meta)));
    };

    /// <summary>Block item whose complete usage contract holds empty states and departures lists.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose usage contract holds empty states and departures lists")]
    public void BlockItemWithEmptyStatesAndDepartures() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["any"], "minContainerWidth": "none", "ownsChrome": true, "headingPolicy": "page", "states": [], "archetypes": ["custom"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        []);

    /// <summary>Block item with no meta object.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item with no meta object")]
    public void BlockItemWithNoMetaObject() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            WriteRegistry(root, """{"name": "litespec", "items": [{"name": "litespec-sample", "type": "registry:block", "files": [{"path": "registry/blocks/Sample.svelte", "target": "src/lib/components/blocks/Sample.svelte"}]}]}""");
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose meta names no regions.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose meta names no regions")]
    public void BlockItemWithNoRegions() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose regions list is empty.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose regions list is empty")]
    public void BlockItemWithEmptyRegions() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": [], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose states name a state outside the vocabulary.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose states name a state outside the vocabulary")]
    public void BlockItemWithUnknownState() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["busy"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose archetypes name an archetype outside the vocabulary.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose archetypes name an archetype outside the vocabulary")]
    public void BlockItemWithUnknownArchetype() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["dashboard"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose ownsChrome is text rather than a boolean.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose ownsChrome is text rather than a boolean")]
    public void BlockItemWithTextOwnsChrome() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": "false", "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose minimum container width is outside the vocabulary.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose minimum container width is outside the vocabulary")]
    public void BlockItemWithUnknownContainerWidth() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "tiny", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose source names no read date.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose source names no read date")]
    public void BlockItemWithUndatedSource() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose source names a read date that is not a calendar day.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose source names a read date that is not a calendar day")]
    public void BlockItemWithImpossibleReadDate() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-02-30", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose departures entry names no evidence.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose departures entry names no evidence")]
    public void BlockItemWithDepartureNoEvidence() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [{"what": "Sample change.", "why": "Sample reason."}], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Block item whose when-to-use sentence is blank.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "block item whose when-to-use sentence is blank")]
    public void BlockItemWithBlankWhenToUse() => Check(
        BlockItemWithMeta("""{"pattern": "sample pattern", "source": "Sample source, read 2026-12-12", "departures": [], "regions": ["results"], "minContainerWidth": "sm", "ownsChrome": false, "headingPolicy": "none", "states": ["ready"], "archetypes": ["list"], "whenToUse": "", "whenNotToUse": "Sample refusal."}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Library helper item carrying only its provenance and its two usage sentences.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "library helper item carrying only its provenance and usage sentences")]
    public void LibraryItemWithOnlyItsFields() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            WriteRegistry(root, """{"name": "litespec", "items": [{"name": "litespec-helper", "type": "registry:lib", "files": [{"path": "registry/blocks/helper.ts", "target": "src/lib/components/blocks/helper.ts"}], "meta": {"pattern": "pure helpers", "source": "LiteSpec convention, read 2026-12-12", "departures": [], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}}]}""");
        },
        []);

    /// <summary>Library helper item that carries a usage contract field.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "library helper item that carries a usage contract field")]
    public void LibraryItemWithRegions() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            WriteRegistry(root, """{"name": "litespec", "items": [{"name": "litespec-helper", "type": "registry:lib", "files": [{"path": "registry/blocks/helper.ts", "target": "src/lib/components/blocks/helper.ts"}], "meta": {"pattern": "pure helpers", "source": "LiteSpec convention, read 2026-12-12", "departures": [], "regions": ["results"], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal."}}]}""");
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Library helper item that names no when-not-to-use sentence.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "library helper item that names no when-not-to-use sentence")]
    public void LibraryItemWithNoWhenNotToUse() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            WriteRegistry(root, """{"name": "litespec", "items": [{"name": "litespec-helper", "type": "registry:lib", "files": [{"path": "registry/blocks/helper.ts", "target": "src/lib/components/blocks/helper.ts"}], "meta": {"pattern": "pure helpers", "source": "LiteSpec convention, read 2026-12-12", "departures": [], "whenToUse": "Sample use."}}]}""");
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Writes a registry document with the sample page templates added to its items.</summary>
    /// <param name="root">The fixture folder.</param>
    /// <param name="document">The registry document; written unchanged when it is not an object holding an items array.</param>
    static void WriteRegistry(string root, string document)
    {
        WriteSchema(root);
        StandardsFixture.Write(root, "registry/registry.json", WithTemplates(root, document));
    }

    /// <summary>Writes a registry document exactly as given, with the record schema its archetype vocabulary reads.</summary>
    /// <param name="root">The fixture folder.</param>
    /// <param name="document">The registry document.</param>
    static void WriteRegistryAsIs(string root, string document)
    {
        WriteSchema(root);
        StandardsFixture.Write(root, "registry/registry.json", document);
    }

    /// <summary>Writes the minimal record schema whose screen archetype enum is the archetype vocabulary.</summary>
    /// <param name="root">The fixture folder.</param>
    static void WriteSchema(string root) => StandardsFixture.Write(root, "schemas/record.schema.yaml", StandardsFixture.ArchetypeSchema);

    /// <summary>Adds the sample page templates to the items of a registry document, so each archetype has its default.</summary>
    /// <param name="root">The fixture folder.</param>
    /// <param name="document">The registry document.</param>
    /// <returns>The document with the templates appended to its items.</returns>
    static string WithTemplates(string root, string document)
    {
        System.Text.Json.Nodes.JsonNode? parsed;
        try
        {
            parsed = System.Text.Json.Nodes.JsonNode.Parse(document);
        }
        catch (System.Text.Json.JsonException)
        {
            return document;
        }

        if (parsed is not System.Text.Json.Nodes.JsonObject registry || registry["items"] is not System.Text.Json.Nodes.JsonArray items)
        {
            return document;
        }

        foreach (var (archetype, component) in SampleTemplates)
        {
            items.Add(System.Text.Json.Nodes.JsonNode.Parse(TemplateItem(root, archetype, component, archetype)));
        }

        return registry.ToJsonString();
    }

    /// <summary>The page template of each archetype of the record schema, with the component its block file names.</summary>
    static readonly (string Archetype, string Component)[] SampleTemplates =
    [
        ("home", "HomePage"), ("list", "ListPage"), ("detail", "DetailPage"), ("form", "FormPage"),
        ("wizard", "WizardPage"), ("settings", "SettingsPage"), ("workbench", "WorkbenchPage"),
        ("report", "ReportPage"), ("auth", "AuthPage"), ("outcome", "OutcomePage"), ("landing", "LandingPage"),
        ("custom", "PageFrame"),
    ];

    /// <summary>Writes the block file of one page template and returns the registry item that names it.</summary>
    /// <param name="root">The fixture folder.</param>
    /// <param name="defaultFor">The archetype the item names in defaultTemplateFor.</param>
    /// <param name="component">The component name, the base name of the block file.</param>
    /// <param name="serves">The archetype the item lists in its archetypes.</param>
    /// <returns>The item JSON.</returns>
    static string TemplateItem(string root, string defaultFor, string component, string serves)
    {
        StandardsFixture.Write(root, "registry/blocks/" + component + ".svelte", "<div>Sample page.</div>\n");
        return RegistryItem(
            "litespec-" + component.ToLowerInvariant(),
            "[" + RegistryFile("registry/blocks/" + component + ".svelte", "src/lib/components/blocks/" + component + ".svelte") + "]",
            meta: "{\"pattern\": \"sample pattern\", \"source\": \"Sample source, read 2026-12-12\", \"departures\": [], \"regions\": [\"results\"], \"minContainerWidth\": \"sm\", \"ownsChrome\": false, \"headingPolicy\": \"none\", \"states\": [\"ready\"], \"archetypes\": [\"" + serves + "\"], \"whenToUse\": \"Sample use.\", \"whenNotToUse\": \"Sample refusal.\", \"defaultTemplateFor\": \"" + defaultFor + "\"}");
    }

    /// <summary>Writes the page templates of the sample set, except the one of the omitted archetype.</summary>
    /// <param name="root">The fixture folder.</param>
    /// <param name="omit">The archetype whose template is left out, or empty for none.</param>
    /// <returns>The item JSON of the templates, comma separated.</returns>
    static string Templates(string root, string omit = "") =>
        string.Join(", ", SampleTemplates.Where(template => template.Archetype != omit).Select(template => TemplateItem(root, template.Archetype, template.Component, template.Archetype)));

    /// <summary>Writes the starter copy of each page template block, matching its registry block file.</summary>
    /// <param name="root">The fixture folder.</param>
    static void WriteStarterCopiesForTemplates(string root)
    {
        foreach (var template in SampleTemplates)
        {
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/web/src/lib/components/blocks/" + template.Component + ".svelte", "<div>Sample page.</div>\n");
        }
    }

    /// <summary>Registry in which every archetype of the record schema has exactly one default page template.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry in which every archetype has exactly one default page template")]
    public void EveryArchetypeHasOneDefaultTemplate() => Check(
        root => WriteRegistryAsIs(root, RegistryDocument(Templates(root))),
        []);

    /// <summary>Registry in which the list archetype has no default page template.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry in which one archetype has no default page template")]
    public void ArchetypeWithoutDefaultTemplate() => Check(
        root => WriteRegistryAsIs(root, RegistryDocument(Templates(root, "list"))),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry in which two items are the default page template of the list archetype.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry in which two items are the default page template of one archetype")]
    public void ArchetypeWithTwoDefaultTemplates() => Check(
        root => WriteRegistryAsIs(root, RegistryDocument(Templates(root), TemplateItem(root, "list", "ListPageCopy", "list"))),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Page template that names an archetype its archetypes list does not serve.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "page template that names an archetype its archetypes do not list")]
    public void TemplateNamesArchetypeItDoesNotServe() => Check(
        root => WriteRegistryAsIs(root, RegistryDocument(Templates(root, "list"), TemplateItem(root, "list", "ListPageCopy", "detail"))),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry library helper that names a default page template.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry library helper that names a default page template")]
    public void LibraryItemNamesDefaultTemplate() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/helper.ts", "export const helperText = \"Sample helper.\";\n");
            WriteRegistryAsIs(root, RegistryDocument(
                Templates(root),
                """{"name": "litespec-helper", "type": "registry:lib", "files": [{"path": "registry/blocks/helper.ts", "target": "src/lib/components/blocks/helper.ts"}], "meta": {"pattern": "pure helpers", "source": "Sample source, read 2026-12-12", "departures": [], "whenToUse": "Sample use.", "whenNotToUse": "Sample refusal.", "defaultTemplateFor": "custom"}}"""));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Record schema that adds an archetype no registry item is the default page template for.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "record schema archetype with no default page template")]
    public void SchemaArchetypeWithoutDefaultTemplate() => Check(
        root =>
        {
            StandardsFixture.Write(root, "schemas/record.schema.yaml", StandardsFixture.ArchetypeSchema.Replace("- custom", "- custom\n        - gallery", StringComparison.Ordinal));
            StandardsFixture.Write(root, "registry/registry.json", RegistryDocument(Templates(root)));
        },
        [MaintainerDiagnostics.Codes.SchemaInvalid]);
}
