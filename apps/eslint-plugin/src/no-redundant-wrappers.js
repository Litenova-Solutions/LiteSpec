// The redundant wrapper refusal. When the svelte-use-case-hooks and
// screen-data-slices sync targets are active, the generated hooks and
// slices replace the hand-written API wrappers under
// src/lib/modules/*/{query,command,types,litespec}.ts, so each of those
// files is a redundant layer that drifts from the generated output. The
// rule refuses any file at one of those four names inside a module folder.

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
 * Whether a normalized file name names one of the redundant API wrapper
 * files inside a module folder.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a redundant wrapper file.
 */
function isRedundantWrapper(fileName) {
  return /(?:^|\/)src\/lib\/modules\/[^/]+\/(query|command|types|litespec)\.(ts|js)$/.test(fileName);
}

/** @type {import("eslint").Rule.RuleModule} */
const noRedundantWrappers = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse redundant hand-written API wrapper files (query.ts, command.ts, types.ts, litespec.ts) under src/lib/modules/*/. The generated svelte-use-case-hooks and screen-data-slices outputs replace them.",
    },
    messages: {
      redundantWrapper:
        'Remove "{{file}}": it is a redundant API wrapper under src/lib/modules/. Read the generated hooks and slices under src/lib/screens/ instead.',
    },
    schema: [],
  },
  create(context) {
    const fileName = normalizedFileName(context);
    if (!isRedundantWrapper(fileName)) {
      return {};
    }
    const base = fileName.slice(fileName.lastIndexOf("/") + 1);
    return {
      Program(node) {
        context.report({ node, messageId: "redundantWrapper", data: { file: base } });
      },
    };
  },
};

export default noRedundantWrappers;