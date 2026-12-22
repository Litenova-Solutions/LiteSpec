#!/usr/bin/env node
import { existsSync, readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const pluginDir = path.resolve(scriptDir, "..");
const metaPath = path.resolve(pluginDir, "src", "block-chrome-meta.json");

function findRegistry() {
  let dir = scriptDir;
  for (;;) {
    const candidate = path.join(dir, "registry", "registry.json");
    if (existsSync(candidate)) return candidate;
    const parent = path.dirname(dir);
    if (parent === dir) break;
    dir = parent;
  }
  const fallback = path.resolve(pluginDir, "..", "..", "registry", "registry.json");
  if (existsSync(fallback)) return fallback;
  throw new Error("registry/registry.json not found");
}

const registry = JSON.parse(readFileSync(findRegistry(), "utf8"));
const derived = {};
for (const item of registry.items ?? []) {
  for (const file of item.files ?? []) {
    const filePath = file.target || file.path;
    if (!filePath || !String(filePath).endsWith(".svelte")) continue;
    const baseName = String(filePath).split("/").pop();
    derived[baseName] = {
      name: item.name,
      ownsChrome: item.meta?.ownsChrome === true,
    };
  }
}
const sorted = {};
for (const key of Object.keys(derived).sort()) sorted[key] = derived[key];
const next = `${JSON.stringify(sorted, null, 2)}\n`;
const check = process.argv.includes("--check");

if (check) {
  const current = readFileSync(metaPath, "utf8");
  if (current !== next) {
    process.stderr.write("block-chrome-meta.json is out of date. Run npm run sync:meta.\n");
    process.exit(1);
  }
  process.stdout.write("block-chrome-meta.json is up to date.\n");
} else {
  writeFileSync(metaPath, next);
  process.stdout.write(`Wrote ${metaPath}\n`);
}
