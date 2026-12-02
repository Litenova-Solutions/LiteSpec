import js from "@eslint/js";
import svelte from "eslint-plugin-svelte";
import globals from "globals";
import tseslint from "typescript-eslint";

// The page code refusals: syntax the shared primitives own, so a route or
// module file never writes a class directive, an inline style, or an unchecked
// cast. The message names the replacement instead of leaving the author to
// search the shared package. A drawing no primitive makes belongs in a
// *.visual.svelte file; that file keeps every one of these refusals.
// (litespec/packs/svelte/components#refuse-page-code-violations-with-eslint)
const pageCodeRefusals = {
  "no-restricted-syntax": [
    "error",
    {
      selector: "SvelteDirective[kind='Class']",
      message: "Use a variant from @__SCOPE__/ui; a custom drawing belongs in a *.visual.svelte file.",
    },
    {
      selector: "SvelteStyleDirective",
      message: "Use a semantic token from @__SCOPE__/ui; a custom drawing belongs in a *.visual.svelte file.",
    },
    {
      selector: 'TSAsExpression[typeAnnotation.type!="TSTypeReference"]',
      message: "Parse at the edge with the generated Zod schema or a toX brand constructor instead of a cast.",
    },
    {
      selector: 'TSAsExpression[typeAnnotation.type="TSTypeReference"][typeAnnotation.typeName.name!="const"]',
      message: "Parse at the edge with the generated Zod schema or a toX brand constructor instead of a cast.",
    },
  ],
};

// The route layout ban: page geometry comes from the page types and the
// shared primitives, so a route file never writes raw layout or spacing
// utilities. The rule reads the route text because the ban is about the
// class names the route writes, not about the script it runs.

/**
 * The class heads a route file must never use.
 * @type {Set<string>}
 */
const bannedUtilityHeads = new Set([
  "m",
  "mt",
  "mb",
  "mx",
  "my",
  "p",
  "px",
  "py",
  "gap",
  "space",
  "flex",
  "grid",
  "w",
  "h",
]);

/**
 * Whether a class token rebuilds geometry the primitives own.
 * @param {string} token the class token as written in the route file.
 * @returns {boolean} true when the token is a banned layout utility.
 */
function isBannedUtility(token) {
  if (token === "flex" || token === "grid") {
    return true;
  }
  const head = token.split("-")[0] ?? "";
  return bannedUtilityHeads.has(head);
}

/**
 * The banned utilities in one class attribute value.
 * @param {string} value the class attribute value as written.
 * @returns {string[]} the banned tokens in the value, in written order.
 */
function bannedInClassValue(value) {
  return value
    .split(/\s+/)
    .map((token) => token.trim())
    .filter((token) => token.length > 0 && isBannedUtility(token));
}

/**
 * The syntax a route file must not write on top of the page code refusals:
 * raw layout and spacing utilities in a class string. Each selector names a
 * utility head at the start of a token, after a space, or after a variant
 * colon, so an identifier such as a module name never matches.
 * @type {{ 'no-restricted-syntax': (string | object)[] }}
 */
const routeLayoutBan = {
  "no-restricted-syntax": [
    "error",
    ...[...bannedUtilityHeads].map((head) => ({
      selector: `Literal[value=/(^|[\\s:])${head.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")}-\\S/]`,
      message:
        "Routes compose only @__SCOPE__/ui page types, layout primitives, and feature components. Move this layout into a page type, FieldGrid, ActionBar, MetricGrid, or a feature component.",
    })),
    {
      selector: "Literal[value=/(^|[\\s:])flex($|\\s)/]",
      message:
        "Routes compose only @__SCOPE__/ui page types, layout primitives, and feature components. Move this layout into a page type, FieldGrid, ActionBar, MetricGrid, or a feature component.",
    },
    {
      selector: "Literal[value=/(^|[\\s:])grid($|\\s)/]",
      message:
        "Routes compose only @__SCOPE__/ui page types, layout primitives, and feature components. Move this layout into a page type, FieldGrid, ActionBar, MetricGrid, or a feature component.",
    },
  ],
};

// One deduplicated selector list: applying the route ban after the page code
// refusals must not drop the earlier selectors. A later object spread over
// `no-restricted-syntax` would overwrite them, so both sets are merged here
// and applied as one rule on route files.
const mergedRouteSyntax = [
  ...pageCodeRefusals["no-restricted-syntax"].slice(1),
  ...routeLayoutBan["no-restricted-syntax"].slice(1),
].filter(
  (entry, index, list) =>
    list.findIndex((item) => JSON.stringify(item) === JSON.stringify(entry)) === index,
);

/**
 * @typedef {object} RouteRuleContext
 * @property {string} [filename] the physical file name as ESLint reports it.
 * @property {{ text: string }} sourceCode the file text under lint.
 * @property {(finding: { node: unknown, message: string }) => void} report the finding sink.
 */

/**
 * The file names a finding was already reported for, so the shared
 * processor blocks of one route file report each banned token once.
 * @type {Set<string>}
 */
const reportedTokens = new Set();

const routeLayoutPlugin = {
  rules: {
    "no-layout-utilities": {
      meta: {
        type: "problem",
        docs: {
          description: "Refuse raw layout and spacing utilities in route files.",
        },
      },
      /**
       * @param {RouteRuleContext} context the rule context of the file under lint.
       * @returns {{ Program: (node: unknown) => void }} the route text visitor.
       */
      create(context) {
        return {
          /**
           * @param {unknown} _node the program node the finding points at.
           */
          Program(_node) {
            const filename = context.filename;
            if (typeof filename !== "string" || !filename.endsWith("+page.svelte")) {
              return;
            }
            const text = context.sourceCode.text;
            /** @type {Set<string>} */
            const found = new Set();
            for (const match of text.matchAll(/class\s*=\s*"([^"]*)"/g)) {
              for (const token of bannedInClassValue(match[1] ?? "")) {
                found.add(token);
              }
            }
            for (const match of text.matchAll(/class:([A-Za-z0-9_-]+)/g)) {
              const token = match[1] ?? "";
              if (token.length > 0 && isBannedUtility(token)) {
                found.add(token);
              }
            }
            for (const token of [...found].sort()) {
              const key = `${filename}:${token}`;
              if (reportedTokens.has(key)) {
                continue;
              }
              reportedTokens.add(key);
              context.report({
                node: _node,
                message: `Route file uses the banned layout utility "${token}"; compose a page type or a shared primitive instead.`,
              });
            }
          },
        };
      },
    },
  },
};

export default [
  { ignores: ["build/", ".svelte-kit/", "dist/"] },
  js.configs.recommended,
  ...tseslint.configs.recommended,
  ...svelte.configs["flat/recommended"],
  {
    // Svelte components carry <script lang="ts">: the Svelte parser hands
    // those blocks to the TypeScript parser.
    files: ["**/*.svelte", "**/*.svelte.ts"],
    languageOptions: {
      parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
    },
  },
  {
    languageOptions: {
      globals: { ...globals.browser, ...globals.node },
    },
  },
  {
    // Page code syntax: no class or style directives and no unchecked casts.
    // This block matches *.visual.svelte as well, so a visual file keeps the
    // no-restricted-syntax rules and stays checked against them.
    files: [
      "src/**/*.ts",
      "src/**/*.svelte.ts",
      "src/routes/**/*.svelte",
      "src/lib/modules/**/*.svelte",
    ],
    rules: pageCodeRefusals,
  },
  {
    files: ["src/routes/**/+page.svelte"],
    plugins: { "route-layout": routeLayoutPlugin },
    rules: { "route-layout/no-layout-utilities": "error" },
  },
  {
    // A route file carries the page code refusals and the layout ban together,
    // merged once above so neither set of selectors is lost.
    files: ["src/routes/**/+page.svelte"],
    rules: {
      ...routeLayoutBan,
      "no-restricted-syntax": ["error", ...mergedRouteSyntax],
    },
  },
];
