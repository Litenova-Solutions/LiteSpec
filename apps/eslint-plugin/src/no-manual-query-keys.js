// The manual query key refusal. The product API package exports one query
// key and query options factory per generated operation, so a route,
// screen, or module reads its key from that factory instead of writing an
// array literal by hand. A hand-written key splits the cache: a prefetch
// under one key misses the readback under another.

import { fileNameOf } from "./markup.js";

/**
 * Whether the file is a generated contract file, which keeps its keys.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a generated file.
 */
function isGeneratedFile(fileName) {
  return /(^|\/)[^/]*\.generated\.ts$/.test(fileName);
}

/**
 * Whether the file is one the rule covers: a route, screen, or module file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isScopedFile(fileName) {
  if (isGeneratedFile(fileName)) {
    return false;
  }
  return (
    fileName.includes("src/routes/") ||
    fileName.includes("src/lib/screens/") ||
    fileName.includes("src/lib/modules/")
  );
}

/**
 * Whether an object property writes the query key.
 * @param {object} node the property node.
 * @returns {boolean} true for a queryKey property.
 */
function isQueryKeyProperty(node) {
  const key = node.key;
  if (node.computed) {
    return key?.type === "Literal" && key.value === "queryKey";
  }
  return (
    (key?.type === "Identifier" && key.name === "queryKey") ||
    (key?.type === "Literal" && key.value === "queryKey")
  );
}

/** @type {import("eslint").Rule.RuleModule} */
const noManualQueryKeys = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse hand-written query key arrays in route, screen, and module files. Query keys come from the generated query options in the product API package.",
    },
    messages: {
      manualQueryKey:
        'Manual query key "{{key}}" splits the cache from its prefetch. Read the key from the generated query options in the product API package instead.',
    },
    schema: [],
  },
  create(context) {
    if (!isScopedFile(fileNameOf(context))) {
      return {};
    }
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    return {
      /**
       * @param {object} node the property node.
       */
      Property(node) {
        if (!isQueryKeyProperty(node) || node.value?.type !== "ArrayExpression") {
          return;
        }
        context.report({
          node: node.value,
          messageId: "manualQueryKey",
          data: { key: sourceCode.getText ? sourceCode.getText(node.value) : "queryKey" },
        });
      },
      /**
       * @param {object} node the variable declarator node.
       */
      VariableDeclarator(node) {
        const name = node.id?.type === "Identifier" ? node.id.name : "";
        if (!name.endsWith("QueryKey") || node.init?.type !== "ArrayExpression") {
          return;
        }
        context.report({
          node: node.init,
          messageId: "manualQueryKey",
          data: { key: name },
        });
      },
    };
  },
};

export default noManualQueryKeys;
