// The class text the layout and arbitrary value rules read. A class string
// reaches the rules from a static class attribute, from an expression in
// braces, from a template string, or from a cn or tv call, so the helpers
// below name each of those positions once and both rules share them.

/**
 * The class heads that set geometry the layout components own. Each entry
 * is the text before the first dash of a utility, after variant prefixes
 * such as `md:` are removed. `flex` and `grid` match with or without a
 * suffix and are handled beside this set.
 * @type {Set<string>}
 */
export const layoutHeads = new Set([
  "m",
  "mt",
  "mr",
  "mb",
  "ml",
  "mx",
  "my",
  "ms",
  "me",
  "p",
  "pt",
  "pr",
  "pb",
  "pl",
  "px",
  "py",
  "ps",
  "pe",
  "gap",
  "space",
  "w",
  "h",
  "size",
  "min",
  "max",
  "col",
  "row",
  "items",
  "justify",
  "self",
  "place",
  "inset",
  "top",
  "left",
  "right",
  "bottom",
]);

/**
 * The call names whose string arguments build class lists.
 * @type {Set<string>}
 */
const classCallNames = new Set(["cn", "tv"]);

/**
 * The node types a class string may sit inside on its way to a class
 * position, such as the branches of a conditional in a class expression or
 * the expressions of a template string.
 * @type {Set<string>}
 */
const transparentWrappers = new Set([
  "ArrayExpression",
  "ConditionalExpression",
  "LogicalExpression",
  "SvelteMustacheTag",
  "TemplateLiteral",
]);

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
 * Whether the file holds only custom drawing.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a `*.visual.svelte` file.
 */
export function isVisualFile(fileName) {
  return fileName.endsWith(".visual.svelte");
}

/**
 * The tokens of one class string in written order.
 * @param {string} value the class string as written.
 * @returns {string[]} the whitespace-separated tokens.
 */
export function splitClassTokens(value) {
  return String(value)
    .split(/\s+/)
    .map((token) => token.trim())
    .filter((token) => token.length > 0);
}

/**
 * The token without its variant prefixes.
 * @param {string} token the class token as written.
 * @returns {string} the token after the last colon.
 */
function withoutVariants(token) {
  const index = token.lastIndexOf(":");
  return index === -1 ? token : token.slice(index + 1);
}

/**
 * Whether a class token sets geometry the layout components own.
 * @param {string} token the class token as written.
 * @returns {boolean} true for a layout or spacing utility.
 */
export function isLayoutUtilityToken(token) {
  const base = withoutVariants(token);
  if (base === "flex" || base === "grid") {
    return true;
  }
  if (base.startsWith("flex-") || base.startsWith("grid-")) {
    return true;
  }
  const dash = base.indexOf("-");
  if (dash === -1) {
    return false;
  }
  return layoutHeads.has(base.slice(0, dash));
}

/**
 * Whether a class token carries an arbitrary value or property.
 * @param {string} token the class token as written.
 * @returns {boolean} true for a `-[...]` value or a `[...]` property.
 */
export function isArbitraryToken(token) {
  const base = withoutVariants(token);
  return base.includes("[") && base.includes("]");
}

/**
 * The name a call expression invokes, or null when it is not a plain call.
 * @param {object} node the ESTree call node.
 * @returns {string|null} the callee name.
 */
function calledName(node) {
  const callee = node.callee;
  if (callee && callee.type === "Identifier") {
    return callee.name;
  }
  return null;
}

/**
 * Whether a string or template literal sits in a class position: a static
 * class attribute, an expression a class attribute holds, or a cn or tv
 * argument. A string elsewhere, such as a route id passed to resolve() or a
 * message, holds no class list.
 * @param {object} node the string or template literal node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {boolean} true when the literal builds a class list.
 */
export function isClassStringLiteral(node, sourceCode) {
  let ancestors = [];
  if (typeof sourceCode.getAncestors === "function") {
    ancestors = sourceCode.getAncestors(node);
  }
  for (let index = ancestors.length - 1; index >= 0; index -= 1) {
    const parent = ancestors[index];
    if (parent.type === "SvelteAttribute") {
      return parent.key && parent.key.name === "class";
    }
    if (parent.type === "CallExpression") {
      return classCallNames.has(calledName(parent));
    }
    if (transparentWrappers.has(parent.type)) {
      continue;
    }
    return false;
  }
  return false;
}
