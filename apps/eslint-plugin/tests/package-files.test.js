import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";

// The packed tarball holds only the paths `files` lists, so every entry the
// manifest points a consumer at must sit under one of them, or the consumer
// installs a package whose import or types cannot resolve.
const manifest = JSON.parse(readFileSync(fileURLToPath(new URL("../package.json", import.meta.url)), "utf8"));

/** @param {string} entry */
const shipped = (entry) => {
  const path = entry.replace(/^\.\//, "");
  return manifest.files.some((listed) => path === listed || path.startsWith(`${listed}/`));
};

const entries = () => {
  const named = [manifest.main, manifest.types];
  for (const target of Object.values(manifest.exports)) {
    named.push(...(typeof target === "string" ? [target] : Object.values(target)));
  }
  return named.filter((entry) => typeof entry === "string");
};

describe("package files", () => {
  it("ships every entry the manifest names", () => {
    expect(entries().filter((entry) => !shipped(entry))).toEqual([]);
  });

  it("names the type declarations", () => {
    expect(manifest.types).toBe("./index.d.ts");
  });
});
