// The type declarations of the @litespec/eslint-plugin package. Layout comes
// from @litespec/ui-svelte, never from utilities, arbitrary values, or inline
// styles, so the recommended flat config applies each rule to the app files it
// covers. A consumer enables the set with one spread:
//
// import litespec from "@litespec/eslint-plugin";
// export default [...litespec.configs.recommended];
import type { ESLint, Linter } from "eslint";

/**
 * The plugin object: the layout rules with the recommended flat config array
 * beside them.
 */
declare const plugin: ESLint.Plugin & {
  configs: {
    recommended: Linter.Config[];
  };
};

export default plugin;
