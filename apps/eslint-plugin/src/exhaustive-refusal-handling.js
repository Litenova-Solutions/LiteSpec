// The exhaustive refusal handling refusal. A page branches on the problem
// code, not on message text, and an unknown code still maps through the
// presence of the code. A switch on a refusal code with no default case,
// or an else-if chain on one code with no final else, drops every refusal
// the author did not name in silence. Each dispatch names its fallback.

import { fileNameOf } from "./markup.js";

/**
 * Whether the file is one the rule covers: a route, screen, or module file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isScopedFile(fileName) {
  return (
    fileName.includes("src/routes/") ||
    fileName.includes("src/lib/screens/") ||
    fileName.includes("src/lib/modules/")
  );
}

/**
 * The discriminant name a switch or comparison reads: an identifier name
 * or a member property name, or an empty string when it has neither.
 * @param {object | null | undefined} node the discriminant node.
 * @returns {string} the discriminant name.
 */
function discriminantNameOf(node) {
  if (node?.type === "Identifier") {
    return node.name;
  }
  if (node?.type === "MemberExpression") {
    if (node.computed) {
      return node.property?.type === "Literal" && typeof node.property.value === "string"
        ? node.property.value
        : "";
    }
    return node.property?.type === "Identifier" ? node.property.name : "";
  }
  return "";
}

/**
 * Whether a name reads as a refusal discriminant: a code, status, kind,
 * state, or refusal field, or a problem or refusal value itself.
 * @param {string} name the discriminant name.
 * @returns {boolean} true for a refusal discriminant.
 */
function isRefusalName(name) {
  return /^(code|status|kind|state|refusalCode)$/i.test(name) || /refusal|problem/i.test(name);
}

/**
 * The refusal member a comparison reads, as written subject text, or null
 * when the comparison is not an equality check on a refusal code or
 * status against a literal.
 * @param {object} node the comparison node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {string | null} the compared subject text.
 */
function refusalSubjectOf(node, sourceCode) {
  if (node?.type !== "BinaryExpression" || !["===", "!==", "==", "!="].includes(node.operator)) {
    return null;
  }
  for (const [member, other] of [
    [node.left, node.right],
    [node.right, node.left],
  ]) {
    if (isRefusalName(discriminantNameOf(member)) && other?.type === "Literal") {
      return sourceCode.getText ? sourceCode.getText(member) : discriminantNameOf(member);
    }
  }
  return null;
}

/** @type {import("eslint").Rule.RuleModule} */
const exhaustiveRefusalHandling = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse a switch on a refusal code, status, kind, or state with no default case, and an else-if chain on one refusal code or status with no final else. Name the fallback an unknown refusal takes.",
    },
    messages: {
      nonExhaustiveRefusal:
        '"{{name}}" dispatches refusals with no fallback. Add a default case or a final else that maps every other code, so an unnamed refusal still shows its problem.',
    },
    schema: [],
  },
  create(context) {
    if (!isScopedFile(fileNameOf(context))) {
      return {};
    }
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    /**
     * @param {object} node the switch statement node.
     */
    function checkSwitch(node) {
      const name = discriminantNameOf(node.discriminant);
      if (!isRefusalName(name)) {
        return;
      }
      const hasDefault = (node.cases ?? []).some((switchCase) => switchCase.test === null);
      if (!hasDefault) {
        context.report({
          node: node.discriminant,
          messageId: "nonExhaustiveRefusal",
          data: { name },
        });
      }
    }
    /**
     * @param {object} node the if statement node heading a chain.
     */
    function checkChain(node) {
      const subject = refusalSubjectOf(node.test, sourceCode);
      if (subject === null) {
        return;
      }
      let comparisons = 1;
      let current = node;
      while (current.alternate?.type === "IfStatement") {
        const next = current.alternate;
        if (refusalSubjectOf(next.test, sourceCode) !== subject) {
          return;
        }
        comparisons += 1;
        current = next;
      }
      if (comparisons >= 2 && current.alternate === null) {
        context.report({
          node,
          messageId: "nonExhaustiveRefusal",
          data: { name: discriminantNameOf(node.test.left) || discriminantNameOf(node.test.right) },
        });
      }
    }
    return {
      SwitchStatement: checkSwitch,
      IfStatement(node) {
        // Only the head of a chain reports; an else-if is visited again as
        // its own statement, so skip a node that is another if's alternate.
        if (node.parent?.type === "IfStatement" && node.parent.alternate === node) {
          return;
        }
        checkChain(node);
      },
    };
  },
};

export default exhaustiveRefusalHandling;
