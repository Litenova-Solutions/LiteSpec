// The shared form creator refusal. Every web form builds on the shared
// Zod-backed form creator, so field setup and field-level refusal display
// match across forms. A route, screen, or module component that draws a
// form element without importing that creator builds its own form beside
// the shared one, and the two drift.

import { fileNameOf } from "./markup.js";

/**
 * Whether the file is one the rule covers: a route, screen, or module
 * component file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isScopedFile(fileName) {
  if (!fileName.endsWith(".svelte")) {
    return false;
  }
  return (
    fileName.includes("src/routes/") ||
    fileName.includes("src/lib/screens/") ||
    fileName.includes("src/lib/modules/")
  );
}

/**
 * Whether an imported local name names a form creator: it carries the
 * form word with a creating, using, building, shared, or super marker,
 * such as `createExpenseForm` or the shared `superForm`.
 * @param {string} name the local imported name.
 * @returns {boolean} true when the name names the shared creator.
 */
function isFormCreatorName(name) {
  return /form/i.test(name) && /(create|creator|use|build|shared|super)/i.test(name);
}

/** @type {import("eslint").Rule.RuleModule} */
const useSharedFormCreator = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse a form element in a route, screen, or module component that does not import the shared Zod-backed form creator. Build every web form on the shared form entry point.",
    },
    messages: {
      missingFormCreator:
        "This form does not build on the shared form creator. Import the shared Zod-backed form creator and build the form on it, so field setup and refusal display match every other form.",
    },
    schema: [],
  },
  create(context) {
    if (!isScopedFile(fileNameOf(context))) {
      return {};
    }
    let hasCreator = false;
    /** @type {object[]} form elements seen before their import, if any. */
    const forms = [];
    /**
     * @param {object} node the import declaration node.
     */
    function noteImport(node) {
      for (const specifier of node.specifiers ?? []) {
        const local = specifier.local?.name;
        if (typeof local === "string" && isFormCreatorName(local)) {
          hasCreator = true;
        }
      }
    }
    return {
      ImportDeclaration: noteImport,
      /**
       * @param {object} node the Svelte element node.
       */
      SvelteElement(node) {
        if (node.name?.name === "form") {
          forms.push(node);
        }
      },
      /**
       * @param {object} node the program node.
       */
      "Program:exit"() {
        if (hasCreator) {
          return;
        }
        for (const form of forms) {
          context.report({ node: form, messageId: "missingFormCreator" });
        }
      },
    };
  },
};

export default useSharedFormCreator;
