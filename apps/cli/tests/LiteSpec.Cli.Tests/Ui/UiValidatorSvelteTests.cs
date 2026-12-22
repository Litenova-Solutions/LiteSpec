using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Tests.Ui;

/// <summary>
/// The Svelte source cases.
/// </summary>
public sealed class UiValidatorSvelteTests
{
    /// <summary>Second Svelte Visual System In The Workspace Root.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void SecondSvelteVisualSystemInTheWorkspaceRoot()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteManifest("dependencies", new JsonObject { ["flowbite-svelte"] = "1.33.1" });
        UiFixture.AssertProblem(
            fixture.Run(),
            "second general-purpose visual dependency 'flowbite-svelte' requires an exception");
    }

    /// <summary>A Svelte Package Validates Cleanly.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void ASveltePackageValidatesCleanly()
    {
        using var fixture = UiFixture.Create();
        fixture.AsSvelte();
        UiFixture.AssertClean(fixture.Run());
    }

    /// <summary>A Svelte Application Importing The Primitive Library.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void ASvelteApplicationImportingThePrimitiveLibrary()
    {
        using var fixture = UiFixture.Create();
        fixture.AsSvelte();
        UiFixture.AssertProblem(
            fixture.PathCase(
                "apps/web/src/routes/bits.svelte",
                "<script>\nimport { Dialog } from \"bits-ui\";\n</script>\n<Dialog />\n"),
            "[litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items] imports the primitive library directly");
    }

    /// <summary>A Svelte Application Importing The React Primitive Library Is Outside Its Boundary.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void ASvelteApplicationImportingTheReactPrimitiveLibraryIsOutsideItsBoundary()
    {
        using var fixture = UiFixture.Create();
        fixture.AsSvelte();
        UiFixture.AssertClean(fixture.PathCase(
            "apps/web/src/routes/shim.svelte",
            "<script>\nimport { Dialog } from \"@base-ui/react/dialog\";\n</script>\n"));
    }

    /// <summary>A Svelte Application Importing A Table Library.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void ASvelteApplicationImportingATableLibrary()
    {
        using var fixture = UiFixture.Create();
        fixture.AsSvelte();
        UiFixture.AssertProblem(
            fixture.PathCase(
                "apps/web/src/routes/table.svelte",
                "<script>\nimport { flexRender } from \"@tanstack/svelte-table\";\n</script>\n"),
            "imports the table library directly");
    }

    /// <summary>A Svelte UI Exception With An Expired Date.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void ASvelteUIExceptionWithAnExpiredDate()
    {
        using var fixture = UiFixture.Create();
        fixture.AsSvelte();
        fixture.WriteWaiver("ui-authority", "litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items", "2020-01-01");
        UiFixture.AssertProblem(
            fixture.Run(),
            "[litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items] expiresOn 2020-01-01 has passed; renew the waiver or close the gap");
    }
}
