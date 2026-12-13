// The route import refusal. A route composes upstream primitives, shared
// blocks, domain components, and app glue with data it reads through a
// module entry point, so a file under src/routes imports only those
// sources, the query cache library, the SvelteKit app helpers and
// generated route types, the generated contract files, the i18n
// dictionary, and stylesheets. A project may name further import sources in
// the `allow` option, matched exactly, when its own route depends on a module
// the rule cannot classify by path.

/**
 * The file name the rule runs on, with separators normalized.
 * @param {object} context the rule context of the file under lint.
 * @returns {string} the file name, or an empty string when unknown.
 */
function fileNameOf(context) {
  const name = context.physicalFilename ?? context.filename ?? "";
  return String(name).replace(/\\/g, "/");
}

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
 * @returns {boolean} true for a component, block, domain, or app module, a
 * module entry point (#lib/modules/<module>/index, with .ts or .js or no extension), the query cache
 * library, a SvelteKit app helper or the route's generated types, a
 * generated contract file, the i18n dictionary, or a stylesheet.
 */
function isAllowedRouteImport(source) {
  if (
    source.startsWith("#lib/components/ui/") ||
    source.startsWith("#lib/components/blocks/") ||
    source.startsWith("#lib/domain/") ||
    source.startsWith("#lib/app/")
  ) {
    return true;
  }
  if (/^#lib\/modules\/[^/]+\/index(\.(ts|js))?$/.test(source)) {
    return true;
  }
  if (
    source === "@tanstack/svelte-query" ||
    source === "svelte" ||
    source === "mode-watcher" ||
    source.startsWith("@lucide/svelte/")
  ) {
    return true;
  }
  if (source.startsWith("$app/") || source === "./$types") {
    return true;
  }
  if (source.endsWith(".css")) {
    return true;
  }
  if (source.includes(".generated")) {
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
      description:
        "Refuse route imports outside components, blocks, domain, app glue, module entry points, the query cache, SvelteKit helpers and route types, generated contracts, i18n and stylesheets.",
    },
    messages: {
      disallowedImport:
        'Move "{{source}}" out of this route file. Routes import components from #lib/components/ui/ and #lib/components/blocks/, domain components from #lib/domain/, app glue from #lib/app/, data from a #lib/modules/<module>/index.ts entry point, the query cache from @tanstack/svelte-query, helpers from $app/* and types from ./$types, labels from the generated contract files and the i18n dictionary, and stylesheets.',
    },
    schema: [
      {
        type: "object",
        properties: {
          allow: { type: "array", items: { type: "string" }, uniqueItems: true },
        },
        additionalProperties: false,
      },
    ],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (!isRouteFile(fileName)) {
      return {};
    }
    const allowed = new Set(context.options[0]?.allow ?? []);
    /**
     * @param {object} node the import or export node carrying a source.
     */
    function checkSource(node) {
      const source = node.source && node.source.value;
      if (typeof source !== "string" || allowed.has(source) || isAllowedRouteImport(source)) {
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
