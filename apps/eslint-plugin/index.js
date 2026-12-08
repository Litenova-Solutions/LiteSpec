// The @litespec/eslint-plugin package. Raw colors live only in app.css and
// route files import only components, domain pieces, app glue, module entry
// points, and generated contracts, so the recommended flat config applies
// each rule to the app files it covers. A consumer enables the set with one
// spread:
//
// import litespec from "@litespec/eslint-plugin";
// export default [...litespec.configs.recommended];

import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noRawColor from "./src/no-raw-color.js";
import routeImports from "./src/route-imports.js";

/**
 * @typedef {import("eslint").ESLint.Plugin} Plugin
 * @typedef {import("eslint").Linter.Config} FlatConfig
 */

const rules = {
  "no-raw-color": noRawColor,
  "route-imports": routeImports,
};

/** @type {Plugin} */
const plugin = {
  meta: { name: "@litespec/eslint-plugin" },
  rules,
};

/**
 * The flat config a Svelte frontend spreads into its own config. The first two
 * entries parse TypeScript Svelte components and TypeScript modules, so the
 * spread works on its own; the raw color ban covers every app file except
 * app.css, and the route import ban covers every file under src/routes.
 * @type {FlatConfig[]}
 */
const recommended = [
  {
    files: ["src/**/*.svelte"],
    languageOptions: {
      parser: svelteParser,
      parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
    },
  },
  {
    files: ["src/**/*.ts"],
    languageOptions: { parser: tseslint.parser },
  },
  {
    files: ["src/**/*.svelte", "src/**/*.ts"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-raw-color": "error",
    },
  },
  {
    files: ["src/routes/**"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/route-imports": "error",
    },
  },
];

plugin.configs = { recommended };

export default plugin;
