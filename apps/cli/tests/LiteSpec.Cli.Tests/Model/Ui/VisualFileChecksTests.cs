using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Ui;

/// <summary>Tests for <c>*.visual.svelte</c> validation closing the form/layout smuggling bypass.</summary>
public sealed class VisualFileChecksTests
{
    /// <summary>A visual file drawing an SVG or canvas graphic with semantic tokens passes cleanly.</summary>
    /// <param name="markup">Valid visual component markup.</param>
    /// <proves>litespec/packs/svelte/components#name-visual-files-with-the-stack-suffix</proves>
    [Theory(DisplayName = "visual file drawing svg or canvas without layout or form tags passes cleanly")]
    [InlineData("<svg class=\"size-full text-foreground\" viewBox=\"0 0 100 40\"><path d=\"M0 20 L100 20\" /></svg>\n")]
    [InlineData("<canvas class=\"size-full\" aria-label=\"Loan trend\"></canvas>\n")]
    public void ValidVisualFilePasses(string markup)
    {
        using var root = CreateFrontendWithVisual("loan-trend.visual.svelte", markup);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code is "ui-visual-invalid" or "ui-class-invalid");
    }

    /// <summary>A visual file without an svg or canvas element reports ui-visual-invalid.</summary>
    /// <proves>litespec/packs/svelte/components#name-visual-files-with-the-stack-suffix</proves>
    [Fact(DisplayName = "visual file missing svg or canvas reports ui-visual-invalid")]
    public void VisualFileWithoutDrawingElementReportsFinding()
    {
        using var root = CreateFrontendWithVisual(
            "loan-trend.visual.svelte",
            "<div><span>Plain text</span></div>\n");

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-visual-invalid");
        Assert.Contains("<svg> or <canvas>", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A visual file smuggling form or layout tags reports ui-visual-invalid.</summary>
    /// <param name="tag">The forbidden tag name.</param>
    /// <param name="markup">The visual component markup containing the forbidden tag.</param>
    /// <proves>litespec/packs/svelte/components#name-visual-files-with-the-stack-suffix</proves>
    [Theory(DisplayName = "visual file containing form or layout tags reports ui-visual-invalid")]
    [InlineData("form", "<svg viewBox=\"0 0 10 10\"></svg><form><button>Go</button></form>\n")]
    [InlineData("input", "<svg viewBox=\"0 0 10 10\"></svg><input type=\"text\" />\n")]
    [InlineData("select", "<svg viewBox=\"0 0 10 10\"></svg><select><option>A</option></select>\n")]
    [InlineData("textarea", "<svg viewBox=\"0 0 10 10\"></svg><textarea></textarea>\n")]
    [InlineData("table", "<svg viewBox=\"0 0 10 10\"></svg><table><tr><td>1</td></tr></table>\n")]
    [InlineData("main", "<main><svg viewBox=\"0 0 10 10\"></svg></main>\n")]
    public void VisualFileWithForbiddenTagsReportsFinding(string tag, string markup)
    {
        using var root = CreateFrontendWithVisual("loan-trend.visual.svelte", markup);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-visual-invalid");
        Assert.Contains($"<{tag}>", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A visual file using flex or grid layout utilities reports ui-class-invalid.</summary>
    /// <param name="utility">The forbidden layout utility class.</param>
    /// <proves>litespec/packs/svelte/ui-primitives#refuse-raw-layout-utilities-in-routes</proves>
    [Theory(DisplayName = "visual file smuggling flex or grid layout classes reports ui-class-invalid")]
    [InlineData("flex")]
    [InlineData("grid")]
    [InlineData("md:grid-cols-2")]
    [InlineData("gap-4")]
    public void VisualFileWithLayoutUtilitiesReportsFinding(string utility)
    {
        using var root = CreateFrontendWithVisual(
            "loan-trend.visual.svelte",
            $"<div class=\"{utility}\"><svg viewBox=\"0 0 10 10\"></svg></div>\n");

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-class-invalid");
        Assert.Contains(utility, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Creates a minimal Svelte frontend containing one visual component file.</summary>
    /// <param name="fileName">The visual component filename.</param>
    /// <param name="content">The component markup.</param>
    /// <returns>The temporary consumer folder.</returns>
    static TempFolder CreateFrontendWithVisual(string fileName, string content)
    {
        var root = TestCli.Temp("ui-visual");
        WriteFile(root.Path, ".litespec/project.yaml", """
            schemaVersion: 1
            project:
              name: Library
            size: small
            shape: server
            stacks:
            - dotnet
            - svelte
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            frontends:
            - name: web
              path: apps/web
              platform: svelte
              ui:
                profile: application-balanced
            """);
        WriteFile(root.Path, "apps/web/src/routes/+page.svelte", "<h1>Library</h1>\n");
        WriteFile(root.Path, "apps/web/tests/routes/every-route.spec.ts", "import { test } from \"@playwright/test\";\ntest(\"home\", async () => {});\n");
        WriteFile(root.Path, $"apps/web/src/lib/modules/lending/{fileName}", content);
        return root;
    }

    /// <summary>Writes a file under the temporary consumer root.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="relative">The forward-slash relative path.</param>
    /// <param name="content">The file text.</param>
    static void WriteFile(string root, string relative, string content)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
