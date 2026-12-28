// Tests for the page and selection index reader: heading slugs, docs completeness,
// stacks, extensions, layers, selections, and executable rule URL helpers.
import { describe, it } from "node:test";
import assert from "node:assert";
import fs from "node:fs";
import path from "node:path";
import {
  appliedPages,
  backendStacks,
  extensionStack,
  frontendStacks,
  layers,
  manifest,
  pageByPath,
  pages,
  root,
  ruleRawUrl,
  ruleUrl,
  rulesJsonUrl,
  rulesUrl,
  selectionKey,
  selectionLayers,
  selections,
  slug,
  version,
} from "./spec.ts";

describe("slug", () => {
  it("normalizes headings, inline code, punctuation, and explicit anchor suffixes", () => {
    assert.strictEqual(slug("Domain Layer"), "domain-layer");
    assert.strictEqual(slug("`AggregateRoot<TId>` Purity"), "aggregateroottid-purity");
    assert.strictEqual(slug("One Path / Two Parts {#custom-id}"), "one-path-two-parts");
    assert.strictEqual(slug("  Multiple   Spaces & Symbols!  "), "multiple-spaces-symbols");
  });
});

/** Every Markdown file under docs/, relative to the repository root. */
function docsFiles(dir: string): string[] {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) return docsFiles(full);
    return entry.name.endsWith(".md") ? [path.relative(root, full).split(path.sep).join("/")] : [];
  });
}

describe("page index", () => {
  it("lists every docs page exactly once", () => {
    const onDisk = docsFiles(path.join(root, "docs")).sort();
    const indexed = pages.map((page) => page.file).sort();
    assert.deepStrictEqual(indexed, onDisk);
  });

  it("gives every page a title, a docs path, and pageByPath lookup", () => {
    for (const page of pages) {
      assert.ok(page.title.length > 0, page.file);
      assert.strictEqual(page.file, `docs/${page.path}.md`, page.file);
      assert.strictEqual(page.area, page.path.split("/")[0], page.file);
      assert.strictEqual(pageByPath(page.path), page, page.path);
    }
  });

  it("lists every stack and extension the manifest ships", () => {
    assert.deepStrictEqual([...backendStacks, ...frontendStacks].sort(), Object.keys(manifest.stacks).sort());
    for (const id of Object.keys(manifest.extensions)) {
      const owner = extensionStack(id);
      assert.ok(owner === null || owner in manifest.stacks, `${id} supports ${owner}`);
      assert.ok(layers().some((layer) => layer.key === `ext/${id}`), `no layer for extension ${id}`);
    }
  });

  it("exposes versioned rule explorer and rule endpoint URLs", () => {
    assert.strictEqual(rulesUrl(), `/${version}/rules/`);
    assert.strictEqual(rulesJsonUrl(), `/${version}/rules.json`);
    assert.strictEqual(ruleUrl("LS2104"), `/${version}/rules/ls2104/`);
    assert.strictEqual(ruleRawUrl("LS2104"), `/${version}/rules/ls2104.md`);
  });

  it("names only indexed pages and layers in every selection", () => {
    const files = new Set(pages.map((page) => page.file));
    const keys = new Set(layers().map((layer) => layer.key));
    for (const selection of selections()) {
      assert.strictEqual(selectionKey(selection), [selection.shape, ...selection.stacks].join("."));
      for (const file of appliedPages(selection)) assert.ok(files.has(file), `${selectionKey(selection)} applies ${file}`);
      for (const key of selectionLayers(selection)) assert.ok(keys.has(key), `${selectionKey(selection)} lists layer ${key}`);
    }
  });
});
