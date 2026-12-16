// The route permission gate refusal. The generated screen contract names
// the permissions a screen needs, and a route or screen component that
// implements such a screen gates its content on those permissions before
// it renders the page template. Without the gate the template draws for a
// reader the screen never meant to admit, and the refusal state stays
// unreachable. A screen with no permissions, or with no contract entry,
// has nothing to gate and stands.

import fs from "node:fs";
import path from "node:path";
import { fileNameOf } from "./markup.js";

const contractPath = path.join("src", "lib", "app", "screen-contracts.generated.ts");

/** The parsed text of each contract file, keyed by path and modification time. */
const contractCache = new Map();

/**
 * The file stats, or null when the path does not exist.
 * @param {string} candidate the path to inspect.
 * @returns {fs.Stats | null} the stats, or null.
 */
function statOrNull(candidate) {
  try {
    return fs.statSync(candidate);
  } catch {
    return null;
  }
}

/**
 * The text of the nearest screen contract above a file, or null when no
 * contract exists. The text is read again only when the file changed.
 * @param {string} fileName the normalized name of the linted file.
 * @returns {string | null} the contract text.
 */
function contractTextAbove(fileName) {
  let directory = path.dirname(path.resolve(fileName));
  for (;;) {
    const candidate = path.join(directory, contractPath);
    const stat = statOrNull(candidate);
    if (stat !== null) {
      const cached = contractCache.get(candidate);
      if (cached !== undefined && cached.mtimeMs === stat.mtimeMs) {
        return cached.text;
      }
      const text = fs.readFileSync(candidate, "utf8");
      contractCache.set(candidate, { mtimeMs: stat.mtimeMs, text });
      return text;
    }
    const parent = path.dirname(directory);
    if (parent === directory) {
      return null;
    }
    directory = parent;
  }
}

/**
 * Escape a string for use inside a regular expression.
 * @param {string} text the text to escape.
 * @returns {string} the escaped text.
 */
function escapeRegExp(text) {
  return text.replace(/[.*+?^${}()|[\]\\/-]/g, "\\$&");
}

/**
 * The index of the brace that closes the opening brace at `open`, or -1.
 * Braces inside strings and comments do not count.
 * @param {string} text the contract text.
 * @param {number} open the index of the opening brace.
 * @returns {number} the closing brace index, or -1.
 */
function closingBraceOf(text, open) {
  let depth = 0;
  let quote = null;
  let inLineComment = false;
  let inBlockComment = false;
  for (let index = open; index < text.length; index += 1) {
    const char = text[index];
    const next = text[index + 1] ?? "";
    if (inLineComment) {
      if (char === "\n") {
        inLineComment = false;
      }
      continue;
    }
    if (inBlockComment) {
      if (char === "*" && next === "/") {
        inBlockComment = false;
        index += 1;
      }
      continue;
    }
    if (quote !== null) {
      if (char === "\\") {
        index += 1;
      } else if (char === quote) {
        quote = null;
      }
      continue;
    }
    if (char === "/" && next === "/") {
      inLineComment = true;
      index += 1;
    } else if (char === "/" && next === "*") {
      inBlockComment = true;
      index += 1;
    } else if (char === '"' || char === "'" || char === "`") {
      quote = char;
    } else if (char === "{") {
      depth += 1;
    } else if (char === "}") {
      depth -= 1;
      if (depth === 0) {
        return index;
      }
    }
  }
  return -1;
}

/**
 * The contract entry text for a screen, or null when it has none.
 * @param {string} text the contract text.
 * @param {string} screen the screen id.
 * @returns {string | null} the entry text inside its braces.
 */
function entryOf(text, screen) {
  const key = new RegExp(`"${escapeRegExp(screen)}"\\s*:\\s*\\{`).exec(text);
  if (key === null) {
    return null;
  }
  const open = key.index + key[0].length - 1;
  const close = closingBraceOf(text, open);
  return close === -1 ? null : text.slice(open + 1, close);
}

/**
 * The permission ids a contract entry names, in written order.
 * @param {string} entry the entry text inside its braces.
 * @returns {string[]} the permission ids.
 */
function permissionsOf(entry) {
  const match = /permissions\s*:\s*\[([^\]]*)\]/.exec(entry);
  if (match === null) {
    return [];
  }
  return [...match[1].matchAll(/"([^"]+)"/g)].map((hit) => hit[1]);
}

/**
 * Unwrap the `as const` and `satisfies` wrappers around an expression.
 * @param {object | null | undefined} node the expression node.
 * @returns {object | null | undefined} the expression under the wrappers.
 */
function unwrapExpression(node) {
  let current = node;
  while (
    current &&
    (current.type === "TSAsExpression" ||
      current.type === "TSSatisfiesExpression" ||
      current.type === "TSNonNullExpression")
  ) {
    current = current.expression;
  }
  return current;
}

/**
 * The screen id a `litespec` mark in one statement names, or null.
 * @param {object} statement a top-level statement of a script element.
 * @returns {string | null} the screen id.
 */
function implementsInStatement(statement) {
  if (statement.type !== "ExportNamedDeclaration" || statement.declaration?.type !== "VariableDeclaration") {
    return null;
  }
  for (const declarator of statement.declaration.declarations) {
    if (declarator.id.type !== "Identifier" || declarator.id.name !== "litespec") {
      continue;
    }
    const object = unwrapExpression(declarator.init);
    if (object?.type !== "ObjectExpression") {
      continue;
    }
    for (const property of object.properties) {
      const key = property.key?.type === "Identifier" ? property.key.name : property.key?.value;
      if (key === "implements" && property.value?.type === "Literal" && typeof property.value.value === "string") {
        return String(property.value.value).replace(/#.*/, "");
      }
    }
  }
  return null;
}

/**
 * The screen id a Svelte file's `litespec` mark names, or null.
 * @param {object} program the Program node of the Svelte file.
 * @returns {string | null} the screen id.
 */
function implementsOf(program) {
  for (const element of program.body) {
    if (element.type !== "SvelteScriptElement") {
      continue;
    }
    for (const statement of element.body ?? []) {
      const screen = implementsInStatement(statement);
      if (screen !== null) {
        return screen;
      }
    }
  }
  return null;
}

/**
 * Whether the file is one the rule covers: a route component, a screen
 * slice component, or a module screen component.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isScopedFile(fileName) {
  if (!fileName.endsWith(".svelte")) {
    return false;
  }
  return (
    fileName.includes("src/routes/") ||
    fileName.includes("src/lib/screens/") ||
    /(?:^|\/)src\/lib\/modules\/[^/]+\/screens\//.test(fileName)
  );
}

/**
 * Whether an identifier name reads as a permission gate: a permission
 * check, an authorization check, or a plain `can` question.
 * @param {string} name the identifier name.
 * @returns {boolean} true when the name gates on permission.
 */
function isGateName(name) {
  return name === "can" || /permission/i.test(name) || /authori[sz]/i.test(name);
}

/** @type {import("eslint").Rule.RuleModule} */
const routePermissionGate = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Require a route or screen component whose screen contract names permissions to gate its content on them, by a permission or authorization check in the file. A screen with no permissions or no contract entry stands.",
    },
    messages: {
      missingPermissionGate:
        '"{{screen}}" needs {{permissions}}, and this file renders it with no permission gate. Check the permission before the template renders, so a reader without it sees the refusal state instead.',
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (!isScopedFile(fileName)) {
      return {};
    }
    let gated = false;
    return {
      /**
       * @param {object} node the identifier node.
       */
      Identifier(node) {
        if (isGateName(node.name)) {
          gated = true;
        }
      },
      /**
       * @param {object} node the Program node, whose body holds the scripts.
       */
      "Program:exit"(node) {
        if (gated) {
          return;
        }
        const text = contractTextAbove(fileName);
        if (text === null) {
          return;
        }
        const screen = implementsOf(node);
        if (screen === null) {
          return;
        }
        const entry = entryOf(text, screen);
        if (entry === null) {
          return;
        }
        const permissions = permissionsOf(entry);
        if (permissions.length === 0) {
          return;
        }
        context.report({
          node,
          loc: { line: 1, column: 0 },
          messageId: "missingPermissionGate",
          data: { screen, permissions: permissions.join(", ") },
        });
      },
    };
  },
};

export default routePermissionGate;
