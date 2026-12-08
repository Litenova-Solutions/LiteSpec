// The ISO date constructor refusal. A date-only string such as
// `new Date("2026-01-15")` parses as UTC midnight, so formatted in a timezone
// behind UTC the value lands on the previous day. The date is read from its
// parts instead, never from a date-only literal.

/** @type {RegExp} a date-only ISO string: YYYY-MM-DD. */
const ISO_DATE_ONLY = /^\d{4}-\d{2}-\d{2}$/;

/**
 * Whether an expression is a string literal holding an ISO date only.
 * @param {object} node the expression node.
 * @returns {string | null} the date string, or null when the expression is
 * not a bare ISO date literal.
 */
function isoDateOf(node) {
  if (!node || typeof node !== "object") {
    return null;
  }
  if (node.type === "Literal" && typeof node.value === "string" && ISO_DATE_ONLY.test(node.value)) {
    return node.value;
  }
  if (
    node.type === "TemplateLiteral" &&
    Array.isArray(node.expressions) &&
    node.expressions.length === 0
  ) {
    const quasi = node.quasis && node.quasis[0];
    const cooked = quasi && quasi.value ? quasi.value.cooked ?? quasi.value.raw : null;
    if (typeof cooked === "string" && ISO_DATE_ONLY.test(cooked)) {
      return cooked;
    }
  }
  return null;
}

/** @type {import("eslint").Rule.RuleModule} */
const noIsoDateConstructor = {
  meta: {
    type: "problem",
    docs: {
      description:
        'Refuse `new Date("YYYY-MM-DD")` calls, which parse a date-only string as UTC midnight.',
    },
    messages: {
      isoDateLiteral:
        'Date-only string "{{value}}" parses as UTC midnight and can shift a day. Build the date from its year, month, and day parts instead.',
    },
    schema: [],
  },
  create(context) {
    return {
      /**
       * @param {object} node the `new` expression node.
       */
      NewExpression(node) {
        const callee = node.callee;
        if (!callee || callee.type !== "Identifier" || callee.name !== "Date") {
          return;
        }
        const firstArgument = node.arguments && node.arguments[0];
        const value = isoDateOf(firstArgument);
        if (value === null) {
          return;
        }
        context.report({
          node: firstArgument,
          messageId: "isoDateLiteral",
          data: { value },
        });
      },
    };
  },
};

export default noIsoDateConstructor;
