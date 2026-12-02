// The visual file refusal. A *.visual.svelte file holds only the custom
// drawing no package component draws, so it holds no form, input, or button
// element or component, and no page type component. Those elements belong in
// the page type region that owns them, written with the package components.

import { fileNameOf, isVisualFile } from "./class-text.js";

/**
 * The plain elements a visual file never holds.
 * @type {Set<string>}
 */
const refusedElements = new Set(["form", "input", "button", "select", "textarea"]);

/**
 * The package field and button components a visual file never holds.
 * @type {Set<string>}
 */
const refusedComponents = new Set([
  "Button",
  "TextField",
  "MoneyField",
  "DateField",
  "Select",
  "Checkbox",
  "TextLink",
  "Textarea",
  "Combobox",
  "RadioGroup",
  "Switch",
  "SegmentedControl",
]);

/**
 * The component tag name of a Svelte element, or null for a plain element.
 * @param {object} node the Svelte element node.
 * @returns {string|null} the component name.
 */
function componentNameOf(node) {
  if (node.kind !== "component") {
    return null;
  }
  if (node.name.type === "SvelteMemberExpressionName") {
    return node.name.property && node.name.property.name ? node.name.property.name : null;
  }
  return node.name && node.name.name ? node.name.name : null;
}

/**
 * Whether the name is refused in a visual file: a field or button
 * component, or a page type component, whose name ends in Page.
 * @param {string|null} name the component name.
 * @returns {boolean} true when the component belongs in a page type region.
 */
function isRefusedComponent(name) {
  if (typeof name !== "string" || name.length === 0) {
    return false;
  }
  return refusedComponents.has(name) || name.endsWith("Page");
}

/** @type {import("eslint").Rule.RuleModule} */
const visualFilesOnlyDraw = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse form, input, button and page type components inside *.visual.svelte files.",
    },
    messages: {
      componentInVisualFile:
        "Move {{name}} out of this *.visual.svelte file. A visual file holds only custom drawing; {{name}} belongs in the page type region that owns it.",
      missingDrawing:
        "Add an <svg> or <canvas> drawing element to this *.visual.svelte file. A visual file holds only custom drawing.",
    },
    schema: [],
  },
  create(context) {
    if (!isVisualFile(fileNameOf(context))) {
      return {};
    }
    let seenDrawing = false;
    return {
      /**
       * @param {object} node the Svelte element node.
       */
      SvelteElement(node) {
        if (node.kind === "html") {
          const name = node.name && node.name.name ? node.name.name : "";
          if (name.toLowerCase() === "svg" || name.toLowerCase() === "canvas") {
            seenDrawing = true;
            return;
          }
          if (refusedElements.has(name)) {
            context.report({ node, messageId: "componentInVisualFile", data: { name } });
          }
          return;
        }
        const name = componentNameOf(node);
        if (isRefusedComponent(name)) {
          context.report({ node, messageId: "componentInVisualFile", data: { name } });
        }
      },
      /**
       * @param {object} node the program node at the end of the file.
       */
      "Program:exit"(node) {
        if (!seenDrawing) {
          context.report({ node, messageId: "missingDrawing" });
        }
      },
    };
  },
};

export default visualFilesOnlyDraw;
