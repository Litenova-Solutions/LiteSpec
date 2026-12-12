// The logical direction rule. Templates and UI Registry items use logical
// properties, so a class that names a physical side (`pl-4`, `text-right`,
// `rounded-tl-md`) is refused where a logical class exists (`ps-4`,
// `text-end`, `rounded-ss-md`). The rule reads class tokens in Svelte `class`
// attributes and `class:` directives, and string literals passed to `cn()`
// and `clsx()`. A token is refused only when its base class, after any
// variant prefix and the leading `!` or `-`, starts with a physical class
// name, so `text-leftover`, `scroll-mt-4` and classes inside an arbitrary
// value are left alone. Only a plain string class attribute gets an autofix,
// since every mapping keeps the same left and right meaning in left-to-right
// text.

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
 * The base class of a token: the part after the last variant separator that
 * sits outside square brackets.
 * @param {string} token the class token as written.
 * @returns {string} the base class, with any leading `!` or `-` still on it.
 */
function baseOf(token) {
  let depth = 0;
  let start = 0;
  for (let index = 0; index < token.length; index += 1) {
    const char = token[index];
    if (char === "[") {
      depth += 1;
    } else if (char === "]") {
      depth = Math.max(0, depth - 1);
    } else if (char === ":" && depth === 0) {
      start = index + 1;
    }
  }
  return token.slice(start);
}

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
 * Every static string inside an expression: string literals, template text,
 * and object keys, wherever they sit. Inside a `class` attribute every such
 * string is a class name, whichever helper or branch produces it.
 * @param {unknown} node an expression node, or a list of them.
 * @param {string[]} [found] the strings found so far.
 * @returns {string[]} the static strings in the expression, in written order.
 */
function stringsInExpression(node, found = []) {
  if (Array.isArray(node)) {
    for (const child of node) {
      stringsInExpression(child, found);
    }
    return found;
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string") {
    return found;
  }
  if (node.type === "Literal" && typeof node.value === "string") {
    found.push(node.value);
    return found;
  }
  if (node.type === "TemplateLiteral") {
    found.push(...templateStrings(node));
    stringsInExpression(node.expressions, found);
    return found;
  }
  for (const key of Object.keys(node)) {
    if (key !== "parent" && key !== "loc" && key !== "range") {
      stringsInExpression(node[key], found);
    }
  }
  return found;
}

/**
 * The cooked text of each quasi of a template literal.
 * @param {object} node the template literal node.
 * @returns {string[]} the static text of the template.
 */
function templateStrings(node) {
  return (node.quasis ?? []).map((quasi) => quasi.value?.cooked ?? quasi.value?.raw ?? "");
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
