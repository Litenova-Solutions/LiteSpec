namespace LiteSpec.Cli.Tests.Ui;

/// <summary>
/// The application boundary cases.
/// </summary>
public sealed class UiValidatorBoundaryTests
{
    // Application boundary (litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items).

    /// <summary>An Application Importing The Primitive Library.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void AnApplicationImportingThePrimitiveLibrary()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertProblem(
            fixture.AppCaseWith("<script>\nimport { Dialog } from \"bits-ui\";\n</script>\n<Dialog />\n"),
            "imports the primitive library directly");
    }

    /// <summary>An Application Importing A Table Library.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void AnApplicationImportingATableLibrary()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertProblem(
            fixture.AppCaseWith("<script>\nimport { flexRender } from \"@tanstack/svelte-table\";\n</script>\n<h1>Orders</h1>\n"),
            "imports the table library directly");
    }

    /// <summary>A Library Name Inside A Doc Comment Is Prose.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void ALibraryNameInsideADocCommentIsProse()
    {
        using var fixture = UiFixture.Create();
        UiFixture.AssertClean(fixture.AppCaseWith(
            "<!-- Reads a value from `bits-ui` in the composite that wraps it. -->\n<h1>Orders</h1>\n"));
    }

}
