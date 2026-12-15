// The @litespec/eslint-plugin package. Raw colors live only in app.css,
// route files import only components, product pieces, screen slices, app
// glue, module entry points, and generated contracts, assertions stay
// const, blocks and product components carry no style element, pair
// sideways scroll with hidden
// vertical overflow or a keyboard region, switch layout at the medium or
// large container width, set no
// spacing, sizing, typography, color, border, radius, shadow, arbitrary
// value or inline style in a route, render the page
// template a screen names, keep direction classes logical, never take dates
// from a date-only literal, blocks never import module internals or
// routes, reads go through the generated client with its query keys,
// state derives instead of syncing in effects, forms build on the shared
// creator, refusals dispatch with a fallback, gated screens check their
// permission, module readers enter through entry points, and route
// scripts stay thin, so the recommended flat config applies each rule to the app files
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
import exhaustiveRefusalHandling from "./src/exhaustive-refusal-handling.js";
import moduleEntryImports from "./src/module-entry-imports.js";
import noLegacySvelteStores from "./src/no-legacy-svelte-stores.js";
import noManualQueryKeys from "./src/no-manual-query-keys.js";
import noRawFetch from "./src/no-raw-fetch.js";
import noStateSyncEffect from "./src/no-state-sync-effect.js";
import routeImports from "./src/route-imports.js";
import routeLayoutVocabulary from "./src/route-layout-vocabulary.js";
import routePermissionGate from "./src/route-permission-gate.js";
import routeTemplate from "./src/route-template.js";
import thinRouteScript from "./src/thin-route-script.js";
import useSharedFormCreator from "./src/use-shared-form-creator.js";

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
  "no-raw-fetch": noRawFetch,
  "no-manual-query-keys": noManualQueryKeys,
  "no-legacy-svelte-stores": noLegacySvelteStores,
  "no-state-sync-effect": noStateSyncEffect,
  "module-entry-imports": moduleEntryImports,
  "use-shared-form-creator": useSharedFormCreator,
  "exhaustive-refusal-handling": exhaustiveRefusalHandling,
  "route-permission-gate": routePermissionGate,
  "thin-route-script": thinRouteScript,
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
 * assertions in routes, modules, product components, and screens, the
 * block rules and the logical direction rule in reusable blocks, and the
 * style element, unpaired overflow-x, small-container and
 * logical-direction rules in product components, so moving those forms
 * into src/lib/components/product/ does not escape them. The layout
 * vocabulary rule applies only to route files: a product component may
 * style itself with semantic tokens and Tailwind utilities. Generated
 * contracts and the app API client keep their assertions. The coding
 * discipline rules refuse raw fetch outside transport glue, hand-written
 * query keys, legacy stores, state-sync effects, imports past a module
 * entry point, forms beside the shared creator, refusal dispatches with
 * no fallback, ungated permission screens, and thick route scripts, each
 * on the files it covers. Generated contracts keep their keys.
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
    files: ["src/routes/**", "src/lib/modules/**", "src/lib/components/product/**", "src/lib/screens/**"],
    ignores: ["**/*.generated.ts", "src/lib/app/api/**"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-non-const-assertions": "error",
    },
  },
  {
    files: ["src/routes/**", "src/lib/components/blocks/**", "src/lib/components/product/**/*.svelte", "src/lib/screens/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-style-element": "error",
    },
  },
  {
    files: ["src/lib/components/blocks/**", "src/lib/components/product/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-unpaired-overflow-x": "error",
    },
  },
  {
    files: ["src/lib/components/blocks/**", "src/lib/components/product/**/*.svelte"],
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
    files: ["src/lib/components/blocks/**", "src/lib/components/product/**/*.svelte"],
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
  {
    files: ["src/**/*.svelte", "src/**/*.ts"],
    ignores: ["src/lib/app/api/**", "**/*.gen.ts"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-raw-fetch": "error",
    },
  },
  {
    files: ["src/routes/**", "src/lib/screens/**", "src/lib/modules/**"],
    ignores: ["**/*.generated.ts"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-manual-query-keys": "error",
    },
  },
  {
    files: ["src/**/*.svelte", "src/**/*.ts"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-legacy-svelte-stores": "error",
    },
  },
  {
    files: ["src/**/*.svelte", "src/**/*.svelte.ts"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/no-state-sync-effect": "error",
    },
  },
  {
    files: ["src/lib/modules/**", "src/lib/screens/**"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/module-entry-imports": "error",
    },
  },
  {
    files: ["src/routes/**/*.svelte", "src/lib/screens/**/*.svelte", "src/lib/modules/**/*.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/use-shared-form-creator": "error",
    },
  },
  {
    files: ["src/routes/**", "src/lib/screens/**", "src/lib/modules/**"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/exhaustive-refusal-handling": "error",
    },
  },
  {
    files: ["src/routes/**/*.svelte", "src/lib/screens/**/*.svelte", "src/lib/modules/**/screens/**"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/route-permission-gate": "error",
    },
  },
  {
    files: ["src/routes/**/+page.svelte"],
    plugins: { "@litespec": plugin },
    rules: {
      "@litespec/thin-route-script": "error",
    },
  },
];

plugin.configs = { recommended };

export default plugin;
