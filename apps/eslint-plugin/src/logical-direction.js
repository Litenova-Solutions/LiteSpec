// The logical direction rule. Templates and UI Registry items use logical
// properties, so a class that names a physical side (`pl-4`, `text-right`,
// `rounded-tl-md`) is refused where a logical class exists (`ps-4`,
// `text-end`, `rounded-ss-md`). The rule reads class tokens in Svelte `class`
// attributes and `class:` directives, string literals passed to `cn()` and
// `clsx()`, and the strings same-file `const` bindings stand for where a
// class value reads such a name (`const c = "pl-4"` used as `class={c}`).
// A token is refused only when its base class, after any
// variant prefix and the leading `!` or `-`, starts with a physical class
// name, so `text-leftover`, `scroll-mt-4` and classes inside an arbitrary
// value are left alone. Only a plain string class attribute gets an autofix,
// since every mapping keeps the same left and right meaning in left-to-right
// text.

import { baseOf, stringsInExpression } from "./markup.js";

/** Physical classes with no value, mapped to their logical class. */
const EXACT = {
  "text-left": "text-start",
  "text-right": "text-end",
  "float-left": "float-start",
  "float-right": "float-end",
  "clear-left": "clear-start",
  "clear-right": "clear-end",
  "border-l": "border-s",
  "border-r": "border-e",
  "rounded-l": "rounded-s",
  "rounded-r": "rounded-e",
  "rounded-tl": "rounded-ss",
  "rounded-tr": "rounded-se",
  "rounded-bl": "rounded-es",
  "rounded-br": "rounded-ee",
};

/** Physical class prefixes followed by a value, mapped to their logical prefix. */
const PREFIXES = [
  ["pl-", "ps-"],
  ["pr-", "pe-"],
  ["ml-", "ms-"],
  ["mr-", "me-"],
  ["scroll-pl-", "scroll-ps-"],
  ["scroll-pr-", "scroll-pe-"],
  ["scroll-ml-", "scroll-ms-"],
  ["scroll-mr-", "scroll-me-"],
  ["left-", "start-"],
  ["right-", "end-"],
  ["border-l-", "border-s-"],
  ["border-r-", "border-e-"],
  ["rounded-l-", "rounded-s-"],
  ["rounded-r-", "rounded-e-"],
  ["rounded-tl-", "rounded-ss-"],
  ["rounded-tr-", "rounded-se-"],
  ["rounded-bl-", "rounded-es-"],
  ["rounded-br-", "rounded-ee-"],
];

/**
 * The logical replacement of a physical class core, without its variant, its
 * leading mark or its trailing `!`.
 * @param {string} core the class core.
 * @returns {string | null} the logical class core, or null when the core is
 * not physical.
 */
function logicalCore(core) {
  if (Object.hasOwn(EXACT, core)) {
    return EXACT[core];
  }
  for (const [physical, logical] of PREFIXES) {
    if (core.startsWith(physical) && core.length > physical.length) {
      return logical + core.slice(physical.length);
    }
  }
  return null;
}

/**
 * The logical class of a physical class token, keeping its variant prefix,
 * leading `!` or `-`, and trailing `!`.
 * @param {string} token the class token as written.
 * @returns {string | null} the logical class token, or null when the token
 * uses no physical direction the rule covers.
 */
function logicalClassOf(token) {
  const base = baseOf(token);
  const lead = /^[!-]*/.exec(base)[0];
  let core = base.slice(lead.length);
  let trail = "";
  if (core.endsWith("!")) {
    trail = "!";
    core = core.slice(0, -1);
  }
  const logical = logicalCore(core);
  if (logical === null) {
    return null;
  }
  return token.slice(0, token.length - base.length) + lead + logical + trail;
}

/**
 * The physical class tokens of a class string, in written order.
 * @param {string} value the class string as written.
 * @returns {{ token: string, replacement: string }[]} each physical token with
 * its logical class.
 */
function physicalTokensIn(value) {
  const found = [];
  for (const token of String(value).split(/\s+/)) {
    const replacement = token === "" ? null : logicalClassOf(token);
    if (replacement !== null) {
      found.push({ token, replacement });
    }
  }
  return found;
}

/**
 * Whether a call is a class helper whose string arguments are class names.
 * @param {object} node the call expression node.
 * @returns {boolean} true for `cn(...)` and `clsx(...)`.
 */
function isClassCall(node) {
  return node.callee?.type === "Identifier" && (node.callee.name === "cn" || node.callee.name === "clsx");
}

/**
 * The ancestors of a node, or none when the source code does not provide them.
 * @param {object} node the node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {object[]} the ancestors, nearest last.
 */
function ancestorsOf(node, sourceCode) {
  return typeof sourceCode.getAncestors === "function" ? sourceCode.getAncestors(node) : [];
}

/**
 * Whether a node sits inside a Svelte `class` attribute, which the attribute
 * handler reads.
 * @param {object} node the string node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {boolean} true inside a `class` attribute.
 */
function isInClassAttribute(node, sourceCode) {
  return ancestorsOf(node, sourceCode).some(
    (ancestor) => ancestor.type === "SvelteAttribute" && ancestor.key?.name === "class",
  );
}

/**
 * Whether a node sits inside a `cn()` or `clsx()` call.
 * @param {object} node the string node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {boolean} true inside a class helper call.
 */
function isInClassCall(node, sourceCode) {
  return ancestorsOf(node, sourceCode).some(
    (ancestor) => ancestor.type === "CallExpression" && isClassCall(ancestor),
  );
}

/**
 * The text of a Svelte literal, when it is the whole attribute value as
 * written, so a fix can rewrite it exactly.
 * @param {object} node the Svelte literal node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {boolean} true when the source text is the literal value.
 */
function isPlainLiteral(node, sourceCode) {
  return typeof sourceCode.getText === "function" && sourceCode.getText(node) === node.value;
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
 * The simple const bindings a file declares, keyed by name. Each value holds
 * the initializer of a top-level `const` with that name in a module or
 * instance script of a Svelte file, or at the top level of a TypeScript
 * module, in written order. Only a `const` is held: a `let` or `var` value
 * can change after its declaration, and a prop or an import is not declared
 * as a string here, so none of those state the classes in use.
 * @param {object} program the Program node of the file.
 * @returns {Map<string, object[]>} the initializer of each const name.
 */
function stringBindingsOf(program) {
  const bindings = new Map();
  /**
   * @param {object} statement a top-level statement.
   */
  function collect(statement) {
    const declaration = statement.type === "ExportNamedDeclaration" ? statement.declaration : statement;
    if (declaration?.type !== "VariableDeclaration" || declaration.kind !== "const") {
      return;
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
  for (const element of program.body ?? []) {
    if (element.type === "SvelteScriptElement") {
      for (const statement of element.body ?? []) {
        collect(statement);
      }
    } else {
      collect(element);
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
 * in the expression are read elsewhere, so only bound names are collected
 * here.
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
 * Whether an identifier reads a binding's value, rather than naming the
 * binding, a member, a key, or the callee of a call.
 * @param {object} node the identifier node.
 * @returns {boolean} true when the identifier stands for a value.
 */
function isValueIdentifier(node) {
  const parent = node.parent;
  if (!parent) {
    return true;
  }
  if (parent.type === "VariableDeclarator" && parent.id === node) {
    return false;
  }
  if (parent.type === "MemberExpression" && parent.property === node && !parent.computed) {
    return false;
  }
  if (parent.type === "Property" && parent.key === node && !parent.computed) {
    return false;
  }
  if (parent.type === "CallExpression" && parent.callee === node) {
    return false;
  }
  return true;
}

/** @type {import("eslint").Rule.RuleModule} */
const logicalDirection = {
  meta: {
    type: "problem",
    fixable: "code",
    docs: {
      description:
        "Refuse physical direction classes where a logical class exists: `pl-4` becomes `ps-4`, `text-right` becomes `text-end`.",
    },
    messages: {
      physicalDirection:
        '"{{token}}" uses a physical direction. Use "{{replacement}}" instead.',
    },
    schema: [],
  },
  create(context) {
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    let bindings = new Map();

    /**
     * @param {object} reportNode the node to report on.
     * @param {string} value the class string as written.
     * @param {(string | null)} [fixedValue] the class string with every
     * physical token replaced, when the whole node can be rewritten exactly.
     */
    function reportString(reportNode, value, fixedValue = null) {
      for (const { token, replacement } of physicalTokensIn(value)) {
        context.report({
          node: reportNode,
          messageId: "physicalDirection",
          data: { token, replacement },
          ...(fixedValue === null ? {} : { fix: (fixer) => fixer.replaceText(reportNode, fixedValue) }),
        });
      }
    }

    /**
     * @param {string} value a class string.
     * @returns {string} the class string with every physical token replaced.
     */
    function fixedClassString(value) {
      return String(value).replace(/\S+/g, (token) => logicalClassOf(token) ?? token);
    }

    return {
      /**
       * @param {object} node the Program node, whose scripts declare the
       * simple const bindings the class values can read.
       */
      Program(node) {
        bindings = stringBindingsOf(node);
      },
      /**
       * @param {object} node the identifier node.
       */
      Identifier(node) {
        if (isInClassAttribute(node, sourceCode) || !isInClassCall(node, sourceCode)) {
          return;
        }
        if (!isValueIdentifier(node)) {
          return;
        }
        for (const text of stringsOfBinding(node.name, bindings, new Set())) {
          reportString(node, text);
        }
      },
      /**
       * @param {object} node the string literal node.
       */
      Literal(node) {
        if (typeof node.value !== "string") {
          return;
        }
        if (isInClassAttribute(node, sourceCode) || !isInClassCall(node, sourceCode)) {
          return;
        }
        reportString(node, node.value);
      },
      /**
       * @param {object} node the template literal node.
       */
      TemplateLiteral(node) {
        if (isInClassAttribute(node, sourceCode) || !isInClassCall(node, sourceCode)) {
          return;
        }
        for (const quasi of node.quasis ?? []) {
          reportString(quasi, quasi.value?.cooked ?? quasi.value?.raw ?? "");
        }
      },
      /**
       * @param {object} node the Svelte attribute node.
       */
      SvelteAttribute(node) {
        if (!node.key || node.key.name !== "class") {
          return;
        }
        for (const value of node.value ?? []) {
          if (value.type === "SvelteLiteral") {
            const fixedValue = isPlainLiteral(value, sourceCode) ? fixedClassString(value.value ?? "") : null;
            reportString(value, value.value ?? "", fixedValue);
          } else if (value.type === "SvelteMustacheTag") {
            for (const text of stringsInExpression(value.expression)) {
              reportString(value, text);
            }
            for (const text of boundStringsInExpression(value.expression, bindings)) {
              reportString(value, text);
            }
          }
        }
      },
      /**
       * @param {object} node the Svelte directive node.
       */
      SvelteDirective(node) {
        if (node.kind !== "Class") {
          return;
        }
        const token = node.key?.name?.name;
        if (typeof token !== "string") {
          return;
        }
        const replacement = logicalClassOf(token);
        if (replacement !== null) {
          context.report({
            node,
            messageId: "physicalDirection",
            data: { token, replacement },
          });
        }
      },
    };
  },
};

export default logicalDirection;
