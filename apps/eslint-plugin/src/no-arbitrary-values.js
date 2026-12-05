// The arbitrary value refusal. Sizes, colors and properties come from the
// token scale of @litespec/ui-svelte, so no app file writes a `-[...]`
// arbitrary value or a `[...]` arbitrary property. The ban covers every app
// file, including *.visual.svelte files.

import {
  isArbitraryToken,
  isClassStringLiteral,
  splitClassTokens,
} from "./class-text.js";

/**
 * The tokens of a string that carry an arbitrary value or property,
 * deduplicated in written order.
 * @param {string} value the class string as written.
 * @returns {string[]} the refused tokens in the string.
 */
function refusedTokensIn(value) {
  const found = [];
  for (const token of splitClassTokens(value)) {
    if (isArbitraryToken(token) && !found.includes(token)) {
      found.push(token);
    }
  }
  return found;
}

/** @type {import("eslint").Rule.RuleModule} */
const noArbitraryValues = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse Tailwind arbitrary values and arbitrary properties in every app file.",
    },
    messages: {
      arbitraryValue:
        'Arbitrary value "{{token}}" bypasses the token scale. Use a token from @litespec/ui-svelte instead.',
    },
    schema: [],
  },
  create(context) {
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
        for (const token of refusedTokensIn(node.value)) {
          context.report({ node, messageId: "arbitraryValue", data: { token } });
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
          for (const token of refusedTokensIn(quasi.value.cooked ?? quasi.value.raw ?? "")) {
            context.report({ node: quasi, messageId: "arbitraryValue", data: { token } });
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
          for (const token of refusedTokensIn(value.value)) {
            context.report({ node: value, messageId: "arbitraryValue", data: { token } });
          }
        }
      },
    };
  },
};

export default noArbitraryValues;
