// The thin route script refusal. A route entry composes its screen and
// reads back query state; decision, filter, and mapping logic lives in
// the screen slice under src/lib/screens, where unit tests reach it. A
// `+page.svelte` script that starts its own queries, declares its own
// state, or defines its own functions carries that logic in the route,
// so this rule refuses those three forms in the instance script. Imports,
// props, derived wiring, and the rendered template stand.

import { fileNameOf } from "./markup.js";

/**
 * Call names that start data work a screen slice owns.
 * @type {ReadonlySet<string>}
 */
const DATA_CALLS = new Set([
  "createQuery",
  "createMutation",
  "createForm",
  "useQuery",
  "useMutation",
  "useQueryClient",
]);

/**
 * Whether the file is a route page component.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a +page.svelte file under src/routes.
 */
function isPageFile(fileName) {
  return /(?:^|\/)src\/routes\/(?:.*\/)?\+page\.svelte$/.test(fileName);
}

/**
 * Whether a script element is the module script, which the rule leaves.
 * @param {object} element the Svelte script element node.
 * @returns {boolean} true for the module script.
 */
function isModuleScript(element) {
  return (element.startTag?.attributes ?? []).some(
    (attribute) =>
      (attribute.type === "SvelteAttribute" && attribute.key?.name === "module"),
  );
}

/**
 * Every node inside a list of nodes, depth first, parents not followed.
 * @param {unknown} node a node, or a list of them.
 * @param {object[]} found the nodes found so far.
 * @returns {object[]} the nodes inside.
 */
function nodesInside(node, found = []) {
  if (Array.isArray(node)) {
    for (const child of node) {
      nodesInside(child, found);
    }
    return found;
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string") {
    return found;
  }
  found.push(node);
  for (const key of Object.keys(node)) {
    if (key !== "parent" && key !== "loc" && key !== "range") {
      nodesInside(node[key], found);
    }
  }
  return found;
}

/**
 * The data call name a call expression carries, or null.
 * @param {object} node the call expression node.
 * @returns {string | null} the call name.
 */
function dataCallNameOf(node) {
  const callee = node.callee;
  if (callee?.type === "Identifier" && DATA_CALLS.has(callee.name)) {
    return callee.name;
  }
  if (
    callee?.type === "MemberExpression" &&
    !callee.computed &&
    callee.property?.type === "Identifier" &&
    DATA_CALLS.has(callee.property.name)
  ) {
    return callee.property.name;
  }
  return null;
}

/**
 * Whether a declarator initializes its variable with `$state`.
 * @param {object} node the variable declarator node.
 * @returns {boolean} true for a $state declaration.
 */
function isStateDeclaration(node) {
  return (
    node.init?.type === "CallExpression" &&
    node.init.callee?.type === "Identifier" &&
    node.init.callee.name === "$state"
  );
}

/** @type {import("eslint").Rule.RuleModule} */
const thinRouteScript = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse data calls, $state declarations, and function declarations in a +page.svelte instance script. Move screen logic into the screen slice under src/lib/screens and compose it from the route.",
    },
    messages: {
      thickRouteScript:
        '"{{name}}" does screen work in the route script. Move it into the screen slice under src/lib/screens and compose that slice from this route.',
      routeState:
        '"{{name}}" declares route state in the +page script. Hold screen state in the screen slice under src/lib/screens and read it back here.',
    },
    schema: [],
  },
  create(context) {
    if (!isPageFile(fileNameOf(context))) {
      return {};
    }
    /**
     * @param {object} element the Svelte script element node.
     */
    function checkInstanceScript(element) {
      if (isModuleScript(element)) {
        return;
      }
      for (const node of nodesInside(element.body ?? [])) {
        if (node.type === "CallExpression") {
          const name = dataCallNameOf(node);
          if (name !== null) {
            context.report({ node: node.callee, messageId: "thickRouteScript", data: { name } });
          }
        } else if (node.type === "FunctionDeclaration") {
          context.report({
            node: node.id ?? node,
            messageId: "thickRouteScript",
            data: { name: node.id?.name ?? "a function" },
          });
        } else if (node.type === "VariableDeclarator" && isStateDeclaration(node)) {
          context.report({
            node: node.id,
            messageId: "routeState",
            data: { name: node.id?.name ?? "state" },
          });
        }
      }
    }
    return {
      SvelteScriptElement: checkInstanceScript,
    };
  },
};

export default thinRouteScript;
