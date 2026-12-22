using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Manifest, stack, shape, extension, and vocabulary cases.</summary>
public sealed partial class StandardsValidatorTests
{
    static readonly string SampleExtensionManifest =
        "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\"," +
        "\"activationScope\":\"local\",\"applicableKinds\":[\"use-case\"]}}}";

    static readonly string LayerExtensionPage = """
        # Sample Extension

        This extension adds one optional capability.

        ## Activation

        Activation scope: `local`.

        Applicable specification kinds: `use-case`.

        Enable this extension when the sample capability is required.

        ## Baseline Relationship

        This extension replaces no baseline provision.

        ## Standards

        ### Record Extension Activation

        **ID:** `litespec/ext/sample#record-extension-activation`

        **Statement:** Consumers MUST record activation on each applicable specification.

        **Checked by:** `litespec-maintain validate` confirms each applicable specification records its activation.

        ## Conventions

        None.

        ## Dependencies

        None.
        """.ReplaceLineEndings("\n") + "\n";

    static readonly string LayerTopicPage = """
        # Sample Topic

        This page defines one repository topic.

        ## Standards

        ### Keep the Topic Bounded

        **ID:** `litespec/core/sample#keep-the-topic-bounded`

        **Statement:** Consumers MUST keep the topic inside its declared boundary.

        **Checked by:** `litespec-maintain validate` confirms the topic stays inside its declared boundary.

        ## Conventions

        None.
        """.ReplaceLineEndings("\n") + "\n";

    static List<string> LayerCodes(Action<string> build)
    {
        using var temp = Cli.Temp("layers");
        build(temp.Path);
        return StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
    }

    static void LayerPage(string root, string relative) => StandardsFixture.Write(root, relative, "# Sample\n");

    /// <summary>Manifest YAML.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "manifest YAML")]
    public void ManifestYaml() => Check(
        root => StandardsFixture.Write(root, "litespec.manifest.yaml", "{"),
        [MaintainerDiagnostics.Codes.ManifestYaml]);

    /// <summary>Manifest path.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "manifest path")]
    public void ManifestPath() => Check(
        root => StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"agentsEntry\":\"missing.md\"}"),
        [MaintainerDiagnostics.Codes.ManifestPath]);

    /// <summary>Manifest anchor.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "manifest anchor")]
    public void ManifestAnchor() => Check(
        root =>
        {
            StandardsFixture.Write(root, "docs/core/topic.md", "# Topic\n\nText.\n");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"agentsEntry\":\"docs/core/topic.md#missing\"}");
        },
        [MaintainerDiagnostics.Codes.ManifestAnchor]);

    /// <summary>Manifest duplicate path.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "manifest duplicate path")]
    public void ManifestDuplicatePath() => Check(
        root => StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"shapes\":{\"server\":{\"backendStacks\":1,\"backendPages\":[\"docs/core/topic.md\",\"docs/core/topic.md\"]}}}"),
        [MaintainerDiagnostics.Codes.ManifestDuplicatePath]);

    /// <summary>Stack folder that does not exist.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack folder that does not exist")]
    public void StackFolderMissing()
    {
        var codes = LayerCodes(root => StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"}}}"));

        Assert.Contains(MaintainerDiagnostics.Codes.StackFolder, codes);
    }

    /// <summary>Stack naming no kind.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack naming no kind")]
    public void StackFolderWithoutKind()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.StackFolder, codes);
    }

    /// <summary>Stack naming a kind outside backend and frontend.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack naming a kind outside backend and frontend")]
    public void StackFolderWithUnknownKind()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"native\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.StackFolder, codes);
    }

    /// <summary>Stack folder outside the stack areas.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack folder outside the stack areas")]
    public void StackFolderOutsideAreas()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/core/topic.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/core\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.StackFolder, codes);
    }

    /// <summary>Stack folder without a stack.md.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack folder without a stack.md")]
    public void StackFolderWithoutEntry()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/domain.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.StackFolder, codes);
    }

    /// <summary>Stack folders holding stack.md.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack folders holding stack.md")]
    public void StackFoldersHoldingEntry()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            LayerPage(root, "docs/packs/svelte/stack.md");
            LayerPage(root, "docs/packs/svelte/data.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"},\"svelte\":{\"folder\":\"docs/packs/svelte\",\"kind\":\"frontend\"}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.StackFolder, codes);
    }

    /// <summary>Stack requiring a stack the manifest does not ship.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack requiring a stack the manifest does not ship")]
    public void StackRequiringUnknownStack()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\",\"requires\":[\"cobol\"]}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.StackReference, codes);
    }

    /// <summary>Stack pairing with a stack the manifest does not ship.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack pairing with a stack the manifest does not ship")]
    public void StackPairingWithUnknownStack()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/svelte/stack.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"svelte\":{\"folder\":\"docs/packs/svelte\",\"kind\":\"frontend\",\"pairsWith\":[\"cobol\"]}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.StackReference, codes);
    }

    /// <summary>Stack pairing with a frontend stack.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack pairing with a frontend stack")]
    public void StackPairingWithFrontendStack()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/svelte/stack.md");
            LayerPage(root, "docs/packs/sample/stack.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"svelte\":{\"folder\":\"docs/packs/svelte\",\"kind\":\"frontend\",\"pairsWith\":[\"sample\"]},\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"frontend\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.StackReference, codes);
    }

    /// <summary>Stack references naming shipped stacks.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack references naming shipped stacks")]
    public void StackReferencesNamingShippedStacks()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/dotnet/stack.md");
            LayerPage(root, "docs/packs/svelte/stack.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"dotnet\":{\"folder\":\"docs/packs/dotnet\",\"kind\":\"backend\"},\"svelte\":{\"folder\":\"docs/packs/svelte\",\"kind\":\"frontend\",\"requires\":[\"dotnet\"],\"pairsWith\":[\"dotnet\"]}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.StackReference, codes);
    }

    /// <summary>Extension outside every ext folder.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "extension outside every ext folder")]
    public void ExtensionOutsideExtFolders()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/core/sample.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{\"sample\":{\"path\":\"docs/core/sample.md\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionLocation, codes);
    }

    /// <summary>Extension file not naming the extension.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "extension file not naming the extension")]
    public void ExtensionFileNotNamingTheExtension()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/ext/other.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/other.md\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionLocation, codes);
    }

    /// <summary>Located extensions.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "located extensions")]
    public void LocatedExtensions()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            LayerPage(root, "docs/ext/outbox.md");
            LayerPage(root, "docs/packs/sample/ext/efcore.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"}},\"extensions\":{\"outbox\":{\"path\":\"docs/ext/outbox.md\"},\"efcore\":{\"path\":\"docs/packs/sample/ext/efcore.md\"}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ExtensionLocation, codes);
    }

    /// <summary>Ext page no extension lists.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "ext page no extension lists")]
    public void ExtPageNoExtensionLists()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/ext/stray.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionUnlisted, codes);
    }

    /// <summary>Every ext page listed.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "every ext page listed")]
    public void EveryExtPageListed()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            LayerPage(root, "docs/ext/outbox.md");
            LayerPage(root, "docs/packs/sample/ext/efcore.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"}},\"extensions\":{\"outbox\":{\"path\":\"docs/ext/outbox.md\"},\"efcore\":{\"path\":\"docs/packs/sample/ext/efcore.md\"}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ExtensionUnlisted, codes);
    }

    /// <summary>Page in a stack folder the manifest does not list.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "page in a pack folder the manifest does not list")]
    public void PageInUncoveredFolder()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            LayerPage(root, "docs/packs/stray/stack.md");
            LayerPage(root, "docs/packs/stray/orphan.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.LayerUnreachable, codes);
    }

    /// <summary>Page in a companion folder applies with its pack.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "page in a companion folder applies with its pack")]
    public void PageInCompanionFolderOfAPack()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            LayerPage(root, "docs/packs/sample/nested/deep.md");
            LayerPage(root, "docs/packs/svelte/stack.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"},\"svelte\":{\"folder\":\"docs/packs/svelte\",\"kind\":\"frontend\"}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.LayerUnreachable, codes);
    }

    /// <summary>Pages in pack folders and their companions.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "pages in pack folders and their companions")]
    public void PagesInPackFoldersAndCompanions()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/stack.md");
            LayerPage(root, "docs/packs/sample/domain.md");
            LayerPage(root, "docs/packs/svelte/stack.md");
            LayerPage(root, "docs/packs/svelte/data.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"stacks\":{\"sample\":{\"folder\":\"docs/packs/sample\",\"kind\":\"backend\"},\"svelte\":{\"folder\":\"docs/packs/svelte\",\"kind\":\"frontend\"}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.LayerUnreachable, codes);
    }

    /// <summary>Shape backend page in a pack folder.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "shape backend page in a pack folder")]
    public void ShapeBackendPageInAPackFolder()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/packs/sample/domain.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"shapes\":{\"client-only\":{\"backendStacks\":0,\"backendPages\":[\"docs/packs/sample/domain.md\"]}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ShapePage, codes);
    }

    /// <summary>Shape backend page in a nested core folder.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "shape backend page in a nested core folder")]
    public void ShapeBackendPageInNestedCoreFolder()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/core/nested/deep.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"shapes\":{\"client-only\":{\"backendStacks\":0,\"backendPages\":[\"docs/core/nested/deep.md\"]}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ShapePage, codes);
    }

    /// <summary>Shape backend pages directly in docs/core.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "shape backend pages directly in docs/core")]
    public void ShapeBackendPagesDirectlyInCore()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/core/backend-architecture.md");
            LayerPage(root, "docs/core/backend-domain.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"shapes\":{\"client-only\":{\"backendStacks\":0,\"backendPages\":[\"docs/core/backend-architecture.md\",\"docs/core/backend-domain.md\"]}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ShapePage, codes);
    }

    /// <summary>Page outside the known areas.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "page outside the known areas")]
    public void PageOutsideKnownAreas()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/profile/leftover.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.LayerUnlisted, codes);
    }

    /// <summary>Every page inside a known area.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "every page inside a known area")]
    public void EveryPageInsideAKnownArea()
    {
        var codes = LayerCodes(root =>
        {
            LayerPage(root, "docs/core/topic.md");
            LayerPage(root, "docs/packs/sample/stack.md");
            LayerPage(root, "docs/guide/sample.md");
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.LayerUnlisted, codes);
    }

    /// <summary>Extension scope mismatch.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "extension scope mismatch")]
    public void ExtensionScopeMismatch()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage);
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"project\"}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionScope, codes);
    }

    /// <summary>Extension kind mismatch.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "extension kind mismatch")]
    public void ExtensionKindMismatch()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage);
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"local\",\"applicableKinds\":[\"workflow\"]}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionKind, codes);
    }

    /// <summary>Missing extension activation.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "missing extension activation")]
    public void MissingExtensionActivation()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage.Replace("\nEnable this extension when the sample capability is required.\n", "\n"));
            StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionManifest);
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionActivation, codes);
    }

    /// <summary>Empty baseline relationship.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "empty baseline relationship")]
    public void EmptyBaselineRelationship()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage.Replace("This extension replaces no baseline provision.\n", ""));
            StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionManifest);
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionBaseline, codes);
    }

    /// <summary>Empty extension dependencies.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "empty extension dependencies")]
    public void EmptyExtensionDependencies()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage.Replace("## Dependencies\n\nNone.", "## Dependencies\n"));
            StandardsFixture.Write(root, "litespec.manifest.yaml", SampleExtensionManifest);
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionDependencies, codes);
    }

    /// <summary>Extension replacing an unknown provision.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "extension replacing an unknown provision")]
    public void ExtensionReplacesUnknown()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage);
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"local\",\"applicableKinds\":[\"use-case\"],\"replaces\":[\"litespec/core/sample#no-such-provision\"]}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionReplacesUnknown, codes);
    }

    /// <summary>Extension enforcing a replaced provision.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "extension enforcing a replaced provision")]
    public void ExtensionReplacesEnforced()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage);
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"local\",\"applicableKinds\":[\"use-case\"],\"replaces\":[\"litespec/ext/sample#record-extension-activation\"]}}}");
        });

        Assert.Contains(MaintainerDiagnostics.Codes.ExtensionReplacesEnforced, codes);
    }

    /// <summary>Extension replacing a baseline provision.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "extension replacing a baseline provision")]
    public void ExtensionReplacesBaseline()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Write(root, "docs/core/sample.md", LayerTopicPage);
            StandardsFixture.Write(root, "docs/ext/sample.md", LayerExtensionPage);
            StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"extensions\":{\"sample\":{\"path\":\"docs/ext/sample.md\",\"activationScope\":\"local\",\"applicableKinds\":[\"use-case\"],\"replaces\":[\"litespec/core/sample#keep-the-topic-bounded\"]}}}");
        });

        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ExtensionReplacesUnknown, codes);
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ExtensionReplacesEnforced, codes);
    }

    /// <summary>Page file name that is not lowercase kebab case.</summary>
    /// <proves>litespec/core/authoring#name-the-owning-page-in-the-identifier</proves>
    [Fact(DisplayName = "page file name that is not lowercase kebab case")]
    public void PageFileNameNotKebabCase()
    {
        var codes = LayerCodes(root => StandardsFixture.Write(root, "docs/core/TwoWords.md", LayerTopicPage));

        Assert.Contains(MaintainerDiagnostics.Codes.IdPageFilename, codes);
    }

    /// <summary>Lowercase workflow prose passes.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "lowercase workflow prose passes")]
    public void LowercaseWorkflowPasses() => Check(
        root => StandardsFixture.Write(root, "docs/README.md", StandardsFixture.Readme("The release workflow runs weekly.")),
        []);

    static readonly string AnalyzerProjectFile = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <Version>4.0.0</Version>
          </PropertyGroup>
        </Project>
        """ + "\n";

    static readonly string AnalyzerShippedFile = """
        ; Shipped analyzer releases
        ; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

        ## Release 4.0.0

        ### New Rules

        Rule ID | Category | Severity | Notes
        --------|----------|----------|-------
        LS1001 | LiteSpec.Domain | Error | Descriptors
        """ + "\n";

    static void AnalyzerPinFiles(string root, string pin)
    {
        StandardsFixture.Write(root, "litespec.manifest.yaml", "{\"packages\":{\"nuget\":{\"LiteSpec.Analyzers\":\"" + pin + "\"}}}");
        StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/LiteSpec.Analyzers.csproj", AnalyzerProjectFile);
        StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/Rules/Descriptors.cs",
            "/// <summary>Descriptors.</summary>\ninternal static class Descriptors\n{\n    public static readonly DiagnosticDescriptor LS1001 = Create(\"LS1001\", \"LiteSpec.Domain\", Provision, \"Title\", \"Message\", \"Description\");\n}\n");
        StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/AnalyzerReleases.Shipped.md", AnalyzerShippedFile);
        StandardsFixture.Write(root, "apps/analyzers/README.md", "# Analyzers\n\n| Rule | Analyzer class | Layer |\n|:---|:---|:---|\n| `LS1001` | `SampleAnalyzer` | Domain |\n");
        StandardsFixture.Write(root, "docs/analyzers/rules/ls1001.md",
            "# LS1001: Sample Rule\n\nLS1001 enforces one provision. Its category is `LiteSpec.Domain`. The rule reports at error severity.\n\n## Reference\n\n| Name | Value |\n|:---|:---|\n| Sample | One published value. |\n\n## Notes\n\nThe values above come from the repository manifest.\n");
        StandardsFixture.Write(root, "docs/analyzers/rules/README.md", "# Rules\n\n- [LS1001: Sample Rule](ls1001.md): reports one sample rule.\n");
        StandardsFixture.Write(root, "docs/README.md", StandardsFixture.Readme(extra: "- [LS1001](analyzers/rules/ls1001.md)\n- [Rules](analyzers/rules/README.md)\n"));
    }

    static void CiteAnalyzerRule(string root, string rule)
    {
        var page = StandardsFixture.TopicPage.Replace(
            "**Checked by:** `litespec-maintain validate` confirms the topic stays inside its declared boundary.",
            "**Checked by:** `dotnet build` reports `" + rule + "` for the topic.");
        StandardsFixture.Write(root, "docs/core/topic.md", page);
        StandardsFixture.RebuildIndex(root);
    }

    /// <summary>Analyzer pin behind the analyzer project.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "analyzer pin behind the analyzer project")]
    public void AnalyzerPinBehindProject() => Check(
        root => AnalyzerPinFiles(root, "0.1.0"),
        [MaintainerDiagnostics.Codes.ManifestAnalyzerPin]);

    /// <summary>Analyzer pin matching the analyzer project.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "analyzer pin matching the analyzer project")]
    public void AnalyzerPinMatchingProject() => Check(
        root => AnalyzerPinFiles(root, "4.0.0"),
        []);

    /// <summary>Stack page citing a rule the pinned release does not ship.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack page citing a rule the pinned release does not ship")]
    public void AnalyzerRuleNotShipped() => Check(
        root =>
        {
            AnalyzerPinFiles(root, "4.0.0");
            StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/AnalyzerReleases.Shipped.md", AnalyzerShippedFile);
            CiteAnalyzerRule(root, "LS9999");
        },
        [MaintainerDiagnostics.Codes.ManifestAnalyzerRule]);

    /// <summary>Stack page citing a rule the pinned release ships.</summary>
    /// <proves>litespec/core/maintaining#list-every-stack-shape-and-extension-in-the-manifest</proves>
    [Fact(DisplayName = "stack page citing a rule the pinned release ships")]
    public void AnalyzerRuleShipped() => Check(
        root =>
        {
            AnalyzerPinFiles(root, "4.0.0");
            StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/AnalyzerReleases.Shipped.md", AnalyzerShippedFile);
            CiteAnalyzerRule(root, "LS1001");
        },
        []);
}
