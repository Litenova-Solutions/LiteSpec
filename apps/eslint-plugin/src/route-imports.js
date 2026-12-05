// The route import refusal. A route composes the page type from
// @litespec/ui-svelte with data it reads back from the query cache, so a
// file under src/routes imports only the page type package, the app module
// entry points, the query cache library, the SvelteKit app helpers and
// generated route types, the generated navigation and records files, the
// i18n dictionary, and stylesheets. A layout file hosts the app frame, so it
// may also import the frame code under #lib/app/.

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
 * @returns {boolean} true for the page type package, a module entry point
 * (#lib/modules/<module>/index.ts), the query cache library, a SvelteKit app
 * helper or the route's generated types, the generated navigation or records
 * file, the i18n dictionary, or a stylesheet.
 */
function isAllowedRouteImport(source) {
  if (source === "@litespec/ui-svelte" || source.startsWith("@litespec/ui-svelte/")) {
    return true;
  }
  if (/^#lib\/modules\/[^/]+\/index(\.ts)?$/.test(source)) {
    return true;
  }
  if (source === "@tanstack/svelte-query") {
    return true;
  }
  if (source.startsWith("$app/") || source === "./$types") {
    return true;
  }
  if (source.endsWith(".css")) {
    return true;
  }
  if (source.includes("navigation.generated") || /(^|\/)litespec-records(\.ts)?$/.test(source)) {
    return true;
  }
  return isI18nSource(source);
}

/**
 * Whether a layout file may import an import source: everything a route may
 * import, plus the frame code under #lib/app/.
 * @param {string} source the import source as written.
 * @returns {boolean} true for a route import or a frame module.
 */
function isAllowedLayoutImport(source) {
  return isAllowedRouteImport(source) || source.startsWith("#lib/app/");
}

/**
 * Whether the file is a SvelteKit layout file (+layout.svelte, +layout.ts,
 * +layout.server.ts), which hosts the app frame and draws no screen.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a layout file.
 */
function isLayoutFile(fileName) {
  return /(^|\/)\+layout(\.server)?\.(svelte|ts|js)$/.test(fileName);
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
      description: "Refuse route imports outside the page type package, module entry points, the query cache, SvelteKit helpers and route types, generated navigation and records, i18n and stylesheets.",
    },
    messages: {
      disallowedImport:
        'Move "{{source}}" out of this route file. Routes import the page type from @litespec/ui-svelte, data from a #lib/modules/<module>/index.ts entry point, the query cache from @tanstack/svelte-query, helpers from $app/* and types from ./$types, labels from the generated navigation file and the i18n dictionary, the screen mark type from the generated records file, and stylesheets.',
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (!isRouteFile(fileName)) {
      return {};
    }
    const allowed = isLayoutFile(fileName) ? isAllowedLayoutImport : isAllowedRouteImport;
    /**
     * @param {object} node the import or export node carrying a source.
     */
    function checkSource(node) {
      const source = node.source && node.source.value;
      if (typeof source !== "string" || allowed(source)) {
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
