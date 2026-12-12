// The block import refusal. A reusable block is composed from upstream
// primitives, domain pieces, and app glue, so it never imports a module
// internal or a route. Data enters a block as props from the route that
// composes it.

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
 * Whether the file is a reusable block file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file under src/lib/components/blocks or
 * registry/blocks.
 */
function isBlockFile(fileName) {
  return /(^|\/)(src\/lib\/components\/blocks|registry\/blocks)\//.test(fileName);
}

/**
 * Whether an import source reaches a module internal or a route file. The
 * source reaches one through an alias (`#lib/modules/...`), a repo path
 * (`src/lib/modules/...`), or a relative path whose segments name the
 * modules folder under lib or the routes folder.
 * @param {string} source the import source as written.
 * @returns {boolean} true for a module or route source.
 */
function isForbiddenBlockImport(source) {
  const segments = source.split("/");
  if (segments.includes("routes")) {
    return true;
  }
  for (let index = 0; index < segments.length; index += 1) {
    if (segments[index] !== "modules") {
      continue;
    }
    const previous = segments[index - 1] ?? "";
    if (previous === "lib" || previous === "#lib" || previous === "$lib") {
      return true;
    }
    if (index === 0) {
      return true;
    }
    // A relative climb straight into the modules folder (`../../modules/...`
    // from a block file) reaches the same module internals.
    if (segments.slice(0, index).every((segment) => segment === "..")) {
      return true;
    }
  }
  return false;
}

/**
 * The static string of a dynamic import source, when it is a bare literal.
 * @param {object} node the import source node.
 * @returns {string | null} the source as written, or null for a computed
 * source.
 */
function staticSourceOf(node) {
  if (!node || typeof node !== "object") {
    return null;
  }
  if (node.type === "Literal" && typeof node.value === "string") {
    return node.value;
  }
  if (
    node.type === "TemplateLiteral" &&
    Array.isArray(node.expressions) &&
    node.expressions.length === 0
  ) {
    const quasi = node.quasis && node.quasis[0];
    const cooked = quasi && quasi.value ? quasi.value.cooked ?? quasi.value.raw : null;
    return typeof cooked === "string" ? cooked : null;
  }
  return null;
}

/** @type {import("eslint").Rule.RuleModule} */
const blockImports = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse block imports of module internals (#lib/modules/*) and route files (src/routes/*).",
    },
    messages: {
      disallowedImport:
        'Move "{{source}}" out of this block file. Blocks import upstream primitives from #lib/components/ui/, domain pieces, and app glue, and take data as props from the route that composes them.',
    },
    schema: [],
  },
  create(context) {
    if (!isBlockFile(fileNameOf(context))) {
      return {};
    }
    /**
     * @param {object} sourceNode the import source node.
     * @param {string} source the import source as written.
     */
    function checkSource(sourceNode, source) {
      if (typeof source !== "string" || !isForbiddenBlockImport(source)) {
        return;
      }
      context.report({ node: sourceNode, messageId: "disallowedImport", data: { source } });
    }
    /**
     * @param {object} node the import or export node carrying a source.
     */
    function checkDeclaration(node) {
      if (node.source) {
        checkSource(node.source, node.source.value);
      }
    }
    return {
      ImportDeclaration: checkDeclaration,
      ExportNamedDeclaration(node) {
        if (node.source) {
          checkDeclaration(node);
        }
      },
      ExportAllDeclaration: checkDeclaration,
      /**
       * @param {object} node the dynamic import node.
       */
      ImportExpression(node) {
        const source = staticSourceOf(node.source);
        if (source !== null) {
          checkSource(node.source, source);
        }
      },
    };
  },
};

export default blockImports;
