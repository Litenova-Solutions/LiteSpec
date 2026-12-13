// The unpaired overflow-x refusal. A block that scrolls sideways carries
// role="region" and a tabindex, so a keyboard user can focus the region and
// scroll it. Horizontal scrolling without that pair strands keyboard users.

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
  return /(^|\/)(src\/lib\/components\/blocks|src\/lib\/domain|registry\/blocks)\//.test(fileName);
}

/**
 * The string literals an expression can produce, from the literal parts of
 * the expression as written.
 * @param {object} node the expression node.
 * @returns {string[]} the static strings in the expression.
 */
function stringsInExpression(node) {
  if (!node || typeof node !== "object") {
    return [];
  }
  if (node.type === "Literal" && typeof node.value === "string") {
    return [node.value];
  }
  if (node.type === "TemplateLiteral") {
    return (node.quasis ?? []).map((quasi) => quasi.value?.cooked ?? quasi.value?.raw ?? "");
  }
  if (node.type === "ConditionalExpression") {
    return [...stringsInExpression(node.consequent), ...stringsInExpression(node.alternate)];
  }
  if (node.type === "LogicalExpression" || node.type === "BinaryExpression") {
    return [...stringsInExpression(node.left), ...stringsInExpression(node.right)];
  }
  if (node.type === "ArrayExpression") {
    return (node.elements ?? []).flatMap((element) => stringsInExpression(element));
  }
  if (node.type === "TSAsExpression" || node.type === "TSSatisfiesExpression") {
    return stringsInExpression(node.expression);
  }
  return [];
}

/**
 * The strings one Svelte attribute value part holds.
 * @param {object} part the attribute value part node.
 * @returns {string[]} the static strings in the part.
 */
function stringsInValuePart(part) {
  if (!part || typeof part !== "object") {
    return [];
  }
  if (part.type === "SvelteLiteral") {
    return [String(part.value ?? "")];
  }
  if (part.type === "SvelteMustacheTag") {
    return stringsInExpression(part.expression);
  }
  return [];
}

/**
 * The class tokens on an element start tag, from the class attribute and
 * from class directives.
 * @param {object} startTag the Svelte start tag node.
 * @returns {string[]} the class tokens as written.
 */
function classTokensOf(startTag) {
  const tokens = [];
  for (const attribute of startTag?.attributes ?? []) {
    if (attribute.type === "SvelteAttribute" && attribute.key?.name === "class") {
      for (const part of attribute.value ?? []) {
        for (const text of stringsInValuePart(part)) {
          tokens.push(...text.split(/\s+/).filter((token) => token !== ""));
        }
      }
    }
    if (
      attribute.type === "SvelteDirective" &&
      attribute.kind === "Class" &&
      typeof attribute.key?.name?.name === "string"
    ) {
      tokens.push(attribute.key.name.name);
    }
  }
  return tokens;
}

/**
 * The overflow-x token of a class token list, ignoring variant prefixes
 * such as `md:` or `@md:`.
 * @param {string[]} tokens the class tokens as written.
 * @returns {string | null} the first horizontal overflow token, or null.
 */
function overflowXTokenOf(tokens) {
  for (const token of tokens) {
    if (token === "overflow-x-auto" || token === "overflow-x-scroll") {
      return token;
    }
    if (token.endsWith(":overflow-x-auto") || token.endsWith(":overflow-x-scroll")) {
      return token;
    }
  }
  return null;
}

/**
 * Whether an element start tag carries the scroll region pair: a role
 * attribute naming the region role.
 * @param {object} startTag the Svelte start tag node.
 * @returns {boolean} true when a role names the region role.
 */
function hasRegionRole(startTag) {
  for (const attribute of startTag?.attributes ?? []) {
    if (attribute.type !== "SvelteAttribute" || attribute.key?.name !== "role") {
      continue;
    }
    for (const part of attribute.value ?? []) {
      for (const text of stringsInValuePart(part)) {
        if (text.split(/\s+/).includes("region")) {
          return true;
        }
      }
    }
  }
  return false;
}

/**
 * Whether an element start tag carries a tabindex attribute.
 * @param {object} startTag the Svelte start tag node.
 * @returns {boolean} true when a tabindex attribute is present.
 */
function hasTabindex(startTag) {
  return (startTag?.attributes ?? []).some(
    (attribute) => attribute.type === "SvelteAttribute" && attribute.key?.name === "tabindex",
  );
}

/** @type {import("eslint").Rule.RuleModule} */
const noUnpairedOverflowX = {
  meta: {
    type: "problem",
    docs: {
      description:
        'Refuse `overflow-x-auto` and `overflow-x-scroll` in blocks without role="region" and tabindex.',
    },
    messages: {
      unpairedOverflowX:
        '"{{token}}" on a <{{tag}}> element needs role="region" and tabindex so keyboard users can scroll it. Add the pair, or stop the sideways scroll.',
    },
    schema: [],
  },
  create(context) {
    if (!isBlockFile(fileNameOf(context))) {
      return {};
    }
    return {
      /**
       * @param {object} node the Svelte element node.
       */
      SvelteElement(node) {
        const startTag = node.startTag;
        const token = overflowXTokenOf(classTokensOf(startTag));
        if (token === null) {
          return;
        }
        if (hasRegionRole(startTag) && hasTabindex(startTag)) {
          return;
        }
        const tag = node.name && typeof node.name.name === "string" ? node.name.name : "element";
        context.report({
          node: startTag ?? node,
          messageId: "unpairedOverflowX",
          data: { token, tag },
        });
      },
    };
  },
};

export default noUnpairedOverflowX;
