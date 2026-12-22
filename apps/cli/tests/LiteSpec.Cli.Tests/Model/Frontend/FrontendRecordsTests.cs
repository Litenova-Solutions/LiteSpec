using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Frontend;

/// <summary>Proves <c>litespec model render</c> writes the records file each web frontend imports from its frame.</summary>
public sealed class FrontendRecordsTests
{
    /// <summary>Render Writes The Records File Into The Svelte Frame.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void RenderWritesTheRecordsFileIntoTheSvelteFrame()
    {
        using var fixture = FrontendMarksFixture.Prepare("clean");
        FrontendMarksFixture.DeclareApiClient(fixture.Path);
        var result = TestCli.Run("sync", "--root", fixture.Path);
        Assert.Equal(0, result.Status);

        var web = Path.Combine(fixture.Path, "apps", "web", "src", "lib", "app", "litespec-records.ts");

        // The fixture holds no proof records, so the proof union is LiteSpec's frontend provisions.
        var text = File.ReadAllText(web);

        Assert.Contains("  | \"litespec/core/ui-verification#run-route-health-on-every-route\"", text);
        Assert.Equal(
            // The tool writes the file with LF; the raw literal takes the test file's line ending.
            ExpectedUnion.ReplaceLineEndings("\n") + "\n",
            System.Text.RegularExpressions.Regex.Replace(
                text, "export type ProofTargetId =\n(  \\| \"[^\"]+\"\n)*?  \\| \"[^\"]+\";\n", "export type ProofTargetId = never;\n"));
        Assert.Contains("apps/web/src/lib/app/litespec-records.ts", result.Stdout);

        // Only Svelte frontends take a records file, so the console frontend takes none.
        Assert.False(File.Exists(Path.Combine(fixture.Path, "apps", "console", "src", "lib", "app", "litespec-records.ts")));
        Assert.DoesNotContain(Path.Combine("apps", "console"), result.Stdout);
    }

    /// <summary>Render Leaves Out Use Cases With No Browser Entry Point.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void RenderLeavesOutUseCasesWithNoBrowserEntryPoint()
    {
        using var fixture = FrontendMarksFixture.Prepare("clean");
        FrontendMarksFixture.DeclareApiClient(fixture.Path);
        var result = TestCli.Run("sync", "--root", fixture.Path);
        Assert.Equal(0, result.Status);

        var web = Path.Combine(fixture.Path, "apps", "web", "src", "lib", "app", "litespec-records.ts");

        Assert.DoesNotContain("use-case/lending.register-copy", File.ReadAllText(web));
    }

    /// <summary>Check Writes No Records File.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void CheckWritesNoRecordsFile()
    {
        using var fixture = FrontendMarksFixture.Prepare("clean");
        TestCli.Run("check", "--root", fixture.Path);

        Assert.False(File.Exists(Path.Combine(fixture.Path, "apps", "web", "src", "lib", "app", "litespec-records.ts")));
        Assert.False(File.Exists(Path.Combine(fixture.Path, "apps", "console", "src", "app", "litespec-records.ts")));
    }

    /// <summary>Render Writes Never For No Ids.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void RenderWritesNeverForNoIds()
    {
        var text = FrontendRecords.Render([], [], []);

        Assert.Contains("export type UseCaseId = never;", text);
        Assert.Contains("export type ScreenId = never;", text);
        Assert.Contains("export type ProofTargetId = never;", text);
        Assert.Contains("export interface LiteSpecMark { readonly implements: UseCaseId | ScreenId }", text);
        Assert.Contains("export interface LiteSpecFacets {}", text);
        Assert.Contains("export interface LiteSpecFacetedMark<Id extends keyof LiteSpecFacets> { readonly implements: Id; readonly facet: LiteSpecFacets[Id]; }", text);
        Assert.Contains("export type ProofPlane = \"domain\" | \"integration\" | \"http\" | \"live\";", text);
        Assert.Contains("export function proves(id: ProofTargetId, plane?: ProofPlane)", text);
        Assert.Contains("export function screen(id: ScreenId)", text);
        Assert.DoesNotContain("offers", text);
        Assert.EndsWith("\n", text);
    }

    /// <summary>Render Breaks A Long Union One Id Per Line.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void RenderBreaksALongUnionOneIdPerLine()
    {
        var ids = Enumerable.Range(1, 30).Select(number => $"use-case/lending.use-case-{number:00}").ToList();
        var text = FrontendRecords.Render(ids, [], []);

        Assert.Contains("\nexport type UseCaseId =\n  | \"use-case/lending.use-case-01\"\n", text);
        Assert.Contains("  | \"use-case/lending.use-case-30\";\n", text);
        Assert.Equal(text, FrontendRecords.Render(ids, [], []));
    }

    /// <summary>Render Writes The Proves And Screen Helpers Typed To Proof Targets And Screens.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void RenderWritesTheProvesHelperTypedToProofTargets()
    {
        var text = FrontendRecords.Render(
            [],
            ["screen/library-app.loan-list"],
            ["scenario/list-loans.listing-succeeds"],
            [
                new FrontendRecords.FrontendFacetEntry("use-case/lending.borrow-copy", "\"mutation\" | \"form\" | \"refusal-handler\""),
                new FrontendRecords.FrontendFacetEntry("screen/library-app.loan-list", "\"route\" | \"cell\" | \"permission-gate\" | \"prefetch\""),
            ]);

        Assert.Contains("export type ProofTargetId = \"scenario/list-loans.listing-succeeds\";", text);
        Assert.Contains("export type ProofPlane = \"domain\" | \"integration\" | \"http\" | \"live\";", text);
        Assert.Contains("export function proves(id: ProofTargetId, plane?: ProofPlane): { annotation: [{ type: \"proves\"; description: ProofTargetId | `${ProofTargetId}#${ProofPlane}` }] } {", text);
        Assert.Contains("return { annotation: [{ type: \"proves\", description: plane ? `${id}#${plane}` : id }] };", text);
        Assert.Contains("export function screen(id: ScreenId): { type: \"screen\"; description: ScreenId } {", text);
        Assert.Contains("return { type: \"screen\", description: id };", text);
        Assert.Contains("\"use-case/lending.borrow-copy\": \"mutation\" | \"form\" | \"refusal-handler\";", text);
        Assert.Contains("\"screen/library-app.loan-list\": \"route\" | \"cell\" | \"permission-gate\" | \"prefetch\";", text);
        Assert.Contains("export interface LiteSpecFacetedMark<Id extends keyof LiteSpecFacets> { readonly implements: Id; readonly facet: LiteSpecFacets[Id]; }", text);
    }

    /// <summary>ProofTargetIds Scopes Records By Actual Module And Frontend Reachability Without Unconditional Fallback.</summary>
    /// <proves>litespec/packs/svelte/structure#generate-the-records-file-into-the-frame</proves>
    [Fact]
    public void ProofTargetIdsScopesByReachableModulesAndFrontendDecisions()
    {
        using var temp = TestCli.Temp("proof-target-scoping");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec/project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Library
            size: small
            shape: server
            stacks:
            - dotnet
            - svelte
            frontends:
            - name: web
              path: apps/web
              platform: svelte
              entryPoint: entry-point/library-app
            - name: portal
              path: apps/portal
              platform: svelte
              entryPoint: entry-point/empty-portal
            """);

        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        model.Records.AddRange(
        [
            RecordOf("entry-point", "entry-point/library-app", """{"kind":"browser"}"""),
            RecordOf("entry-point", "entry-point/admin-app", """{"kind":"browser"}"""),
            RecordOf("entry-point", "entry-point/empty-portal", """{"kind":"browser"}"""),
            RecordOf("module", "module/lending", """{"title":"Lending"}"""),
            RecordOf("module", "module/catalog", """{"title":"Catalog"}"""),
            RecordOf("aggregate", "aggregate/lending.loan", """{"title":"Loan"}""", module: "lending"),
            RecordOf("aggregate", "aggregate/catalog.title", """{"title":"Title"}""", module: "catalog"),
            RecordOf("use-case", "use-case/lending.borrow-copy", """{"kind":"command","via":["entry-point/library-app"],"fulfills":["requirement/borrowing.max-loans"],"effects":[{"calls":"external-system/notice-gateway"}]}""", module: "lending"),
            RecordOf("use-case", "use-case/catalog.index-title", """{"kind":"command","via":["entry-point/admin-app"],"fulfills":["requirement/cataloging.search-index"],"effects":[{"calls":"external-system/catalog-sync"}]}""", module: "catalog"),
            RecordOf("scenario", "scenario/borrow-copy.borrowing-succeeds", """{"title":"Borrowing succeeds"}""", pageId: "use-case/lending.borrow-copy"),
            RecordOf("scenario", "scenario/index-title.indexing-succeeds", """{"title":"Indexing succeeds"}""", pageId: "use-case/catalog.index-title"),
            RecordOf("rule", "rule/loan.copy-available", """{"governs":["use-case/lending.borrow-copy"]}"""),
            RecordOf("rule", "rule/title.isbn-valid", """{"governs":["use-case/catalog.index-title"]}"""),
            RecordOf("feature", "feature/borrowing", """{"title":"Borrowing"}"""),
            RecordOf("feature", "feature/cataloging", """{"title":"Cataloging"}"""),
            RecordOf("requirement", "requirement/borrowing.max-loans", """{"kind":"functional"}"""),
            RecordOf("requirement", "requirement/borrowing.borrow-latency", """{"kind":"quality"}"""),
            RecordOf("requirement", "requirement/cataloging.search-index", """{"kind":"functional"}"""),
            RecordOf("requirement", "requirement/cataloging.index-freshness", """{"kind":"quality"}"""),
            RecordOf("requirement", "requirement/ui-reflow", """{"kind":"quality","check":"route-suite"}"""),
            RecordOf("decision", "decision/0001-lending-read-store", """{"title":"Lending Read Store"}""", module: "lending"),
            RecordOf("decision", "decision/0002-catalog-index-shape", """{"title":"Catalog Index Shape"}""", module: "catalog"),
            RecordOf("decision", "decision/0003-audit-trail", """{"title":"Audit Trail"}"""),
            RecordOf("decision", "decision/0004-ui-theme-tokens", """{"title":"UI Theme Tokens","basedOn":["requirement/ui-reflow"]}"""),
            RecordOf("external-system", "external-system/notice-gateway", """{"title":"Notice Gateway"}"""),
            RecordOf("external-system", "external-system/catalog-sync", """{"title":"Catalog Sync"}"""),
            RecordOf("domain-event", "domain-event/loan.loan-borrowed", """{"title":"Loan Borrowed"}""", module: "lending"),
            RecordOf("domain-event", "domain-event/title.title-indexed", """{"title":"Title Indexed"}""", module: "catalog"),
            RecordOf("integration-event", "integration-event/loan-borrowed", """{"translates":"domain-event/loan.loan-borrowed"}"""),
            RecordOf("integration-event", "integration-event/title-indexed", """{"translates":"domain-event/title.title-indexed"}"""),
        ]);

        var web = model.Config.Frontends.Single(frontend => frontend.Name == "web");
        var webTargets = FrontendRecords.ProofTargetIds(model, web);

        Assert.Contains("scenario/borrow-copy.borrowing-succeeds", webTargets);
        Assert.Contains("rule/loan.copy-available", webTargets);
        Assert.Contains("requirement/borrowing.max-loans", webTargets);
        Assert.Contains("requirement/borrowing.borrow-latency", webTargets);
        Assert.Contains("requirement/ui-reflow", webTargets);
        Assert.Contains("decision/0001-lending-read-store", webTargets);
        Assert.Contains("decision/0004-ui-theme-tokens", webTargets);
        Assert.Contains("external-system/notice-gateway", webTargets);
        Assert.Contains("integration-event/loan-borrowed", webTargets);

        Assert.DoesNotContain("scenario/index-title.indexing-succeeds", webTargets);
        Assert.DoesNotContain("rule/title.isbn-valid", webTargets);
        Assert.DoesNotContain("requirement/cataloging.search-index", webTargets);
        Assert.DoesNotContain("requirement/cataloging.index-freshness", webTargets);
        Assert.DoesNotContain("decision/0002-catalog-index-shape", webTargets);
        Assert.DoesNotContain("decision/0003-audit-trail", webTargets);
        Assert.DoesNotContain("external-system/catalog-sync", webTargets);
        Assert.DoesNotContain("integration-event/title-indexed", webTargets);

        // A frontend declaring an entry point with zero reachable modules must not fall back to all proof targets.
        var portal = model.Config.Frontends.Single(frontend => frontend.Name == "portal");
        var portalTargets = FrontendRecords.ProofTargetIds(model, portal);

        Assert.DoesNotContain("scenario/borrow-copy.borrowing-succeeds", portalTargets);
        Assert.DoesNotContain("scenario/index-title.indexing-succeeds", portalTargets);
        Assert.DoesNotContain("rule/loan.copy-available", portalTargets);
        Assert.DoesNotContain("decision/0001-lending-read-store", portalTargets);
        Assert.DoesNotContain("decision/0003-audit-trail", portalTargets);
        Assert.Contains("requirement/ui-reflow", portalTargets);
    }

    /// <summary>Builds a model record from JSON fields for frontend scoping tests.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="json">The JSON representation of the record's fields.</param>
    /// <param name="module">The owning module folder name, or null.</param>
    /// <param name="pageId">The carrying page record id, or null.</param>
    /// <returns>The constructed model record.</returns>
    static Record RecordOf(string type, string id, string json, string? module = null, string? pageId = null)
    {
        using var document = JsonDocument.Parse(json);
        return new Record
        {
            Type = type,
            Id = id,
            Module = module,
            PageId = pageId,
            File = Path.Combine(".litespec", id.Replace('/', Path.DirectorySeparatorChar) + ".yaml"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    const string ExpectedUnion = """
        // This file is generated by litespec model render. Do not edit it by hand.
        export type UseCaseId = "use-case/lending.borrow-copy" | "use-case/lending.list-loans";
        export type ScreenId = never;
        export type ProofTargetId = never;
        export interface LiteSpecMark { readonly implements: UseCaseId | ScreenId }
        export interface LiteSpecFacets {
          "use-case/lending.borrow-copy": "mutation" | "form" | "refusal-handler";
          "use-case/lending.list-loans": "query" | "form" | "refusal-handler";
        }
        export interface LiteSpecFacetedMark<Id extends keyof LiteSpecFacets> { readonly implements: Id; readonly facet: LiteSpecFacets[Id]; }
        export type ProofPlane = "domain" | "integration" | "http" | "live";
        export function proves(id: ProofTargetId, plane?: ProofPlane): { annotation: [{ type: "proves"; description: ProofTargetId | `${ProofTargetId}#${ProofPlane}` }] } {
          return { annotation: [{ type: "proves", description: plane ? `${id}#${plane}` : id }] };
        }
        export function screen(id: ScreenId): { type: "screen"; description: ScreenId } {
          return { type: "screen", description: id };
        }
        """;
}
