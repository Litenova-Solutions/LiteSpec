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

    // Application boundary (litespec/packs/svelte/ui-package#build-pages-from-locked-primitives).

    /// <summary>A Route Composing One Page Type.</summary>
    /// <proves>litespec/packs/svelte/ui-package#build-pages-from-locked-primitives</proves>
    [Fact]
    public void ARouteComposingOnePageType()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertClean(fixture.AppCaseWith(
            "<script>import ListPage from \"@fixture/ui/page-types\";</script>\n<ListPage title=\"Orders\" />\n"));
    }

    // Token stylesheet entry (litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet).

    /// <summary>Feature Selector In The Token Entry.</summary>
    /// <proves>litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet</proves>
    [Fact]
    public void FeatureSelectorInTheTokenEntry()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertProblem(
            fixture.CssCase(UiFixture.CleanCss + ".promo-card{color:red}\n"),
            "selector '.promo-card' is a feature style");
    }

    /// <summary>A Comma Inside A Quoted Attribute Value Is Not A Selector List.</summary>
    /// <proves>litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet</proves>
    [Fact]
    public void ACommaInsideAQuotedAttributeValueIsNotASelectorList()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertClean(fixture.CssCase(UiFixture.CleanCss + "[data-token=\",.promo\"]{color:red}\n"));
    }

    /// <summary>A Brace Inside A Quoted Attribute Value Is Not A Block.</summary>
    /// <proves>litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet</proves>
    [Fact]
    public void ABraceInsideAQuotedAttributeValueIsNotABlock()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertClean(fixture.CssCase(UiFixture.CleanCss + "[data-token=\"{\"]{color:red}\n"));
    }

    /// <summary>An Unterminated String Is Reported Once.</summary>
    /// <proves>litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet</proves>
    [Fact]
    public void AnUnterminatedStringIsReportedOnce()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertProblem(
            fixture.CssCase(UiFixture.CleanCss + "[data-token=\"promo]{color:red}\n"),
            "global CSS has an unterminated string");
    }

    /// <summary>Apply Directive Outside The Generated Base Layer.</summary>
    /// <proves>litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet</proves>
    [Fact]
    public void ApplyDirectiveOutsideTheGeneratedBaseLayer()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertProblem(
            fixture.CssCase(UiFixture.CleanCss + "@layer components {\n  .btn { @apply px-4 py-2; }\n}\n"),
            "'@apply' outside the generated '@layer base' block");
    }

    /// <summary>Unapproved Global Import.</summary>
    /// <proves>litespec/packs/svelte/ui-package#take-theme-values-from-the-generated-stylesheet</proves>
    [Fact]
    public void UnapprovedGlobalImport()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertProblem(
            fixture.CssCase(UiFixture.CleanCss + "@import \"bootstrap/dist/css/bootstrap.css\";\n"),
            "import 'bootstrap/dist/css/bootstrap.css' is outside the approved global CSS surface");
    }
}
