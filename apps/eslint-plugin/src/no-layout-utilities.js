// The layout utility refusal. Geometry comes from the Stack and Inline
// layout components of @litespec/ui-svelte, so no app file outside a
// *.visual.svelte file writes Tailwind layout or spacing utilities. The rule
// reads class strings wherever they are written: a static class attribute,
// a class expression in braces, a template string, or a cn or tv argument.

import {
  fileNameOf,
  isClassStringLiteral,
  isLayoutUtilityToken,
  isVisualFile,
  splitClassTokens,
} from "./class-text.js";

/**
 * The tokens of a string that set geometry the package owns, deduplicated
 * in written order.
 * @param {string} value the class string as written.
 * @returns {string[]} the banned tokens in the string.
 */
function bannedTokensIn(value) {
  const found = [];
  for (const token of splitClassTokens(value)) {
    if (isLayoutUtilityToken(token) && !found.includes(token)) {
      found.push(token);
    }
  }
  return found;
}

/** @type {import("eslint").Rule.RuleModule} */
const noLayoutUtilities = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse Tailwind layout and spacing utilities outside *.visual.svelte files.",
    },
    messages: {
      layoutUtility:
        'Layout utility "{{token}}" sets geometry the package owns. Use Stack or Inline from @litespec/ui-svelte instead.',
    },
    schema: [],
  },
  create(context) {
    if (isVisualFile(fileNameOf(context))) {
      return {};
    }
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    return {
      /**
       * @param {object} node the string literal node.
       */
      Literal(node) {
        if (typeof node.value !== "string") {
          return;
        }
        if (!isClassStringLiteral(node, sourceCode)) {
          return;
        }
        for (const token of bannedTokensIn(node.value)) {
          context.report({ node, messageId: "layoutUtility", data: { token } });
        }
      },
      /**
       * @param {object} node the template literal node.
       */
      TemplateLiteral(node) {
        if (!isClassStringLiteral(node, sourceCode)) {
          return;
        }
        for (const quasi of node.quasis ?? []) {
          for (const token of bannedTokensIn(quasi.value.cooked ?? quasi.value.raw ?? "")) {
            context.report({ node: quasi, messageId: "layoutUtility", data: { token } });
          }
        }
      },
      /**
       * @param {object} node the Svelte attribute node.
       */
      SvelteAttribute(node) {
        if (!node.key || node.key.name !== "class") {
          return;
        }
        for (const value of node.value ?? []) {
          if (value.type !== "SvelteLiteral") {
            continue;
          }
          for (const token of bannedTokensIn(value.value)) {
            context.report({ node: value, messageId: "layoutUtility", data: { token } });
          }
        }
      },
    };
  },
};

export default noLayoutUtilities;
