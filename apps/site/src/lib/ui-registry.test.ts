// Tests for the UI Registry catalog: category completeness against
// registry/registry.json, prop and export extraction from the real block
// sources, dependency splitting, standard links, and Shiki highlighting.
import { describe, it } from "node:test";
import assert from "node:assert";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import {
  extractBlockApi,
  highlightSourceFile,
  loadBlockCatalog,
  renderBlockFiles,
  type BlockApiEntry,
  type BlockCatalogEntry,
} from "./ui-registry.ts";
import { SITE_ORIGIN } from "./origin.ts";
import { loadRegistry, type RegistryFileWithContent } from "./registry.ts";
import { version } from "./spec.ts";

const catalog = loadBlockCatalog();

function catalogEntry(name: string): BlockCatalogEntry {
  const entry = catalog.byName.get(name);
  if (!entry) throw new Error(`the catalog has no block named ${name}`);
  return entry;
}

function apiEntry(entry: BlockCatalogEntry, name: string, sourceFile?: string): BlockApiEntry {
  const found = entry.api.find((candidate) => candidate.name === name && (sourceFile === undefined || candidate.sourceFile === sourceFile));
  if (!found) throw new Error(`${entry.name} has no API entry named ${name}${sourceFile ? ` from ${sourceFile}` : ""}`);
  return found;
}

function fileWithContent(pathName: string, content: string): RegistryFileWithContent {
  return { path: pathName, type: "registry:block", content };
}

describe("the catalog on disk", () => {
  it("holds every registry item exactly once, in the nine categories", () => {
    const registry = loadRegistry();
    assert.strictEqual(registry.items.length, 49);
    assert.strictEqual(catalog.byName.has("litespec-date-picker"), false);
    assert.strictEqual(catalog.byName.has("litespec-filter-bar"), false);
    assert.strictEqual(catalog.items.length, registry.items.length);
    assert.deepStrictEqual(
      catalog.categories.map((category) => category.id),
      [
        "application-shells",
        "page-layouts",
        "layout-primitives",
        "data-display",
        "filters-and-pagination",
        "input-controls",
        "overlays-and-commands",
        "workflow-and-feedback",
        "headless-library",
      ],
    );
    assert.deepStrictEqual(
      catalog.categories.map((category) => category.label),
      [
        "Application Shells",
        "Page Layouts",
        "Layout Primitives",
        "Data Display",
        "Filters and Pagination",
        "Input Controls",
        "Overlays and Commands",
        "Workflow and Feedback",
        "Headless Library",
      ],
    );
    assert.deepStrictEqual(
      catalog.categories.map((category) => category.items.length),
      [3, 8, 5, 7, 1, 4, 4, 4, 13],
    );

    const categorized = catalog.categories.flatMap((category) => category.items.map((entry) => entry.name));
    assert.strictEqual(new Set(categorized).size, categorized.length);
    assert.deepStrictEqual([...categorized].sort(), registry.items.map((item) => item.name).sort());

    for (const category of catalog.categories) {
      for (const entry of category.items) {
        assert.strictEqual(entry.categoryId, category.id, entry.name);
        assert.strictEqual(entry.categoryLabel, category.label, entry.name);
        assert.strictEqual(catalog.byName.get(entry.name), entry, entry.name);
      }
    }
  });

  it("names the first block of each category in catalog order", () => {
    assert.deepStrictEqual(
      catalog.categories.map((category) => category.items[0].name),
      [
        "litespec-shell-sidebar",
        "litespec-page-frame",
        "litespec-stack",
        "litespec-data-table",
        "litespec-table-toolbar",
        "litespec-combobox",
        "litespec-confirm-dialog",
        "litespec-wizard-stepper",
        "litespec-table-helpers",
      ],
    );
  });

  it("refuses a registry item that no category assigns", () => {
    const dir = fs.mkdtempSync(path.join(os.tmpdir(), "litespec-ui-registry-"));
    try {
      fs.mkdirSync(path.join(dir, "registry"), { recursive: true });
      fs.writeFileSync(
        path.join(dir, "registry", "registry.json"),
        JSON.stringify({
          name: "litespec",
          items: [{ name: "litespec-unassigned", type: "registry:block", title: "Unassigned", description: "No category.", files: [] }],
        }),
      );
      assert.throws(() => loadBlockCatalog(dir), /"litespec-unassigned" in registry\/registry\.json are not assigned to a category/);
    } finally {
      fs.rmSync(dir, { recursive: true, force: true });
    }
  });

  it("gives every block its page, JSON and preview URLs under the version", () => {
    for (const entry of catalog.items) {
      assert.strictEqual(entry.pageUrl, `/${version}/ui-registry/${entry.name}/`, entry.name);
      assert.strictEqual(entry.jsonUrl, `/${version}/r/${entry.name}.json`, entry.name);
      assert.strictEqual(entry.absoluteJsonUrl, `${SITE_ORIGIN}/${version}/r/${entry.name}.json`, entry.name);
      assert.strictEqual(entry.previewUrl, `/${version}/ui-registry/preview/${entry.name}/`, entry.name);
      assert.ok(entry.title !== "" && entry.description !== "" && entry.type !== "", entry.name);
    }
  });

  it("marks exactly the six viewport-shaped blocks", () => {
    assert.deepStrictEqual(
      catalog.items.filter((entry) => entry.viewportShaped).map((entry) => entry.name).sort(),
      [
        "litespec-command-palette",
        "litespec-companion-sheet",
        "litespec-detail-drawer",
        "litespec-shell-auth",
        "litespec-shell-sidebar",
        "litespec-shell-topbar",
      ],
    );
  });

  it("chains previous and next links across the whole catalog order", () => {
    assert.strictEqual(catalog.items[0].prev, undefined);
    assert.strictEqual(catalog.items[catalog.items.length - 1].next, undefined);
    for (let index = 1; index < catalog.items.length; index++) {
      const entry = catalog.items[index];
      const prior = catalog.items[index - 1];
      assert.strictEqual(entry.prev?.name, prior.name, entry.name);
      assert.strictEqual(entry.prev?.title, prior.title, entry.name);
      assert.strictEqual(entry.prev?.pageUrl, prior.pageUrl, entry.name);
      assert.strictEqual(prior.next?.name, entry.name, prior.name);
    }
    assert.strictEqual(catalogEntry("litespec-page-frame").prev?.name, "litespec-shell-auth");
    assert.strictEqual(catalogEntry("litespec-shell-auth").next?.name, "litespec-page-frame");
  });

  it("links every block to standard pages under the version", () => {
    for (const entry of catalog.items) {
      assert.ok(entry.standards.length >= 2, entry.name);
      assert.strictEqual(entry.standards[0].href, `/${version}/packs/svelte/ui-package/`, entry.name);
      for (const link of entry.standards) {
        assert.ok(link.href.startsWith(`/${version}/`), `${entry.name} -> ${link.href}`);
        assert.ok(link.title !== "" && link.note !== "", `${entry.name} -> ${link.href}`);
      }
    }
  });

  it("gives every block When to Use guidance with sibling alternatives", () => {
    for (const entry of catalog.items) {
      assert.strictEqual(entry.whenToUse.patternsUrl, `/${version}/core/ui-patterns/`, entry.name);
      assert.ok(entry.whenToUse.note !== "", entry.name);
      assert.ok(/^[\x00-\x7F]*$/.test(entry.whenToUse.note), entry.name);
      for (const alternative of entry.whenToUse.alternatives) {
        assert.strictEqual(alternative.pageUrl, `/${version}/ui-registry/${alternative.name}/`, entry.name);
        assert.strictEqual(alternative.title, catalogEntry(alternative.name).title, entry.name);
        assert.notStrictEqual(alternative.name, entry.name, entry.name);
      }
    }
    assert.deepStrictEqual(
      catalogEntry("litespec-date-input").whenToUse.alternatives.map((alternative) => alternative.name),
      ["litespec-date-range-picker"],
    );
    assert.deepStrictEqual(
      catalogEntry("litespec-date-range-picker").whenToUse.alternatives.map((alternative) => alternative.name),
      ["litespec-date-input"],
    );
    assert.deepStrictEqual(
      catalogEntry("litespec-combobox").whenToUse.alternatives.map((alternative) => alternative.name),
      ["litespec-multi-select-combobox"],
    );
    assert.deepStrictEqual(
      catalogEntry("litespec-multi-select-combobox").whenToUse.alternatives.map((alternative) => alternative.name),
      ["litespec-combobox"],
    );
    assert.deepStrictEqual(
      catalogEntry("litespec-detail-drawer").whenToUse.alternatives.map((alternative) => alternative.name),
      ["litespec-detail-page-layout"],
    );
    assert.deepStrictEqual(
      catalogEntry("litespec-detail-page-layout").whenToUse.alternatives.map((alternative) => alternative.name),
      ["litespec-detail-drawer"],
    );
    assert.ok(catalogEntry("litespec-date-input").whenToUse.note.includes("litespec-date-range-picker"));
    assert.ok(catalogEntry("litespec-metric-strip").whenToUse.note.includes("strip"));
    assert.ok(catalogEntry("litespec-metric-strip").whenToUse.note.includes("cards variant"));
    assert.ok(catalogEntry("litespec-confirm-dialog").whenToUse.note.includes("standard"));
    assert.ok(catalogEntry("litespec-confirm-dialog").whenToUse.note.includes("name-to-confirm"));
    assert.ok(catalogEntry("litespec-settings-page-layout").whenToUse.note.includes("settings"));
    assert.deepStrictEqual(catalogEntry("litespec-settings-page-layout").whenToUse.alternatives, []);
  });
});

describe("API extraction from the real block sources", () => {
  it("extracts at least one prop or export for every block", () => {
    for (const entry of catalog.items) {
      assert.ok(entry.api.length >= 1, entry.name);
      for (const api of entry.api) {
        assert.ok(api.name !== "", `${entry.name} api name`);
        assert.ok(["prop", "function", "type", "const"].includes(api.kind), `${entry.name} ${api.name}`);
        assert.ok(api.type !== "", `${entry.name} ${api.name} type`);
        assert.ok(api.sourceFile !== "", `${entry.name} ${api.name} source file`);
        assert.strictEqual(typeof api.description, "string", `${entry.name} ${api.name}`);
      }
    }
  });

  it("reads the sidebar shell props with their defaults", () => {
    const shell = catalogEntry("litespec-shell-sidebar");
    const variant = apiEntry(shell, "variant", "AppShell.svelte");
    assert.strictEqual(variant.kind, "prop");
    assert.strictEqual(variant.defaultValue, "'inset'");
    assert.strictEqual(variant.required, false);
    assert.ok(variant.type.includes("'inset'"));

    assert.strictEqual(shell.api.some((api) => api.name === "contentWidth"), false);
    assert.strictEqual(apiEntry(shell, "paletteVariant", "AppShell.svelte").defaultValue, "'outline'");

    const navigation = apiEntry(shell, "navigation", "AppShell.svelte");
    assert.strictEqual(navigation.required, true);
    assert.strictEqual(navigation.type, "AppNavigation");
    assert.strictEqual(navigation.defaultValue, undefined);
  });

  it("reads a type exported from a component instance script", () => {
    const topbar = catalogEntry("litespec-shell-topbar");
    const navItem = apiEntry(topbar, "TopbarNavItem", "ShellTopbar.svelte");
    assert.strictEqual(navItem.kind, "type");
    assert.strictEqual(navItem.type, "interface TopbarNavItem");
  });

  it("reads the data table props, the class rename and the bindable default", () => {
    const table = catalogEntry("litespec-data-table");
    assert.strictEqual(apiEntry(table, "surface").defaultValue, "'ledger'");
    assert.ok(apiEntry(table, "surface").type.includes("DataTableSurface"));
    assert.strictEqual(apiEntry(table, "density").defaultValue, "'default'");
    assert.ok(apiEntry(table, "density").type.includes("DataTableDensity"));
    assert.ok(apiEntry(table, "hiddenColumns").type.includes("readonly string[]"));
    assert.strictEqual(apiEntry(table, "hiddenColumns").sourceFile, "DataTable.svelte");
    assert.ok(apiEntry(table, "onRowClick").type.includes("(row: T) => void"));
    assert.strictEqual(apiEntry(table, "rows").required, true);
    assert.strictEqual(apiEntry(table, "class").defaultValue, "''");
    assert.strictEqual(apiEntry(table, "selectedIds").defaultValue, "[] (bindable)");
  });

  it("reads props from every file of the table toolbar", () => {
    const toolbar = catalogEntry("litespec-table-toolbar");
    assert.strictEqual(toolbar.files.length, 6);
    const sourceFiles = new Set(toolbar.api.map((api) => api.sourceFile));
    for (const fileName of ["TableToolbar.svelte", "FacetPopover.svelte", "RangePopover.svelte", "ActiveFilterChips.svelte", "TableViewControls.svelte", "PaginationBar.svelte"]) {
      assert.ok(sourceFiles.has(fileName), fileName);
    }
    assert.strictEqual(apiEntry(toolbar, "hiddenColumns", "TableViewControls.svelte").defaultValue, "[] (bindable)");
    assert.strictEqual(apiEntry(toolbar, "density", "TableViewControls.svelte").defaultValue, "'default' (bindable)");
    assert.ok(apiEntry(toolbar, "title", "FacetPopover.svelte"));
  });

  it("reads the exported functions and types of the table helpers", () => {
    const helpers = catalogEntry("litespec-table-helpers");
    assert.strictEqual(helpers.files.length, 2);
    const sort = apiEntry(helpers, "sortTableRows", "table-helpers.ts");
    assert.strictEqual(sort.kind, "function");
    assert.ok(sort.type.includes("function sortTableRows"));
    assert.strictEqual(sort.required, false);
    assert.ok(sort.description.includes("Sort rows by the given sort keys"));
    const toggle = apiEntry(helpers, "toggleHiddenColumn", "table-helpers.ts");
    assert.strictEqual(toggle.kind, "function");
    assert.strictEqual(apiEntry(helpers, "DataTableSurface", "table-helpers.ts").kind, "type");
    assert.strictEqual(apiEntry(helpers, "createClientTableQuery", "client-table-query.svelte.ts").kind, "function");
    assert.strictEqual(apiEntry(helpers, "ClientTableQuery", "client-table-query.svelte.ts").kind, "const");
  });

  it("splits internal block dependencies from upstream primitives", () => {
    const table = catalogEntry("litespec-data-table");
    assert.deepStrictEqual(table.internalDependencies.map((dependency) => dependency.name), ["litespec-table-helpers"]);
    const helpers = catalogEntry("litespec-table-helpers");
    assert.strictEqual(table.internalDependencies[0].title, helpers.title);
    assert.strictEqual(table.internalDependencies[0].pageUrl, `/${version}/ui-registry/litespec-table-helpers/`);
    assert.ok(table.primitiveDependencies.includes("button"));
    assert.ok(table.primitiveDependencies.includes("table"));
    assert.ok(!table.primitiveDependencies.includes("litespec-table-helpers"));
    for (const primitive of table.primitiveDependencies) assert.ok(!catalog.byName.has(primitive), primitive);

    const strip = catalogEntry("litespec-metric-strip");
    assert.deepStrictEqual(strip.internalDependencies.map((dependency) => dependency.name), ["litespec-status-badge", "litespec-chart-helpers"]);
    assert.strictEqual(strip.internalDependencies[0].pageUrl, `/${version}/ui-registry/litespec-status-badge/`);

    for (const entry of catalog.items) {
      for (const dependency of entry.internalDependencies) {
        assert.strictEqual(dependency.pageUrl, `/${version}/ui-registry/${dependency.name}/`, entry.name);
        assert.ok(catalog.byName.has(dependency.name), `${entry.name} -> ${dependency.name}`);
      }
      assert.deepStrictEqual(entry.npmDependencies, [...(loadRegistry().items.find((item) => item.name === entry.name)?.dependencies ?? [])], entry.name);
    }
  });
});

describe("extractBlockApi on synthetic sources", () => {
  it("reads an inline $props() type with a rename, a bindable default and a comment", () => {
    const api = extractBlockApi([
      fileWithContent(
        "registry/blocks/Synthetic.svelte",
        `<script lang="ts">
  let {
    label,
    tone = 'neutral',
    open = $bindable(false),
    class: className = ''
  }: {
    /** The visible label. */
    label: string;
    tone?: 'neutral' | 'strong';
    open?: boolean;
    class?: string;
  } = $props();
</script>
`,
      ),
    ]);
    const byName = new Map(api.map((entry) => [entry.name, entry] as const));
    assert.strictEqual(byName.get("label")?.kind, "prop");
    assert.strictEqual(byName.get("label")?.required, true);
    assert.strictEqual(byName.get("label")?.type, "string");
    assert.strictEqual(byName.get("label")?.description, "The visible label.");
    assert.strictEqual(byName.get("label")?.sourceFile, "Synthetic.svelte");
    assert.strictEqual(byName.get("tone")?.defaultValue, "'neutral'");
    assert.strictEqual(byName.get("tone")?.required, false);
    assert.strictEqual(byName.get("open")?.defaultValue, "false (bindable)");
    assert.strictEqual(byName.get("class")?.defaultValue, "''");
  });

  it("reads a named Props interface", () => {
    const api = extractBlockApi([
      fileWithContent(
        "registry/blocks/Named.svelte",
        `<script lang="ts">
  interface Props {
    title: string;
    /** How many rows show. */
    count?: number;
  }
  let { title, count = 3 }: Props = $props();
</script>
`,
      ),
    ]);
    const byName = new Map(api.map((entry) => [entry.name, entry] as const));
    assert.strictEqual(byName.get("title")?.required, true);
    assert.strictEqual(byName.get("title")?.type, "string");
    assert.strictEqual(byName.get("count")?.defaultValue, "3");
    assert.strictEqual(byName.get("count")?.description, "How many rows show.");
    assert.strictEqual(byName.get("count")?.type, "number");
  });

  it("reads exported functions, types and constants from a TypeScript file", () => {
    const api = extractBlockApi([
      fileWithContent(
        "registry/blocks/helpers.ts",
        `/** Adds two numbers. */
export function add(a: number, b: number): number {
  return a + b;
}
export interface Box {
  label: string;
}
/** Accepted labels. */
export type Label = 'a' | 'b';
export const answer: number = 42;
`,
      ),
    ]);
    const byName = new Map(api.map((entry) => [entry.name, entry] as const));
    assert.strictEqual(byName.get("add")?.kind, "function");
    assert.strictEqual(byName.get("add")?.description, "Adds two numbers.");
    assert.ok(byName.get("add")?.type.includes("function add(a: number, b: number): number"));
    assert.strictEqual(byName.get("Box")?.kind, "type");
    assert.strictEqual(byName.get("Box")?.type, "interface Box");
    assert.strictEqual(byName.get("Label")?.kind, "type");
    assert.strictEqual(byName.get("Label")?.type, "type Label = 'a' | 'b'");
    assert.strictEqual(byName.get("Label")?.description, "Accepted labels.");
    assert.strictEqual(byName.get("answer")?.kind, "const");
    assert.strictEqual(byName.get("answer")?.type, "const answer: number");
    assert.strictEqual(byName.get("answer")?.sourceFile, "helpers.ts");
    assert.strictEqual(byName.get("answer")?.required, false);
  });

  it("reads module script exports beside the props of a component", () => {
    const api = extractBlockApi([
      fileWithContent(
        "registry/blocks/WithModule.svelte",
        `<script lang="ts" module>
  export interface NavItem {
    label: string;
  }
</script>
<script lang="ts">
  let { label }: { label: string } = $props();
</script>
`,
      ),
    ]);
    const kinds = new Map(api.map((entry) => [entry.name, entry.kind] as const));
    assert.strictEqual(kinds.get("NavItem"), "type");
    assert.strictEqual(kinds.get("label"), "prop");
  });

  it("returns no entries for a file with no props and no exports", () => {
    assert.deepStrictEqual(extractBlockApi([fileWithContent("registry/blocks/Plain.svelte", "<div>plain</div>\n")]), []);
    assert.deepStrictEqual(extractBlockApi([fileWithContent("registry/blocks/plain.txt", "export const answer = 42;\n")]), []);
  });
});

describe("highlighting", () => {
  it("highlights a source file as a Shiki pre element in its language", async () => {
    const html = await highlightSourceFile("Snippet.ts", "const answer: number = 42;\n");
    assert.ok(html.startsWith('<pre class="astro-code'), html.slice(0, 80));
    assert.ok(html.includes('data-language="ts"'));
    assert.ok(html.includes("const"));

    const svelteHtml = await highlightSourceFile("Snippet.svelte", "<div>{answer}</div>\n");
    assert.ok(svelteHtml.startsWith('<pre class="astro-code'));
    assert.ok(svelteHtml.includes('data-language="svelte"'));
  });

  it("keeps a fence line inside the source from closing the block early", async () => {
    const html = await highlightSourceFile("Fenced.ts", "const first = 1;\n~~~~\nconst second = 2;\n");
    assert.ok(html.startsWith('<pre class="astro-code'));
    assert.ok(html.includes("first"));
    assert.ok(html.includes("second"));
  });

  it("renders every file of the table toolbar and the table helpers", async () => {
    const toolbar = await renderBlockFiles(catalogEntry("litespec-table-toolbar"));
    assert.strictEqual(toolbar.length, 6);
    assert.deepStrictEqual(
      toolbar.map((file) => file.fileName),
      ["TableToolbar.svelte", "FacetPopover.svelte", "RangePopover.svelte", "ActiveFilterChips.svelte", "TableViewControls.svelte", "PaginationBar.svelte"],
    );
    for (const [index, rendered] of toolbar.entries()) {
      assert.ok(rendered.html.startsWith('<pre class="astro-code'), rendered.fileName);
      assert.ok(rendered.html.includes('data-language="svelte"'), rendered.fileName);
      assert.strictEqual(rendered.source, catalogEntry("litespec-table-toolbar").files[index].content, rendered.fileName);
      assert.strictEqual(rendered.language, "svelte", rendered.fileName);
    }

    const helpers = await renderBlockFiles(catalogEntry("litespec-table-helpers"));
    assert.strictEqual(helpers.length, 2);
    for (const rendered of helpers) {
      assert.ok(rendered.html.startsWith('<pre class="astro-code'), rendered.fileName);
      assert.ok(rendered.html.includes('data-language="ts"'), rendered.fileName);
      assert.strictEqual(rendered.language, "ts", rendered.fileName);
      assert.ok(rendered.source.length > 0, rendered.fileName);
    }
  });
});