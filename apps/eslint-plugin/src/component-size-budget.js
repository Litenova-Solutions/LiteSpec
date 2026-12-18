// The component size budget refusal. A non-generated `.svelte`
// component or `.ts` logic file holds at most 300 lines outside
// `+page.svelte`, so a file past the budget splits into smaller pieces
// that each hold one job. Generated files keep their length because
// sync writes them whole, and a route page keeps its length because the
// template contract holds it.

import { fileNameOf, isGeneratedSyncFile } from "./markup.js";

/**
 * The line budget a covered file holds by default.
 * @type {number}
 */
const DEFAULT_MAX_LINES = 300;

/**
 * Whether the file is a route page component the budget leaves out.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a `+page.svelte` file.
 */
function isPageFile(fileName) {
  return fileName.slice(fileName.lastIndexOf("/") + 1) === "+page.svelte";
}

/**
 * Whether the file is a component or logic file the budget covers: a
 * `.svelte` component or a `.ts` module, including `.svelte.ts`.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isBudgetFile(fileName) {
  return /\.(svelte|ts)$/i.test(fileName);
}

/**
 * The line count of a source text: its lines, with no line past a
 * trailing newline.
 * @param {string} text the source text of the file under lint.
 * @returns {number} the line count.
 */
function lineCountOf(text) {
  if (text === "") {
    return 0;
  }
  const lines = text.split(/\r\n|\r|\n/);
  if (lines[lines.length - 1] === "") {
    lines.pop();
  }
  return lines.length;
}

/** @type {import("eslint").Rule.RuleModule} */
const componentSizeBudget = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse non-generated .svelte components and .ts logic files past 300 lines, outside +page.svelte. The option { max: <lines> } sets the budget and cannot raise it above 300 lines.",
    },
    messages: {
      oversizedFile:
        '"{{file}}" holds {{lines}} lines, past the {{max}}-line budget. Split the file into smaller pieces that each hold one job.',
    },
    schema: [
      {
        type: "object",
        properties: {
          max: { type: "integer", minimum: 1, maximum: 300 },
        },
        additionalProperties: false,
      },
    ],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (isGeneratedSyncFile(context) || isPageFile(fileName) || !isBudgetFile(fileName)) {
      return {};
    }
    const option = context.options[0]?.max;
    const max =
      Number.isInteger(option) && option > 0 ? Math.min(option, DEFAULT_MAX_LINES) : DEFAULT_MAX_LINES;
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    return {
      /**
       * @param {object} node the program node of the file under lint.
       */
      Program(node) {
        const lines = lineCountOf(sourceCode?.text ?? "");
        if (lines > max) {
          context.report({
            node,
            messageId: "oversizedFile",
            data: {
              file: fileName.slice(fileName.lastIndexOf("/") + 1),
              lines: String(lines),
              max: String(max),
            },
          });
        }
      },
    };
  },
};

export default componentSizeBudget;
