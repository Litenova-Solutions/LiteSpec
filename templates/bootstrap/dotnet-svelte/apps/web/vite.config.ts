import path from "node:path";
import { fileURLToPath } from "node:url";
import { svelte, vitePreprocess } from "@sveltejs/vite-plugin-svelte";
import { defineConfig, loadEnv } from "vite";

const rootDir = path.dirname(fileURLToPath(import.meta.url));

export default defineConfig(({ mode }) => {
  const backend = loadEnv(mode, ".", "").BACKEND_URL ?? "http://localhost:5005";
  return {
    plugins: [
      svelte({
        preprocess: vitePreprocess(),
      }),
    ],
    publicDir: "static",
    resolve: {
      alias: {
        "#lib": path.resolve(rootDir, "src/lib"),
      },
    },
    build: {
      target: "es2022",
    },
    server: {
      proxy: {
        "/api": backend,
        "/auth": backend,
      },
    },
  };
});
