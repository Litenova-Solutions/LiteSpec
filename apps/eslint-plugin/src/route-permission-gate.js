// The route permission gate refusal. The generated screen contract names
// the permissions a screen needs, and a route or screen component that
// implements such a screen gates its content on every declared permission
// before it renders the page template. Without checking every declared
// permission, the template draws for a reader the screen never meant to
// admit, or misses one required capability behind a generic flag. A screen
// with no permissions, or with no contract entry, has nothing to gate and
// stands. A screen slice may instead import its `{screen}Permissions`
// tuple from the generated queries file in its own folder and pass that
// tuple to the gate; the tuple counts only when it matches the contract
// permissions exactly, and a missing or drifted tuple gates nothing. A route
// may also read its entry `const contract = screens["<screenId>"]` from
// `screen-contracts.generated.ts` and gate on `contract.permissions`.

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
      const splitDir = path.join(path.dirname(candidate), "screen-contracts");
      const splitFiles = listSplitContracts(splitDir);
      let maxMtime = stat.mtimeMs;
      for (const file of splitFiles) {
        const splitStat = statOrNull(file);
        if (splitStat !== null && splitStat.mtimeMs > maxMtime) {
          maxMtime = splitStat.mtimeMs;
        }
      }
      const cacheKey = `${candidate}|${splitFiles.length}`;
      const cached = contractCache.get(cacheKey);
      if (cached !== undefined && cached.mtimeMs === maxMtime) {
        return cached.text;
      }
      const parts = [fs.readFileSync(candidate, "utf8")];
      for (const file of splitFiles) {
        parts.push(fs.readFileSync(file, "utf8"));
      }
      const text = parts.join("\n");
      contractCache.set(cacheKey, { mtimeMs: maxMtime, text });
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
 * The sorted list of split generated screen contract files, or an empty array when absent.
 * @param {string} splitDir the sibling screen-contracts folder path.
 * @returns {string[]} absolute file paths.
 */
function listSplitContracts(splitDir) {
  try {
    return fs
      .readdirSync(splitDir)
      .filter((name) => name.endsWith(".generated.ts"))
      .sort()
      .map((name) => path.join(splitDir, name));
  } catch {
    return [];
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
  const escaped = escapeRegExp(screen);
  const key = new RegExp(`"${escaped}"\\s*:\\s*\\{`).exec(text);
  const open = key !== null
    ? key.index + key[0].length - 1
    : (new RegExp(`\\{[\\s\\r\\n]+id\\s*:\\s*"${escaped}"`).exec(text)?.index ?? -1);
  if (open === -1) {
    return null;
  }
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
  return [...match[1].matchAll(/["']([^"']+)["']/g)].map((hit) => hit[1]);
}

/** The text of each generated slice file, keyed by path and modification time. */
const sliceCache = new Map();

/**
 * Whether an imported name names a generated permissions tuple, such as
 * `expenseListPermissions`.
 * @param {string} name the imported binding name.
 * @returns {boolean} true for a `{screen}Permissions` name.
 */
function isPermissionsTupleName(name) {
  return name.length > "Permissions".length && name.endsWith("Permissions");
}

/**
 * Whether a generated tuple matches the contract permissions exactly, in
 * the same order.
 * @param {string[]} tuple the permissions the generated slice file names.
 * @param {string[]} permissions the permissions the contract entry names.
 * @returns {boolean} true when both lists are the same.
 */
function samePermissions(tuple, permissions) {
  return tuple.length === permissions.length && tuple.every((value, index) => value === permissions[index]);
}

/**
 * The literal permission tuple the generated queries file beside the
 * linted file exports under one name, or null when the import does not
 * resolve to a `queries.generated.ts` file under `src/lib/screens/` or
 * the file names no such export. The text is read again only when the
 * file changed.
 * @param {string} fileName the normalized name of the linted file.
 * @param {string} source the import specifier.
 * @param {string} exportedName the imported binding name.
 * @returns {string[] | null} the tuple values, or null.
 */
function generatedPermissionsOf(fileName, source, exportedName) {
  if (!source.startsWith("./") && !source.startsWith("../")) {
    return null;
  }
  const resolved = path.resolve(path.dirname(path.resolve(fileName)), source);
  const candidates = resolved.endsWith(".ts") ? [resolved] : [resolved, `${resolved}.ts`];
  for (const candidate of candidates) {
    if (path.basename(candidate) !== "queries.generated.ts") {
      continue;
    }
    const normalized = candidate.replace(/\\/g, "/");
    if (!normalized.includes("/src/lib/screens/")) {
      continue;
    }
    const stat = statOrNull(candidate);
    if (stat === null) {
      continue;
    }
    const cached = sliceCache.get(candidate);
    let text;
    if (cached !== undefined && cached.mtimeMs === stat.mtimeMs) {
      text = cached.text;
    } else {
      text = fs.readFileSync(candidate, "utf8");
      sliceCache.set(candidate, { mtimeMs: stat.mtimeMs, text });
    }
    const match = new RegExp(
      `export\\s+const\\s+${escapeRegExp(exportedName)}\\s*=\\s*\\[([^\\]]*)\\]`,
    ).exec(text);
    if (match === null) {
      return null;
    }
    return [...match[1].matchAll(/["']([^"']+)["']/g)].map((hit) => hit[1]);
  }
  return null;
}

/**
 * Unwrap TypeScript and grouping wrappers around an expression.
 * @param {object | null | undefined} node the expression node.
 * @returns {object | null | undefined} the expression under the wrappers.
 */
function unwrapExpression(node) {
  let current = node;
  while (
    current &&
    (current.type === "TSAsExpression" ||
      current.type === "TSSatisfiesExpression" ||
      current.type === "TSNonNullExpression" ||
      current.type === "ChainExpression" ||
      current.type === "ParenthesizedExpression")
  ) {
    current = current.expression;
  }
  return current;
}

/**
 * Static string value of a literal or static template expression, or null.
 * @param {object | null | undefined} node the expression node.
 * @returns {string | null} the string value, or null.
 */
function stringValueOf(node) {
  const inner = unwrapExpression(node);
  if (inner?.type === "Literal" && typeof inner.value === "string") {
    return inner.value;
  }
  if (inner?.type === "TemplateLiteral" && (inner.expressions ?? []).length === 0) {
    return inner.quasis?.[0]?.value?.cooked ?? inner.quasis?.[0]?.value?.raw ?? "";
  }
  return null;
}

/**
 * Whether a call expression logs to `console`, which is not a permission gate.
 * @param {object} node the call expression node.
 * @returns {boolean} true for a console call.
 */
function isConsoleCall(node) {
  const callee = unwrapExpression(node.callee);
  return (
    callee?.type === "MemberExpression" &&
    !callee.computed &&
    callee.object?.type === "Identifier" &&
    callee.object.name === "console"
  );
}

/**
 * Whether a node sits inside the `export const litespec = ...` mark initializer.
 * @param {object} node an AST node.
 * @returns {boolean} true when enclosed in the `litespec` declarator.
 */
function isInsideLiteSpecMark(node) {
  let current = node;
  while (current) {
    if (
      current.type === "VariableDeclarator" &&
      current.id?.type === "Identifier" &&
      current.id.name === "litespec"
    ) {
      return true;
    }
    current = current.parent;
  }
  return false;
}

/**
 * Whether an import source names the generated screen contracts module
 * (`screen-contracts.generated.ts`).
 * @param {string} source the import specifier.
 * @returns {boolean} true for a screen contracts module source.
 */
function isScreenContractsSource(source) {
  return /(?:^|\/)screen-contracts\.generated(?:\.(?:ts|js))?$/i.test(source);
}

/**
 * Merge a set of strings into a map entry, returning true when any entry changed.
 * @param {Map<string, Set<string>>} map target map.
 * @param {string} key map key.
 * @param {Iterable<string>} values values to merge.
 * @returns {boolean} true when the map changed.
 */
function mergeStringsInto(map, key, values) {
  let added = false;
  let existing = map.get(key);
  for (const value of values) {
    if (!existing) {
      existing = new Set();
      map.set(key, existing);
      added = true;
    }
    if (!existing.has(value)) {
      existing.add(value);
      added = true;
    }
  }
  return added;
}

/**
 * Collect static string values referenced inside an expression, resolving
 * local constant bindings where known.
 * @param {unknown} node an expression node or array of nodes.
 * @param {Map<string, Set<string>>} bindings local variable string bindings.
 * @param {Set<string>} found collected string values.
 * @param {Set<object>} [seen] visited AST nodes to guard cycles.
 * @param {((expr: object) => Set<string>) | null} [resolveContractPermissions] optional resolver for `<contract>.permissions`.
 */
function collectStrings(node, bindings, found, seen = new Set(), resolveContractPermissions = null) {
  if (Array.isArray(node)) {
    for (const item of node) {
      collectStrings(item, bindings, found, seen, resolveContractPermissions);
    }
    return;
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string" || seen.has(node)) {
    return;
  }
  seen.add(node);
  const inner = unwrapExpression(node);
  if (!inner || typeof inner !== "object") {
    return;
  }
  const literal = stringValueOf(inner);
  if (literal !== null) {
    found.add(literal);
    return;
  }
  if (inner.type === "Identifier") {
    const bound = bindings.get(inner.name);
    if (bound) {
      for (const value of bound) {
        found.add(value);
      }
    }
    return;
  }
  if (resolveContractPermissions && inner.type === "MemberExpression") {
    const propName =
      !inner.computed && inner.property?.type === "Identifier"
        ? inner.property.name
        : inner.computed
          ? stringValueOf(inner.property)
          : null;
    if (propName === "permissions") {
      for (const perm of resolveContractPermissions(inner.object)) {
        found.add(perm);
      }
    }
    return;
  }
  if (inner.type === "ArrayExpression") {
    collectStrings(inner.elements, bindings, found, seen, resolveContractPermissions);
    return;
  }
  if (inner.type === "ObjectExpression") {
    for (const prop of inner.properties ?? []) {
      if (prop.type === "Property") {
        collectStrings(prop.value, bindings, found, seen, resolveContractPermissions);
      } else if (prop.type === "SpreadElement") {
        collectStrings(prop.argument, bindings, found, seen, resolveContractPermissions);
      }
    }
    return;
  }
  if (inner.type === "SpreadElement") {
    collectStrings(inner.argument, bindings, found, seen, resolveContractPermissions);
    return;
  }
  if (inner.type === "ConditionalExpression") {
    collectStrings(inner.consequent, bindings, found, seen, resolveContractPermissions);
    collectStrings(inner.alternate, bindings, found, seen, resolveContractPermissions);
    return;
  }
  if (inner.type === "LogicalExpression") {
    collectStrings(inner.left, bindings, found, seen, resolveContractPermissions);
    collectStrings(inner.right, bindings, found, seen, resolveContractPermissions);
  }
}

/**
 * Resolve local variable bindings whose initializers hold static strings or
 * arrays of strings (or aliases to other bindings).
 * @param {object[]} declarators variable declarators in the file.
 * @returns {Map<string, Set<string>>} map of identifier name to string values.
 */
function buildStringBindings(declarators) {
  /** @type {Map<string, Set<string>>} */
  const bindings = new Map();
  let changed = true;
  while (changed) {
    changed = false;
    for (const declarator of declarators) {
      if (declarator.id?.type !== "Identifier" || !declarator.init) {
        continue;
      }
      const name = declarator.id.name;
      const next = new Set();
      collectStrings(declarator.init, bindings, next);
      if (next.size === 0) {
        continue;
      }
      const existing = bindings.get(name);
      if (!existing) {
        bindings.set(name, next);
        changed = true;
      } else {
        for (const value of next) {
          if (!existing.has(value)) {
            existing.add(value);
            changed = true;
          }
        }
      }
    }
  }
  return bindings;
}

/**
 * Whether two AST expressions represent the exact same reference or static
 * string (so comparing them like `p === p` or `"a" === "a"` proves nothing).
 * @param {object | null | undefined} left the left expression.
 * @param {object | null | undefined} right the right expression.
 * @returns {boolean} true when both sides are trivially identical.
 */
function isTrivialSameSide(left, right) {
  const a = unwrapExpression(left);
  const b = unwrapExpression(right);
  if (!a || !b || a.type !== b.type) {
    return false;
  }
  const strA = stringValueOf(a);
  const strB = stringValueOf(b);
  if (strA !== null && strB !== null) {
    return strA === strB;
  }
  if (a.type === "Identifier" && b.type === "Identifier") {
    return a.name === b.name;
  }
  if (a.type === "MemberExpression" && b.type === "MemberExpression" && a.computed === b.computed) {
    return isTrivialSameSide(a.object, b.object) && isTrivialSameSide(a.property, b.property);
  }
  return false;
}

/**
 * Whether an AST subtree contains a check expression (call, non-trivial
 * comparison, computed lookup, or switch case) that references `identifierName`.
 * Stops at nested function definitions so uncalled functions do not count.
 * @param {unknown} node the subtree root.
 * @param {string} identifierName the loop or callback parameter name.
 * @returns {boolean} true when the identifier is checked inside the subtree.
 */
function checksIdentifierInside(node, identifierName) {
  if (Array.isArray(node)) {
    return node.some((child) => checksIdentifierInside(child, identifierName));
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string") {
    return false;
  }
  if (
    node.type === "FunctionDeclaration" ||
    node.type === "FunctionExpression" ||
    node.type === "ArrowFunctionExpression"
  ) {
    return false;
  }
  const hasIdentifier = (target) => {
    if (Array.isArray(target)) {
      return target.some(hasIdentifier);
    }
    if (!target || typeof target !== "object" || typeof target.type !== "string") {
      return false;
    }
    if (target.type === "Identifier" && target.name === identifierName) {
      return true;
    }
    for (const key of Object.keys(target)) {
      if (key !== "parent" && key !== "loc" && key !== "range" && hasIdentifier(target[key])) {
        return true;
      }
    }
    return false;
  };
  if (node.type === "CallExpression" && !isConsoleCall(node) && hasIdentifier(node.arguments)) {
    return true;
  }
  if (
    node.type === "BinaryExpression" &&
    ["===", "!==", "==", "!=", "in"].includes(node.operator) &&
    !isTrivialSameSide(node.left, node.right) &&
    hasIdentifier(node.left) !== hasIdentifier(node.right)
  ) {
    return true;
  }
  if (node.type === "MemberExpression" && node.computed && hasIdentifier(node.property)) {
    return true;
  }
  if (node.type === "SwitchCase" && node.test !== null && hasIdentifier(node.test)) {
    return true;
  }
  for (const key of Object.keys(node)) {
    if (key !== "parent" && key !== "loc" && key !== "range" && checksIdentifierInside(node[key], identifierName)) {
      return true;
    }
  }
  return false;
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
 * Iteration methods whose receiver elements are only checked when the
 * callback inspects its element parameter.
 * @type {ReadonlySet<string>}
 */
const ITERATION_CHECK_METHODS = new Set(["every", "some", "filter", "map", "forEach"]);

/**
 * Membership methods whose static receiver elements are checked against
 * a non-static runtime argument.
 * @type {ReadonlySet<string>}
 */
const MEMBERSHIP_CHECK_METHODS = new Set(["includes", "has"]);

/**
 * Whether a callback passed to an array iteration method genuinely checks
 * its element parameter.
 * @param {object | null | undefined} callbackNode the callback argument node.
 * @param {Map<string, { param: string | null, body: object }>} localFunctions local function definitions.
 * @returns {boolean} true when the callback checks its parameter.
 */
function callbackChecksElement(callbackNode, localFunctions) {
  const cb = unwrapExpression(callbackNode);
  if (!cb) {
    return false;
  }
  if (cb.type === "ArrowFunctionExpression" || cb.type === "FunctionExpression") {
    const param = cb.params?.[0]?.type === "Identifier" ? cb.params[0].name : null;
    return typeof param === "string" && checksIdentifierInside(cb.body, param);
  }
  if (cb.type === "Identifier") {
    const local = localFunctions.get(cb.name);
    if (!local) {
      return cb.name !== "console";
    }
    return typeof local.param === "string" && checksIdentifierInside(local.body, local.param);
  }
  return false;
}

/** @type {import("eslint").Rule.RuleModule} */
const routePermissionGate = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Require a route or screen component whose screen contract names permissions to explicitly check every declared permission. A generated {screen}Permissions tuple imported from the screen slice queries file counts only when it matches the declared permissions exactly, and gating on contract.permissions from screens[screenId] covers every declared permission of that screen. A screen with no permissions or no contract entry stands.",
    },
    messages: {
      missingPermissionGate:
        '"{{screen}}" needs {{permissions}}, and this file renders it with no permission gate. Check every declared permission before the template renders, so a reader without it sees the refusal state instead.',
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (!isScopedFile(fileName)) {
      return {};
    }
    /** @type {object[]} */
    const declarators = [];
    /** @type {object[]} */
    const functionDecls = [];
    /** @type {object[]} */
    const calls = [];
    /** @type {object[]} */
    const comparisons = [];
    /** @type {object[]} */
    const lookups = [];
    /** @type {object[]} */
    const switchCases = [];
    /** @type {object[]} */
    const forOfLoops = [];
    /** @type {{ source: string, imported: string, local: string }[]} */
    const imports = [];
    /** @type {Set<string>} */
    const screensImports = new Set();
    /** @type {Set<string>} */
    const otherImportedLocals = new Set();

    return {
      /**
       * @param {object} node the import declaration node.
       */
      ImportDeclaration(node) {
        if (node.importKind === "type") {
          return;
        }
        const source = node.source?.value;
        if (typeof source !== "string") {
          return;
        }
        for (const specifier of node.specifiers ?? []) {
          if (specifier.importKind === "type") {
            continue;
          }
          const local = specifier.local?.name;
          if (typeof local !== "string") {
            continue;
          }
          if (specifier.type !== "ImportSpecifier") {
            otherImportedLocals.add(local);
            continue;
          }
          const imported =
            specifier.imported?.type === "Identifier"
              ? specifier.imported.name
              : specifier.imported?.type === "Literal" && typeof specifier.imported.value === "string"
                ? specifier.imported.value
                : null;
          if (typeof imported === "string") {
            imports.push({ source, imported, local });
            if (isScreenContractsSource(source) && imported === "screens") {
              screensImports.add(local);
            } else {
              otherImportedLocals.add(local);
            }
          }
        }
      },
      VariableDeclarator(node) {
        if (!isInsideLiteSpecMark(node)) {
          declarators.push(node);
        }
      },
      FunctionDeclaration(node) {
        functionDecls.push(node);
      },
      CallExpression(node) {
        if (!isInsideLiteSpecMark(node) && !isConsoleCall(node)) {
          calls.push(node);
        }
      },
      BinaryExpression(node) {
        if (!isInsideLiteSpecMark(node) && ["===", "!==", "==", "!=", "in"].includes(node.operator)) {
          comparisons.push(node);
        }
      },
      MemberExpression(node) {
        if (!isInsideLiteSpecMark(node) && node.computed) {
          lookups.push(node);
        }
      },
      SwitchCase(node) {
        if (!isInsideLiteSpecMark(node) && node.test !== null) {
          switchCases.push(node);
        }
      },
      ForOfStatement(node) {
        if (!isInsideLiteSpecMark(node)) {
          forOfLoops.push(node);
        }
      },
      /**
       * @param {object} node the Program node, whose body holds the scripts.
       */
      "Program:exit"(node) {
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

        const bindings = buildStringBindings(declarators);
        for (const candidate of imports) {
          if (!isPermissionsTupleName(candidate.imported)) {
            continue;
          }
          const tuple = generatedPermissionsOf(fileName, candidate.source, candidate.imported);
          if (tuple === null || !samePermissions(tuple, permissions)) {
            continue;
          }
          bindings.set(candidate.local, new Set(tuple));
        }

        /** @type {Set<string>} */
        const localDeclaredNames = new Set();
        for (const declarator of declarators) {
          if (declarator.id?.type === "Identifier") {
            localDeclaredNames.add(declarator.id.name);
          }
        }
        for (const fn of functionDecls) {
          if (fn.id?.name) {
            localDeclaredNames.add(fn.id.name);
          }
        }
        /** @type {Set<string>} */
        const screensIdentifiers = new Set(screensImports);
        if (!otherImportedLocals.has("screens") && !localDeclaredNames.has("screens")) {
          screensIdentifiers.add("screens");
        }
        /** @type {Map<string, Set<string>>} */
        const contractBindings = new Map();
        /**
         * Resolve the declared permissions for an expression evaluating to a
         * screen contract entry (either `screens["<screenId>"]` or a bound variable).
         * @param {object | null | undefined} expr the candidate contract expression.
         * @returns {Set<string>} the resolved permissions, or an empty set.
         */
        function resolveContractPermissions(expr) {
          const inner = unwrapExpression(expr);
          if (!inner || typeof inner !== "object") {
            return new Set();
          }
          if (inner.type === "Identifier") {
            return contractBindings.get(inner.name) ?? new Set();
          }
          if (inner.type === "MemberExpression" && inner.computed) {
            const obj = unwrapExpression(inner.object);
            if (obj?.type === "Identifier" && screensIdentifiers.has(obj.name)) {
              const ids = new Set();
              collectStrings(inner.property, bindings, ids);
              if (ids.size === 0) {
                const prop = unwrapExpression(inner.property);
                if (
                  prop?.type === "MemberExpression" &&
                  !prop.computed &&
                  unwrapExpression(prop.object)?.type === "Identifier" &&
                  unwrapExpression(prop.object).name === "litespec" &&
                  prop.property?.type === "Identifier" &&
                  prop.property.name === "implements"
                ) {
                  ids.add(screen);
                }
              }
              const resolved = new Set();
              for (const id of ids) {
                const normalizedId = String(id).replace(/#.*/, "");
                if (normalizedId === screen) {
                  for (const perm of permissions) {
                    resolved.add(perm);
                  }
                } else {
                  const otherEntry = entryOf(text, normalizedId);
                  if (otherEntry !== null) {
                    for (const perm of permissionsOf(otherEntry)) {
                      resolved.add(perm);
                    }
                  }
                }
              }
              return resolved;
            }
          }
          return new Set();
        }

        let changed = true;
        while (changed) {
          changed = false;
          for (const declarator of declarators) {
            if (!declarator.init) {
              continue;
            }
            const initContractPerms = resolveContractPermissions(declarator.init);
            if (initContractPerms.size > 0) {
              if (declarator.id?.type === "Identifier") {
                if (mergeStringsInto(contractBindings, declarator.id.name, initContractPerms)) {
                  changed = true;
                }
              } else if (declarator.id?.type === "ObjectPattern") {
                for (const prop of declarator.id.properties ?? []) {
                  if (prop.type !== "Property") {
                    continue;
                  }
                  const keyName =
                    !prop.computed && prop.key?.type === "Identifier" ? prop.key.name : stringValueOf(prop.key);
                  if (keyName === "permissions") {
                    const target = prop.value?.type === "AssignmentPattern" ? prop.value.left : prop.value;
                    if (target?.type === "Identifier" && mergeStringsInto(bindings, target.name, initContractPerms)) {
                      changed = true;
                    }
                  }
                }
              }
              continue;
            }
            if (declarator.id?.type !== "Identifier") {
              continue;
            }
            const next = new Set();
            collectStrings(declarator.init, bindings, next, new Set(), resolveContractPermissions);
            if (mergeStringsInto(bindings, declarator.id.name, next)) {
              changed = true;
            }
          }
        }
        /** @type {Map<string, { param: string | null, body: object }>} */
        const localFunctions = new Map();
        for (const fn of functionDecls) {
          if (fn.id?.name && fn.body) {
            const param = fn.params?.[0]?.type === "Identifier" ? fn.params[0].name : null;
            localFunctions.set(fn.id.name, { param, body: fn.body });
          }
        }
        for (const declarator of declarators) {
          const init = unwrapExpression(declarator.init);
          if (
            declarator.id?.type === "Identifier" &&
            (init?.type === "ArrowFunctionExpression" || init?.type === "FunctionExpression")
          ) {
            const param = init.params?.[0]?.type === "Identifier" ? init.params[0].name : null;
            localFunctions.set(declarator.id.name, { param, body: init.body });
          }
        }

        /** @type {Set<string>} */
        const checked = new Set();

        for (const call of calls) {
          collectStrings(call.arguments, bindings, checked, new Set(), resolveContractPermissions);
          const callee = unwrapExpression(call.callee);
          if (
            callee?.type === "MemberExpression" &&
            !callee.computed &&
            callee.property?.type === "Identifier"
          ) {
            const method = callee.property.name;
            if (ITERATION_CHECK_METHODS.has(method) && callbackChecksElement(call.arguments?.[0], localFunctions)) {
              collectStrings(callee.object, bindings, checked, new Set(), resolveContractPermissions);
            } else if (MEMBERSHIP_CHECK_METHODS.has(method) && (call.arguments ?? []).length > 0) {
              const argStrings = new Set();
              collectStrings(call.arguments[0], bindings, argStrings, new Set(), resolveContractPermissions);
              if (argStrings.size === 0 && !isTrivialSameSide(callee.object, call.arguments[0])) {
                collectStrings(callee.object, bindings, checked, new Set(), resolveContractPermissions);
              }
            }
          }
        }
        for (const comparison of comparisons) {
          if (isTrivialSameSide(comparison.left, comparison.right)) {
            continue;
          }
          const leftStrings = new Set();
          const rightStrings = new Set();
          collectStrings(comparison.left, bindings, leftStrings, new Set(), resolveContractPermissions);
          collectStrings(comparison.right, bindings, rightStrings, new Set(), resolveContractPermissions);
          if (leftStrings.size > 0 && rightStrings.size > 0) {
            continue;
          }
          for (const value of leftStrings) {
            checked.add(value);
          }
          for (const value of rightStrings) {
            checked.add(value);
          }
        }
        for (const lookup of lookups) {
          collectStrings(lookup.property, bindings, checked, new Set(), resolveContractPermissions);
        }
        for (const switchCase of switchCases) {
          collectStrings(switchCase.test, bindings, checked, new Set(), resolveContractPermissions);
        }
        for (const loop of forOfLoops) {
          const leftName =
            loop.left?.type === "VariableDeclaration"
              ? loop.left.declarations?.[0]?.id?.name
              : loop.left?.type === "Identifier"
                ? loop.left.name
                : null;
          if (typeof leftName === "string" && checksIdentifierInside(loop.body, leftName)) {
            collectStrings(loop.right, bindings, checked, new Set(), resolveContractPermissions);
          }
        }

        const missing = permissions.filter((permission) => !checked.has(permission));
        if (missing.length === 0) {
          return;
        }
        context.report({
          node,
          loc: { line: 1, column: 0 },
          messageId: "missingPermissionGate",
          data: { screen, permissions: missing.join(", ") },
        });
      },
    };
  },
};

export default routePermissionGate;
