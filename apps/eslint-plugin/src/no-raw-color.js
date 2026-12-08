// The raw color refusal. Every color in the app comes from the theme in
// app.css, so no other app file writes a hex color or a color function.
// The ban covers every app file except app.css itself.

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
 * Whether the file holds the theme, which keeps raw values by design.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for the app theme file.
 */
function isThemeFile(fileName) {
  return fileName.endsWith("app.css");
}

/**
 * Whether a literal is the module source of an import or export, which
 * names a path rather than a color.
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
 * The raw colors of a string in written order, deduplicated.
 * @param {string} value the string as written.
 * @returns {string[]} the raw colors in the string.
 */
function rawColorsIn(value) {
  const text = String(value);
  const hits = [];
  const hex = /(?:^|[\s:,;(\[])#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})(?=$|[\s;,)\]"'])/g;
  let match = hex.exec(text);
  while (match !== null) {
    const inner = match[0].match(/#[0-9a-fA-F]{3,8}/);
    if (inner) {
      hits.push({ index: match.index, color: inner[0] });
    }
    match = hex.exec(text);
  }
  const functional = /\b(?:rgba?|hsla?|oklch|oklab)\s*\([^)]+\)/gi;
  match = functional.exec(text);
  while (match !== null) {
    hits.push({ index: match.index, color: match[0] });
    match = functional.exec(text);
  }
  hits.sort((first, second) => first.index - second.index);
  const found = [];
  for (const hit of hits) {
    if (!found.includes(hit.color)) {
      found.push(hit.color);
    }
  }
  return found;
}

/** @type {import("eslint").Rule.RuleModule} */
const noRawColor = {
  meta: {
    type: "problem",
    docs: {
      description: "Refuse raw color literals in every app file except app.css.",
    },
    messages: {
      rawColor: 'Raw color "{{color}}" bypasses the theme. Define the color in app.css instead.',
    },
    schema: [],
  },
  create(context) {
    if (isThemeFile(fileNameOf(context))) {
      return {};
    }
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    return {
      /**
       * @param {object} node the string literal node.
       */
      Literal(node) {
        if (typeof node.value !== "string") {
          return;
        }
        if (isImportOrExportSource(node, sourceCode)) {
          return;
        }
        for (const color of rawColorsIn(node.value)) {
          context.report({ node, messageId: "rawColor", data: { color } });
        }
      },
      /**
       * @param {object} node the template literal node.
       */
      TemplateLiteral(node) {
        if (isImportOrExportSource(node, sourceCode)) {
          return;
        }
        for (const quasi of node.quasis ?? []) {
          for (const color of rawColorsIn(quasi.value.cooked ?? quasi.value.raw ?? "")) {
            context.report({ node: quasi, messageId: "rawColor", data: { color } });
          }
        }
      },
      /**
       * @param {object} node the Svelte attribute node.
       */
      SvelteAttribute(node) {
        const name = node.key ? node.key.name : "";
        for (const value of node.value ?? []) {
          if (value.type !== "SvelteLiteral") {
            continue;
          }
          if (name === "href" && String(value.value).trim().startsWith("#")) {
            continue;
          }
          for (const color of rawColorsIn(value.value)) {
            context.report({ node: value, messageId: "rawColor", data: { color } });
          }
        }
      },
    };
  },
};

export default noRawColor;
