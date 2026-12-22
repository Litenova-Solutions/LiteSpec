import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";

const here = path.dirname(fileURLToPath(import.meta.url));
const metaPath = path.resolve(here, "../src/block-chrome-meta.json");
const registryPath = path.resolve(here, "../../../registry/registry.json");

describe("block-chrome-meta parity", () => {
  it("matches registry/registry.json", () => {
    const registry = JSON.parse(fs.readFileSync(registryPath, "utf8"));
    const derived = {};
    for (const item of registry.items ?? []) {
      for (const file of item.files ?? []) {
        const filePath = file.target || file.path;
        if (!filePath || !String(filePath).endsWith(".svelte")) continue;
        const baseName = String(filePath).split("/").pop();
        derived[baseName] = { name: item.name, ownsChrome: item.meta?.ownsChrome === true };
      }
    }
    const sorted = {};
    for (const key of Object.keys(derived).sort()) sorted[key] = derived[key];
    const expected = `${JSON.stringify(sorted, null, 2)}\n`;
    const actual = fs.readFileSync(metaPath, "utf8");
    expect(actual).toBe(expected);
  });
});
