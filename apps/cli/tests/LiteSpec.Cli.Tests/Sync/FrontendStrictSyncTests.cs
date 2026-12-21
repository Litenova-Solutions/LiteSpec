using System.Diagnostics;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests for frontend strictness in sync output: the browser scenario harness stays clean under <c>noUncheckedIndexedAccess</c>, and screen shells emit only when a floorplan matching their archetype is exported.</summary>
public sealed class FrontendStrictSyncTests
{
    /// <summary>Minimal Playwright test-surface types so the rendered harness compiles without the real package installed.</summary>
    private const string PlaywrightStubTypes = """
        export interface Page {
          on(event: string, handler: (response: Response) => void): void;
          off(event: string, handler: (response: Response) => void): void;
          locator(selector: string): unknown;
        }
        export interface Response {
          status(): number;
          url(): string;
          headers(): Record<string, string>;
          json(): Promise<unknown>;
          request(): { method(): string };
        }
        export interface LiteSpecExpectation {
          toBeDefined(): void;
          toBe(expected: unknown): void;
          toBeGreaterThan(value: number): void;
          toBeGreaterThanOrEqual(value: number): void;
          readonly not: { toBeNull(): void };
        }
        export declare function expect(value: unknown, message?: string): LiteSpecExpectation;
        type LiteSpecUse<TValue> = (value: TValue) => Promise<void>;
        type LiteSpecFixture<TValue> = (fixtures: any, use: LiteSpecUse<TValue>) => Promise<void>;
        export interface LiteSpecTest {
          extend<TFixtures>(fixtures: { [Key in keyof TFixtures]: LiteSpecFixture<TFixtures[Key]> }): LiteSpecTest;
        }
        export declare const test: LiteSpecTest;
        """;

    /// <summary>The browser harness traffic-recorder module narrows every indexed array element before dereferencing it, so no <c>noUncheckedIndexedAccess</c> error can surface in the split harness modules.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Browser harness TypeScript narrows indexed access before dereferencing")]
    public void BrowserHarnessTypeScriptNarrowsIndexedAccessBeforeDereferencing()
    {
        var text = ScenarioBrowserHarnessRenderer.RenderFiles([SampleOperation()])
            .Single(splitFile => string.Equals(splitFile.FileName, "traffic-recorder.generated.ts", StringComparison.Ordinal))
            .Content;

        Assert.DoesNotContain("actual[index].", text, StringComparison.Ordinal);
        Assert.Contains("const candidate = actual[index];", text);
        Assert.Contains("candidate !== undefined", text);
        Assert.Contains("candidate.length > 0", text);
        Assert.Contains("segment === candidate", text);
        Assert.Contains("url.split(\"?\")[0] ?? url", text);
        Assert.Contains("response.headers()[liteSpecUseCaseHeader] ?? null", text);
    }

    /// <summary>The rendered split browser harness modules and barrel compile clean under strict TypeScript with <c>noUncheckedIndexedAccess</c>; the test fails when no TypeScript compiler is present in the repository instead of passing without compiling.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Browser harness TypeScript compiles clean under noUncheckedIndexedAccess")]
    public void BrowserHarnessTypeScriptCompilesCleanUnderNoUncheckedIndexedAccess()
    {
        var candidates = new[]
        {
            Path.Combine(TestCli.Repository, "apps", "registry", "node_modules", "typescript", "bin", "tsc"),
            Path.Combine(TestCli.Repository, "apps", "cli", "book", "node_modules", "typescript", "bin", "tsc"),
        };
        var locatedTscPath = candidates.FirstOrDefault(File.Exists);

        Assert.True(
            locatedTscPath is not null,
            $"TypeScript compiler not found; expected one of: {string.Join(", ", candidates)}. Restore the registry or book node_modules to run this test.");
        var tscPath = locatedTscPath!;

        using var temp = TestCli.Temp("frontend-strict-ts");
        var stubDir = Path.Combine(temp.Path, "node_modules", "@playwright", "test");
        Directory.CreateDirectory(stubDir);
        File.WriteAllText(
            Path.Combine(stubDir, "package.json"),
            "{\"name\":\"@playwright/test\",\"private\":true,\"types\":\"index.d.ts\",\"main\":\"index.js\"}\n");
        File.WriteAllText(Path.Combine(stubDir, "index.d.ts"), PlaywrightStubTypes);
        File.WriteAllText(Path.Combine(stubDir, "index.js"), "export {};\n");
        var splitFiles = ScenarioBrowserHarnessRenderer.RenderFiles([SampleOperation()]);
        Assert.Equal(5, splitFiles.Count);
        var harnessPaths = new List<string>();

        foreach (var splitFile in splitFiles)
        {
            var harnessPath = Path.Combine(temp.Path, splitFile.FileName);
            File.WriteAllText(harnessPath, splitFile.Content);
            harnessPaths.Add(harnessPath);
        }

        var psi = new ProcessStartInfo("node")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add(tscPath);
        psi.ArgumentList.Add("--noEmit");
        psi.ArgumentList.Add("--strict");
        psi.ArgumentList.Add("--noUncheckedIndexedAccess");
        psi.ArgumentList.Add("--target");
        psi.ArgumentList.Add("es2022");
        psi.ArgumentList.Add("--lib");
        psi.ArgumentList.Add("es2022,dom");
        psi.ArgumentList.Add("--module");
        psi.ArgumentList.Add("esnext");
        psi.ArgumentList.Add("--moduleResolution");
        psi.ArgumentList.Add("bundler");
        psi.ArgumentList.Add("--allowImportingTsExtensions");
        foreach (var harnessPath in harnessPaths)
        {
            psi.ArgumentList.Add(harnessPath);
        }
        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        Assert.True(process.ExitCode == 0, $"tsc failed (exit {process.ExitCode}): {stderr} {stdout}");
    }

    /// <summary>The floorplan gate matches the configured UI package exports per archetype: <c>/floorplans</c>, a blocks wildcard, the root entry, and a package-prefixed floorplans entry match every archetype, a single block export matches only its archetype, and primitive-only or empty exports match none.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Floorplan export gate matches UI package exports per archetype")]
    public void FloorplanExportGateMatchesUiPackageExportsPerArchetype()
    {
        var archetypes = new[] { "list", "detail", "form", "settings" };

        foreach (var archetype in archetypes)
        {
            Assert.True(
                ScreenShellsRenderer.HasMatchingFloorplanExport(archetype, null),
                $"{archetype} emits with local starter floorplans when no UI package is configured");
        }

        Assert.All(
            archetypes,
            archetype => Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport(
                archetype,
                new UiPackageConfig("@claimwick/ui", "", ["./floorplans"]))));

        Assert.All(
            archetypes,
            archetype => Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport(
                archetype,
                new UiPackageConfig("@claimwick/ui", "", ["@claimwick/ui/floorplans"]))));

        Assert.All(
            archetypes,
            archetype => Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport(
                archetype,
                new UiPackageConfig("@claimwick/ui", "", ["./blocks/*"]))));

        Assert.All(
            archetypes,
            archetype => Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport(
                archetype,
                new UiPackageConfig("@claimwick/ui", "", ["."]))));

        var listBlockOnly = new UiPackageConfig("@claimwick/ui", "", ["./blocks/ListPage.svelte"]);
        Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport("list", listBlockOnly));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("detail", listBlockOnly));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("form", listBlockOnly));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("settings", listBlockOnly));

        var primitivesOnly = new UiPackageConfig("@claimwick/ui", "", ["./primitives/*", "./utils"]);
        Assert.All(
            archetypes,
            archetype => Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport(archetype, primitivesOnly)));

        var noExports = new UiPackageConfig("@claimwick/ui", "", []);
        Assert.All(
            archetypes,
            archetype => Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport(archetype, noExports)));
    }

    /// <summary>A local block adapter in the frontend satisfies the floorplan gate for its archetype even when the configured UI package exports no floorplan.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "A local block adapter satisfies the floorplan gate for its archetype")]
    public void LocalBlockAdapterSatisfiesFloorplanGateForItsArchetype()
    {
        using var temp = TestCli.Temp("floorplan-local-adapter");
        var blocksDir = Path.Combine(temp.Path, "src", "lib", "components", "blocks");
        Directory.CreateDirectory(blocksDir);
        File.WriteAllText(Path.Combine(blocksDir, "ListPage.svelte"), "// local adapter\n");
        var primitivesOnly = new UiPackageConfig("@claimwick/ui", "", ["./primitives/*"]);

        Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport("list", primitivesOnly, temp.Path));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("detail", primitivesOnly, temp.Path));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("form", primitivesOnly, temp.Path));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("settings", primitivesOnly, temp.Path));
    }

    /// <summary>Collect emits a screen shell only when the configured UI package exports a floorplan matching the needed archetype; primitive-only exports and a block export for another archetype emit no shell and no error.</summary>
    /// <param name="publicExportsYaml">The <c>publicExports</c> entries declared for the UI package, one YAML list item per line.</param>
    /// <param name="expectedShells">The number of generated shell files Collect is expected to emit.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory(DisplayName = "Collect skips shells without a matching floorplan export")]
    [InlineData("- ./primitives/*", 0)]
    [InlineData("- ./floorplans", 1)]
    [InlineData("- ./blocks/ListPage.svelte", 1)]
    [InlineData("- ./blocks/DetailPage.svelte", 0)]
    public void CollectSkipsShellsWithoutMatchingFloorplanExport(string publicExportsYaml, int expectedShells)
    {
        using var temp = PrepareProject(publicExportsYaml);
        WriteReadLoanQuery(temp.Path);
        WriteListScreen(temp.Path);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();
        ScreenShellsRenderer.Collect(
            model,
            new SyncTarget("screen-shells", "svelte", "apps/web/src/lib/components/blocks", "", ""),
            files,
            errors);

        Assert.Empty(errors);
        Assert.Equal(
            expectedShells,
            files.Count(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal)));
        Assert.All(
            files.Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal)),
            file => Assert.Contains("<!-- @implements litespec/packs/svelte/ui-package#generate-shells-for-page-placed-crud-screens-only -->", file.Content));
    }

    /// <summary>One refused scenario operation used to render the browser harness.</summary>
    /// <returns>The sample scenario operation.</returns>
    private static ScenarioBrowserHarnessRenderer.ScenarioOperation SampleOperation() =>
        new(
            "scenario/borrow-copy.copy-unavailable",
            "use-case/lending.borrow-copy",
            "POST",
            "/api/lending/borrow-copy",
            "screen/library-app.borrow-copy",
            [new ScenarioBrowserHarnessRenderer.ScenarioRefusal("lending.copy-not-available", 409)],
            "lending.copy-not-available",
            409);

    /// <summary>Prepares the small library fixture with a Svelte web frontend and a UI package declaring the given public exports.</summary>
    /// <param name="publicExportsYaml">The <c>publicExports</c> YAML list items for the UI package declaration.</param>
    /// <returns>The prepared temporary project folder.</returns>
    private static TempFolder PrepareProject(string publicExportsYaml)
    {
        var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);

        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace("stacks:\n- dotnet", "stacks:\n- dotnet\n- svelte", StringComparison.Ordinal));

        Directory.CreateDirectory(Path.Combine(temp.Path, "packages", "ui"));
        SyncCommandTests.AppendGenerate(
            temp.Path,
            "ui:\n  package:\n    name: '@claimwick/ui'\n    path: packages/ui\n    publicExports:\n    " + publicExportsYaml.Replace("\n", "\n    ", StringComparison.Ordinal));

        var entryPointFile = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "entry-point.yaml");
        File.WriteAllText(
            entryPointFile,
            """
            type: entry-point-set
            title: Entry points
            entryPoints:
            - id: entry-point/library-app
              title: Library app
              kind: browser
              formats:
                money: code-and-decimals-with-the-column-totals-at-the-foot
                moment: grouped-by-day-so-the-column-is-the-day
              authentication:
              - session
              audience:
              - actor/reader
              - actor/librarian
            """);

        return temp;
    }

    /// <summary>Writes a single-loan read query record matching the <c>{loanId}</c> route parameter.</summary>
    /// <param name="root">The prepared project root.</param>
    private static void WriteReadLoanQuery(string root)
    {
        SyncCommandTests.WriteQueryRecord(
            root,
            "read-loan",
            """
            type: use-case
            id: use-case/lending.read-loan
            title: Read loan
            kind: query
            access:
              grant: permission/read-loans
              tenant: own
            via:
            - entry-point/library-app
            http:
              method: GET
              route: /api/lending/loans/{loanId}
            inputs:
            - name: loanId
              meaning: The loan to read.
              type: id
              identifies: aggregate/lending.loan
              required: true
              origin: caller
              classification: internal
            outputs:
              include:
                loan:
                  reads:
                  - aggregate/lending.loan
                  classification: internal
                  freshness:
                    mode: immediate
                  fields:
                  - name: loanId
                    type: id
                    identifies: aggregate/lending.loan
                    required: true
                    meaning: The loan identifier.
                  - name: title
                    type: text
                    required: true
                    meaning: The book title.
                  - name: status
                    type: choice
                    choices:
                    - active
                    - returned
                    required: true
                    meaning: The loan status.
            audit:
              exemptBecause: Read-only single loan query.
            steps:
            - statement: The reader views one loan.
            results:
            - id: result/read-loan.found
              title: Found
              outcome: success
              meaning: The loan is returned.
            """);
    }

    /// <summary>Writes one list screen record offering the fixture list-loans use case.</summary>
    /// <param name="root">The prepared project root.</param>
    private static void WriteListScreen(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "loan-list");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "loan-list.yaml"),
            """
            type: screen
            id: screen/library-app.loan-list
            title: Loans
            summary: A reader lists loans.
            route: /loans
            archetype: list
            offers:
            - use-case/lending.list-loans
            """);
    }
}
