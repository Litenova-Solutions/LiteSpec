// The style element refusal. Layout and state styling come from stock
// primitives and the Tailwind stylesheet, so a route or a reusable block
// carries no `<style>` block of its own.

/**
 * The file name the rule runs on, with separators normalized.
 * @param {object} context the rule context of the file under lint.
 * @returns {string} the file name, or an empty string when unknown.
 */
function fileNameOf(context) {
  const name = context.physicalFilename ?? context.filename ?? "";
  return String(name).replace(/\\/g, "/");
}

/**
 * Whether the file is a reusable block file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file under src/lib/components/blocks or
 * registry/blocks.
 */
function isBlockFile(fileName) {
  return /(^|\/)(src\/lib\/components\/blocks|registry\/blocks)\//.test(fileName);
}

/**
 * Whether the file is a route or a reusable block file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file under src/routes or
 * src/lib/components/blocks or registry/blocks.
 */
function isScopedFile(fileName) {
  return (
    fileName.includes("src/routes/") || isBlockFile(fileName)
  );
}

/** @type {import("eslint").Rule.RuleModule} */
const noStyleElement = {
  meta: {
    type: "problem",
    docs: {
      description: "Refuse `<style>` elements in route and reusable block files.",
    },
    messages: {
      styleElement:
        "A `<style>` element bypasses the theme. Move the styles into app.css and name the classes on the element instead.",
    },
    schema: [],
  },
  create(context) {
    if (!isScopedFile(fileNameOf(context))) {
      return {};
    }
    /**
     * @param {object} node the style element node.
     */
    function checkStyleElement(node) {
      context.report({ node, messageId: "styleElement" });
    }
    return {
      SvelteStyleElement: checkStyleElement,
      /**
       * @param {object} node the Svelte element node.
       */
      SvelteElement(node) {
        const name = node.name && node.name.name;
        if (name === "style") {
          checkStyleElement(node);
        }
      },
    };
  },
};

export default noStyleElement;
