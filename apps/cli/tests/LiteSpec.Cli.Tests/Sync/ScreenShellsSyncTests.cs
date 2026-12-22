using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests for <c>ScreenShellsRenderer</c>: emitting generated CRUD archetype shells for screens with complete template facts, with exact slots/props and strict sync errors on invalid target paths.</summary>
public sealed class ScreenShellsSyncTests
{
    /// <summary>Screens without shell: generated (absent or shell: custom) still emit shells for their CRUD archetypes when template facts are complete.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Shells emit by default when shell is custom or absent")]
    public void ShellsEmitByDefaultWhenCustomOrAbsent()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: null);
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "custom");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "custom");
        WriteCrudScreen(temp.Path, "loan-settings", "/settings", "settings", ["use-case/lending.extend-loan"], shell: null);

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files.Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal)).ToList();

        Assert.Empty(plan.Errors);
        Assert.Equal(4, shells.Count);
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "ListScreenShell.generated.svelte");
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "DetailScreenShell.generated.svelte");
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "FormScreenShell.generated.svelte");
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "SettingsScreenShell.generated.svelte");
    }

    /// <summary>Every CRUD archetype with complete template facts emits its shell file, whether the shell setting is generated, custom, or absent.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "All complete CRUD archetypes emit shells regardless of the shell setting")]
    public void EmitsAllCompleteCrudArchetypesRegardlessOfShellSetting()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "custom");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-settings", "/settings", "settings", ["use-case/lending.extend-loan"], shell: null);

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files.Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal)).ToList();

        Assert.Empty(plan.Errors);
        Assert.Equal(4, shells.Count);
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "ListScreenShell.generated.svelte");
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "DetailScreenShell.generated.svelte");
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "FormScreenShell.generated.svelte");
        Assert.Contains(shells, file => Path.GetFileName(file.AbsolutePath) == "SettingsScreenShell.generated.svelte");
    }

    /// <summary>Opting into shell: generated across all four CRUD archetypes emits all four Svelte 5 shells with shared and archetype-specific props and snippets.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "All four CRUD shells emit with shared props, floorplan wrappers, permission gates, sweep hooks, and exact snippets")]
    public void EmitsAllFourCrudShellsWithExactPropsAndSnippets()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-settings", "/settings", "settings", ["use-case/lending.extend-loan"], shell: "generated");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files
            .Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetFileName(file.AbsolutePath), file => file.Content, StringComparer.Ordinal);

        Assert.Empty(plan.Errors);
        Assert.Equal(4, shells.Count);

        foreach (var (name, content) in shells)
        {
            Assert.Contains($"<!-- {SyncNaming.HeaderText} -->", content);
            Assert.Contains("<!-- @implements litespec/packs/svelte/ui-package#generate-shells-for-page-placed-crud-screens-only -->", content);
            Assert.DoesNotContain("\r", content);
            Assert.DoesNotContain(": any", content);
            Assert.DoesNotContain("as any", content);
            Assert.True(content.EndsWith('\n'), $"{name} should end with LF");
            Assert.Contains("readForcedState(drawableStates)", content);
            Assert.Contains("screen?.canRender === false", content);
            Assert.Contains("'forbidden'", content);
            Assert.Contains("data-slot=\"problem-alert\"", content);
            Assert.Contains("onRetry", content);
            Assert.Contains("contract", content);
            Assert.Contains("labels", content);
            Assert.Contains("screen", content);
            Assert.Contains("commands", content);
            Assert.Contains("backHref", content);
            Assert.Contains("trail", content);
            Assert.Contains("notice?: Snippet", content);
            Assert.Contains("headerActions?: Snippet", content);
            Assert.Contains("tabs?: Snippet", content);
            Assert.Contains("dialogs?: Snippet", content);
            Assert.Contains("money: 'code-and-decimals-with-the-column-totals-at-the-foot'", content);
            Assert.Contains("moment: 'grouped-by-day-so-the-column-is-the-day'", content);
            Assert.Contains("import { onMount, type Snippet } from 'svelte';", content);
            Assert.Contains("onMount(() => {\n\t\tforced = readForcedState(drawableStates);\n\t});", content);
            Assert.DoesNotContain("$effect(", content, StringComparison.Ordinal);
            Assert.Contains("<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->\n\t\t\t\t\t\t", content.Replace("\t\t\t\t\t\t\t\t", "\t\t\t\t\t\t", StringComparison.Ordinal));
            Assert.DoesNotContain(" != ", content, StringComparison.Ordinal);
            Assert.DoesNotContain(" == ", content, StringComparison.Ordinal);
        }

        var list = shells["ListScreenShell.generated.svelte"];
        Assert.Contains("<ListPage", list);
        Assert.Contains("rows:", list);
        Assert.Contains("total:", list);
        Assert.Contains("rowKey?", list);
        Assert.Contains("rowHref?", list);
        Assert.Contains("columns?", list);
        Assert.Contains("paging?", list);
        Assert.Contains("sorting?", list);
        Assert.Contains("appliedFilters?", list);
        Assert.Contains("onFilter?", list);
        Assert.Contains("facets?", list);
        Assert.Contains("searchValue?", list);
        Assert.Contains("onSearch?", list);
        Assert.Contains("onClearFilters?", list);
        Assert.Contains("exportable?", list);
        Assert.Contains("compact?", list);
        Assert.Contains("highlight?", list);
        Assert.Contains("controllers?: Record<string, ScreenShellController> | undefined;", list);
        Assert.Contains("columnPriorities?: Record<string, ScreenColumnPriority> | undefined;", list);
        Assert.Contains("export type ScreenColumnPriority = 'primary' | 'secondary' | 'optional';", list);
        Assert.Contains("priority: columnPriorities?.[column.name] ?? 'primary'", list);
        Assert.Contains("function columnPriorityClassOf(priority: DataTableColumn<RowFor<C>>['priority']): string {", list);
        Assert.Contains("if (priority === 'secondary') return 'hidden @md:block';", list);
        Assert.Contains("if (priority === 'optional') return 'hidden @3xl:block';", list);
        Assert.Contains("Object.entries(controllers).flatMap(([commandId, ctrl]) =>", list);
        Assert.Contains("<div class={cn('min-w-0', columnPriorityClassOf(col.priority))}>", list);
        Assert.Contains("data-region=\"row-slots\" class=\"flex min-w-0 flex-col gap-2\"", list);
        Assert.Contains("columnPriorities = undefined,", list);
        Assert.Contains("cells?: Snippet<[RowFor<C>, string]>", list);
        Assert.Contains("rowActions?: Snippet<[RowFor<C>]>", list);
        Assert.Contains("bulkBar?: Snippet", list);
        Assert.Contains("summary?: Snippet", list);
        Assert.Contains("toolbarExtra?: Snippet", list);
        Assert.Contains("empty?: Snippet", list);
        Assert.Contains("detailDrawer?: Snippet", list);

        var detail = shells["DetailScreenShell.generated.svelte"];
        Assert.Contains("<DetailPage", detail);
        Assert.Contains("record?: DetailRecord | Record<string, unknown> | object | null | undefined;", detail);
        Assert.Contains("const detailRecord = $derived((record ?? null) as DetailRecord | null);", detail);
        Assert.Contains("record={detailRecord}", detail);
        Assert.Contains("{@render main(detailRecord)}", detail);
        Assert.Contains("{@render status(detailRecord)}", detail);
        Assert.Contains("{@render summary(detailRecord)}", detail);
        Assert.Contains("{@render facts(detailRecord)}", detail);
        Assert.Contains("{@render aside(detailRecord)}", detail);
        Assert.Contains("controllers?: Record<string, ScreenShellController> | undefined;", detail);
        Assert.Contains("const controllerRefusal = $derived.by((): FormRefusal | undefined => {", detail);
        Assert.Contains("const resolvedRefusal = $derived(refusal ?? controllerRefusal);", detail);
        Assert.Contains("{resolvedRefusal.text}", detail);
        Assert.Contains("data-region=\"facts-slot\" class=\"min-w-0\"", detail);
        Assert.Contains("titleFact?", detail);
        Assert.Contains("statusFact?", detail);
        Assert.Contains("refusal?", detail);
        Assert.Contains("narrowView?", detail);
        Assert.Contains("detailHref?", detail);
        Assert.Contains("status?: Snippet<[DetailRecord | null]>", detail);
        Assert.Contains("summary?: Snippet<[DetailRecord | null]>", detail);
        Assert.Contains("facts?: Snippet<[DetailRecord | null]>", detail);
        Assert.Contains("main?: Snippet<[DetailRecord | null]>", detail);
        Assert.Contains("aside?: Snippet<[DetailRecord | null]>", detail);
        Assert.Contains("activity?: Snippet", detail);
        Assert.Contains("master?: Snippet", detail);

        var form = shells["FormScreenShell.generated.svelte"];
        Assert.Contains("<FormPage", form);
        Assert.Contains("bind:this={innerPage}", form);
        Assert.Contains("export function guard(proceed: () => void): void", form);
        Assert.Contains("export function markSaved(): void", form);
        Assert.Contains("fieldErrors?: Record<string, string> | undefined;", form);
        Assert.Contains("controllers?: Record<string, FormShellController> | undefined;", form);
        Assert.Contains("const activeController = $derived<FormShellController | undefined>(", form);
        Assert.Contains("activeController?.fieldErrors ?? activeController?.errors", form);
        Assert.Contains("const submitFn = activeController?.submit;", form);
        Assert.Contains("((event?: Event) => void | Promise<void>)", form);
        Assert.Contains("await submitFn();", form);
        Assert.Contains("controller?", form);
        Assert.Contains("values?", form);
        Assert.Contains("errors?", form);
        Assert.Contains("refusal?", form);
        Assert.Contains("options?", form);
        Assert.Contains("uploads?", form);
        Assert.Contains("cancelTo?", form);
        Assert.Contains("onCancel?", form);
        Assert.Contains("onSubmit?", form);
        Assert.Contains("width?", form);
        Assert.Contains("fields?: Snippet", form);
        Assert.Contains("beforeFields?: Snippet", form);
        Assert.Contains("afterFields?: Snippet", form);
        Assert.Contains("review?: Snippet", form);
        Assert.Contains("problem?: Snippet<[unknown]>", form);
        Assert.Contains("actions?: Snippet", form);

        var settings = shells["SettingsScreenShell.generated.svelte"];
        Assert.Contains("<SettingsPage", settings);
        Assert.Contains("bind:this={innerPage}", settings);
        Assert.Contains("export function guard(proceed: () => void): void", settings);
        Assert.Contains("export function markSaved(sectionId?: string): void", settings);
        Assert.Contains("fieldErrors?: Record<string, string> | undefined;", settings);
        Assert.Contains("ctrl.fieldErrors ?? ctrl.errors", settings);
        Assert.Contains("ctrl.refusalCopy", settings);
        Assert.Contains("((event?: Event) => void | Promise<void>)", settings);
        Assert.Contains("await submitFn();", settings);
        Assert.Contains("sections?", settings);
        Assert.Contains("controllers?", settings);
        Assert.Contains("controllers?: Record<string, SettingsSectionController> | undefined;", settings);
        Assert.Contains("const ctrl = controllers?.[sectionId];", settings);
        Assert.Contains("values?", settings);
        Assert.Contains("errors?", settings);
        Assert.Contains("refusals?", settings);
        Assert.Contains("layout?: 'rail' | 'directory'", settings);
        Assert.Contains("onSave?", settings);
        Assert.Contains("onChange?", settings);
        Assert.Contains("onDiscard?", settings);
        Assert.Contains("sectionBody?: Snippet<[SectionBodyContext]>", settings);
        Assert.Contains("sectionActions?: Snippet<[SectionBodyContext]>", settings);
        Assert.Contains("directoryGroups?: Snippet", settings);
    }

    /// <summary>Types imported in &lt;script module&gt; are never duplicated in the instance &lt;script&gt; block of any generated shell.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Module-script imported types are not duplicated in instance script blocks")]
    public void DoesNotDuplicateModuleImportedTypesInInstanceScript()
    {
        foreach (var archetype in new[] { "list", "detail", "form", "settings" })
        {
            var content = ScreenShellsRenderer.RenderShell(archetype);
            var instanceScriptStart = content.IndexOf("<script lang=\"ts\"", content.IndexOf("</script>", StringComparison.Ordinal), StringComparison.Ordinal);
            Assert.True(instanceScriptStart > 0, $"{archetype} should have an instance <script> block");
            var instanceScriptEnd = content.IndexOf("</script>", instanceScriptStart, StringComparison.Ordinal);
            var instanceScript = content[instanceScriptStart..instanceScriptEnd];

            Assert.DoesNotContain("type TemplateState", instanceScript);
            Assert.DoesNotContain("type FormValues", instanceScript);

            if (archetype == "form")
            {
                Assert.DoesNotContain("type FormRefusal", instanceScript);
            }
        }
    }

    /// <summary>Non-CRUD archetypes emit no shell and no shell error, whatever the shell setting.</summary>
    /// <param name="archetype">The non-CRUD archetype under test.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory(DisplayName = "Non-CRUD archetypes emit no shell and report no shell error")]
    [InlineData("workbench")]
    [InlineData("report")]
    [InlineData("wizard")]
    [InlineData("home")]
    [InlineData("outcome")]
    [InlineData("auth")]
    [InlineData("landing")]
    [InlineData("custom")]
    public void NonCrudArchetypesEmitNoShellAndNoShellError(string archetype)
    {
        using var temp = PrepareBaseProject();
        WriteCrudScreen(temp.Path, "unsupported-screen", "/unsupported", archetype, ["use-case/lending.list-loans"], shell: "generated");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));

        Assert.DoesNotContain(plan.Errors, error =>
            error.Contains("screen/library-app.unsupported-screen", StringComparison.Ordinal)
            && error.Contains("shell", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal));
    }

    /// <summary>Custom, home, and undeclared-archetype screens are explicit no-shell screens: they emit no shell file and no error or warning, while a CRUD list screen still emits its shared shell in the components/blocks folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Custom, home, and undeclared archetypes emit no shell and no errors or warnings")]
    public void CustomHomeAndUndeclaredArchetypesEmitNoShellSilently()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-home", "/home", "home", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-dashboard", "/dashboard", "custom", ["use-case/lending.list-loans"], shell: "generated");

        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "loan-start");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "loan-start.yaml"),
            """
            type: screen
            id: screen/library-app.loan-start
            title: Start
            summary: A reader starts at the library app home.
            route: /start
            shell: generated
            offers:
            - use-case/lending.list-loans
            """);

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files.Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal)).ToList();

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Warnings);
        var shell = Assert.Single(shells);
        Assert.Equal("ListScreenShell.generated.svelte", Path.GetFileName(shell.AbsolutePath));
        Assert.EndsWith(Path.Combine("src", "lib", "components", "blocks", "ListScreenShell.generated.svelte"), shell.AbsolutePath);
        Assert.DoesNotContain("{screen}", shell.AbsolutePath, StringComparison.Ordinal);
    }

    /// <summary>Many screens sharing CRUD archetypes emit one shared shell per archetype in the components/blocks folder, never one wrapper file per screen.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Shared archetype shells emit once per archetype in components/blocks")]
    public void SharedArchetypeShellsEmitOncePerArchetype()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "copy-list", "/copies", "list", ["use-case/lending.list-loans"], shell: null);
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "copy-detail", "/copies/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "custom");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files.Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal)).ToList();

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Warnings);
        Assert.Equal(2, shells.Count);
        Assert.Equal(2, shells.Select(file => Path.GetFileName(file.AbsolutePath)).Distinct(StringComparer.Ordinal).Count());
        Assert.All(shells, file => Assert.Contains(Path.Combine("src", "lib", "components", "blocks"), file.AbsolutePath));
        Assert.All(shells, file => Assert.DoesNotContain("{screen}", file.AbsolutePath, StringComparison.Ordinal));
    }

    /// <summary>A screen-shells target declared at the frontend components/blocks folder emits the shared archetype shells there with no error, and a home screen beside the list screen contributes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "An explicit components/blocks screen-shells target emits shared shells there")]
    public void ExplicitComponentsBlocksTargetEmitsSharedShells()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-home", "/home", "home", ["use-case/lending.list-loans"], shell: "generated");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();
        ScreenShellsRenderer.Collect(
            model,
            new SyncTarget("screen-shells", "svelte", "apps/web/src/lib/components/blocks", "", ""),
            files,
            errors);

        Assert.Empty(errors);
        var shell = Assert.Single(files);
        Assert.EndsWith(
            Path.Combine("apps", "web", "src", "lib", "components", "blocks", "ListScreenShell.generated.svelte"),
            shell.AbsolutePath);
    }

    /// <summary>Screens with a non-page placement emit no shell and no shell error, whatever the shell setting.</summary>
    /// <param name="placement">The non-page placement under test.</param>
    /// <param name="useHost">Whether the screen uses host instead of route, as modal and sheet records do.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory(DisplayName = "Non-page placements emit no shell and report no shell error")]
    [InlineData("modal", true)]
    [InlineData("sheet", true)]
    [InlineData("tab", false)]
    [InlineData("wizard", false)]
    [InlineData("wizard-step", false)]
    public void NonPagePlacementsEmitNoShellAndNoShellError(string placement, bool useHost)
    {
        using var temp = PrepareBaseProject();
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "modal-form");
        Directory.CreateDirectory(folder);
        var locationLine = useHost
            ? "host: modal"
            : "route: /loans/modal";
        File.WriteAllText(
            Path.Combine(folder, "modal-form.yaml"),
            $"""
            type: screen
            id: screen/library-app.modal-form
            title: Modal Extend Loan
            summary: A reader extends a loan in a modal dialog.
            {locationLine}
            archetype: form
            placement: {placement}
            shell: generated
            offers:
            - use-case/lending.extend-loan
            """);

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));

        Assert.DoesNotContain(plan.Errors, error =>
            error.Contains("screen/library-app.modal-form", StringComparison.Ordinal)
            && error.Contains("shell", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal));
    }

    /// <summary>CRUD archetype screens missing their required template facts emit no shell; shells generate only where facts are complete.</summary>
    /// <param name="archetype">The CRUD archetype missing required facts.</param>
    /// <param name="route">The screen route.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory(DisplayName = "CRUD screens missing template facts emit no shell and report no shell error")]
    [InlineData("list", "/empty-list")]
    [InlineData("detail", "/empty-detail")]
    [InlineData("form", "/empty-form")]
    [InlineData("settings", "/empty-settings")]
    public void MissingTemplateFactsEmitNoShellAndNoShellError(string archetype, string route)
    {
        using var temp = PrepareBaseProject();
        WriteCrudScreen(temp.Path, $"missing-{archetype}", route, archetype, [], shell: "generated");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));

        Assert.DoesNotContain(plan.Errors, error =>
            error.Contains($"screen/library-app.missing-{archetype}", StringComparison.Ordinal)
            && error.Contains("shell", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal));
    }

    /// <summary>A screen-shells target resolving outside the frontend src/ tree reports an error in a direct Collect call.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Target path outside frontend src/ tree fails with a clear sync error")]
    public void RejectsTargetPathOutsideFrontendSrcTree()
    {
        using var temp = PrepareBaseProject();
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var directErrors = new List<string>();
        var directFiles = new List<SyncPlan.SyncedFile>();
        var target = new SyncTarget("screen-shells", "svelte", "apps/web/static/shells", "", "");
        ScreenShellsRenderer.Collect(model, target, directFiles, directErrors);

        Assert.Contains(directErrors, error => error.Contains("src/", StringComparison.Ordinal));
        Assert.Empty(directFiles);
    }

    /// <summary>When ui.package declares @claimwick/ui with ./floorplans and ./primitives/* in publicExports, all four shells import floorplans and primitives from the package instead of #lib/components/.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "External ui.package resolves floorplans and primitives imports instead of #lib/components/")]
    public void ExternalUiPackageResolvesFloorplansAndPrimitivesImports()
    {
        using var temp = PrepareBaseProject(uiPackageYaml: """
            ui:
              package:
                name: '@claimwick/ui'
                path: packages/ui
                publicExports:
                - ./floorplans
                - ./primitives/*
            """);
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-settings", "/settings", "settings", ["use-case/lending.extend-loan"], shell: "generated");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files
            .Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetFileName(file.AbsolutePath), file => file.Content, StringComparer.Ordinal);

        Assert.Empty(plan.Errors);
        Assert.Equal(4, shells.Count);

        foreach (var (name, content) in shells)
        {
            Assert.DoesNotContain("#lib/components/blocks/", content, StringComparison.Ordinal);
            Assert.DoesNotContain("#lib/components/ui/", content, StringComparison.Ordinal);
            Assert.Contains("import * as Alert from '@claimwick/ui/primitives/alert';", content);
            Assert.Contains("import { Button } from '@claimwick/ui/primitives/button';", content);
            Assert.Contains("from '@claimwick/ui/floorplans';", content);
            Assert.True(content.Length > 0, name);
        }

        Assert.Contains("ListPage,", shells["ListScreenShell.generated.svelte"]);
        Assert.Contains("EntityPage as DetailPage,", shells["DetailScreenShell.generated.svelte"]);
        Assert.Contains("import { FormPage, type FormContract, type FormPageLabels } from '@claimwick/ui/floorplans';", shells["FormScreenShell.generated.svelte"]);
        Assert.Contains("SettingsPage,", shells["SettingsScreenShell.generated.svelte"]);
    }

    /// <summary>When ui.package exports ./feedback, ./primitives/button, and ./utils without ./primitives/*, Alert resolves to {pkg}/feedback, Button to {pkg}/primitives/button, and cn to {pkg}/utils.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "External ui.package supports feedback, specific primitive, and utils exports")]
    public void ExternalUiPackageSupportsFeedbackAndUtilsExports()
    {
        var pkg = new UiPackageConfig(
            "@claimwick/ui",
            "",
            ["./floorplans", "./feedback", "./primitives/button", "./utils"]);

        var list = ScreenShellsRenderer.RenderShell("list", uiPackage: pkg);
        var detail = ScreenShellsRenderer.RenderShell("detail", uiPackage: pkg);

        Assert.Contains("import * as Alert from '@claimwick/ui/feedback';", list);
        Assert.Contains("import { Button } from '@claimwick/ui/primitives/button';", list);
        Assert.Contains("import { cn } from '@claimwick/ui/utils';", list);
        Assert.Contains("EntityPage as DetailPage,", detail);
        Assert.DoesNotContain("#lib/components/", list, StringComparison.Ordinal);
        Assert.DoesNotContain("#lib/utils.js", list, StringComparison.Ordinal);
    }

    /// <summary>When local block adapters exist under src/lib/components/blocks/ alongside ui.package, generated shells import the local adapters and primitives with the frontend lib alias instead of ui.package floorplans.</summary>
    /// <param name="declareHashLibImport">Whether <c>package.json</c> declares a <c>#lib/*</c> subpath import.</param>
    /// <param name="expectedAlias">The expected library import alias (<c>#lib</c> or <c>$lib</c>).</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory(DisplayName = "Local block adapters take precedence over ui.package floorplans using #lib or $lib")]
    [InlineData(true, "#lib")]
    [InlineData(false, "$lib")]
    public void LocalBlockAdaptersTakePrecedenceOverUiPackage(bool declareHashLibImport, string expectedAlias)
    {
        using var temp = PrepareBaseProject(uiPackageYaml: """
            ui:
              package:
                name: '@claimwick/ui'
                path: packages/ui
                publicExports:
                - ./floorplans
                - ./primitives/*
                - ./utils
            """);
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-settings", "/settings", "settings", ["use-case/lending.extend-loan"], shell: "generated");

        var webRoot = Path.Combine(temp.Path, "apps", "web");
        Directory.CreateDirectory(webRoot);
        var importsBlock = declareHashLibImport
            ? "\"imports\": { \"#lib/*\": \"./src/lib/*\" }, "
            : "";
        File.WriteAllText(
            Path.Combine(webRoot, "package.json"),
            $"{{ \"name\": \"web\", {importsBlock}\"dependencies\": {{ \"@sveltejs/kit\": \"^3.0.0\" }} }}\n");

        var blocksDir = Path.Combine(webRoot, "src", "lib", "components", "blocks");
        Directory.CreateDirectory(blocksDir);
        foreach (var file in new[]
        {
            "ListPage.svelte",
            "DetailPage.svelte",
            "FormPage.svelte",
            "SettingsPage.svelte",
            "template-helpers.ts",
            "table-helpers.ts",
            "Combobox.svelte",
            "FormFields.svelte",
        })
        {
            File.WriteAllText(Path.Combine(blocksDir, file), "// local adapter\n");
        }

        Directory.CreateDirectory(Path.Combine(webRoot, "src", "lib", "components", "ui", "alert"));
        Directory.CreateDirectory(Path.Combine(webRoot, "src", "lib", "components", "ui", "button"));
        File.WriteAllText(Path.Combine(webRoot, "src", "lib", "utils.ts"), "export const cn = () => '';\n");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files
            .Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetFileName(file.AbsolutePath), file => file.Content, StringComparer.Ordinal);

        Assert.Empty(plan.Errors);
        Assert.Equal(4, shells.Count);

        foreach (var (_, content) in shells)
        {
            Assert.DoesNotContain("@claimwick/ui/floorplans", content, StringComparison.Ordinal);
            Assert.DoesNotContain("@claimwick/ui/primitives", content, StringComparison.Ordinal);
            Assert.DoesNotContain("@claimwick/ui/utils", content, StringComparison.Ordinal);
            Assert.Contains($"import * as Alert from '{expectedAlias}/components/ui/alert/index.js';", content);
            Assert.Contains($"import {{ Button }} from '{expectedAlias}/components/ui/button/index.js';", content);
            Assert.Contains($"from '{expectedAlias}/components/blocks/template-helpers.js';", content);
            Assert.Contains($"import {{ cn }} from '{expectedAlias}/utils.js';", content);
        }

        Assert.Contains($"import ListPage, {{", shells["ListScreenShell.generated.svelte"]);
        Assert.Contains($"}} from '{expectedAlias}/components/blocks/ListPage.svelte';", shells["ListScreenShell.generated.svelte"]);
        Assert.Contains($"import DetailPage, {{", shells["DetailScreenShell.generated.svelte"]);
        Assert.Contains($"}} from '{expectedAlias}/components/blocks/DetailPage.svelte';", shells["DetailScreenShell.generated.svelte"]);
        Assert.DoesNotContain("EntityPage as DetailPage", shells["DetailScreenShell.generated.svelte"], StringComparison.Ordinal);
        Assert.Contains($"import FormPage, {{ type FormContract, type FormPageLabels }} from '{expectedAlias}/components/blocks/FormPage.svelte';", shells["FormScreenShell.generated.svelte"]);
        Assert.Contains($"import SettingsPage, {{", shells["SettingsScreenShell.generated.svelte"]);
        Assert.Contains($"}} from '{expectedAlias}/components/blocks/SettingsPage.svelte';", shells["SettingsScreenShell.generated.svelte"]);
    }

    /// <summary>An on-disk UI package whose floorplans entry exports FormPage without TemplateState, FormValues, or FormRefusal emits no shell into a frontend lacking the matching local block adapter, while the same frontend carrying the local FormPage adapter still receives its form shell.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "An on-disk UI package without the template types emits no shell, but a local block adapter still does")]
    public void OnDiskUiPackageWithoutTemplateTypesSkipsShellsWithoutLocalAdapter()
    {
        using var temp = PrepareBaseProject(uiPackageYaml: """
            ui:
              package:
                name: '@shop/ui'
                path: packages/ui
                publicExports:
                - ./floorplans
                - ./primitives/*
            """);
        var floorplansDir = Path.Combine(temp.Path, "packages", "ui", "src", "svelte", "floorplans");
        Directory.CreateDirectory(floorplansDir);
        File.WriteAllText(
            Path.Combine(floorplansDir, "index.ts"),
            "export const FormPage = {};\nexport const ListPage = {};\n");
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "generated");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "FormScreenShell.generated.svelte");
        Assert.DoesNotContain(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "ListScreenShell.generated.svelte");

        var blocksDir = Path.Combine(temp.Path, "apps", "web", "src", "lib", "components", "blocks");
        Directory.CreateDirectory(blocksDir);
        File.WriteAllText(Path.Combine(blocksDir, "FormPage.svelte"), "<!-- local adapter -->\n");

        var localPlan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var formShell = Assert.Single(localPlan.Files, file => Path.GetFileName(file.AbsolutePath) == "FormScreenShell.generated.svelte");

        Assert.Empty(localPlan.Errors);
        Assert.Contains("components/blocks/FormPage.svelte", formShell.Content);
        Assert.DoesNotContain(localPlan.Files, file => Path.GetFileName(file.AbsolutePath) == "ListScreenShell.generated.svelte");
    }

    /// <summary>An on-disk UI package whose floorplans entry exports TemplateState, FormValues, and FormRefusal emits every complete CRUD shell as before.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "An on-disk UI package exporting the template types emits all shells")]
    public void OnDiskUiPackageWithTemplateTypesEmitsShells()
    {
        using var temp = PrepareBaseProject(uiPackageYaml: """
            ui:
              package:
                name: '@shop/ui'
                path: packages/ui
                publicExports:
                - ./floorplans
                - ./primitives/*
            """);
        var floorplansDir = Path.Combine(temp.Path, "packages", "ui", "src", "svelte", "floorplans");
        Directory.CreateDirectory(floorplansDir);
        File.WriteAllText(
            Path.Combine(floorplansDir, "index.ts"),
            "export type TemplateState = 'ready' | 'empty';\nexport type FormValues = Record<string, unknown>;\nexport type FormRefusal = { text: string };\nexport const FormPage = {};\n");
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-settings", "/settings", "settings", ["use-case/lending.extend-loan"], shell: "generated");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files.Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal)).ToList();

        Assert.Empty(plan.Errors);
        Assert.Equal(4, shells.Count);
    }

    /// <summary>The floorplan gate keeps the declared-exports verdict when no package entry is readable on disk, refuses a readable entry without the template types, accepts types reached through a relative re-export, and accepts a matching local block adapter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "The floorplan gate verifies on-disk template types only when a package entry is readable")]
    public void FloorplanGateVerifiesOnDiskTemplateTypes()
    {
        using var packageTemp = TestCli.Temp("ui-package-gate");
        var packageConfig = new UiPackageConfig("@shop/ui", packageTemp.Path, ["./floorplans"]);

        Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport("form", packageConfig));

        var floorplansDir = Path.Combine(packageTemp.Path, "src", "svelte", "floorplans");
        Directory.CreateDirectory(floorplansDir);
        var entryFile = Path.Combine(floorplansDir, "index.ts");
        File.WriteAllText(entryFile, "export const FormPage = {};\n");

        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("form", packageConfig));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("list", packageConfig));

        using var frontendTemp = TestCli.Temp("ui-package-frontend");
        var blocksDir = Path.Combine(frontendTemp.Path, "src", "lib", "components", "blocks");
        Directory.CreateDirectory(blocksDir);
        File.WriteAllText(Path.Combine(blocksDir, "FormPage.svelte"), "<!-- local adapter -->\n");

        Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport("form", packageConfig, frontendTemp.Path));
        Assert.False(ScreenShellsRenderer.HasMatchingFloorplanExport("list", packageConfig, frontendTemp.Path));

        File.WriteAllText(Path.Combine(packageTemp.Path, "src", "svelte", "template-helpers.ts"), "export type TemplateState = 'ready';\nexport type FormValues = Record<string, unknown>;\nexport type FormRefusal = { text: string };\n");
        File.WriteAllText(entryFile, "export * from '../template-helpers.js';\nexport const FormPage = {};\n");

        Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport("form", packageConfig));
        Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport("detail", packageConfig));
        Assert.True(ScreenShellsRenderer.HasMatchingFloorplanExport("settings", packageConfig));
    }

    /// <summary>Without a floorplan target option, shells resolve floorplan imports from local block adapters when they exist and from the ui.package exports otherwise.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Shells resolve floorplan imports from local blocks or the ui.package without a target option")]
    public void ShellImportsResolveFromLocalBlocksOrUiPackage()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        WriteCrudScreen(temp.Path, "loan-list", "/loans", "list", ["use-case/lending.list-loans"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-detail", "/loans/{loanId}", "detail", ["use-case/lending.read-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-extend", "/loans/{loanId}/extend", "form", ["use-case/lending.extend-loan"], shell: "generated");
        WriteCrudScreen(temp.Path, "loan-settings", "/settings", "settings", ["use-case/lending.extend-loan"], shell: "generated");

        var webRoot = Path.Combine(temp.Path, "apps", "web");
        var blocksDir = Path.Combine(webRoot, "src", "lib", "components", "blocks");
        Directory.CreateDirectory(blocksDir);
        File.WriteAllText(Path.Combine(blocksDir, "ListPage.svelte"), "// local adapter\n");

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var shells = plan.Files
            .Where(file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetFileName(file.AbsolutePath), file => file.Content, StringComparer.Ordinal);

        Assert.Empty(plan.Errors);
        Assert.Equal(4, shells.Count);

        foreach (var (_, content) in shells)
        {
            Assert.DoesNotContain("@claimwick/ui", content, StringComparison.Ordinal);
        }

        Assert.Contains("components/blocks/ListPage.svelte", shells["ListScreenShell.generated.svelte"]);
        Assert.Contains("components/blocks/DetailPage.svelte", shells["DetailScreenShell.generated.svelte"]);

        var direct = ScreenShellsRenderer.RenderShell("list");
        Assert.Contains("from '#lib/components/blocks/ListPage.svelte';", direct);
        Assert.DoesNotContain("@claimwick/ui/floorplans", direct, StringComparison.Ordinal);
    }

    /// <summary>Column priorities declared on a list screen record with priority detail map to the optional table tier in the shell default, priority secondary stays secondary, and undeclared columns default to primary.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Record column priorities map to responsive table tiers in the list shell default")]
    public void ColumnPrioritiesFromRecordMapToTableTiers()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "loan-list");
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
            shell: generated
            offers:
            - use-case/lending.list-loans
            columns:
            - name: title
              priority: primary
            - name: status
              priority: secondary
            - name: dueDate
              priority: detail
            """);

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));
        var list = Assert.Single(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "ListScreenShell.generated.svelte");

        Assert.Empty(plan.Errors);
        Assert.Contains("columnPriorities = { \"dueDate\": \"optional\", \"status\": \"secondary\", \"title\": \"primary\" },", list.Content);
        Assert.Contains("priority: columnPriorities?.[column.name] ?? 'primary'", list.Content);
        Assert.Contains("<div class={cn('min-w-0', columnPriorityClassOf(col.priority))}>", list.Content);

        var direct = ScreenShellsRenderer.RenderShell(
            "list",
            columnPriorities: new Dictionary<string, string> { ["status"] = "secondary" });
        Assert.Contains("columnPriorities = { \"status\": \"secondary\" },", direct);

        var none = ScreenShellsRenderer.RenderShell("list");
        Assert.Contains("columnPriorities = undefined,", none);
        Assert.DoesNotContain("\"dueDate\": \"optional\"", none, StringComparison.Ordinal);
    }

    /// <summary>One screen identifier with two route paths contributes no shell and records no error; the multi-route screen is skipped instead of overwriting route files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "A screen id with more than one route path contributes no shell")]
    public void MultiRouteScreenContributesNoShell()
    {
        using var temp = PrepareBaseProject();
        WriteReadLoanQuery(temp.Path);

        foreach (var (folderName, route) in new[] { ("dup-loans-a", "/loans"), ("dup-loans-b", "/catalog/loans") })
        {
            var folder = Path.Combine(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", folderName);
            Directory.CreateDirectory(folder);
            File.WriteAllText(
                Path.Combine(folder, $"{folderName}.yaml"),
                $$"""
                type: screen
                id: screen/library-app.loan-list
                title: Loans
                summary: A reader lists loans.
                route: {{route}}
                archetype: list
                shell: generated
                offers:
                - use-case/lending.list-loans
                """);
        }

        var plan = SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)), new SyncPlan.SyncBuildOptions(FilterKind: "screen-shells"));

        Assert.DoesNotContain(plan.Errors, error =>
            error.Contains("screen/library-app.loan-list", StringComparison.Ordinal)
            && error.Contains("more than one route path", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ScreenShell.generated.svelte", StringComparison.Ordinal));
    }

    /// <summary>Prepares the small library fixture configured with a browser entry point, web frontend, formats, and the derived screen-shells sync target.</summary>
    /// <param name="uiPackageYaml">Optional top-level <c>ui.package</c> YAML block to append.</param>
    /// <returns>The prepared temporary project folder.</returns>
    private static TempFolder PrepareBaseProject(string? uiPackageYaml = null)
    {
        var temp = ModelFixture.Prepare("small");
        SyncCommandTests.ReplaceFrontends(temp.Path);

        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace("stacks:\n- dotnet", "stacks:\n- dotnet\n- svelte", StringComparison.Ordinal));

        if (uiPackageYaml is { Length: > 0 })
        {
            Directory.CreateDirectory(Path.Combine(temp.Path, "packages", "ui"));
            SyncCommandTests.AppendGenerate(temp.Path, uiPackageYaml);
        }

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

    /// <summary>Writes a CRUD screen record under the library-app entry point.</summary>
    /// <param name="root">The prepared project root.</param>
    /// <param name="name">The screen folder and name.</param>
    /// <param name="route">The screen route.</param>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="offers">The offered use-case identifiers.</param>
    /// <param name="shell">The optional legacy shell setting written to the record; the renderer ignores it.</param>
    private static void WriteCrudScreen(
        string root,
        string name,
        string route,
        string archetype,
        IReadOnlyList<string> offers,
        string? shell)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        var offersBlock = offers.Count == 0
            ? "offers: []"
            : "offers:\n" + string.Join('\n', offers.Select(offer => $"- {offer}"));
        var shellLine = shell is null ? "" : $"\nshell: {shell}";
        File.WriteAllText(
            Path.Combine(folder, $"{name}.yaml"),
            $"""
            type: screen
            id: screen/library-app.{name}
            title: {SyncNaming.Pascal(name)}
            summary: A reader interacts with {name}.
            route: {route}
            archetype: {archetype}{shellLine}
            {offersBlock}
            """);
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

    /// <summary>ListScreenShell separates exportable and controller spreads with a comma, and all generated shells parse cleanly under Svelte 5.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Generated screen shells have valid Svelte 5 and TypeScript syntax")]
    public void GeneratedShellsHaveValidSvelteSyntax()
    {
        var list = ScreenShellsRenderer.RenderShell("list");
        Assert.Contains("\t\t\t: []),\n\t\t...(controllers === undefined", list);

        var repoRoot = FindRepoRoot();
        var svelteCompiler = Path.Combine(repoRoot, "apps", "registry", "node_modules", "svelte", "compiler", "index.js");

        if (!File.Exists(svelteCompiler))
        {
            return;
        }

        using var temp = TestCli.Temp("svelte-shell-syntax");

        foreach (var archetype in new[] { "list", "detail", "form", "settings" })
        {
            var file = Path.Combine(temp.Path, ScreenShellsRenderer.ShellFileName(archetype));
            File.WriteAllText(file, ScreenShellsRenderer.RenderShell(archetype));
        }

        var scriptPath = Path.Combine(temp.Path, "check.mjs");
        File.WriteAllText(
            scriptPath,
            $$"""
            import fs from 'node:fs';
            import path from 'node:path';
            import { createRequire } from 'node:module';

            const require = createRequire(import.meta.url);
            const svelte = require({{System.Text.Json.JsonSerializer.Serialize(svelteCompiler)}});
            const dir = {{System.Text.Json.JsonSerializer.Serialize(temp.Path)}};

            for (const name of ['ListScreenShell.generated.svelte', 'DetailScreenShell.generated.svelte', 'FormScreenShell.generated.svelte', 'SettingsScreenShell.generated.svelte']) {
              const source = fs.readFileSync(path.join(dir, name), 'utf8');
              svelte.parse(source, { modern: true });
            }
            """);

        var psi = new System.Diagnostics.ProcessStartInfo("node", scriptPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = System.Diagnostics.Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        Assert.True(process.ExitCode == 0, $"Svelte parse failed (exit {process.ExitCode}): {stderr} {stdout}");
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;

        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir, "litespec.manifest.yaml")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        return Directory.GetCurrentDirectory();
    }
}
