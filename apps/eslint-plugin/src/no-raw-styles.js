// The raw style refusal. Element styling comes from the @litespec/ui-svelte
// components and the token scale, so no app file outside a *.visual.svelte
// file writes a class directive, a style directive, or a style attribute. A
// visual file keeps the drawing the package has no component for, and only
// that file may write raw styles.

import { fileNameOf, isVisualFile } from "./class-text.js";

/**
 * The written name of a directive key, which the parser holds as a string
 * or as a name node.
 * @param {object|null} key the directive key node.
 * @returns {string} the directive name.
 */
function directiveName(key) {
  if (!key) {
    return "property";
  }
  if (typeof key.name === "string") {
    return key.name;
  }
  if (key.name && typeof key.name.name === "string") {
    return key.name.name;
  }
  return "property";
}

/** @type {import("eslint").Rule.RuleModule} */
const noRawStyles = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse class directives, style directives and style attributes outside *.visual.svelte files.",
    },
    messages: {
      classDirective:
        "Remove the class:{{name}} directive. Use a variant from @litespec/ui-svelte instead; a custom drawing belongs in a *.visual.svelte file.",
      styleDirective:
        "Remove the style:{{name}} directive. Use a semantic token from @litespec/ui-svelte instead; a custom drawing belongs in a *.visual.svelte file.",
      styleAttribute:
        "Remove the style attribute. Use a semantic token from @litespec/ui-svelte instead; a custom drawing belongs in a *.visual.svelte file.",
    },
    schema: [],
  },
  create(context) {
    if (isVisualFile(fileNameOf(context))) {
      return {};
    }
    return {
      /**
       * @param {object} node the Svelte attribute node.
       */
      SvelteAttribute(node) {
        if (node.key && node.key.name === "style") {
          context.report({ node, messageId: "styleAttribute" });
        }
      },
      /**
       * @param {object} node the Svelte directive node.
       */
      SvelteDirective(node) {
        if (node.kind === "Class") {
          context.report({ node, messageId: "classDirective", data: { name: directiveName(node.key) } });
        }
      },
      /**
       * @param {object} node the Svelte style directive node.
       */
      SvelteStyleDirective(node) {
        context.report({ node, messageId: "styleDirective", data: { name: directiveName(node.key) } });
      },
    };
  },
};

export default noRawStyles;
