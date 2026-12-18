// The closed lib folder refusal. The lib folder holds only the five
// top-level folders `app`, `components`, `modules`, `screens` and
// `hooks`, so a file under `src/lib/` sits in one of those folders. A
// flat file directly in `src/lib/` and a file under any other top-level
// folder name a home the closed set does not hold, and each moves into
// the folder that owns it.

import { fileNameOf } from "./markup.js";

/**
 * The closed top-level folders under `src/lib/`.
 * @type {ReadonlySet<string>}
 */
const TOP_LEVEL_FOLDERS = new Set(["app", "components", "modules", "screens", "hooks"]);

/**
 * The part of a file name below `src/lib/`, read past the last `src/lib`
 * segment, or null when the file sits outside `src/lib/`.
 * @param {string} fileName the normalized file name.
 * @returns {string | null} the path below `src/lib/`, or null.
 */
function libRemainderOf(fileName) {
  const pattern = /(?:^|\/)src\/lib\//g;
  let remainder = null;
  let match = pattern.exec(fileName);
  while (match !== null) {
    remainder = fileName.slice(match.index + match[0].length);
    match = pattern.exec(fileName);
  }
  return remainder;
}

/**
 * The base name of a normalized file name.
 * @param {string} fileName the normalized file name.
 * @returns {string} the base name.
 */
function baseNameOf(fileName) {
  return fileName.slice(fileName.lastIndexOf("/") + 1);
}

/** @type {import("eslint").Rule.RuleModule} */
const closedLibFolders = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse files under src/lib/ outside the closed top-level folders app/, components/, modules/, screens/ and hooks/, including flat files directly in src/lib/.",
    },
    messages: {
      flatLibFile:
        '"{{file}}" sits directly in src/lib/. The lib folder holds only app/, components/, modules/, screens/ and hooks/; move the file into the folder that owns it.',
      disallowedTopLevelFolder:
        '"src/lib/{{folder}}/" is not a lib folder. The lib folder holds only app/, components/, modules/, screens/ and hooks/; move the file into the folder that owns it.',
    },
    schema: [],
  },
  create(context) {
    const remainder = libRemainderOf(fileNameOf(context));
    if (remainder === null || remainder === "") {
      return {};
    }
    return {
      /**
       * @param {object} node the program node of the file under lint.
       */
      Program(node) {
        if (!remainder.includes("/")) {
          context.report({
            node,
            messageId: "flatLibFile",
            data: { file: baseNameOf(fileNameOf(context)) },
          });
          return;
        }
        const folder = remainder.slice(0, remainder.indexOf("/"));
        if (!TOP_LEVEL_FOLDERS.has(folder)) {
          context.report({
            node,
            messageId: "disallowedTopLevelFolder",
            data: { folder },
          });
        }
      },
    };
  },
};

export default closedLibFolders;
