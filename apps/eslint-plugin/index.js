// The @litespec/eslint-plugin package. Raw colors live only in app.css,
// route files import only components, domain pieces, app glue, module entry
// points, and generated contracts, assertions stay const, blocks and domain
// components carry no style element, pair sideways scroll with hidden
// vertical overflow or a keyboard region, switch layout at the medium or
// large container width, set no
// spacing, sizing, typography, color, border, radius, shadow, arbitrary
// value or inline style in a route, render the page
// template a screen names, keep direction classes logical, never take dates
// from a date-only literal, and blocks never import module internals or
// routes, so the recommended flat config applies each rule to the app files
// it covers. A consumer enables the set with one spread:
//
// import litespec from "@litespec/eslint-plugin";
// export default [...litespec.configs.recommended];

import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import blockChrome from "./src/block-chrome.js";
import blockImports from "./src/block-imports.js";
import logicalDirection from "./src/logical-direction.js";
import noBlockOuterMargin from "./src/no-block-outer-margin.js";
import noIsoDateConstructor from "./src/no-iso-date-constructor.js";
import noNonConstAssertions from "./src/no-non-const-assertions.js";
import noRawColor from "./src/no-raw-color.js";
import noSmContainerInBlocks from "./src/no-sm-container-in-blocks.js";
import noStyleElement from "./src/no-style-element.js";
import noUnpairedOverflowX from "./src/no-unpaired-overflow-x.js";
import routeImports from "./src/route-imports.js";
import routeLayoutVocabulary from "./src/route-layout-vocabulary.js";
import routeTemplate from "./src/route-template.js";

/**
 * @typedef {import("eslint").ESLint.Plugin} Plugin
 * @typedef {import("eslint").Linter.Config} FlatConfig
 */

const rules = {
  "no-raw-color": noRawColor,
  "route-imports": routeImports,
  "no-non-const-assertions": noNonConstAssertions,
  "no-style-element": noStyleElement,
  "no-unpaired-overflow-x": noUnpairedOverflowX,
  "no-sm-container-in-blocks": noSmContainerInBlocks,
  "no-iso-date-constructor": noIsoDateConstructor,
  "block-imports": blockImports,
  "logical-direction": logicalDirection,
  "route-layout-vocabulary": routeLayoutVocabulary,
  "route-template": routeTemplate,
  "no-block-outer-margin": noBlockOuterMargin,
  "block-chrome": blockChrome,
};

/** @type {Plugin} */
const plugin = {
  meta: { name: "@litespec/eslint-plugin" },
  rules,
};

/**
 * The flat config a Svelte frontend spreads into its own config. The first
 * two entries parse TypeScript Svelte components and TypeScript modules, so
 * the spread works on its own. Each rule then applies only to the files it
 * covers: raw colors and date-only constructor strings are refused in every
 * app file, route imports and style elements in route files, non-const
 * assertions in routes, modules, and domain files, the block rules and the
 * logical direction rule in reusable blocks, and the style element,
 * unpaired overflow-x, small-container and logical-direction rules in
 * domain components, so moving those forms into src/lib/domain/ does not
 * escape them. The layout vocabulary rule applies only to route files: a
 * domain component may style itself with semantic tokens and Tailwind
 * utilities. Generated contracts and the app API client keep their
 * assertions.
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
  {
    files: ["src/routes/**", "src/lib/modules/**", "src/lib/domain/**"],
    ignores: ["**/*.generated.ts", "src/lib/app/api/**"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-non-const-assertions": "error",
    },
  },
  {
    files: ["src/routes/**", "src/lib/components/blocks/**", "src/lib/domain/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-style-element": "error",
    },
  },
  {
    files: ["src/lib/components/blocks/**", "src/lib/domain/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-unpaired-overflow-x": "error",
    },
  },
  {
    files: ["src/lib/components/blocks/**", "src/lib/domain/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-sm-container-in-blocks": "error",
    },
  },
  {
    files: ["src/**/*.svelte", "src/**/*.ts"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-iso-date-constructor": "error",
    },
  },
  {
    files: ["src/lib/components/blocks/**"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/block-imports": "error",
    },
  },
  {
    files: ["src/lib/components/blocks/**", "src/lib/domain/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/logical-direction": "error",
    },
  },
  {
    files: ["src/routes/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/route-layout-vocabulary": "error",
    },
  },
  {
    files: ["src/lib/components/blocks/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-block-outer-margin": "error",
      "@litespec/block-chrome": "error",
    },
  },
  {
    files: ["src/routes/**/+page.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/route-template": "error",
    },
  },
];

plugin.configs = { recommended };

export default plugin;
