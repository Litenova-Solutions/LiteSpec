import adapter from "@sveltejs/adapter-static";
import { sveltekit } from "@sveltejs/kit/vite";
import { vitePreprocess } from "@sveltejs/vite-plugin-svelte";
import tailwindcss from "@tailwindcss/vite";
import { defineConfig } from "vite";

export default defineConfig({
  // The console is a single-page app behind sign-in, so every address falls
  // back to the app shell.
  plugins: [
    tailwindcss(),
    sveltekit({ adapter: adapter({ fallback: "index.html" }), preprocess: vitePreprocess() }),
  ],
  // The bundle uses top-level await, which Vite's default browser target
  // refuses; every browser the starter supports runs ES2022.
  build: {
    target: "es2022",
  },
});
