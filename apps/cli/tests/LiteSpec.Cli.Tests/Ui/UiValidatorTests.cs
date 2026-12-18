namespace LiteSpec.Cli.Tests.Ui;

/// <summary>
/// Controlled UI pass cases: one test per validator rule, asserting the expected diagnostics.
/// </summary>
public sealed partial class UiValidatorTests
{
    /// <summary>Tracked Templates Validate As Shipped.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void TrackedTemplatesValidateAsShipped()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertClean(fixture.Run());
    }

}
