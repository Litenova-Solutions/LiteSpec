using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Published registry and synced skill cases, each asserting its diagnostic codes.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>Registry item naming a block file the checkout holds.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item naming a block file the checkout holds")]
    public void RegistryItemNamingABlockFileTheCheckoutHolds() => Check(
        root =>
        {
            StandardsFixture.Write(root, "registry/blocks/Sample.svelte", "<div>Sample block.</div>\n");
            StandardsFixture.Write(root, "registry/registry.json", """{"name": "litespec", "items": [{"name": "litespec-sample", "type": "registry:block", "files": [{"path": "registry/blocks/Sample.svelte", "target": "src/lib/components/blocks/Sample.svelte"}]}]}""");
        },
        []);

    /// <summary>Registry item naming a block file the checkout lacks.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry item naming a block file the checkout lacks")]
    public void RegistryItemNamingABlockFileTheCheckoutLacks() => Check(
        root => StandardsFixture.Write(root, "registry/registry.json", """{"name": "litespec", "items": [{"name": "litespec-sample", "type": "registry:block", "files": [{"path": "registry/blocks/Missing.svelte", "target": "src/lib/components/blocks/Missing.svelte"}]}]}"""),
        [MaintainerDiagnostics.Codes.SchemaInvalid]);

    /// <summary>Registry payload that is not valid JSON.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "registry payload that is not valid JSON")]
    public void RegistryPayloadThatIsNotValidJson() => Check(
        root => StandardsFixture.Write(root, "registry/registry.json", "{broken\n"),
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
}
