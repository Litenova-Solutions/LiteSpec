// Tests for the docs navigation: README list order, explicit folder order,
// breadcrumb trail, pager neighbors, reading time, Rules Explorer, and UI Registry.
import { describe, it } from "node:test";
import assert from "node:assert";
import { groups, registryCatalogUrl, registryLabel, rulesExplorerUrl, rulesLabel } from "./areas.ts";
import {
  crumbTrail,
  folderOrder,
  groupHomeUrl,
  groupPages,
  pageNeighbors,
  pageOrder,
  readmeLinkOrder,
  readingTime,
} from "./nav.ts";
import { pageByFile, pageUrl, pages, version, type Page } from "./spec.ts";

describe("readmeLinkOrder", () => {
  it("reads list-item links in order, first occurrence of each", () => {
    const markdown = [
      "# Overview",
      "",
      "See [Setup](setup.md) first.",
      "",
      "- [System](system.md): the parts.",
      "- [Scope](scope.md): the shape.",
      "- [System again](system.md): repeated.",
    ].join("\n");
    assert.deepStrictEqual(readmeLinkOrder(markdown), ["system.md", "scope.md"]);
  });

  it("strips anchors and skips external, absolute and non-Markdown targets", () => {
    const markdown = [
      "- [Scoped](scope.md#layer-claims): an anchor.",
      "- [Site](https://example.com/page.md): external.",
      "- [Root](/docs/architecture/domain.md): absolute.",
      "- [Image](./diagram.svg): not Markdown.",
    ].join("\n");
    assert.deepStrictEqual(readmeLinkOrder(markdown), ["scope.md"]);
  });
});

describe("pageOrder", () => {
  it("orders docs/start in canonical onboarding order", () => {
    assert.deepStrictEqual(
      pageOrder("docs/start").map((page) => page.file),
      [
        "docs/start/overview.md",
        "docs/start/install.md",
        "docs/start/quickstart.md",
        "docs/start/golden-slice.md",
      ],
    );
  });

  it("orders docs/architecture in canonical reading order", () => {
    const files = pageOrder("docs/architecture").map((page) => page.file);
    assert.strictEqual(files[0], "docs/architecture/layers-and-records.md");
    assert.ok(files.includes("docs/architecture/domain.md"));
    assert.ok(files.includes("docs/architecture/persistence.md"));
    assert.strictEqual(files[files.length - 1], "docs/architecture/extensions.md");
  });

  it("follows docs/packs/svelte/README.md after its overview", () => {
    const files = pageOrder("docs/packs/svelte").map((page) => page.file);
    assert.strictEqual(files[0], "docs/packs/svelte/README.md");
    assert.strictEqual(files[files.length - 1], "docs/packs/svelte/golden-slice.md");
  });
});

describe("folderOrder", () => {
  it("lists the svelte stack pack under docs/packs", () => {
    assert.deepStrictEqual(folderOrder("docs/packs"), ["docs/packs/svelte"]);
  });
});

describe("groupHomeUrl", () => {
  it("points each docs group at its first page or overview", () => {
    const home = new Map(groups.map((group) => [group.key, groupHomeUrl(group)]));
    assert.strictEqual(home.get("start"), `/${version}/start/overview/`);
    assert.strictEqual(home.get("architecture"), `/${version}/architecture/layers-and-records/`);
    assert.strictEqual(home.get("cli"), `/${version}/cli/`);
  });
});

describe("crumbTrail", () => {
  it("collapses the group crumb on its home page", () => {
    const page = pageByFile("docs/start/overview.md");
    assert.deepStrictEqual(crumbTrail(page!), [{ name: "Start", url: null }]);
  });

  it("links a start page back to the Start group home", () => {
    const page = pageByFile("docs/start/quickstart.md");
    assert.deepStrictEqual(crumbTrail(page!), [{ name: "Start", url: `/${version}/start/overview/` }]);
  });

  it("includes the area and stack subfolder for Svelte stack pack pages", () => {
    const page = pageByFile("docs/packs/svelte/components.md");
    assert.deepStrictEqual(crumbTrail(page!), [
      { name: "Architecture", url: `/${version}/architecture/layers-and-records/` },
      { name: "Svelte Stack Pack", url: null },
      { name: "Svelte", url: `/${version}/packs/svelte/` },
    ]);
  });

  it("links a CLI command page back to the CLI & Agent group home", () => {
    const page = pageByFile("docs/cli/check.md");
    assert.deepStrictEqual(crumbTrail(page!), [{ name: "CLI & Agent", url: `/${version}/cli/` }]);
  });
});

describe("pageNeighbors", () => {
  it("walks the reading order within Start", () => {
    const page = pageByFile("docs/start/install.md");
    const { prev, next, nextGroup } = pageNeighbors(page!);
    assert.strictEqual(prev!.file, "docs/start/overview.md");
    assert.strictEqual(next!.file, "docs/start/quickstart.md");
    assert.strictEqual(nextGroup, null);
  });

  it("starts a group with no previous page", () => {
    const page = pageByFile("docs/start/overview.md");
    const { prev, next } = pageNeighbors(page!);
    assert.strictEqual(prev, null);
    assert.strictEqual(next!.file, "docs/start/install.md");
  });

  it("steps from the last Start page to the Architecture group home", () => {
    const start = groups.find((group) => group.key === "start")!;
    const last = groupPages(start).at(-1)!;
    const { prev, next, nextGroup } = pageNeighbors(last);
    assert.strictEqual(last.file, "docs/start/golden-slice.md");
    assert.ok(prev);
    assert.strictEqual(next, null);
    assert.deepStrictEqual(nextGroup, {
      url: `/${version}/architecture/layers-and-records/`,
      label: "Architecture",
    });
  });

  it("ends the last group with no next page", () => {
    const cli = groups.find((group) => group.key === "cli")!;
    const last = groupPages(cli).at(-1)!;
    const { next, nextGroup } = pageNeighbors(last);
    assert.strictEqual(next, null);
    assert.strictEqual(nextGroup, null);
  });
});

describe("readingTime", () => {
  const page = (words: number): Page => ({ markdown: "word ".repeat(words).trim() } as Page);

  it("counts minutes at 220 words a minute, at least one", () => {
    assert.strictEqual(readingTime(page(30)), 1);
    assert.strictEqual(readingTime(page(220)), 1);
    assert.strictEqual(readingTime(page(440)), 2);
    assert.strictEqual(readingTime(page(0)), 1);
  });

  it("matches a real documentation page", () => {
    const overview = pageByFile("docs/start/overview.md")!;
    assert.strictEqual(readingTime(overview), Math.max(1, Math.round(overview.markdown.split(/\s+/).length / 220)));
    assert.strictEqual(pageUrl(overview), `/${version}/start/overview/`);
  });
});

describe("Rules Explorer and UI Registry navigation", () => {
  it("names Rules Explorer and UI Registry at their versioned URLs", () => {
    assert.strictEqual(rulesLabel, "Rules");
    assert.strictEqual(rulesExplorerUrl(), `/${version}/rules/`);
    assert.strictEqual(registryLabel, "UI Registry");
    assert.strictEqual(registryCatalogUrl(), `/${version}/ui-registry/`);
  });

  it("keeps catalog URLs disjoint from docs pages and group homes", () => {
    for (const url of [rulesExplorerUrl(), registryCatalogUrl()]) {
      assert.strictEqual(pages.some((page) => pageUrl(page) === url), false);
      assert.strictEqual(groups.some((group) => groupHomeUrl(group) === url), false);
    }
  });
});
