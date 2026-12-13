import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import blockChrome from "../src/block-chrome.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

// The fixture repository: its registry/registry.json holds three items, one
// that owns no chrome, one that owns its chrome, and one with no contract.
const fixtureRoot = fileURLToPath(new URL("./fixtures/chrome/", import.meta.url));
const registryPath = `${fixtureRoot}registry/registry.json`;
const options = [{ registryPath }];
const freePanel = `${fixtureRoot}registry/blocks/chrome-free-panel.svelte`;
const ownerScroller = `${fixtureRoot}registry/blocks/chrome-owner-scroller.svelte`;
const noContract = `${fixtureRoot}registry/blocks/chrome-no-contract.svelte`;

const frame = (token, frameName, name = "chrome-free-panel") => ({
  messageId: "frame",
  data: { token, frame: frameName, name },
});

// A consumer-shaped path outside every repository that holds a
// registry/registry.json, so walking up from it finds no registry file.
const consumerRoot = path.join(tmpdir(), "litespec-block-chrome-consumer");
const consumerFile = (name) => path.join(consumerRoot, "src/lib/components/blocks", name);

describe("block-chrome", () => {
  it("allows a root without a frame, an item that owns its chrome, and items with no contract", () => {
    ruleTester.run("block-chrome", blockChrome, {
      valid: [
        { code: `<div class="flex gap-2 bg-card">A</div>`, filename: freePanel, languageOptions: svelte, options },
        { code: `<div class="border-input">A</div>`, filename: freePanel, languageOptions: svelte, options },
        { code: `<div class="border-0">A</div>`, filename: freePanel, languageOptions: svelte, options },
        { code: `<div class="flex"><span class="border shadow-sm">A</span></div>`, filename: freePanel, languageOptions: svelte, options },
        { code: `<div class="border shadow-sm rounded-md bg-card">A</div>`, filename: ownerScroller, languageOptions: svelte, options },
        { code: `<div class="border">A</div>`, filename: noContract, languageOptions: svelte, options },
        { code: `<div class="border">A</div>`, filename: `${fixtureRoot}registry/blocks/not-listed.svelte`, languageOptions: svelte, options },
        { code: `<div class="border">A</div>`, filename: freePanel, languageOptions: svelte, options: [{ registryPath: `${fixtureRoot}missing/registry.json` }] },
        { code: `<div class="border">A</div>`, filename: "src/routes/expenses/+page.svelte", languageOptions: svelte, options },
      ],
      invalid: [],
    });
  });

  it("reports a border, a shadow, a ring and a rounded card background on the root of an item that owns no chrome", () => {
    ruleTester.run("block-chrome", blockChrome, {
      valid: [],
      invalid: [
        {
          code: `<div class="border border-t shadow-sm ring-2">A</div>`,
          filename: freePanel,
          languageOptions: svelte,
          options,
          errors: [frame("border", "a border"), frame("border-t", "a border"), frame("shadow-sm", "a shadow"), frame("ring-2", "a ring")],
        },
        {
          code: `<div class="bg-card rounded-lg">A</div>`,
          filename: freePanel,
          languageOptions: svelte,
          options,
          errors: [frame("bg-card", "a card background on a rounded root")],
        },
        {
          code: `<div class="md:border">A</div>`,
          filename: freePanel,
          languageOptions: svelte,
          options,
          errors: [frame("md:border", "a border")],
        },
      ],
    });
  });

  it("finds the registry by walking up from the linted file when no option is given", () => {
    ruleTester.run("block-chrome", blockChrome, {
      valid: [],
      invalid: [
        {
          code: `<div class="shadow-md">A</div>`,
          filename: freePanel,
          languageOptions: svelte,
          errors: [frame("shadow-md", "a shadow")],
        },
      ],
    });
  });

  it("checks a consumer block file from the bundled metadata map when no registry is on disk", () => {
    ruleTester.run("block-chrome", blockChrome, {
      valid: [
        { code: `<div class="border shadow-sm rounded-md bg-card">A</div>`, filename: consumerFile("DataTable.svelte"), languageOptions: svelte },
        { code: `<div class="border">A</div>`, filename: consumerFile("UnknownBlock.svelte"), languageOptions: svelte },
        { code: `<div class="flex">A</div>`, filename: consumerFile("ListPage.svelte"), languageOptions: svelte },
        { code: `<div class="border">A</div>`, filename: consumerFile("ListPage.svelte"), languageOptions: svelte, options: [{ registryPath: path.join(consumerRoot, "missing/registry.json") }] },
      ],
      invalid: [
        {
          code: `<div class="border">A</div>`,
          filename: consumerFile("ListPage.svelte"),
          languageOptions: svelte,
          errors: [frame("border", "a border", "litespec-list-page")],
        },
        {
          code: `<div class="bg-card rounded-lg">A</div>`,
          filename: consumerFile("AuthPage.svelte"),
          languageOptions: svelte,
          errors: [frame("bg-card", "a card background on a rounded root", "litespec-auth-page")],
        },
      ],
    });
  });

  it("matches a registry item by file target and by file name, and lets an explicit registryPath override the bundled map", () => {
    const root = mkdtempSync(path.join(tmpdir(), "litespec-block-chrome-registry-"));
    try {
      mkdirSync(path.join(root, "registry"), { recursive: true });
      writeFileSync(
        path.join(root, "registry/registry.json"),
        JSON.stringify({
          items: [
            {
              name: "target-matched-panel",
              files: [{ path: "registry/blocks/TargetMatchedPanel.svelte", target: "src/lib/components/blocks/TargetMatchedPanel.svelte" }],
              meta: { ownsChrome: false },
            },
            {
              name: "override-owner-panel",
              files: [{ path: "registry/blocks/ListPage.svelte", target: "src/lib/components/blocks/ListPage.svelte" }],
              meta: { ownsChrome: true },
            },
          ],
        }),
      );
      const targetRegistry = [{ registryPath: path.join(root, "registry/registry.json") }];
      ruleTester.run("block-chrome", blockChrome, {
        valid: [
          { code: `<div class="border">A</div>`, filename: path.join(root, "src/lib/components/blocks/ListPage.svelte"), languageOptions: svelte, options: targetRegistry },
        ],
        invalid: [
          {
            code: `<div class="shadow-sm">A</div>`,
            filename: path.join(root, "src/lib/components/blocks/TargetMatchedPanel.svelte"),
            languageOptions: svelte,
            options: targetRegistry,
            errors: [frame("shadow-sm", "a shadow", "target-matched-panel")],
          },
          {
            code: `<div class="ring-1">A</div>`,
            filename: path.join(root, "src/lib/components/blocks/nested/TargetMatchedPanel.svelte"),
            languageOptions: svelte,
            options: targetRegistry,
            errors: [frame("ring-1", "a ring", "target-matched-panel")],
          },
        ],
      });
    } finally {
      rmSync(root, { recursive: true, force: true });
    }
  });

  it("fires on a snippet-bearing block with a single chrome root in repo and consumer paths, and spares a clean root", () => {
    ruleTester.run("block-chrome", blockChrome, {
      valid: [
        {
          code: `{#snippet body()}<p class="border shadow-sm">x</p>{/snippet}<div class="flex">A</div>`,
          filename: freePanel,
          languageOptions: svelte,
          options,
        },
        {
          code: `{#snippet body()}<p class="border">x</p>{/snippet}`,
          filename: freePanel,
          languageOptions: svelte,
          options,
        },
        {
          code: `{#snippet body()}<p class="border">x</p>{/snippet}<div class="flex">A</div>`,
          filename: consumerFile("ListPage.svelte"),
          languageOptions: svelte,
        },
        {
          code: `{#snippet body()}<p>x</p>{/snippet}<div class="border shadow-sm rounded-md bg-card">A</div>`,
          filename: consumerFile("DataTable.svelte"),
          languageOptions: svelte,
        },
        {
          code: `{#snippet body()}<p>x</p>{/snippet}<div class="border">A</div>`,
          filename: ownerScroller,
          languageOptions: svelte,
          options,
        },
      ],
      invalid: [
        {
          code: `{#snippet header()}<h2>T</h2>{/snippet}{#snippet body()}<p class="border">x</p>{/snippet}<section class="border shadow-sm">A</section>`,
          filename: freePanel,
          languageOptions: svelte,
          options,
          errors: [frame("border", "a border"), frame("shadow-sm", "a shadow")],
        },
        {
          code: `<div class="border">A</div>{#snippet body()}<p class="shadow-sm">x</p>{/snippet}`,
          filename: freePanel,
          languageOptions: svelte,
          options,
          errors: [frame("border", "a border")],
        },
        {
          code: `{#snippet body()}<p>x</p>{/snippet}<div class="ring-2">A</div>`,
          filename: freePanel,
          languageOptions: svelte,
          errors: [frame("ring-2", "a ring")],
        },
        {
          code: `{#snippet header()}<h2>T</h2>{/snippet}{#snippet body()}<p class="border">x</p>{/snippet}<div class="border">A</div>`,
          filename: consumerFile("ListPage.svelte"),
          languageOptions: svelte,
          errors: [frame("border", "a border", "litespec-list-page")],
        },
        {
          code: `<div class="bg-card rounded-lg">A</div>{#snippet body()}<p>x</p>{/snippet}`,
          filename: consumerFile("FormPage.svelte"),
          languageOptions: svelte,
          errors: [frame("bg-card", "a card background on a rounded root", "litespec-form-page")],
        },
      ],
    });
  });

  it("bundles a metadata entry with a name and a boolean ownsChrome for every mapped block file", () => {
    const meta = JSON.parse(readFileSync(new URL("../src/block-chrome-meta.json", import.meta.url), "utf8"));
    expect(meta["DataTable.svelte"]).toEqual({ name: "litespec-data-table", ownsChrome: true });
    expect(meta["ListPage.svelte"]).toEqual({ name: "litespec-list-page", ownsChrome: false });
    expect(Object.keys(meta).length).toBeGreaterThan(0);
    for (const [fileName, entry] of Object.entries(meta)) {
      expect(fileName.endsWith(".svelte")).toBe(true);
      expect(Object.keys(entry).sort()).toEqual(["name", "ownsChrome"]);
      expect(typeof entry.name).toBe("string");
      expect(entry.name).not.toBe("");
      expect(typeof entry.ownsChrome).toBe("boolean");
    }
  });
});
