// The litespec.dev site: static output built from the standard at the repository root.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { defineConfig } from "astro/config";
import { parse } from "yaml";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const { version } = parse(fs.readFileSync(path.join(root, "litespec.manifest.yaml"), "utf8"));

// Workers static assets read _redirects from the output root. Astro ignores route files
// that start with an underscore, so the build writes it once the pages exist.
// A release root has no page of its own: it opens the learn overview.
const latestRedirects = {
  name: "litespec-latest-redirects",
  hooks: {
    "astro:build:done": ({ dir }) => {
      fs.writeFileSync(new URL("_redirects", dir), `/latest  /${version}/learn/  302\n/latest/*  /${version}/:splat  302\n/${version}/  /${version}/learn/  301\n`);
      const registryBuild = path.join(root, "apps", "registry", "build");
      if (fs.existsSync(registryBuild)) {
        const dest = path.join(fileURLToPath(dir), version, "registry");
        fs.rmSync(dest, { recursive: true, force: true });
        fs.cpSync(registryBuild, dest, { recursive: true });
      }
    },
  },
};

export default defineConfig({
  site: "https://litespec.dev",
  output: "static",
  trailingSlash: "always",
  build: { format: "directory" },
  integrations: [latestRedirects],
});
