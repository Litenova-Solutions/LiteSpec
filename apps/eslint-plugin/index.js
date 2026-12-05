// The @litespec/eslint-plugin package. Layout comes from @litespec/ui-svelte,
// never from utilities, arbitrary values, or inline styles, so the
// recommended flat config applies each rule to the app files it covers. A
// consumer enables the set with one spread:
//
// import litespec from "@litespec/eslint-plugin";
// export default [...litespec.configs.recommended];

import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noArbitraryValues from "./src/no-arbitrary-values.js";
import noLayoutUtilities from "./src/no-layout-utilities.js";
import noRawColor from "./src/no-raw-color.js";
import noRawStyles from "./src/no-raw-styles.js";
import routeImports from "./src/route-imports.js";
import visualFilesOnlyDraw from "./src/visual-files-only-draw.js";

/**
 * @typedef {import("eslint").ESLint.Plugin} Plugin
 * @typedef {import("eslint").Linter.Config} FlatConfig
 */

const rules = {
  "no-layout-utilities": noLayoutUtilities,
  "no-arbitrary-values": noArbitraryValues,
  "no-raw-color": noRawColor,
  "no-raw-styles": noRawStyles,
  "route-imports": routeImports,
  "visual-files-only-draw": visualFilesOnlyDraw,
};

/** @type {Plugin} */
const plugin = {
  meta: { name: "@litespec/eslint-plugin" },
  rules,
};

/**
 * The flat config a Svelte frontend spreads into its own config. The first two
 * entries parse TypeScript Svelte components and TypeScript modules, so the
 * spread works on its own; each rule carries the app files it covers, and the
 * visual drawing files keep the arbitrary value and raw color bans.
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
    ignores: ["**/*.visual.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-layout-utilities": "error",
      "@litespec/no-raw-styles": "error",
    },
  },
  {
    files: ["src/**/*.svelte", "src/**/*.ts"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-arbitrary-values": "error",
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
  {
    files: ["**/*.visual.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/visual-files-only-draw": "error",
    },
  },
];

plugin.configs = { recommended };

export default plugin;
