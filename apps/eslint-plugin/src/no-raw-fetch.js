// The raw fetch refusal. Reads and writes reach the API through the
// generated client in the product package, which owns transport, headers,
// and refusal mapping, so a page, screen, or module never calls the global
// `fetch` itself. The app API client under src/lib/app/api, generated
// client files by suffix (`.generated.ts` and `.gen.ts`), and the server
// hook that proxies browser calls to the API host keep their own fetch
// calls because transport glue owns them.

import { fileNameOf } from "./markup.js";

/**
 * Whether the file keeps its own fetch calls by design: the app API
 * client, a generated client file by suffix (`.generated.ts` or
 * `.gen.ts`), or the server proxy hook.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a transport file.
 */
function isTransportFile(fileName) {
  return (
    fileName.includes("src/lib/app/api/") ||
    /(^|\/)[^/]*\.(generated|gen)\.ts$/.test(fileName) ||
    fileName.endsWith("src/hooks.server.ts") ||
    fileName.endsWith("/hooks.server.ts")
  );
}

/**
 * Whether a call node calls the global fetch.
 * @param {object} node the call expression node.
 * @returns {boolean} true for a global fetch call.
 */
function isFetchCall(node) {
  const callee = node.callee;
  if (callee?.type === "Identifier" && callee.name === "fetch") {
    return true;
  }
  return (
    callee?.type === "MemberExpression" &&
    callee.object?.type === "Identifier" &&
    callee.object.name === "globalThis" &&
    (callee.computed
      ? callee.property?.type === "Literal" && callee.property.value === "fetch"
      : callee.property?.type === "Identifier" && callee.property.name === "fetch")
  );
}

/** @type {import("eslint").Rule.RuleModule} */
const noRawFetch = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse calls to the global fetch outside the app API client, generated client files by suffix (.generated.ts and .gen.ts), and the server proxy hook. Reads and writes go through the generated client in the product package.",
    },
    messages: {
      rawFetch:
        "A raw fetch call bypasses the generated client. Call the operation from the product API package instead, and let it own transport and refusal mapping.",
    },
    schema: [],
  },
  create(context) {
    if (isTransportFile(fileNameOf(context))) {
      return {};
    }
    return {
      /**
       * @param {object} node the call expression node.
       */
      CallExpression(node) {
        if (isFetchCall(node)) {
          context.report({ node: node.callee, messageId: "rawFetch" });
        }
      },
    };
  },
};

export default noRawFetch;
