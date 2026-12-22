// The vague name refusal. A file name or an exported name that is a
// vague word whole, or carries one as its trailing role word (`utils`,
// `util`, `helper`, `helpers`, `common`, `shared`, `misc`, `manager`
// or `service`), describes none of the work it holds, so each file and
// export names its work instead. A vague word used as the opening
// domain word of a specific name stands. Generated files, the
// framework-mandated service worker file, the sanctioned primitives
// under `src/lib/components/ui/`, the sanctioned class-names module,
// UI Registry items under `registry/blocks/` and installed UI Registry
// items under `src/lib/components/blocks/` keep their names, and the
// shared form creator pattern keeps the `shared` word beside its form
// word.

import { fileNameOf, isGeneratedSyncFile } from "./markup.js";

/**
 * The name words that describe no work: each names a pile, not a job.
 * @type {ReadonlySet<string>}
 */
const VAGUE_WORDS = new Set([
  "utils",
  "util",
  "helper",
  "helpers",
  "common",
  "shared",
  "misc",
  "manager",
  "service",
]);

/**
 * Whether the file keeps its names by design: a sanctioned primitive
 * under `src/lib/components/ui/`, the sanctioned class-names module, a
 * UI Registry item beside `registry/blocks/`, an installed UI Registry
 * item under `src/lib/components/blocks/`, or an installed package file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a sanctioned primitive file.
 */
function isSanctionedFile(fileName) {
  return (
    /(?:^|\/)src\/lib\/components\/ui\//.test(fileName) ||
    /(?:^|\/)src\/lib\/app\/ui\/class-names\.ts$/.test(fileName) ||
    /(?:^|\/)src\/lib\/components\/blocks\//.test(fileName) ||
    /(?:^|\/)registry\/blocks\//.test(fileName) ||
    /(?:^|\/)node_modules\//.test(fileName)
  );
}

/**
 * Whether the file is the framework-mandated service worker file at
 * `src/service-worker.ts` or `src/service-worker.js`, whose name the
 * framework owns.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for the service worker file.
 */
function isServiceWorkerFile(fileName) {
  return /(?:^|\/)src\/service-worker\.(ts|js)$/.test(fileName);
}

/**
 * Whether the file is a generated API client file by suffix: a `.gen.ts`
 * file, a `.generated.ts` file or a `.generated.svelte` file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a generated API client file.
 */
function isGeneratedClientFile(fileName) {
  return /(?:^|\/)[^/]*\.(gen|generated)\.(?:svelte\.ts|ts|svelte)$/i.test(fileName);
}

/**
 * The name words of a file stem or an exported name: the parts split on
 * separators and on camel-case joins, each in lowercase.
 * @param {string} name the file stem or exported name as written.
 * @returns {string[]} the name words in written order.
 */
function wordsOf(name) {
  const words = [];
  for (const part of String(name).split(/[^A-Za-z0-9]+/)) {
    if (part === "") {
      continue;
    }
    const pieces = part.match(/[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z][a-z0-9]*|[0-9]+/g) ?? [part];
    words.push(...pieces.map((piece) => piece.toLowerCase()));
  }
  return words;
}

/**
 * The vague word a name carries as its whole name or as its trailing
 * role word, or null when the name is specific. A vague word in any
 * other place, such as the opening domain word of a specific name,
 * stands. The word `shared` beside a form word names the shared form
 * creator pattern and stands.
 * @param {string} name the file stem or exported name as written.
 * @returns {string | null} the vague word, or null.
 */
function vagueWordOf(name) {
  const words = wordsOf(name);
  if (words.length === 0) {
    return null;
  }
  const word = words[words.length - 1];
  if (!VAGUE_WORDS.has(word)) {
    return null;
  }
  if (word === "shared" && words.includes("form")) {
    return null;
  }
  return word;
}

/**
 * The stem of a file name: the base name before its first dot, so
 * `date-utils.svelte.ts` reads as `date-utils`.
 * @param {string} fileName the normalized file name.
 * @returns {string} the file stem.
 */
function stemOf(fileName) {
  const base = fileName.slice(fileName.lastIndexOf("/") + 1);
  const dot = base.indexOf(".");
  return dot >= 0 ? base.slice(0, dot) : base;
}

/**
 * Every binding name a declaration pattern binds, in written order.
 * @param {object | null | undefined} pattern the binding pattern node.
 * @param {object[]} found the identifier nodes found so far.
 * @returns {object[]} the binding identifier nodes.
 */
function patternNamesOf(pattern, found = []) {
  if (!pattern || typeof pattern.type !== "string") {
    return found;
  }
  if (pattern.type === "Identifier") {
    found.push(pattern);
    return found;
  }
  if (pattern.type === "ObjectPattern") {
    for (const property of pattern.properties ?? []) {
      patternNamesOf(property.value ?? property.argument, found);
    }
    return found;
  }
  if (pattern.type === "ArrayPattern") {
    for (const element of pattern.elements ?? []) {
      patternNamesOf(element, found);
    }
    return found;
  }
  if (pattern.type === "RestElement") {
    patternNamesOf(pattern.argument, found);
    return found;
  }
  if (pattern.type === "AssignmentPattern") {
    patternNamesOf(pattern.left, found);
  }
  return found;
}

/**
 * Every name an exported declaration binds: its variables, its
 * function, class, interface, type alias and enum name.
 * @param {object | null | undefined} declaration the exported declaration node.
 * @returns {object[]} the binding identifier nodes.
 */
function declarationNamesOf(declaration) {
  if (!declaration) {
    return [];
  }
  if (declaration.type === "VariableDeclaration") {
    return (declaration.declarations ?? []).flatMap((entry) => patternNamesOf(entry.id));
  }
  if (declaration.id?.type === "Identifier") {
    return [declaration.id];
  }
  return [];
}

/** @type {import("eslint").Rule.RuleModule} */
const noVagueNames = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Refuse vague file names and exported names that are utils, util, helper, helpers, common, shared, misc, manager or service whole or as a trailing role word, outside generated files, the framework-mandated service worker file, the sanctioned primitives under src/lib/components/ui/, the sanctioned class-names module, UI Registry items under registry/blocks/, and installed UI Registry items under src/lib/components/blocks/.",
    },
    messages: {
      vagueFileName:
        '"{{file}}" carries the vague name "{{word}}". Name the file for the work it holds instead of "{{word}}".',
      vagueExportName:
        '"{{name}}" carries the vague name "{{word}}". Name the export for the work it does instead of "{{word}}".',
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (
      isGeneratedSyncFile(context) ||
      isGeneratedClientFile(fileName) ||
      isServiceWorkerFile(fileName) ||
      isSanctionedFile(fileName)
    ) {
      return {};
    }
    /**
     * @param {object} node the exported name node.
     */
    function checkName(node) {
      const name = typeof node?.name === "string" ? node.name : "";
      if (name === "") {
        return;
      }
      const word = vagueWordOf(name);
      if (word !== null) {
        context.report({ node, messageId: "vagueExportName", data: { name, word } });
      }
    }
    return {
      /**
       * @param {object} node the program node of the file under lint.
       */
      Program(node) {
        const stem = stemOf(fileName);
        const word = stem === "" ? null : vagueWordOf(stem);
        if (word !== null) {
          context.report({
            node,
            messageId: "vagueFileName",
            data: { file: fileName.slice(fileName.lastIndexOf("/") + 1), word },
          });
        }
      },
      /**
       * @param {object} node the export declaration node.
       */
      ExportNamedDeclaration(node) {
        for (const specifier of node.specifiers ?? []) {
          checkName(specifier.exported);
        }
        for (const nameNode of declarationNamesOf(node.declaration)) {
          checkName(nameNode);
        }
      },
      /**
       * @param {object} node the default export declaration node.
       */
      ExportDefaultDeclaration(node) {
        if (node.declaration?.id?.type === "Identifier") {
          checkName(node.declaration.id);
        }
      },
    };
  },
};

export default noVagueNames;
