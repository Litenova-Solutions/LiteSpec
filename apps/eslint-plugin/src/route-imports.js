// The route import refusal. A route composes the page type from
// @litespec/ui-svelte with data from the module entry points, so a file
// under src/routes imports only the page type package, the app module entry
// points, the SvelteKit app helpers, the generated navigation file, and the
// i18n dictionary.

import { fileNameOf } from "./class-text.js";

/**
 * Whether an import source names the i18n dictionary: the svelte-i18n
 * package or a module whose path names i18n.
 * @param {string} source the import source as written.
 * @returns {boolean} true for the i18n dictionary.
 */
function isI18nSource(source) {
  if (source === "svelte-i18n") {
    return true;
  }
  return /(^|\/)i18n(\.|$|\/)/.test(source);
}

/**
 * Whether a route file may import an import source.
 * @param {string} source the import source as written.
 * @returns {boolean} true for the page type package, a module entry point,
 * a SvelteKit app helper, the generated navigation file, or the i18n
 * dictionary.
 */
function isAllowedRouteImport(source) {
  if (source === "@litespec/ui-svelte" || source.startsWith("@litespec/ui-svelte/")) {
    return true;
  }
  if (source.startsWith("#lib/modules/")) {
    return true;
  }
  if (source.startsWith("$app/")) {
    return true;
  }
  if (source.includes("navigation.generated")) {
    return true;
  }
  return isI18nSource(source);
}

/**
 * Whether the file is a route file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file under src/routes.
 */
function isRouteFile(fileName) {
  return fileName.includes("src/routes/");
}

/** @type {import("eslint").Rule.RuleModule} */
const routeImports = {
  meta: {
    type: "problem",
    docs: {
      description: "Refuse route imports outside the page type package, module entry points, app helpers, generated navigation and i18n.",
    },
    messages: {
      disallowedImport:
        'Move "{{source}}" out of this route file. Routes import the page type from @litespec/ui-svelte, data from a #lib/modules/** entry point, navigation helpers from $app/*, and labels from the generated navigation file and the i18n dictionary.',
    },
    schema: [],
  },
  create(context) {
    if (!isRouteFile(fileNameOf(context))) {
      return {};
    }
    /**
     * @param {object} node the import or export node carrying a source.
     */
    function checkSource(node) {
      const source = node.source && node.source.value;
      if (typeof source !== "string" || isAllowedRouteImport(source)) {
        return;
      }
      context.report({ node: node.source, messageId: "disallowedImport", data: { source } });
    }
    return {
      ImportDeclaration: checkSource,
      ExportNamedDeclaration(node) {
        if (node.source) {
          checkSource(node);
        }
      },
      ExportAllDeclaration: checkSource,
    };
  },
};

export default routeImports;
