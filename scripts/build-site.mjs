// Builds the UI Registry showcase with its preview base, then the site.
// The preview base comes from the manifest version, so the registry build
// and the site copy step agree on the versioned UI Registry path.
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const manifest = fs.readFileSync(path.join(root, "litespec.manifest.yaml"), "utf8");
const match = manifest.match(/^version:\s*["']?([^"'\s#]+)["']?/m);
if (!match) {
  throw new Error("litespec.manifest.yaml: no version line found.");
}
const version = match[1];

function run(args, env) {
  const result = spawnSync("pnpm", args, { cwd: root, env, stdio: "inherit" });
  if (result.error) throw result.error;
  if (result.status !== 0) {
    process.exit(result.status ?? 1);
  }
}

run(["--dir", "apps/registry", "build"], {
  ...process.env,
  PUBLIC_REGISTRY_BASE: `/${version}/ui-registry`,
});
run(["--dir", "apps/site", "build"], process.env);
