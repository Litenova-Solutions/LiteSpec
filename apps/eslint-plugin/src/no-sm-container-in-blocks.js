// The small container variant refusal. A reusable block switches layout at
// the medium or large container width, never at the small one, so the same
// block keeps one calm layout in narrow panels and wide pages alike. The
// `@sm:` container variant is refused in block files.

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
  return /(^|\/)(src\/lib\/components\/blocks|src\/lib\/components\/product|registry\/blocks)\//.test(fileName);
}

/**
 * Whether a class token uses the small container variant.
 * @param {string} token the class token as written.
 * @returns {boolean} true for a token carrying the `@sm:` variant.
 */
function isSmContainerToken(token) {
  return token.startsWith("@sm:") || token.includes(":@sm:");
}

/**
 * The small container tokens in a class string, deduplicated in written
 * order.
 * @param {string} value the class string as written.
 * @returns {string[]} the offending class tokens.
 */
function smTokensIn(value) {
  const found = [];
  for (const token of String(value).split(/\s+/)) {
    if (token !== "" && isSmContainerToken(token) && !found.includes(token)) {
      found.push(token);
    }
  }
  return found;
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
  if (node.type === "CallExpression") {
    return (node.arguments ?? []).flatMap((argument) => stringsInExpression(argument));
  }
  return [];
}

/**
 * Whether a literal is the module source of an import or export, which
 * names a path rather than a class list.
 * @param {object} node the literal node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {boolean} true when the literal is an import or export source.
 */
function isImportOrExportSource(node, sourceCode) {
  if (typeof sourceCode.getAncestors !== "function") {
    return false;
  }
  const ancestors = sourceCode.getAncestors(node);
  const parent = ancestors[ancestors.length - 1];
  if (!parent) {
    return false;
  }
  if (parent.type === "ImportDeclaration") {
    return parent.source === node;
  }
  if (parent.type === "ExportNamedDeclaration" || parent.type === "ExportAllDeclaration") {
    return parent.source === node;
  }
  return false;
}

/**
 * Whether a node sits inside a Svelte mustache tag, where the class
 * attribute handler already reads its strings.
 * @param {object} node the literal node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {boolean} true inside a mustache tag.
 */
function isInMustacheTag(node, sourceCode) {
  if (typeof sourceCode.getAncestors !== "function") {
    return false;
  }
  return sourceCode.getAncestors(node).some((ancestor) => ancestor.type === "SvelteMustacheTag");
}

/** @type {import("eslint").Rule.RuleModule} */
const noSmContainerInBlocks = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse the `@sm:` container variant in reusable block files; blocks switch at `@md:` or `@lg:`.",
    },
    messages: {
      smContainer:
        '"{{token}}" switches a block at the small container width. Switch reusable blocks at @md: or @lg: instead.',
    },
    schema: [],
  },
  create(context) {
    if (!isBlockFile(fileNameOf(context))) {
      return {};
    }
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    /**
     * @param {object} reportNode the node to report on.
     * @param {string} value the class string as written.
     */
    function reportString(reportNode, value) {
      for (const token of smTokensIn(value)) {
        context.report({ node: reportNode, messageId: "smContainer", data: { token } });
      }
    }
    return {
      /**
       * @param {object} node the string literal node.
       */
      Literal(node) {
        if (typeof node.value !== "string") {
          return;
        }
        if (isImportOrExportSource(node, sourceCode) || isInMustacheTag(node, sourceCode)) {
          return;
        }
        reportString(node, node.value);
      },
      /**
       * @param {object} node the template literal node.
       */
      TemplateLiteral(node) {
        if (isInMustacheTag(node, sourceCode)) {
          return;
        }
        for (const quasi of node.quasis ?? []) {
          reportString(quasi, quasi.value?.cooked ?? quasi.value?.raw ?? "");
        }
      },
      /**
       * @param {object} node the Svelte attribute node.
       */
      SvelteAttribute(node) {
        if (!node.key || node.key.name !== "class") {
          return;
        }
        for (const value of node.value ?? []) {
          if (value.type === "SvelteLiteral") {
            reportString(value, value.value ?? "");
          } else if (value.type === "SvelteMustacheTag") {
            for (const text of stringsInExpression(value.expression)) {
              reportString(value, text);
            }
          }
        }
      },
      /**
       * @param {object} node the Svelte directive node.
       */
      SvelteDirective(node) {
        if (node.kind !== "Class") {
          return;
        }
        const token = node.key?.name?.name;
        if (typeof token === "string" && isSmContainerToken(token)) {
          context.report({ node, messageId: "smContainer", data: { token } });
        }
      },
    };
  },
};

export default noSmContainerInBlocks;
