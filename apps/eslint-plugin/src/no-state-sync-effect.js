// The state-sync effect refusal. A value computed from other state uses
// `$derived`, which states the relation once, so the value follows its
// sources without a copy step. This rule refuses the pure copy form: an
// `$effect` whose whole body assigns one plain identifier or member value
// to a variable the same file declares with `$state`. An effect that calls
// a function, guards a branch, writes to the document, or observes an
// external source states an action derivation cannot state, so it stands.

import { fileNameOf } from "./markup.js";

/**
 * Whether an expression contains a call anywhere inside it.
 * @param {unknown} node an expression node, or a list of them.
 * @returns {boolean} true when a call sits inside.
 */
function containsCall(node) {
  if (Array.isArray(node)) {
    return node.some((child) => containsCall(child));
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string") {
    return false;
  }
  if (node.type === "CallExpression" || node.type === "NewExpression") {
    return true;
  }
  return Object.keys(node).some(
    (key) => key !== "parent" && key !== "loc" && key !== "range" && containsCall(node[key]),
  );
}

/**
 * The single assignment a statement is, or null.
 * @param {object} statement a statement node.
 * @returns {{ target: string, value: object } | null} the assignment parts.
 */
function soleAssignmentOf(statement) {
  if (statement?.type !== "ExpressionStatement") {
    return null;
  }
  const expression = statement.expression;
  if (
    expression?.type !== "AssignmentExpression" ||
    expression.operator !== "=" ||
    expression.left?.type !== "Identifier"
  ) {
    return null;
  }
  const value = expression.right;
  const plainValue =
    value?.type === "Identifier" ||
    (value?.type === "MemberExpression" &&
      value.object?.type === "Identifier" &&
      (value.computed
        ? value.property?.type === "Literal" || value.property?.type === "Identifier"
        : value.property?.type === "Identifier"));
  if (!plainValue || containsCall(value)) {
    return null;
  }
  return { target: expression.left.name, value };
}

/**
 * The assignment an `$effect` callback body holds alone, when the body is
 * exactly one plain assignment statement or a concise assignment body.
 * @param {object} callback the effect callback node.
 * @returns {{ target: string, value: object } | null} the sole assignment.
 */
function soleAssignmentIn(callback) {
  const body = callback?.body;
  if (!body) {
    return null;
  }
  if (body.type !== "BlockStatement") {
    if (
      body.type === "AssignmentExpression" &&
      body.operator === "=" &&
      body.left?.type === "Identifier"
    ) {
      return soleAssignmentOf({ type: "ExpressionStatement", expression: body });
    }
    return null;
  }
  if ((body.body ?? []).length !== 1) {
    return null;
  }
  return soleAssignmentOf(body.body[0]);
}

/**
 * Whether a call node calls `$effect` or `$effect.pre`.
 * @param {object} node the call expression node.
 * @returns {boolean} true for an effect call.
 */
function isEffectCall(node) {
  const callee = node.callee;
  if (callee?.type === "Identifier" && callee.name === "$effect") {
    return true;
  }
  return (
    callee?.type === "MemberExpression" &&
    callee.object?.type === "Identifier" &&
    callee.object.name === "$effect" &&
    (callee.computed
      ? callee.property?.type === "Literal" && callee.property.value === "pre"
      : callee.property?.type === "Identifier" && callee.property.name === "pre")
  );
}

/**
 * Whether a call node calls `$state`.
 * @param {object} node the call expression node.
 * @returns {boolean} true for a state call.
 */
function isStateCall(node) {
  return node?.callee?.type === "Identifier" && node.callee.name === "$state";
}

/** @type {import("eslint").Rule.RuleModule} */
const noStateSyncEffect = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse an $effect whose whole body copies one plain value into a $state variable. Derive the value with $derived instead; effects that call, guard, or write outside component state stand.",
    },
    messages: {
      stateSyncEffect:
        '"{{target}}" only copies another value inside $effect. Derive it with $derived from its source instead of syncing state in an effect.',
    },
    schema: [],
  },
  create(context) {
    if (!fileNameOf(context)) {
      return {};
    }
    /** @type {Set<string>} names the file declares with $state. */
    const stateNames = new Set();
    /** @type {object[]} effect calls seen before their $state declaration. */
    const pending = [];
    /**
     * @param {object} node the effect call node.
     */
    function checkEffect(node) {
      const callback = node.arguments?.[0];
      if (!callback || (callback.type !== "ArrowFunctionExpression" && callback.type !== "FunctionExpression")) {
        return;
      }
      const assignment = soleAssignmentIn(callback);
      if (assignment === null) {
        return;
      }
      pending.push({ node, target: assignment.target });
    }
    return {
      /**
       * @param {object} node the variable declarator node.
       */
      VariableDeclarator(node) {
        if (node.id?.type === "Identifier" && isStateCall(node.init)) {
          stateNames.add(node.id.name);
        }
      },
      CallExpression(node) {
        if (isEffectCall(node)) {
          checkEffect(node);
        }
      },
      /**
       * @param {object} node the program node.
       */
      "Program:exit"(node) {
        for (const entry of pending) {
          if (stateNames.has(entry.target)) {
            context.report({
              node: entry.node.callee,
              messageId: "stateSyncEffect",
              data: { target: entry.target },
            });
          }
        }
      },
    };
  },
};

export default noStateSyncEffect;
