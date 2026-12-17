// The legacy store refusal. Svelte 5 components hold state in runes and
// read navigation and server state through `$app/state` getters, so no
// file imports the store contracts from `svelte/store` or `$app/stores`.
// A store read splits reactivity across two models, and each conversion
// between them adds a copy that can go stale.

/**
 * Import sources that name a legacy store contract.
 * @type {ReadonlySet<string>}
 */
const STORE_SOURCES = new Set(["svelte/store", "$app/stores"]);

/**
 * The static string of an import source node.
 * @param {object | null | undefined} node the source node.
 * @returns {string | null} the source as written, or null.
 */
function sourceOf(node) {
  if (node?.type === "Literal" && typeof node.value === "string") {
    return node.value;
  }
  if (node?.type === "TemplateLiteral" && (node.expressions ?? []).length === 0) {
    const quasi = node.quasis?.[0];
    const cooked = quasi?.value?.cooked ?? quasi?.value?.raw;
    return typeof cooked === "string" ? cooked : null;
  }
  return null;
}

/** @type {import("eslint").Rule.RuleModule} */
const noLegacySvelteStores = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse imports from svelte/store and $app/stores. Hold state in runes and read app state through $app/state getters instead.",
    },
    messages: {
      legacyStore:
        'Import "{{source}}" uses a legacy store contract. Hold state in runes and read app state through $app/state getters instead.',
    },
    schema: [],
  },
  create(context) {
    /**
     * @param {object} node the import declaration node.
     */
    function checkImport(node) {
      const source = sourceOf(node.source);
      if (source === null || !STORE_SOURCES.has(source)) {
        return;
      }
      context.report({ node: node.source, messageId: "legacyStore", data: { source } });
    }
    return {
      ImportDeclaration: checkImport,
      /**
       * @param {object} node the dynamic import node.
       */
      ImportExpression(node) {
        const source = sourceOf(node.source);
        if (source === null || !STORE_SOURCES.has(source)) {
          return;
        }
        context.report({ node: node.source, messageId: "legacyStore", data: { source } });
      },
    };
  },
};

export default noLegacySvelteStores;
