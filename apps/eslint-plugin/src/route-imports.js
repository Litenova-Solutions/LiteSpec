// The route import refusal. A route composes upstream primitives, shared
// blocks, product components, screen slices, and app glue with data it reads through a
// module entry point, so a file under src/routes imports only those
// sources, the query cache library, the SvelteKit app helpers including
// `@sveltejs/kit` and generated route types, the generated contract files,
// the i18n dictionary, and stylesheets. A dynamic `import()` with a static
// string source is checked the same way. App glue under `#lib/app/` is
// allowed in route files, except `#lib/app/api/`, which no page file
// (`+page.*`) may import; page data comes through a module entry point
// instead, and layout files may still read `#lib/app/api/`. A project may
// name further import sources in the `allow` option when its own route
// depends on a module the rule cannot classify by path. An entry without a
// wildcard matches one source exactly. An entry that ends in `/*` or `*`
// matches by prefix: each `*` stands for any text, so `@acme/ui/*` allows
// every source under `@acme/ui/`.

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
 * Whether an import source names the app API client area.
 * @param {string} source the import source as written.
 * @returns {boolean} true for `#lib/app/api` and everything under it.
 */
function isAppApiSource(source) {
  return source === "#lib/app/api" || source.startsWith("#lib/app/api/");
}

/**
 * Whether a generated contract source ends with a `.generated` suffix: the
 * specifier itself ends in `.generated`, optionally followed by one file
 * extension such as `.generated.ts`, so a `.generated` segment in the
 * middle of a path does not count.
 * @param {string} source the import source as written.
 * @returns {boolean} true for a generated contract file.
 */
function isGeneratedSource(source) {
  return /\.generated(\.[^/]+)?$/.test(source);
}

/**
 * Whether a route file may import an import source.
 * @param {string} source the import source as written.
 * @param {string} fileName the normalized name of the route file.
 * @returns {boolean} true for a component, block, product, screen, or app module, a
 * module entry point (#lib/modules/<module>/index, with .ts or .js or no extension), the query cache
 * library, a SvelteKit app helper including `@sveltejs/kit` or the route's
 * generated types, a generated contract file, the i18n dictionary, or a
 * stylesheet. `#lib/app/api/` counts only outside page files.
 */
function isAllowedRouteImport(source, fileName) {
  if (isAppApiSource(source)) {
    return !isPageFile(fileName);
  }
  if (
    source.startsWith("#lib/components/ui/") ||
    source.startsWith("#lib/components/blocks/") ||
    source.startsWith("#lib/components/product/") ||
    source.startsWith("#lib/screens/") ||
    source.startsWith("#lib/app/")
  ) {
    return true;
  }
  if (/^#lib\/modules\/[^/]+\/index(\.(ts|js))?$/.test(source)) {
    return true;
  }
  if (
    source === "@tanstack/svelte-query" ||
    source === "@sveltejs/kit" ||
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
  if (isGeneratedSource(source)) {
    return true;
  }
  return isI18nSource(source);
}

/**
 * Whether the file is a page file: a `+page.*` file under `src/routes`.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a page file.
 */
function isPageFile(fileName) {
  const base = fileName.slice(fileName.lastIndexOf("/") + 1);
  return base.startsWith("+page.");
}

/**
 * Whether the file is a route file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file under src/routes.
 */
function isRouteFile(fileName) {
  return fileName.includes("src/routes/");
}

/**
 * Whether an import source matches one `allow` entry. An entry without a
 * wildcard must equal the source. An entry with a wildcard matches when
 * each `*` stands for any text, so an entry that ends in `/*` or `*` matches
 * every source with the text before the wildcard as its prefix.
 * @param {string} source the import source as written.
 * @param {string} allowEntry the allow entry as written.
 * @returns {boolean} true when the entry allows the source.
 */
function matchesAllowEntry(source, allowEntry) {
  if (!allowEntry.includes("*")) {
    return source === allowEntry;
  }
  const pattern = allowEntry
    .split("*")
    .map((part) => part.replace(/[.*+?^${}()|[\]\\]/g, "\\$&"))
    .join(".*");
  return new RegExp(`^${pattern}$`).test(source);
}

/**
 * Whether an import source is named in the `allow` option.
 * @param {string} source the import source as written.
 * @param {string[]} allow the allow entries as written.
 * @returns {boolean} true when an entry allows the source.
 */
function isAllowedByOption(source, allow) {
  return allow.some((allowEntry) => matchesAllowEntry(source, String(allowEntry)));
}

/** @type {import("eslint").Rule.RuleModule} */
const routeImports = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse route imports and static dynamic imports outside components, blocks, product components, screen slices, app glue, module entry points, the query cache, SvelteKit helpers including @sveltejs/kit and route types, generated contracts, i18n and stylesheets; #lib/app/api/ is refused in page files.",
    },
    messages: {
      disallowedImport:
        'Move "{{source}}" out of this route file. Routes import components from #lib/components/ui/ and #lib/components/blocks/, product components from #lib/components/product/, screen slices from #lib/screens/, app glue from #lib/app/ (never #lib/app/api/ in a page file), data from a #lib/modules/<module>/index.ts entry point, the query cache from @tanstack/svelte-query, helpers from $app/* and @sveltejs/kit and types from ./$types, labels from the generated contract files and the i18n dictionary, and stylesheets.',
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
    const allowed = context.options[0]?.allow ?? [];
    /**
     * @param {object} sourceNode the node carrying the source.
     * @param {string} [sourceOverride] the static source text, for a
     * template literal source that carries no single value.
     */
    function checkSourceValue(sourceNode, sourceOverride) {
      const source = sourceOverride ?? (sourceNode && sourceNode.value);
      if (
        typeof source !== "string" ||
        isAllowedByOption(source, allowed) ||
        isAllowedRouteImport(source, fileName)
      ) {
        return;
      }
      context.report({ node: sourceNode, messageId: "disallowedImport", data: { source } });
    }
    /**
     * @param {object} node the import or export node carrying a source.
     */
    function checkSource(node) {
      checkSourceValue(node.source);
    }
    return {
      ImportDeclaration: checkSource,
      ExportNamedDeclaration(node) {
        if (node.source) {
          checkSource(node);
        }
      },
      ExportAllDeclaration: checkSource,
      ImportExpression(node) {
        if (node.source?.type === "Literal") {
          checkSourceValue(node.source);
        } else if (
          node.source?.type === "TemplateLiteral" &&
          (node.source.expressions ?? []).length === 0
        ) {
          const quasi = node.source.quasis?.[0];
          const value = quasi?.value?.cooked ?? quasi?.value?.raw;
          if (typeof value === "string") {
            checkSourceValue(node.source, value);
          }
        }
      },
    };
  },
};

export default routeImports;
