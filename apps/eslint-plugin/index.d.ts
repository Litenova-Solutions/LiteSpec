// The type declarations of the @litespec/eslint-plugin package. Raw colors
// live only in app.css, route files keep clean imports, assertions stay
// const, blocks carry no style element, scroll sideways only as keyboard
// regions, switch at the medium or large container width, dates never come
// from a date-only literal, lib folders stay closed, names stay specific,
// files stay within their line budget, and blocks never import module internals or
// routes, so the recommended flat config applies each rule to the app files
// it covers. A consumer enables the set with one spread:
//
// import litespec from "@litespec/eslint-plugin";
// export default [...litespec.configs.recommended];
// or with overrides: [...litespec.recommendedWith({ allowFiles: [...] })];
import type { ESLint, Linter } from "eslint";

export type LiteSpecConfigOverrides = {
  allowFiles?: string[];
  allow?: string[];
  ignores?: string[];
  rules?: Record<string, unknown>;
} & Record<string, unknown>;

/**
 * The plugin object: the lint rules with the recommended flat config array
 * beside them.
 */
declare const plugin: ESLint.Plugin & {
  configs: {
    recommended: Linter.Config[];
    createRecommendedConfig: (overrides?: LiteSpecConfigOverrides) => Linter.Config[];
    recommendedWith: (overrides?: LiteSpecConfigOverrides) => Linter.Config[];
  };
  createRecommendedConfig: (overrides?: LiteSpecConfigOverrides) => Linter.Config[];
  recommendedWith: (overrides?: LiteSpecConfigOverrides) => Linter.Config[];
};

export default plugin;
