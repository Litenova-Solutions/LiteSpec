namespace LiteSpec.Cli.Tests.Ui;

/// <summary>
/// Controlled UI pass cases: one test per validator rule, asserting the expected diagnostics.
/// </summary>
public sealed partial class UiValidatorTests
{
    /// <summary>Tracked Templates Validate As Shipped.</summary>
    /// <proves>litespec/packs/svelte/ui-package#build-pages-from-locked-primitives</proves>
    [Fact]
    public void TrackedTemplatesValidateAsShipped()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertClean(fixture.Run());
    }

}
