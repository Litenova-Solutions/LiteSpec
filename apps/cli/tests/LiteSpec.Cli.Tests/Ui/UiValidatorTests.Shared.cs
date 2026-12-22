using System.Globalization;
using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Tests.Ui;

/// <summary>
/// The source boundary and shared package cases.
/// </summary>
public sealed partial class UiValidatorTests
{
    // Source boundary (litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items).

    /// <summary>Second Visual System In The Workspace Root.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void SecondVisualSystemInTheWorkspaceRoot()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteManifest("dependencies", new JsonObject { ["@mui/material"] = "7.0.0" });
        UiFixture.AssertProblem(
            fixture.Run(),
            "second general-purpose visual dependency '@mui/material' requires an exception");
    }

    /// <summary>Second Visual System In OptionalDependencies.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void SecondVisualSystemInOptionalDependencies()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteManifest("optionalDependencies", new JsonObject { ["bootstrap"] = "5.3.3" });
        UiFixture.AssertProblem(
            fixture.Run(),
            "second general-purpose visual dependency 'bootstrap' requires an exception");
    }

    /// <summary>Second Visual System Pinned Through Pnpm Overrides.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void SecondVisualSystemPinnedThroughPnpmOverrides()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteManifest("pnpm", new JsonObject
        {
            ["overrides"] = new JsonObject { ["@mantine/core"] = "8.0.0" },
        });
        UiFixture.AssertProblem(
            fixture.Run(),
            "second general-purpose visual dependency '@mantine/core' requires an exception");
    }

    /// <summary>Second Visual System Pinned Through Resolutions.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void SecondVisualSystemPinnedThroughResolutions()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteManifest("resolutions", new JsonObject { ["antd"] = "5.0.0" });
        UiFixture.AssertProblem(
            fixture.Run(),
            "second general-purpose visual dependency 'antd' requires an exception");
    }

    /// <summary>UI Exception With An Expired Date.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void UIExceptionWithAnExpiredDate()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteWaiver("ui-authority", "ui-dependency-invalid", "2020-01-01");
        UiFixture.AssertProblem(
            fixture.Run(),
            "Waiver 'waiver/ui-authority' stands past its expiresOn 2020-01-01.");
    }

    /// <summary>UI Exception With A Live Date.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void UIExceptionWithALiveDate()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteWaiver("ui-authority", "ui-dependency-invalid", LiveExpiry());
        UiFixture.AssertClean(fixture.Run());
    }

    /// <summary>Exception Against Another Area Stays Unread By The UI Validator.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void ExceptionAgainstAnotherAreaStaysUnreadByTheUIValidator()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteWaiver("other-area", "litespec/core/agent#select-task-context", "2020-01-01");
        var problems = UiFixture.Problems(fixture.Run());

        // The model check owns the expiry of every exception, so it reports this
        // one; the UI validator must not read it. The UI expiry line carries the
        // provision in brackets, which the model line never does.
        Assert.DoesNotContain(
            problems,
            problem => problem.Contains("[litespec/core/agent#select-task-context]", StringComparison.Ordinal));
    }

    // Shared package (litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items).

    /// <summary>A Controlled Frontend With No Shared Package.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry</proves>
    [Fact]
    public void AControlledFrontendWithNoSharedPackage()
    {
        using var fixture = UiFixture.Create();
        fixture.MutateProject(project => project.Remove("ui"));
        Assert.DoesNotContain("missing required property 'ui'", fixture.Run().Output, StringComparison.Ordinal);
    }

    /// <summary>Findings Carry Their Code And Level.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact]
    public void FindingsCarryTheirCodeAndLevel()
    {
        using var fixture = UiFixture.Create();
        fixture.WriteManifest("dependencies", new JsonObject { ["@mui/material"] = "7.0.0" });
        var problems = UiFixture.Problems(fixture.Run());
        Assert.NotEmpty(problems);
        Assert.All(problems, problem =>
        {
            Assert.Contains("[G]", problem);
            Assert.Contains("[ui-dependency-invalid]", problem);
        });
    }

    /// <summary>An expiry date fourteen days from today, inside the thirty-day gap span.</summary>
    /// <returns>The live expiry date in year-month-day form.</returns>
    static string LiveExpiry() => DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
