// Tests for the published Block Registry: the per-item document shape with
// inlined file contents, the index and its URLs, the registry file checks, and
// the real registry/registry.json read from the repository root.
import { describe, it } from "node:test";
import assert from "node:assert";
import fs from "node:fs";
import path from "node:path";
import {
  buildRegistryIndex,
  buildRegistryItem,
  loadRegistry,
  loadRegistryIndex,
  loadRegistryItem,
  parseRegistry,
  readRegistryFile,
  registryIndexSchema,
  registryIndexUrl,
  registryItemSchema,
  registryItemUrl,
  resolveRegistryDependency,
  resolveRegistryFile,
  type RegistryItem,
} from "./registry.ts";
import { SITE_ORIGIN } from "./origin.ts";
import { root, version } from "./spec.ts";

const exampleItem = (overrides: Partial<RegistryItem> = {}): RegistryItem => ({
  name: "litespec-example",
  type: "registry:block",
  title: "Example",
  description: "An example item.",
  files: [
    {
      path: "registry/blocks/Example.svelte",
      type: "registry:block",
      target: "src/lib/components/blocks/Example.svelte",
    },
  ],
  ...overrides,
});

const contents: Record<string, string> = {
  "registry/blocks/Example.svelte": "<div>example</div>\n",
  "registry/blocks/example-helpers.ts": "export const answer = 42;\n",
};

const readContent = (filePath: string): string => {
  const content = contents[filePath];
  if (content === undefined) throw new Error(`missing ${filePath}`);
  return content;
};

describe("buildRegistryItem", () => {
  it("inlines every file content and states both dependency lists", () => {
    const doc = buildRegistryItem(
      exampleItem({ dependencies: ["@lucide/svelte"], registryDependencies: ["button"] }),
      readContent,
    );
    assert.strictEqual(doc.$schema, registryItemSchema);
    assert.strictEqual(doc.$schema, "https://shadcn-svelte.com/schema/registry-item.json");
    assert.strictEqual(doc.name, "litespec-example");
    assert.strictEqual(doc.type, "registry:block");
    assert.strictEqual(doc.title, "Example");
    assert.strictEqual(doc.description, "An example item.");
    assert.deepStrictEqual(doc.dependencies, ["@lucide/svelte"]);
    assert.deepStrictEqual(doc.registryDependencies, ["button"]);
    assert.deepStrictEqual(doc.files, [
      {
        path: "registry/blocks/Example.svelte",
        type: "registry:block",
        target: "src/lib/components/blocks/Example.svelte",
        content: "<div>example</div>\n",
      },
    ]);
  });

  it("defaults absent dependency lists to empty lists", () => {
    const doc = buildRegistryItem(exampleItem(), readContent);
    assert.deepStrictEqual(doc.dependencies, []);
    assert.deepStrictEqual(doc.registryDependencies, []);
  });

  it("keeps files in item order and omits an absent target", () => {
    const doc = buildRegistryItem(
      exampleItem({
        files: [
          { path: "registry/blocks/example-helpers.ts", type: "registry:lib" },
          { path: "registry/blocks/Example.svelte", type: "registry:block" },
        ],
      }),
      readContent,
    );
    assert.deepStrictEqual(
      doc.files.map((file) => file.path),
      ["registry/blocks/example-helpers.ts", "registry/blocks/Example.svelte"],
    );
    assert.deepStrictEqual(
      doc.files.map((file) => file.content),
      [contents["registry/blocks/example-helpers.ts"], contents["registry/blocks/Example.svelte"]],
    );
    assert.strictEqual("target" in doc.files[0], false);
  });

  it("rewrites Block Registry dependencies to absolute URLs and keeps upstream names bare", () => {
    const internalNames = new Set(["litespec-table-helpers", "litespec-status-badge"]);
    const doc = buildRegistryItem(
      exampleItem({
        registryDependencies: ["table", "button", "kbd", "litespec-table-helpers", "litespec-status-badge"],
      }),
      readContent,
      { internalNames, forVersion: "9.9.9" },
    );
    assert.deepStrictEqual(doc.registryDependencies, [
      "table",
      "button",
      "kbd",
      "https://litespec.dev/9.9.9/r/litespec-table-helpers.json",
      "https://litespec.dev/9.9.9/r/litespec-status-badge.json",
    ]);
  });

  it("uses the manifest version when rewriting without an explicit version", () => {
    const doc = buildRegistryItem(
      exampleItem({ registryDependencies: ["litespec-table-helpers", "button"] }),
      readContent,
      { internalNames: new Set(["litespec-table-helpers"]) },
    );
    assert.deepStrictEqual(doc.registryDependencies, [
      `${SITE_ORIGIN}/${version}/r/litespec-table-helpers.json`,
      "button",
    ]);
  });

  it("keeps dependency names as written when no internal names are given", () => {
    const item = exampleItem({ registryDependencies: ["litespec-table-helpers", "button"] });
    assert.deepStrictEqual(buildRegistryItem(item, readContent).registryDependencies, [
      "litespec-table-helpers",
      "button",
    ]);
    assert.deepStrictEqual(buildRegistryItem(item, readContent, {}).registryDependencies, [
      "litespec-table-helpers",
      "button",
    ]);
    assert.deepStrictEqual(
      buildRegistryItem(item, readContent, { internalNames: new Set() }).registryDependencies,
      ["litespec-table-helpers", "button"],
    );
  });

  it("fails when a named file cannot be read", () => {
    assert.throws(
      () => buildRegistryItem(exampleItem({ files: [{ path: "registry/blocks/Gone.svelte", type: "registry:block" }] }), readContent),
      /missing registry\/blocks\/Gone\.svelte/,
    );
  });
});

describe("resolveRegistryDependency", () => {
  const internalNames = new Set(["litespec-table-helpers", "litespec-status-badge"]);

  it("rewrites a Block Registry item name to its absolute document URL for the release", () => {
    assert.strictEqual(
      resolveRegistryDependency("litespec-table-helpers", internalNames, "9.9.9"),
      "https://litespec.dev/9.9.9/r/litespec-table-helpers.json",
    );
    assert.strictEqual(
      resolveRegistryDependency("litespec-status-badge", internalNames, "9.9.9"),
      `${SITE_ORIGIN}/9.9.9/r/litespec-status-badge.json`,
    );
  });

  it("defaults to the manifest version", () => {
    assert.strictEqual(
      resolveRegistryDependency("litespec-table-helpers", internalNames),
      `https://litespec.dev/${version}/r/litespec-table-helpers.json`,
    );
  });

  it("keeps upstream registry block names unchanged", () => {
    for (const dep of ["button", "table", "kbd", "checkbox", "dropdown-menu", "empty", "skeleton"]) {
      assert.strictEqual(resolveRegistryDependency(dep, internalNames, "9.9.9"), dep, dep);
    }
  });

  it("keeps an already-qualified URL unchanged", () => {
    const qualified = "https://litespec.dev/9.9.9/r/litespec-table-helpers.json";
    assert.strictEqual(resolveRegistryDependency(qualified, internalNames, "9.9.9"), qualified);
  });

  it("keeps every name unchanged for an empty set of internal names", () => {
    assert.strictEqual(resolveRegistryDependency("litespec-table-helpers", new Set(), "9.9.9"), "litespec-table-helpers");
    assert.strictEqual(resolveRegistryDependency("button", new Set(), "9.9.9"), "button");
  });
});

describe("registry URLs", () => {
  it("places item documents and the index under the version", () => {
    assert.strictEqual(registryItemUrl("litespec-data-table", "9.9.9"), "/9.9.9/r/litespec-data-table.json");
    assert.strictEqual(registryIndexUrl("9.9.9"), "/9.9.9/r/index.json");
  });
});

describe("buildRegistryIndex", () => {
  it("lists every item in order with its document URL", () => {
    const index = buildRegistryIndex(
      {
        name: "litespec",
        homepage: "https://litespec.dev",
        items: [exampleItem(), exampleItem({ name: "litespec-other", title: "Other" })],
      },
      "9.9.9",
    );
    assert.strictEqual(index.$schema, registryIndexSchema);
    assert.strictEqual(index.$schema, "https://shadcn-svelte.com/schema/registry.json");
    assert.strictEqual(index.name, "litespec");
    assert.strictEqual(index.homepage, "https://litespec.dev");
    assert.deepStrictEqual(index.items, [
      {
        name: "litespec-example",
        type: "registry:block",
        title: "Example",
        description: "An example item.",
        url: "/9.9.9/r/litespec-example.json",
      },
      {
        name: "litespec-other",
        type: "registry:block",
        title: "Other",
        description: "An example item.",
        url: "/9.9.9/r/litespec-other.json",
      },
    ]);
  });

  it("omits the homepage when the registry states none and accepts no items", () => {
    const index = buildRegistryIndex({ name: "litespec", items: [] }, "9.9.9");
    assert.strictEqual("homepage" in index, false);
    assert.deepStrictEqual(index.items, []);
  });
});

describe("parseRegistry", () => {
  const rawItem = (overrides: Record<string, unknown> = {}): Record<string, unknown> => ({
    name: "litespec-example",
    type: "registry:block",
    title: "Example",
    description: "An example item.",
    files: [{ path: "registry/blocks/Example.svelte", type: "registry:block" }],
    ...overrides,
  });
  const raw = (items: unknown[]): Record<string, unknown> => ({ name: "litespec", items });

  it("rejects duplicate item names", () => {
    assert.throws(() => parseRegistry(raw([rawItem(), rawItem()])), /duplicate item name "litespec-example"/);
  });

  it("rejects the reserved index name and names with a slash", () => {
    assert.throws(() => parseRegistry(raw([rawItem({ name: "index" })])), /cannot name a registry item URL/);
    assert.throws(() => parseRegistry(raw([rawItem({ name: "a/b" })])), /cannot name a registry item URL/);
  });

  it("rejects an item without a title and a dependency list that is not strings", () => {
    assert.throws(() => parseRegistry(raw([rawItem({ title: "" })])), /items\[0\]\.title/);
    assert.throws(() => parseRegistry(raw([rawItem({ dependencies: ["ok", 7] })])), /items\[0\]\.dependencies/);
  });

  it("rejects a file entry without a path and an absolute file path", () => {
    assert.throws(() => parseRegistry(raw([rawItem({ files: [{ type: "registry:block" }] })])), /items\[0\]\.files\[0\]\.path/);
    assert.throws(
      () => parseRegistry(raw([rawItem({ files: [{ path: "/etc/passwd", type: "registry:block" }] })])),
      /must be relative/,
    );
  });

  it("accepts an empty item list", () => {
    assert.deepStrictEqual(parseRegistry(raw([])).items, []);
  });
});

describe("resolveRegistryFile", () => {
  it("resolves a file inside the root and rejects escapes", () => {
    assert.strictEqual(
      resolveRegistryFile("registry/registry.json", "/repo"),
      path.join("/repo", "registry", "registry.json"),
    );
    assert.throws(() => resolveRegistryFile("../outside.txt", "/repo"), /escapes the repository root/);
    assert.throws(() => resolveRegistryFile("/etc/passwd", "/repo"), /escapes the repository root/);
  });
});

describe("the registry on disk", () => {
  it("publishes every item with its file contents inlined from disk", () => {
    const registry = loadRegistry();
    assert.ok(registry.items.length > 0, "registry/registry.json names no items");
    for (const item of registry.items) {
      const doc = loadRegistryItem(item.name);
      assert.ok(doc, item.name);
      assert.deepStrictEqual(
        doc.files.map((file) => [file.path, file.type, file.target ?? null]),
        item.files.map((file) => [file.path, file.type, file.target ?? null]),
        item.name,
      );
      for (const file of doc.files) {
        assert.strictEqual(file.content, fs.readFileSync(path.join(root, file.path), "utf8"), file.path);
      }
    }
    assert.strictEqual(loadRegistryItem("litespec-no-such-item"), undefined);
  });

  it("indexes the items on disk at their version URLs", () => {
    const registry = loadRegistry();
    const index = loadRegistryIndex();
    assert.strictEqual(index.name, registry.name);
    assert.deepStrictEqual(
      index.items.map((entry) => entry.url),
      registry.items.map((item) => `/${version}/r/${item.name}.json`),
    );
    assert.strictEqual(readRegistryFile("registry/registry.json"), fs.readFileSync(path.join(root, "registry/registry.json"), "utf8"));
  });

  it("rewrites Block Registry dependencies in real items to absolute URLs and keeps upstream names bare", () => {
    const dataTable = loadRegistryItem("litespec-data-table");
    assert.ok(dataTable, "litespec-data-table");
    assert.ok(
      dataTable.registryDependencies.includes(`https://litespec.dev/${version}/r/litespec-table-helpers.json`),
      dataTable.registryDependencies.join(", "),
    );
    assert.strictEqual(dataTable.registryDependencies.includes("litespec-table-helpers"), false);
    assert.strictEqual(dataTable.registryDependencies.includes("litespec-status-badge"), false);
    for (const dep of ["button", "checkbox", "dropdown-menu", "empty", "skeleton", "table"]) {
      assert.ok(dataTable.registryDependencies.includes(dep), dep);
    }

    const metricStrip = loadRegistryItem("litespec-metric-strip");
    assert.ok(metricStrip, "litespec-metric-strip");
    assert.ok(
      metricStrip.registryDependencies.includes(`https://litespec.dev/${version}/r/litespec-status-badge.json`),
      metricStrip.registryDependencies.join(", "),
    );
    assert.strictEqual(metricStrip.registryDependencies.includes("litespec-status-badge"), false);
    assert.ok(metricStrip.registryDependencies.includes("button"));
    assert.ok(metricStrip.registryDependencies.includes("popover"));

    const dataTableForVersion = loadRegistryItem("litespec-data-table", root, "9.9.9");
    assert.ok(dataTableForVersion, "litespec-data-table");
    assert.ok(
      dataTableForVersion.registryDependencies.includes("https://litespec.dev/9.9.9/r/litespec-table-helpers.json"),
      dataTableForVersion.registryDependencies.join(", "),
    );
  });

  it("rewrites every internal dependency on disk and keeps every other dependency as written", () => {
    const registry = loadRegistry();
    const internalNames = new Set(registry.items.map((entry) => entry.name));
    for (const item of registry.items) {
      const doc = loadRegistryItem(item.name);
      assert.ok(doc, item.name);
      assert.deepStrictEqual(
        doc.registryDependencies,
        (item.registryDependencies ?? []).map((dep) =>
          internalNames.has(dep) ? `${SITE_ORIGIN}/${version}/r/${dep}.json` : dep,
        ),
        item.name,
      );
    }
  });
});
