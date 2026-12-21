// The route template rule. A route marks the screen it implements with
// `export const litespec = { implements: "screen/..." }`, and the generated
// screen contract names the page template that screen composes. A route
// renders that template and passes its content in. A screen that opts into
// a generated shell names it in `shell` in the contract, and rendering that
// shell component stands in for the template. The rule reads the template
// and shell names from the generated contract, so a project writes no
// options.
// When a generated screen contract file exists, a `+page.svelte` with no
// screen mark, or with a mark naming no entry in the contract, is refused:
// without the mark and the entry the contract can name no template, and the
// route could drift from its screen in silence. The rule passes silently
// only when no contract file exists at all.
//
// A route path is the folder of its +page.svelte under src/routes, with
// route groups such as `(app)` left out.

import fs from "node:fs";
import path from "node:path";
import { fileNameOf } from "./markup.js";

const contractPath = path.join("src", "lib", "app", "screen-contracts.generated.ts");

/** The parsed text of each contract file, keyed by path and modification time. */
const contractCache = new Map();

/**
 * The route path of a page file, or null when the file is not a page.
 * @param {string} fileName the normalized file name.
 * @returns {string | null} the route path, empty for the root route.
 */
function routePathOf(fileName) {
  const match = /(?:^|\/)src\/routes\/(?:(.*)\/)?\+page\.svelte$/.exec(fileName);
  if (match === null) {
    return null;
  }
  return (match[1] ?? "")
    .split("/")
    .filter((segment) => segment !== "" && !(segment.startsWith("(") && segment.endsWith(")")))
    .join("/");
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
 * Escape a string for use inside a regular expression.
 * @param {string} text the text to escape.
 * @returns {string} the escaped text.
 */
function escapeRegExp(text) {
  return text.replace(/[.*+?^${}()|[\]\\/-]/g, "\\$&");
}

/**
 * The index of the brace that closes the opening brace at `open`, or -1 when
 * the text ends first. Braces inside strings and comments do not count, so
 * the match follows the entry shape, not its indentation or line layout.
 * @param {string} text the contract text.
 * @param {number} open the index of the opening brace.
 * @returns {number} the index of the closing brace, or -1.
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
 * The template a screen names in the contract text. The contract is written
 * by `litespec sync` as one object per screen under its quoted id, and the
 * entry's `template: "<Name>"` line sits inside that object. The entry runs
 * from its opening brace to the brace that closes it, matched by counting
 * braces outside strings and comments, so any indentation, spacing or line
 * layout finds the same entry and a screen with no template line is not
 * given the template of the screen after it.
 * @param {string} text the contract text.
 * @param {string} screen the screen id.
 * @returns {string | null} the template name, or null when the screen has none.
 */
function templateOf(text, screen) {
  return contractFieldOf(text, screen, "template");
}

/**
 * The shell a screen names in the contract text, or null. A screen opts
 * into a generated shell with `shell: "<Name>"`; `shell: null` and an entry
 * with no shell line both name no shell. The entry bounds match the ones
 * `templateOf` reads, so the shell of the screen after a bare entry is
 * never read for the bare screen.
 * @param {string} text the contract text.
 * @param {string} screen the screen id.
 * @returns {string | null} the shell name, or null when the screen has none.
 */
function shellOf(text, screen) {
  return contractFieldOf(text, screen, "shell");
}

/**
 * The quoted value of one field inside a screen's contract entry, or null
 * when the entry or the field is absent.
 * @param {string} text the contract text.
 * @param {string} screen the screen id.
 * @param {string} field the entry field name.
 * @returns {string | null} the field value, or null.
 */
function entryOpenOf(text, screen) {
  const escaped = escapeRegExp(screen);
  const key = new RegExp(`"${escaped}"\\s*:\\s*\\{`).exec(text);
  if (key !== null) {
    return key.index + key[0].length - 1;
  }
  const split = new RegExp(`\\{[\\s\\r\\n]+id\\s*:\\s*"${escaped}"`).exec(text);
  return split === null ? -1 : split.index;
}

function contractFieldOf(text, screen, field) {
  const open = entryOpenOf(text, screen);
  if (open === -1) {
    return null;
  }
  const close = closingBraceOf(text, open);
  if (close === -1) {
    return null;
  }
  const match = new RegExp(`\\b${field}\\s*:\\s*"([^"]+)"`).exec(text.slice(open + 1, close));
  return match === null ? null : match[1];
}

/**
 * Whether the contract text carries an entry for a screen: its quoted id
 * followed by the opening brace of its entry, wherever the entry sits.
 * @param {string} text the contract text.
 * @param {string} screen the screen id.
 * @returns {boolean} true when the screen has an entry in the contract.
 */
function hasScreenEntry(text, screen) {
  return entryOpenOf(text, screen) !== -1;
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
 * The fixed primitive value of a literal operand, or not known. This covers
 * the equality folds below; a name other than the two falsy globals and
 * `undefined` has no fixed value here.
 * @param {object | null | undefined} node the expression node.
 * @returns {{ known: boolean, value: unknown }} the fixed value, when known.
 */
function literalConstant(node) {
  const expression = unwrapExpression(node);
  if (expression?.type === "Literal") {
    return { known: true, value: expression.value };
  }
  if (expression?.type === "Identifier" && expression.name === "undefined") {
    return { known: true, value: undefined };
  }
  if (expression?.type === "Identifier" && expression.name === "NaN") {
    return { known: true, value: NaN };
  }
  if (expression?.type === "UnaryExpression" && expression.operator === "void") {
    return { known: true, value: undefined };
  }
  return { known: false, value: undefined };
}

/**
 * The truthiness of a unary expression, or null when it is not fixed.
 * @param {object} node the unary expression node.
 * @returns {boolean | null} the fixed truthiness, or null when unfixed.
 */
function unaryTruthiness(node) {
  if (node.operator === "!") {
    const argument = constantTruthiness(node.argument);
    return argument === null ? null : !argument;
  }
  if (node.operator === "void") {
    return false;
  }
  if (node.operator === "typeof") {
    return true;
  }
  if (
    (node.operator === "-" || node.operator === "+" || node.operator === "~") &&
    node.argument?.type === "Literal"
  ) {
    try {
      const value = node.argument.value;
      const result =
        node.operator === "-" ? -value : node.operator === "+" ? +value : ~value;
      return Boolean(result);
    } catch {
      return null;
    }
  }
  return null;
}

/**
 * Whether a constant expression is null or undefined: true, false, or null
 * when that is not fixed. The nullish coalescing fold needs this, because
 * `0 ?? x` keeps the falsy `0` while `null ?? x` takes `x`.
 * @param {object | null | undefined} node the expression node.
 * @returns {boolean | null} the fixed nullish state, or null when unfixed.
 */
function constantNullish(node) {
  const expression = unwrapExpression(node);
  if (!expression || typeof expression !== "object") {
    return null;
  }
  if (expression.type === "Literal") {
    return expression.value === null;
  }
  if (expression.type === "Identifier" && expression.name === "undefined") {
    return true;
  }
  if (expression.type === "UnaryExpression" && expression.operator === "void") {
    return true;
  }
  if (expression.type === "LogicalExpression" && expression.operator === "??") {
    const left = constantNullish(expression.left);
    if (left === true) {
      return constantNullish(expression.right);
    }
    return left === false ? false : null;
  }
  if (expression.type === "ConditionalExpression") {
    const condition = constantTruthiness(expression.test);
    if (condition !== null) {
      return constantNullish(condition ? expression.consequent : expression.alternate);
    }
    const consequent = constantNullish(expression.consequent);
    const alternate = constantNullish(expression.alternate);
    return consequent !== null && consequent === alternate ? consequent : null;
  }
  return null;
}

/**
 * The truthiness of a logical expression, or null when it is not fixed.
 * @param {object} node the logical expression node.
 * @returns {boolean | null} the fixed truthiness, or null when unfixed.
 */
function logicalTruthiness(node) {
  const left = constantTruthiness(node.left);
  if (node.operator === "&&") {
    if (left === false) {
      return false;
    }
    if (left === true) {
      return constantTruthiness(node.right);
    }
    return constantTruthiness(node.right) === false ? false : null;
  }
  if (node.operator === "||") {
    if (left === true) {
      return true;
    }
    if (left === false) {
      return constantTruthiness(node.right);
    }
    return constantTruthiness(node.right) === true ? true : null;
  }
  if (node.operator === "??") {
    const nullish = constantNullish(node.left);
    if (nullish === true) {
      return constantTruthiness(node.right);
    }
    return nullish === false ? left : null;
  }
  return null;
}

/**
 * The truthiness of a constant expression: true or false when the value is
 * fixed, or null when it is not. Only literals and the operators built from
 * them fold; a name, call or member access is never fixed, so a guard on
 * component state still counts as a branch that can render.
 * @param {object | null | undefined} node the expression node.
 * @returns {boolean | null} the fixed truthiness, or null when unfixed.
 */
function constantTruthiness(node) {
  const expression = unwrapExpression(node);
  if (!expression || typeof expression !== "object") {
    return null;
  }
  if (expression.type === "Literal") {
    return Boolean(expression.value);
  }
  if (expression.type === "Identifier") {
    return expression.name === "undefined" || expression.name === "NaN" ? false : null;
  }
  if (expression.type === "TemplateLiteral") {
    return (expression.expressions?.length ?? 0) === 0
      ? Boolean(expression.quasis?.[0]?.value?.cooked ?? "")
      : null;
  }
  if (expression.type === "UnaryExpression") {
    return unaryTruthiness(expression);
  }
  if (expression.type === "LogicalExpression") {
    return logicalTruthiness(expression);
  }
  if (expression.type === "ConditionalExpression") {
    const condition = constantTruthiness(expression.test);
    if (condition !== null) {
      return constantTruthiness(condition ? expression.consequent : expression.alternate);
    }
    const consequent = constantTruthiness(expression.consequent);
    const alternate = constantTruthiness(expression.alternate);
    return consequent !== null && consequent === alternate ? consequent : null;
  }
  if (expression.type === "BinaryExpression") {
    const operators = ["==", "!=", "===", "!=="];
    if (!operators.includes(expression.operator)) {
      return null;
    }
    const left = literalConstant(expression.left);
    const right = literalConstant(expression.right);
    if (!left.known || !right.known) {
      return null;
    }
    try {
      // The loose operators fold by running the written operator on the literals.
      if (expression.operator === "==") {
        return Boolean(left.value == right.value);
      }
      if (expression.operator === "!=") {
        return Boolean(left.value != right.value);
      }
      if (expression.operator === "===") {
        return left.value === right.value;
      }
      return left.value !== right.value;
    } catch {
      return null;
    }
  }
  return null;
}

/**
 * Whether a node sits inside an `{#if}` branch that can never render: the
 * main branch of a constant-falsy condition, or the else branch of a
 * constant-truthy one. An unfixed condition renders either branch.
 * @param {object} node a template node.
 * @returns {boolean} true when no render of the node is reachable.
 */
function inUnreachableBranch(node) {
  let child = node;
  let ancestor = node.parent;
  while (ancestor) {
    if (ancestor.type === "SvelteIfBlock") {
      const truthiness = constantTruthiness(ancestor.expression);
      const inElse = ancestor.else !== null && child === ancestor.else;
      if (!inElse && truthiness === false) {
        return true;
      }
      if (inElse && truthiness === true) {
        return true;
      }
    }
    child = ancestor;
    ancestor = ancestor.parent;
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
 * The screen id a Svelte file's `litespec` mark names, or null when it has
 * none. The mark sits in a script element, so the scripts are searched.
 * @param {object} program the Program node of the Svelte file.
 * @returns {string | null} the screen id.
 */
function implementsOf(program) {
  for (const element of program.body) {
    if (element.type !== "SvelteScriptElement") {
      continue;
    }
    for (const statement of element.body) {
      const screen = implementsInStatement(statement);
      if (screen !== null) {
        return screen;
      }
    }
  }
  return null;
}

/** @type {import("eslint").Rule.RuleModule} */
const routeTemplate = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Require a route whose screen names a page template or a generated shell to render that component. The template and shell names come from the generated screen contract. When a contract file exists, require the route's litespec screen mark and a contract entry for its screen.",
    },
    messages: {
      missingTemplate:
        '"{{route}}" implements {{screen}}, whose page template is <{{template}}>. Render <{{template}}> and pass the screen content into it.',
      missingScreenMark:
        '"{{route}}" has no litespec screen mark. Add export const litespec = { implements: "screen/..." } naming the screen this route implements, so the generated contract can name its page template.',
      missingScreenEntry:
        '"{{route}}" implements {{screen}}, which has no entry in the generated screen contract. Run litespec sync, or fix the mark to name a screen in the contract.',
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    const route = routePathOf(fileName);
    if (route === null) {
      return {};
    }
    const rendered = new Set();
    return {
      /**
       * @param {object} node the Svelte element node.
       */
      SvelteElement(node) {
        if (node.kind === "component" && node.name?.name && !inUnreachableBranch(node)) {
          rendered.add(node.name.name);
        }
      },
      /**
       * @param {object} node the Program node, whose body holds the module script.
       */
      "Program:exit"(node) {
        const text = contractTextAbove(fileName);
        if (text === null) {
          return;
        }
        const routeLabel = route === "" ? "/" : route;
        const screen = implementsOf(node);
        if (screen === null) {
          context.report({
            node,
            loc: { line: 1, column: 0 },
            messageId: "missingScreenMark",
            data: { route: routeLabel },
          });
          return;
        }
        if (!hasScreenEntry(text, screen)) {
          context.report({
            node,
            loc: { line: 1, column: 0 },
            messageId: "missingScreenEntry",
            data: { route: routeLabel, screen },
          });
          return;
        }
        const template = templateOf(text, screen);
        const shell = shellOf(text, screen);
        if (
          (template === null && shell === null) ||
          (template !== null && rendered.has(template)) ||
          (shell !== null && rendered.has(shell))
        ) {
          return;
        }
        context.report({
          node,
          loc: { line: 1, column: 0 },
          messageId: "missingTemplate",
          data: { route: routeLabel, screen, template: template ?? shell },
        });
      },
    };
  },
};

export default routeTemplate;
