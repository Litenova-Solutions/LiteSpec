// The route template rule. A route marks the screen it implements with
// `export const litespec = { implements: "screen/..." }`, and the generated
// screen contract names the page template that screen composes. A route
// renders that template and passes its content in. The rule reads the
// template name from the generated contract, so a project writes no options.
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
 * The template a screen names in the contract text. The contract is written
 * by `litespec sync`, in the shape the CLI's renderer tests pin: each screen
 * is `"<id>": {` and closes with a line of two spaces and `},`, and its
 * `template: "<Name>",` line sits inside that entry. The match stops at the
 * entry's closing line, so a screen with no template line is not given the
 * template of the screen after it.
 * @param {string} text the contract text.
 * @param {string} screen the screen id.
 * @returns {string | null} the template name, or null when the screen has none.
 */
function templateOf(text, screen) {
  const pattern = new RegExp(
    `"${escapeRegExp(screen)}": \\{(?:(?!\\n  \\},)[\\s\\S])*?\\n\\s*template: "([^"]+)",`,
  );
  const match = pattern.exec(text);
  return match === null ? null : match[1];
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
        return property.value.value;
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
        "Require a route whose screen names a page template to render that template. The template comes from the generated screen contract.",
    },
    messages: {
      missingTemplate:
        '"{{route}}" implements {{screen}}, whose page template is <{{template}}>. Render <{{template}}> and pass the screen content into it.',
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
        if (node.kind === "component" && node.name?.name) {
          rendered.add(node.name.name);
        }
      },
      /**
       * @param {object} node the Program node, whose body holds the module script.
       */
      "Program:exit"(node) {
        const screen = implementsOf(node);
        if (screen === null) {
          return;
        }
        const text = contractTextAbove(fileName);
        if (text === null) {
          return;
        }
        const template = templateOf(text, screen);
        if (template === null || rendered.has(template)) {
          return;
        }
        context.report({
          node,
          loc: { line: 1, column: 0 },
          messageId: "missingTemplate",
          data: { route: route === "" ? "/" : route, screen, template },
        });
      },
    };
  },
};

export default routeTemplate;
