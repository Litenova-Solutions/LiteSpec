// The block outer margin rule. A UI Registry item's root takes no outer
// margin and no fixed width: the parent sets the space between items through
// its gap, and the root fills or caps its container. Only the root element of
// a component is checked, and only when the component has one root; a single
// top-level `{#if}` block has the root of each branch checked.

import { classTokensOf, fileNameOf, isBlockFile, rootElementsOf } from "./markup.js";

/** An outer margin on any side, negative or not, and `mx-auto` among them. */
const OUTER_MARGIN = /^-?m[xytblrse]?-/;

/** A fixed width: a number, `px`, or an arbitrary value. Fractions are not fixed. */
const FIXED_WIDTH = /^w-(\d+(\.\d+)?|px|\[.+\])$/;

/** @type {import("eslint").Rule.RuleModule} */
const noBlockOuterMargin = {
  meta: {
    type: "suggestion",
    docs: {
      description:
        "Refuse an outer margin or a fixed width on the root of a UI Registry item; the parent sets the spacing and the root fills its container.",
    },
    messages: {
      outerMargin:
        '"{{token}}" sets an outer margin on the root of a UI Registry item. The parent sets the space between items with its gap, so remove the margin from the root.',
      fixedWidth:
        '"{{token}}" fixes the width of the root of a UI Registry item. Let the root fill its container (w-full) or cap it (max-w-*), so the region sets the width.',
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (!isBlockFile(fileName) || !fileName.endsWith(".svelte")) {
      return {};
    }
    return {
      /**
       * @param {object} node the component's program node.
       */
      Program(node) {
        for (const root of rootElementsOf(node.body)) {
          for (const entry of classTokensOf(root)) {
            if (OUTER_MARGIN.test(entry.core)) {
              context.report({ node: entry.node, messageId: "outerMargin", data: { token: entry.token } });
            } else if (FIXED_WIDTH.test(entry.core)) {
              context.report({ node: entry.node, messageId: "fixedWidth", data: { token: entry.token } });
            }
          }
        }
      },
    };
  },
};

export default noBlockOuterMargin;
