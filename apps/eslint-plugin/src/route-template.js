// The route template rule. A screen's archetype names the template it
// composes, so a route whose screen has the archetype renders that template
// and passes its content in. The mapping comes from options, so the rule does
// nothing until a project names its archetypes and templates:
//
//   archetypeTemplates: { list: "ListPage" }
//   screenArchetypes: { "expenses": "list" }
//
// A route path is the folder of its +page.svelte under src/routes, with
// route groups such as `(app)` left out. Keys of screenArchetypes are route
// paths written without a leading or trailing slash.

import { fileNameOf } from "./markup.js";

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
 * Trim the slashes around a route path key.
 * @param {string} key the route path as written in the options.
 * @returns {string} the route path without leading or trailing slashes.
 */
function normalizeRoute(key) {
  return key.replace(/^\/+|\/+$/g, "");
}

/** @type {import("eslint").Rule.RuleModule} */
const routeTemplate = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Require a route whose screen archetype maps to a template to compose that template.",
    },
    messages: {
      missingTemplate:
        '"{{route}}" has the {{archetype}} screen archetype, so it composes <{{template}}>. Render <{{template}}> and pass the screen content into it.',
    },
    schema: [
      {
        type: "object",
        properties: {
          archetypeTemplates: { type: "object", additionalProperties: { type: "string" } },
          screenArchetypes: { type: "object", additionalProperties: { type: "string" } },
        },
        additionalProperties: false,
      },
    ],
  },
  create(context) {
    const route = routePathOf(fileNameOf(context));
    const options = context.options[0] ?? {};
    if (route === null || !options.screenArchetypes || !options.archetypeTemplates) {
      return {};
    }
    const archetypeOfRoute = new Map(
      Object.entries(options.screenArchetypes).map(([key, archetype]) => [normalizeRoute(key), archetype]),
    );
    const archetype = archetypeOfRoute.get(route);
    const template = archetype === undefined ? undefined : options.archetypeTemplates[archetype];
    if (template === undefined) {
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
       * @param {object} node the component's program node.
       */
      "Program:exit"(node) {
        if (!rendered.has(template)) {
          context.report({
            node,
            loc: { line: 1, column: 0 },
            messageId: "missingTemplate",
            data: { route: route === "" ? "/" : route, archetype, template },
          });
        }
      },
    };
  },
};

export default routeTemplate;
