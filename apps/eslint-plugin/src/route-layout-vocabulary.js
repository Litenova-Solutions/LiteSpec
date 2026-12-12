// The route layout vocabulary rule. A route composes templates and layout
// primitives and passes them content, so a route file sets no spacing, no
// width or height, no typography, no color, no border, radius or shadow, no
// arbitrary value and no inline style. Arrangement classes (`flex`, `grid`,
// `grid-cols-*`, `items-*`, `justify-*`, `hidden`) are not refused: the
// template or primitive is where a route's arrangement lives, and the rule
// does not reject them in a route.

import { classTokensOf, fileNameOf } from "./markup.js";

/** Categories of class cores, in the order they are tested. */
const CATEGORIES = [
  [
    "spacing",
    /^-?(m|mx|my|mt|mb|ms|me|mr|ml|p|px|py|pt|pb|ps|pe|pr|pl|gap|gap-x|gap-y|space-x|space-y)-/,
  ],
  ["a width or height", /^(min-|max-)?[wh]-|^size-/],
  ["typography", /^(font|leading|tracking)-|^text-(xs|sm|base|lg|xl|\dxl)$/],
  ["a border", /^border$|^border-(\d+|x|y|t|r|b|l|s|e|solid|dashed|dotted|double|hidden|none)$|^ring/],
  ["a radius", /^rounded(-|$)/],
  ["a shadow", /^shadow(-|$)/],
  [
    "a color",
    /^bg-|^text-|^border-|^from-|^to-|^via-|^fill-|^stroke-|^outline-|^decoration-|^accent-|^caret-|^placeholder-|^ring-/,
  ],
];

/**
 * The category a class core falls in, or null when the route may use it.
 * @param {string} core the class core, with its variant and `!` removed.
 * @returns {string | null} the category phrase, or null for an allowed class.
 */
function categoryOf(core) {
  for (const [phrase, pattern] of CATEGORIES) {
    if (pattern.test(core)) {
      return phrase;
    }
  }
  return core.includes("[") ? "an arbitrary value" : null;
}

/**
 * Whether a node is an inline style: a `style` attribute or a `style:` directive.
 * @param {object} attribute the attribute or directive node.
 * @returns {boolean} true for an inline style.
 */
function isInlineStyle(attribute) {
  return (
    attribute.type === "SvelteStyleDirective" ||
    (attribute.type === "SvelteAttribute" && attribute.key?.name === "style")
  );
}

/**
 * Whether a file is a route file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a Svelte file under src/routes.
 */
function isRouteFile(fileName) {
  return fileName.endsWith(".svelte") && fileName.includes("src/routes/");
}

/** @type {import("eslint").Rule.RuleModule} */
const routeLayoutVocabulary = {
  meta: {
    type: "suggestion",
    docs: {
      description:
        "Refuse spacing, sizing, typography, color, border, radius, shadow, arbitrary values and inline styles in route files; a route composes templates and primitives.",
    },
    messages: {
      layoutClass:
        '"{{token}}" sets {{category}} in a route. Move it into a template region or a layout primitive (Stack, Cluster, Grid, Split, Section) and pass the content in.',
      inlineStyle:
        "An inline style in a route. Move the value into a template region or a layout primitive, and let the route pass content only.",
    },
    schema: [],
  },
  create(context) {
    if (!isRouteFile(fileNameOf(context))) {
      return {};
    }
    /**
     * @param {object} node the Svelte element node.
     */
    return {
      SvelteElement(node) {
        for (const attribute of node.startTag?.attributes ?? []) {
          if (isInlineStyle(attribute)) {
            context.report({ node: attribute, messageId: "inlineStyle" });
          }
        }
        for (const entry of classTokensOf(node)) {
          const category = categoryOf(entry.core);
          if (category !== null) {
            context.report({
              node: entry.node,
              messageId: "layoutClass",
              data: { token: entry.token, category },
            });
          }
        }
      },
    };
  },
};

export default routeLayoutVocabulary;
