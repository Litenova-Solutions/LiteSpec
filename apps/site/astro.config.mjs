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
// A release root has no page of its own: it opens the Start overview.
const latestRedirects = {
  name: "litespec-latest-redirects",
  hooks: {
    "astro:build:done": ({ dir }) => {
      fs.writeFileSync(new URL("_redirects", dir), `/latest  /${version}/start/overview/  302\n/latest/*  /${version}/:splat  302\n/${version}/  /${version}/start/overview/  301\n`);
      const registryBuild = path.join(root, "apps", "registry", "build");
      const dest = path.join(fileURLToPath(dir), version, "ui-registry");
      // Copy only the preview engine output built from apps/registry. Astro
      // owns the UI Registry index and preview pages at this destination, so
      // copying the whole showcase build would overwrite them.
      for (const name of ["preview", "_app"]) {
        const source = path.join(registryBuild, name);
        if (!fs.existsSync(source)) {
          throw new Error(
            `The UI Registry showcase build is missing ${source}. Run pnpm run build:site, or build apps/registry with PUBLIC_REGISTRY_BASE=/${version}/ui-registry first.`,
          );
        }
        const target = path.join(dest, name);
        fs.mkdirSync(target, { recursive: true });
        fs.cpSync(source, target, { recursive: true });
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
