// Shared reading of Svelte markup for the layout rules: the file a rule runs
// on, the class tokens an element carries, the base class of a token, and the
// root element of a component. A class token is read from a `class`
// attribute, from a `class:` directive, and from string pieces inside an
// expression, so a class built by a helper or a branch is still checked.

/**
 * The file name the rule runs on, with separators normalized.
 * @param {object} context the rule context of the file under lint.
 * @returns {string} the file name, or an empty string when unknown.
 */
export function fileNameOf(context) {
  const name = context.physicalFilename ?? context.filename ?? "";
  return String(name).replace(/\\/g, "/");
}

/**
 * Whether the file was written by `litespec sync`: either its filename
 * carries `.generated.<ext>` or its source starts with
 * `// Written by litespec sync`.
 * @param {object} context the rule context of the file under lint.
 * @returns {boolean} true for a sync-generated file.
 */
export function isGeneratedSyncFile(context) {
  const fileName = fileNameOf(context);
  if (/\.generated\.[a-z0-9.]+$/i.test(fileName)) {
    return true;
  }
  const sourceCode = context.sourceCode ?? context.getSourceCode?.();
  const text = sourceCode?.text ?? "";
  return text.trimStart().startsWith("// Written by litespec sync");
}

/**
 * Whether the file is a UI Registry item or a reusable block file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a file under src/lib/components/blocks or
 * registry/blocks.
 */
export function isBlockFile(fileName) {
  return /(^|\/)(src\/lib\/components\/blocks|registry\/blocks)\//.test(fileName);
}

/**
 * The base class of a token: the part after the last variant separator that
 * sits outside square brackets.
 * @param {string} token the class token as written.
 * @returns {string} the base class, with any leading `!` or `-` still on it.
 */
export function baseOf(token) {
  let depth = 0;
  let start = 0;
  for (let index = 0; index < token.length; index += 1) {
    const char = token[index];
    if (char === "[") {
      depth += 1;
    } else if (char === "]") {
      depth = Math.max(0, depth - 1);
    } else if (char === ":" && depth === 0) {
      start = index + 1;
    }
  }
  return token.slice(start);
}

/**
 * The class a token names with its variant, its `!` marks and its arbitrary
 * value removed. A leading `-` stays, because a negative margin is still a
 * margin.
 * @param {string} token the class token as written.
 * @returns {string} the class core, such as `-mt-2` for `md:-mt-2!`.
 */
export function coreOf(token) {
  return baseOf(token).replace(/^!+/, "").replace(/!$/, "");
}

/**
 * Every static string inside an expression: string literals, template text,
 * and object keys, wherever they sit.
 * @param {unknown} node an expression node, or a list of them.
 * @param {string[]} [found] the strings found so far.
 * @returns {string[]} the static strings in the expression, in written order.
 */
export function stringsInExpression(node, found = []) {
  if (Array.isArray(node)) {
    for (const child of node) {
      stringsInExpression(child, found);
    }
    return found;
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string") {
    return found;
  }
  if (node.type === "Literal" && typeof node.value === "string") {
    found.push(node.value);
    return found;
  }
  if (node.type === "TemplateLiteral") {
    found.push(...(node.quasis ?? []).map((quasi) => quasi.value?.cooked ?? quasi.value?.raw ?? ""));
    stringsInExpression(node.expressions, found);
    return found;
  }
  for (const key of Object.keys(node)) {
    if (key !== "parent" && key !== "loc" && key !== "range") {
      stringsInExpression(node[key], found);
    }
  }
  return found;
}

/**
 * The class tokens of an element's `class` attribute and `class:` directives.
 * @param {object} element the Svelte element node.
 * @returns {{ token: string, core: string, node: object }[]} each token as
 * written, its class core, and the attribute or directive it came from.
 */
export function classTokensOf(element) {
  const found = [];
  for (const attribute of element.startTag?.attributes ?? []) {
    if (attribute.type === "SvelteAttribute" && attribute.key?.name === "class") {
      for (const part of attribute.value ?? []) {
        const texts =
          part.type === "SvelteLiteral"
            ? [part.value ?? ""]
            : part.type === "SvelteMustacheTag"
              ? stringsInExpression(part.expression)
              : [];
        for (const text of texts) {
          for (const token of String(text).split(/\s+/)) {
            if (token !== "") {
              found.push({ token, core: coreOf(token), node: attribute });
            }
          }
        }
      }
    } else if (attribute.type === "SvelteDirective" && attribute.kind === "Class") {
      const token = attribute.key?.name?.name;
      if (typeof token === "string") {
        found.push({ token, core: coreOf(token), node: attribute });
      }
    }
  }
  return found;
}

/**
 * Whether a top-level template node draws something: an element, a block, or
 * text that is not only whitespace. Script, style, comments, the `svelte:`
 * meta elements, and snippet blocks draw nothing on their own: a snippet
 * declares a reusable template fragment and renders only where it is called.
 * @param {object} node a top-level node of the component.
 * @returns {boolean} true when the node draws something.
 */
function isMarkup(node) {
  if (node.type === "SvelteText") {
    return String(node.value ?? "").trim() !== "";
  }
  if (
    node.type === "SvelteScriptElement" ||
    node.type === "SvelteStyleElement" ||
    node.type === "SvelteHTMLComment" ||
    node.type === "SvelteSnippetBlock"
  ) {
    return false;
  }
  if (node.type === "SvelteElement") {
    return !String(node.name?.name ?? "").startsWith("svelte:");
  }
  return true;
}

/**
 * The root elements of a list of template nodes. A component with one root
 * element has that element as its root. A single `{#if}` block at the top has
 * the root of each branch. Snippet declarations beside the root do not count
 * as top-level markup. Two or more markup nodes have no root to check.
 * @param {object[]} nodes the top-level template nodes.
 * @returns {object[]} the root element nodes.
 */
export function rootElementsOf(nodes) {
  const markup = nodes.filter(isMarkup);
  if (markup.length !== 1) {
    return [];
  }
  const [only] = markup;
  if (only.type === "SvelteElement") {
    return [only];
  }
  if (only.type === "SvelteIfBlock") {
    return [...rootElementsOf(only.children ?? []), ...rootElementsOf(only.else?.children ?? [])];
  }
  return [];
}
