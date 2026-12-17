// The non-const assertion refusal. A type assertion other than `as const`
// silences the checker instead of stating the shape, so route, module,
// product, and screen files state types at their declarations and keep `as const` for
// literal values. Generated contracts and the app API client keep their own
// assertions because generated code and transport glue are not hand typed.

import { fileNameOf, isGeneratedSyncFile } from "./markup.js";

/**
 * Whether the file is the app API client, which keeps its assertions.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file under src/lib/app/api.
 */
function isApiFile(fileName) {
  return fileName.includes("src/lib/app/api/");
}

/**
 * Whether the file is one the rule covers: a route, module, product, or screen file
 * that is not the app API client.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isScopedFile(fileName) {
  if (isApiFile(fileName)) {
    return false;
  }
  return (
    fileName.includes("src/routes/") ||
    fileName.includes("src/lib/modules/") ||
    fileName.includes("src/lib/components/product/") ||
    fileName.includes("src/lib/screens/")
  );
}

/**
 * Whether an `as` expression asserts the const type.
 * @param {object} node the assertion node.
 * @returns {boolean} true for `as const`.
 */
function isConstAssertion(node) {
  const typeAnnotation = node.typeAnnotation;
  return (
    typeAnnotation !== null &&
    typeof typeAnnotation === "object" &&
    typeAnnotation.type === "TSTypeReference" &&
    typeAnnotation.typeName !== null &&
    typeof typeAnnotation.typeName === "object" &&
    typeAnnotation.typeName.name === "const"
  );
}

/** @type {import("eslint").Rule.RuleModule} */
const noNonConstAssertions = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse type assertions other than `as const` in route, module, product, and screen files.",
    },
    messages: {
      nonConstAssertion:
        'Type assertion "{{assertion}}" bypasses the checker. State the type at the declaration instead, or use "as const" for a literal value.',
    },
    schema: [],
  },
  create(context) {
    if (isGeneratedSyncFile(context) || !isScopedFile(fileNameOf(context))) {
      return {};
    }
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    /**
     * @param {object} node the assertion node.
     */
    function checkAssertion(node) {
      const typeAnnotation = node.typeAnnotation;
      const assertion =
        typeAnnotation && sourceCode.getText ? sourceCode.getText(typeAnnotation) : "unknown";
      context.report({ node: typeAnnotation ?? node, messageId: "nonConstAssertion", data: { assertion } });
    }
    return {
      /**
       * @param {object} node the `as` expression node.
       */
      TSAsExpression(node) {
        if (isConstAssertion(node)) {
          return;
        }
        checkAssertion(node);
      },
      /**
       * @param {object} node the angle bracket assertion node.
       */
      TSTypeAssertion(node) {
        checkAssertion(node);
      },
    };
  },
};

export default noNonConstAssertions;
