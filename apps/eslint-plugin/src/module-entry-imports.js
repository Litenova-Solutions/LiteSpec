// The module entry import refusal. A module exposes one public entry
// point at its index file, and a screen slice reads module data through
// that entry point, so no file in a module or a screen reaches into
// another module past its entry point, and no screen reaches into another
// screen slice. Imports inside the owning module or the owning screen
// stay relative and stand.

import { fileNameOf } from "./markup.js";

/**
 * The static string of an import source node.
 * @param {object | null | undefined} node the source node.
 * @returns {string | null} the source as written, or null.
 */
function sourceOf(node) {
  if (node?.type === "Literal" && typeof node.value === "string") {
    return node.value;
  }
  if (node?.type === "TemplateLiteral" && (node.expressions ?? []).length === 0) {
    const quasi = node.quasis?.[0];
    const cooked = quasi?.value?.cooked ?? quasi?.value?.raw;
    return typeof cooked === "string" ? cooked : null;
  }
  return null;
}

/**
 * Whether a path tail names a module entry point file.
 * @param {string} tail the path after the module folder.
 * @returns {boolean} true for the index entry point.
 */
function isEntryTail(tail) {
  return tail === "index" || tail === "index.ts" || tail === "index.js";
}

/**
 * The module folder a file under src/lib/modules sits in, or null.
 * @param {string} fileName the normalized file name.
 * @returns {{ module: string, screen: string | null } | null} the owner.
 */
function ownerOf(fileName) {
  const moduleMatch = /(?:^|\/)src\/lib\/modules\/([^/]+)\//.exec(fileName);
  if (moduleMatch !== null) {
    const screenMatch = /(?:^|\/)src\/lib\/modules\/[^/]+\/screens\/([^/]+)\//.exec(fileName);
    return { module: moduleMatch[1], screen: screenMatch?.[1] ?? null };
  }
  const screenMatch = /(?:^|\/)src\/lib\/screens\/([^/]+)\//.exec(fileName);
  if (screenMatch !== null) {
    return { module: "", screen: screenMatch[1] };
  }
  return null;
}

/**
 * The lib-relative path a relative import resolves to from a file, with
 * dot segments folded, or null when the import is not relative.
 * @param {string} fileName the normalized file name.
 * @param {string} source the import source as written.
 * @returns {string | null} the resolved lib-relative path.
 */
function resolvedRelative(fileName, source) {
  if (!source.startsWith("./") && !source.startsWith("../")) {
    return null;
  }
  const marker = "src/lib/";
  const at = fileName.indexOf(marker);
  if (at === -1) {
    return null;
  }
  const directory = fileName.slice(at + marker.length).split("/").slice(0, -1);
  const parts = [...directory];
  for (const segment of source.split("/")) {
    if (segment === "" || segment === ".") {
      continue;
    }
    if (segment === "..") {
      parts.pop();
    } else {
      parts.push(segment);
    }
  }
  return parts.join("/");
}

/**
 * Whether an import source reaches past an entry point from the owner.
 * @param {string} source the import source as written.
 * @param {string} fileName the normalized file name.
 * @param {{ module: string, screen: string | null }} owner the file owner.
 * @returns {boolean} true when the import reaches past an entry point.
 */
function reachesPastEntry(source, fileName, owner) {
  const alias = /^#lib\/(?:modules|screens)\//.test(source)
    ? source.slice("#lib/".length)
    : source.startsWith("$lib/")
      ? source.slice("$lib/".length)
      : null;
  const target = alias ?? resolvedRelative(fileName, source);
  if (target === null) {
    return false;
  }
  const moduleMatch = /^modules\/([^/]+)\/(.+)$/.exec(target);
  if (moduleMatch !== null) {
    if (isEntryTail(moduleMatch[2])) {
      return false;
    }
    // The owning module reaches its own slices; every other reader,
    // screens included, enters through the entry point.
    return !(owner.module !== "" && owner.module === moduleMatch[1] && alias === null);
  }
  const screenMatch = /^screens\/([^/]+)\/(.+)$/.exec(target);
  if (screenMatch !== null) {
    return owner.screen !== screenMatch[1];
  }
  const moduleScreenMatch = /^modules\/([^/]+)\/screens\/([^/]+)\/(.+)$/.exec(target);
  if (moduleScreenMatch !== null) {
    return !(owner.module === moduleScreenMatch[1] && owner.screen === moduleScreenMatch[2]);
  }
  return false;
}

/** @type {import("eslint").Rule.RuleModule} */
const moduleEntryImports = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse module and screen imports that reach into another module past its index entry point, or into another screen slice. Enter other modules through #lib/modules/<module>/index.ts and keep own-slice imports relative.",
    },
    messages: {
      disallowedImport:
        'Move "{{source}}" to the entry point of the module or screen it names. Reach other modules through their index entry point, and keep imports inside the owning slice relative.',
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    const owner = ownerOf(fileName);
    if (owner === null) {
      return {};
    }
    /**
     * @param {object} node the import or export node carrying a source.
     */
    function checkDeclaration(node) {
      const source = sourceOf(node.source);
      if (source === null || !reachesPastEntry(source, fileName, owner)) {
        return;
      }
      context.report({ node: node.source, messageId: "disallowedImport", data: { source } });
    }
    return {
      ImportDeclaration: checkDeclaration,
      ExportNamedDeclaration(node) {
        if (node.source) {
          checkDeclaration(node);
        }
      },
      ExportAllDeclaration: checkDeclaration,
      /**
       * @param {object} node the dynamic import node.
       */
      ImportExpression(node) {
        const source = sourceOf(node.source);
        if (source === null || !reachesPastEntry(source, fileName, owner)) {
          return;
        }
        context.report({ node: node.source, messageId: "disallowedImport", data: { source } });
      },
    };
  },
};

export default moduleEntryImports;
