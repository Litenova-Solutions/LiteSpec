// The route layout vocabulary rule. A route composes templates and layout
// primitives and passes them content, so a route file sets no spacing, no
// width or height, no typography, no color, no border, radius or shadow, no
// arbitrary value and no inline style. The rule applies only to files under
// src/routes. A domain component under src/lib/domain is a product component:
// it may style itself with semantic tokens and Tailwind utilities, so this
// rule does not apply there. Arrangement classes (`flex`, `grid`,
// `grid-cols-*`, `items-*`, `justify-*`, `hidden`) are not refused: the
// template or primitive is where the arrangement lives, and the rule does
// not reject them. A class string held in a simple `const` in a script
// element of the same file is read at its use site, so `class={cls}` and
// `cn(cls, ...)` are refused like the literal they stand for.

import { classTokensOf, coreOf, fileNameOf } from "./markup.js";

/** Categories of class cores, in the order they are tested. */
const CATEGORIES = [
  [
    "spacing",
    /^-?(m|mx|my|mt|mb|ms|me|mr|ml|p|px|py|pt|pb|ps|pe|pr|pl|gap|gap-x|gap-y|space-x|space-y)-/,
  ],
  ["a width or height", /^(min-|max-)?[wh]-|^size-/],
  ["typography", /^(font|leading|tracking)-|^text-(xs|sm|base|lg|xl|\dxl)$/],
  ["a border", /^border$|^border-(\d+|x|y|t|r|b|l|s|e|solid|dashed|dotted|double|hidden|none)$|^ring/],
  ["a radius", /^rounded(-|$)/],
  ["a shadow", /^shadow(-|$)/],
  [
    "a color",
    /^bg-|^text-|^border-|^from-|^to-|^via-|^fill-|^stroke-|^outline-|^decoration-|^accent-|^caret-|^placeholder-|^ring-/,
  ],
];

/**
 * Whether a class core that starts like a color utility is not a color.
 * `text-` alignment, wrapping and overflow forms, `border-` table forms,
 * `bg-` sizing, position, repeat, attachment, clip, origin and gradient
 * forms, `outline-` style, width and offset forms, and `decoration-` style,
 * thickness and alignment forms set no color, so the color category does
 * not refuse them.
 * @param {string} core the class core, with its variant and `!` removed.
 * @returns {boolean} true when the core sets no color.
 */
function isNonColorUtility(core) {
  return (
    /^text-(left|center|right|justify|start|end|wrap|nowrap|balance|pretty|ellipsis|clip)$/.test(core) ||
    /^border-(collapse|separate)$/.test(core) ||
    /^border-spacing-/.test(core) ||
    /^bg-(auto|cover|contain|center|top|bottom|left|right|left-top|left-bottom|right-top|right-bottom|repeat|no-repeat|repeat-x|repeat-y|repeat-round|repeat-space|fixed|local|scroll|none|gradient|linear|radial|conic)$/.test(
      core,
    ) ||
    /^bg-(clip|origin|gradient|linear|radial|conic)-/.test(core) ||
    /^outline-(none|solid|dashed|dotted|double|hidden)$/.test(core) ||
    /^outline-offset-/.test(core) ||
    /^outline-\d+$/.test(core) ||
    /^decoration-(solid|double|dotted|dashed|wavy|auto|from-font|clone|slice)$/.test(core) ||
    /^decoration-\d+$/.test(core)
  );
}

/**
 * The category a class core falls in, or null when the route may use it.
 * @param {string} core the class core, with its variant and `!` removed.
 * @returns {string | null} the category phrase, or null for an allowed class.
 */
function categoryOf(core) {
  for (const [phrase, pattern] of CATEGORIES) {
    if (phrase === "a color" && isNonColorUtility(core)) {
      continue;
    }
    if (pattern.test(core)) {
      return phrase;
    }
  }
  return core.includes("[") ? "an arbitrary value" : null;
}

/**
 * Whether a node is an inline style: a `style` attribute or a `style:` directive.
 * @param {object} attribute the attribute or directive node.
 * @returns {boolean} true for an inline style.
 */
function isInlineStyle(attribute) {
  return (
    attribute.type === "SvelteStyleDirective" ||
    (attribute.type === "SvelteAttribute" && attribute.key?.name === "style")
  );
}

/**
 * Whether the file is a route file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a Svelte file under src/routes.
 */
function isScopedFile(fileName) {
  return fileName.endsWith(".svelte") && fileName.includes("src/routes/");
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
 * Whether a call is a class helper whose arguments are class names.
 * @param {object} node the call expression node.
 * @returns {boolean} true for `cn(...)` and `clsx(...)`.
 */
function isClassCall(node) {
  return node.callee?.type === "Identifier" && (node.callee.name === "cn" || node.callee.name === "clsx");
}

/**
 * The simple const bindings the script elements of a Svelte file declare,
 * keyed by name. Each value holds the initializer of a top-level `const`
 * with that name in a module or instance script, in written order. Only a
 * `const` is held: a `let` or `var` value can change after its declaration,
 * and a prop or an import is not declared as a string here, so none of those
 * state the classes in use.
 * @param {object} program the Program node of the Svelte file.
 * @returns {Map<string, object[]>} the initializer of each const name.
 */
function stringBindingsOf(program) {
  const bindings = new Map();
  for (const element of program.body ?? []) {
    if (element.type !== "SvelteScriptElement") {
      continue;
    }
    for (const statement of element.body ?? []) {
      const declaration = statement.type === "ExportNamedDeclaration" ? statement.declaration : statement;
      if (declaration?.type !== "VariableDeclaration" || declaration.kind !== "const") {
        continue;
      }
      for (const declarator of declaration.declarations ?? []) {
        if (declarator.id?.type !== "Identifier" || !declarator.init) {
          continue;
        }
        const initializers = bindings.get(declarator.id.name) ?? [];
        initializers.push(declarator.init);
        bindings.set(declarator.id.name, initializers);
      }
    }
  }
  return bindings;
}

/**
 * The static strings the const bindings of a name can produce, following
 * names that stand for other bound consts. A cycle of names produces no
 * strings.
 * @param {string} name the bound const name.
 * @param {Map<string, object[]>} bindings the const initializers by name.
 * @param {Set<string>} seen the names already followed on this path.
 * @returns {string[]} the static strings, in written order.
 */
function stringsOfBinding(name, bindings, seen) {
  if (seen.has(name)) {
    return [];
  }
  const initializers = bindings.get(name);
  if (!initializers) {
    return [];
  }
  const followed = new Set(seen);
  followed.add(name);
  return initializers.flatMap((initializer) => stringsInInitializer(initializer, bindings, followed));
}

/**
 * The static strings of an object property key in a class object: a string
 * literal key, or the strings a computed key stands for. Object values are
 * conditions, not classes, and are not read.
 * @param {object} property the object property node.
 * @param {Map<string, object[]>} bindings the const initializers by name.
 * @param {Set<string>} seen the names already followed on this path.
 * @returns {string[]} the static strings of the key.
 */
function stringsOfPropertyKey(property, bindings, seen) {
  if (property.computed) {
    return stringsInInitializer(property.key, bindings, seen);
  }
  return property.key?.type === "Literal" && typeof property.key.value === "string"
    ? [property.key.value]
    : [];
}

/**
 * The static strings a const initializer can produce: a string literal, the
 * text of a template, both branches of a conditional, both sides of a
 * logical or concatenation expression, every element of an array, the keys
 * of a class object, the arguments of `cn(...)` and `clsx(...)`, and the
 * strings a bound name nested in any of those stands for.
 * @param {object} node the initializer expression node.
 * @param {Map<string, object[]>} bindings the const initializers by name.
 * @param {Set<string>} seen the names already followed on this path.
 * @returns {string[]} the static strings, in written order.
 */
function stringsInInitializer(node, bindings, seen) {
  const expression = unwrapExpression(node);
  if (!expression || typeof expression !== "object") {
    return [];
  }
  switch (expression.type) {
    case "Literal":
      return typeof expression.value === "string" ? [expression.value] : [];
    case "TemplateLiteral":
      return [
        ...(expression.quasis ?? []).map((quasi) => quasi.value?.cooked ?? quasi.value?.raw ?? ""),
        ...(expression.expressions ?? []).flatMap((part) =>
          stringsInInitializer(part, bindings, seen),
        ),
      ];
    case "Identifier":
      return stringsOfBinding(expression.name, bindings, seen);
    case "ConditionalExpression":
      return [
        ...stringsInInitializer(expression.consequent, bindings, seen),
        ...stringsInInitializer(expression.alternate, bindings, seen),
      ];
    case "LogicalExpression":
    case "BinaryExpression":
      return [
        ...stringsInInitializer(expression.left, bindings, seen),
        ...stringsInInitializer(expression.right, bindings, seen),
      ];
    case "ArrayExpression":
      return (expression.elements ?? []).flatMap((element) =>
        element ? stringsInInitializer(element, bindings, seen) : [],
      );
    case "ObjectExpression":
      return (expression.properties ?? []).flatMap((property) =>
        property.type === "SpreadElement"
          ? stringsInInitializer(property.argument, bindings, seen)
          : stringsOfPropertyKey(property, bindings, seen),
      );
    case "CallExpression":
      return isClassCall(expression)
        ? (expression.arguments ?? []).flatMap((argument) =>
            stringsInInitializer(argument, bindings, seen),
          )
        : [];
    case "SpreadElement":
      return stringsInInitializer(expression.argument, bindings, seen);
    default:
      return [];
  }
}

/**
 * The strings bound const names in an expression stand for. A name is read
 * where it stands for a class string: as the whole `class` value, inside a
 * template, a conditional branch, an array, a class object value, or an
 * argument of `cn(...)` and `clsx(...)`. A member property name and a
 * non-computed object key name are not reads of a binding. String literals
 * in the expression are read by `classTokensOf`, so only bound names are
 * collected here.
 * @param {object} node the expression node.
 * @param {Map<string, object[]>} bindings the const initializers by name.
 * @param {Set<string>} [seen] the names already followed on this path.
 * @returns {string[]} the static strings, in written order.
 */
function boundStringsInExpression(node, bindings, seen = new Set()) {
  const expression = unwrapExpression(node);
  if (!expression || typeof expression !== "object") {
    return [];
  }
  switch (expression.type) {
    case "Identifier":
      return stringsOfBinding(expression.name, bindings, seen);
    case "MemberExpression":
      return [
        ...boundStringsInExpression(expression.object, bindings, seen),
        ...(expression.computed
          ? boundStringsInExpression(expression.property, bindings, seen)
          : []),
      ];
    case "TemplateLiteral":
      return (expression.expressions ?? []).flatMap((part) =>
        boundStringsInExpression(part, bindings, seen),
      );
    case "ConditionalExpression":
      return [
        ...boundStringsInExpression(expression.consequent, bindings, seen),
        ...boundStringsInExpression(expression.alternate, bindings, seen),
      ];
    case "LogicalExpression":
    case "BinaryExpression":
      return [
        ...boundStringsInExpression(expression.left, bindings, seen),
        ...boundStringsInExpression(expression.right, bindings, seen),
      ];
    case "ArrayExpression":
      return (expression.elements ?? []).flatMap((element) =>
        element ? boundStringsInExpression(element, bindings, seen) : [],
      );
    case "ObjectExpression":
      return (expression.properties ?? []).flatMap((property) => {
        if (property.type === "SpreadElement") {
          return boundStringsInExpression(property.argument, bindings, seen);
        }
        return [
          ...(property.computed
            ? boundStringsInExpression(property.key, bindings, seen)
            : []),
          ...boundStringsInExpression(property.value, bindings, seen),
        ];
      });
    case "CallExpression":
      return isClassCall(expression)
        ? (expression.arguments ?? []).flatMap((argument) =>
            boundStringsInExpression(argument, bindings, seen),
          )
        : [];
    case "SpreadElement":
      return boundStringsInExpression(expression.argument, bindings, seen);
    default:
      return [];
  }
}

/**
 * The class tokens an element gets from bound const names in its `class`
 * attribute, each token as written, its class core, and the attribute it
 * came from.
 * @param {object} element the Svelte element node.
 * @param {Map<string, object[]>} bindings the const initializers by name.
 * @returns {{ token: string, core: string, node: object }[]} the tokens a
 * bound name in the class attribute stands for.
 */
function boundClassTokensOf(element, bindings) {
  if (bindings.size === 0) {
    return [];
  }
  const found = [];
  for (const attribute of element.startTag?.attributes ?? []) {
    if (attribute.type !== "SvelteAttribute" || attribute.key?.name !== "class") {
      continue;
    }
    for (const part of attribute.value ?? []) {
      if (part.type !== "SvelteMustacheTag") {
        continue;
      }
      for (const text of boundStringsInExpression(part.expression, bindings)) {
        for (const token of String(text).split(/\s+/)) {
          if (token !== "") {
            found.push({ token, core: coreOf(token), node: attribute });
          }
        }
      }
    }
  }
  return found;
}

/** @type {import("eslint").Rule.RuleModule} */
const routeLayoutVocabulary = {
  meta: {
    type: "suggestion",
    docs: {
      description:
        "Refuse spacing, sizing, typography, color, border, radius, shadow, arbitrary values and inline styles in route files; a route composes templates and primitives.",
    },
    messages: {
      layoutClass:
        '"{{token}}" sets {{category}} in a route. Move it into a template region or a layout primitive (Stack, Cluster, Grid, Split, Section) and pass the content in.',
      inlineStyle:
        "An inline style in a route. Move the value into a template region or a layout primitive instead.",
    },
    schema: [],
  },
  create(context) {
    if (!isScopedFile(fileNameOf(context))) {
      return {};
    }
    let bindings = new Map();
    /**
     * @param {object} node the Svelte element node.
     */
    return {
      /**
       * @param {object} node the Program node, whose script elements hold
       * the simple const class bindings.
       */
      Program(node) {
        bindings = stringBindingsOf(node);
      },
      SvelteElement(node) {
        for (const attribute of node.startTag?.attributes ?? []) {
          if (isInlineStyle(attribute)) {
            context.report({ node: attribute, messageId: "inlineStyle" });
          }
        }
        for (const entry of [...classTokensOf(node), ...boundClassTokensOf(node, bindings)]) {
          const category = categoryOf(entry.core);
          if (category !== null) {
            context.report({
              node: entry.node,
              messageId: "layoutClass",
              data: { token: entry.token, category },
            });
          }
        }
      },
    };
  },
};

export default routeLayoutVocabulary;
