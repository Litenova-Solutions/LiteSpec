// The single screen tree refusal. Every screen slice lives under
// src/lib/screens/{screen}/, so a second screen tree under
// src/lib/modules/*/screens/ duplicates the contract and drifts. The rule
// refuses any file under a module screen tree, and any import that reaches
// into one.

import { fileNameOf } from "./markup.js";

/**
 * The file name the rule runs on, with separators normalized.
 * @param {object} context the rule context of the file under lint.
 * @returns {string} the file name, or an empty string when unknown.
 */
function normalizedFileName(context) {
  return fileNameOf(context);
}

/**
 * Whether a normalized file name sits inside a module screen tree rather
 * than the single screen tree under src/lib/screens/.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file in a split screen tree.
 */
function isModuleScreenFile(fileName) {
  return /(?:^|\/)src\/lib\/modules\/[^/]+\/screens\//.test(fileName);
}

/**
 * The static string of an import source node.
 * @param {object | null | undefined} node the source node.
 * @returns {string | null} the source as written, or null.
 */
function sourceOf(node) {
  if (node?.type === "Literal" && typeof node.value === "string") {
    return node.value;
  }
  if (node?.type === "TemplateLiteral" && (node.expressions ?? []).length === 0) {
    const quasi = node.quasis?.[0];
    const cooked = quasi?.value?.cooked ?? quasi?.value?.raw;
    return typeof cooked === "string" ? cooked : null;
  }
  return null;
}

/**
 * Whether an import source reaches into a module screen tree.
 * @param {string} source the import source as written.
 * @returns {boolean} true for an import of a split screen tree.
 */
function isModuleScreenImport(source) {
  if (/^#lib\/modules\/[^/]+\/screens\//.test(source)) {
    return true;
  }
  if (/^\$lib\/modules\/[^/]+\/screens\//.test(source)) {
    return true;
  }
  return false;
}

/** @type {import("eslint").Rule.RuleModule} */
const singleScreenTree = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Enforce a single screen tree under src/lib/screens/. Refuse files and imports under src/lib/modules/*/screens/.",
    },
    messages: {
      splitScreenTree:
        'Move "{{source}}" into the single screen tree under src/lib/screens/. Screens live only in src/lib/screens/{screen}/.',
      splitScreenFile:
        'Move this file into the single screen tree under src/lib/screens/. Screens live only in src/lib/screens/{screen}/.',
    },
    schema: [],
  },
  create(context) {
    const fileName = normalizedFileName(context);
    const fileIsSplit = isModuleScreenFile(fileName);
    /**
     * @param {object} node the import or export node carrying a source.
     */
    function checkDeclaration(node) {
      const source = sourceOf(node.source);
      if (source === null || !isModuleScreenImport(source)) {
        return;
      }
      context.report({ node: node.source, messageId: "splitScreenTree", data: { source } });
    }
    const visitors = {
      ImportDeclaration: checkDeclaration,
      ExportNamedDeclaration(node) {
        if (node.source) {
          checkDeclaration(node);
        }
      },
      ExportAllDeclaration: checkDeclaration,
      ImportExpression(node) {
        const source = sourceOf(node.source);
        if (source === null || !isModuleScreenImport(source)) {
          return;
        }
        context.report({ node: node.source, messageId: "splitScreenTree", data: { source } });
      },
    };
    if (fileIsSplit) {
      visitors.Program = (node) => {
        context.report({ node, messageId: "splitScreenFile" });
      };
    }
    return visitors;
  },
};

export default singleScreenTree;