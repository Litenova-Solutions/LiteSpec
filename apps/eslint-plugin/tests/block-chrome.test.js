import { fileURLToPath } from "node:url";
import { describe, it } from "vitest";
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

const frame = (token, frameName) => ({
  messageId: "frame",
  data: { token, frame: frameName, name: "chrome-free-panel" },
});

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
});
