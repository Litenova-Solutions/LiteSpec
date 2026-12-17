// The block chrome rule. An item whose usage contract says it owns no chrome
// (`meta.ownsChrome` is false in registry/registry.json) leaves the frame to
// the region it sits in, so its root draws no border, shadow, ring, or card
// background with a radius. An item with no `ownsChrome` value is not checked.
// An explicit `registryPath` option is the only source when given. Without
// it, the registry/registry.json found by walking up from the linted file
// governs when it lists the file; otherwise the bundled metadata map in
// block-chrome-meta.json applies. That map keys each block file name to the
// item name and its `ownsChrome` value from registry/registry.json, so a
// consumer repository without registry/registry.json is checked the same
// way. A registry item is matched by the linted file's path, relative to
// the folder that holds `registry/`, against each item's `files[].path` and
// `files[].target`, or by file name when the linted file sits under a
// blocks folder.

import { existsSync, readFileSync } from "node:fs";
import path from "node:path";
import { classTokensOf, fileNameOf, isBlockFile, rootElementsOf } from "./markup.js";

/** Item lists read so far, keyed by registry file. */
const registries = new Map();

/** Block file names mapped to item name and ownsChrome value, read once at load. */
const bundledMeta = JSON.parse(readFileSync(new URL("./block-chrome-meta.json", import.meta.url), "utf8"));

/** Frame classes and the phrase that names each one. */
const FRAMES = [
  [/^border(-[xytrblse])?(-[1-9]\d*)?$/, "a border"],
  [/^shadow(-|$)/, "a shadow"],
  [/^ring(-\d+)?$/, "a ring"],
];

const CARD_BACKGROUND = /^bg-(card|background)$/;
const RADIUS = /^rounded(-|$)/;

/**
 * The items of a registry file, read once per run.
 * @param {string} registryFile the absolute path of registry.json.
 * @returns {object[]} the registry items.
 */
function itemsOf(registryFile) {
  if (!registries.has(registryFile)) {
    const parsed = JSON.parse(readFileSync(registryFile, "utf8"));
    registries.set(registryFile, parsed.items ?? []);
  }
  return registries.get(registryFile);
}

/**
 * The registry file that governs a linted file.
 * @param {string} absolute the absolute path of the linted file.
 * @param {string | undefined} option the `registryPath` option, when given.
 * @returns {string | null} the registry file, or null when none is found.
 */
function registryFileFor(absolute, option) {
  if (option !== undefined) {
    const named = path.resolve(option);
    return existsSync(named) ? named : null;
  }
  let dir = path.dirname(absolute);
  for (;;) {
    const candidate = path.join(dir, "registry", "registry.json");
    if (existsSync(candidate)) {
      return candidate;
    }
    const parent = path.dirname(dir);
    if (parent === dir) {
      return null;
    }
    dir = parent;
  }
}

/**
 * The file name at the end of a normalized path.
 * @param {string} name the normalized path.
 * @returns {string} the last path segment.
 */
function baseNameOf(name) {
  return name.split("/").pop() ?? "";
}

/**
 * The registry item a linted file belongs to, matched by `files[].path`,
 * by `files[].target`, or by file name under a blocks folder.
 * @param {object[]} items the registry items.
 * @param {string} relative the linted path relative to the folder that holds `registry/`.
 * @param {string} baseName the linted file name.
 * @returns {{ name: string, ownsChrome: unknown } | null} the item, or null when unlisted.
 */
function registryItemFor(items, relative, baseName) {
  const found = items.find((candidate) =>
    (candidate.files ?? []).some((file) =>
      [file.path, file.target]
        .filter(Boolean)
        .some((entry) => entry === relative || baseNameOf(entry) === baseName),
    ),
  );
  return found ? { name: found.name, ownsChrome: found.meta?.ownsChrome } : null;
}

/**
 * The bundled metadata entry for a block file name.
 * @param {string} baseName the linted file name.
 * @returns {{ name: string, ownsChrome: unknown } | null} the entry, or null when unlisted.
 */
function bundledItemFor(baseName) {
  return Object.hasOwn(bundledMeta, baseName) ? bundledMeta[baseName] : null;
}

/**
 * The frame a class draws on a root, or null when it draws none.
 * @param {string} core the class core.
 * @param {boolean} rounded whether the root also has a radius class.
 * @returns {string | null} the phrase naming the frame, or null.
 */
function frameOf(core, rounded) {
  for (const [pattern, phrase] of FRAMES) {
    if (pattern.test(core)) {
      return phrase;
    }
  }
  if (CARD_BACKGROUND.test(core) && rounded) {
    return "a card background on a rounded root";
  }
  return null;
}

/** @type {import("eslint").Rule.RuleModule} */
const blockChrome = {
  meta: {
    type: "suggestion",
    docs: {
      description:
        "Refuse a frame on the root of a UI Registry item whose usage contract says it owns no chrome.",
    },
    messages: {
      frame:
        '"{{token}}" draws {{frame}} on the root of {{name}}, which owns no chrome: its usage contract leaves the frame to the region it sits in. Remove the class from the root.',
    },
    schema: [
      {
        type: "object",
        properties: { registryPath: { type: "string" } },
        additionalProperties: false,
      },
    ],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (!isBlockFile(fileName) || !fileName.endsWith(".svelte")) {
      return {};
    }
    const absolute = path.resolve(context.physicalFilename ?? context.filename);
    const baseName = baseNameOf(fileName);
    const option = (context.options[0] ?? {}).registryPath;
    let item = null;
    if (option !== undefined) {
      const registryFile = registryFileFor(absolute, option);
      if (registryFile === null) {
        return {};
      }
      const root = path.dirname(path.dirname(registryFile));
      const relative = path.relative(root, absolute).split(path.sep).join("/");
      item = registryItemFor(itemsOf(registryFile), relative, baseName);
    } else {
      const registryFile = registryFileFor(absolute, undefined);
      if (registryFile !== null) {
        const root = path.dirname(path.dirname(registryFile));
        const relative = path.relative(root, absolute).split(path.sep).join("/");
        item = registryItemFor(itemsOf(registryFile), relative, baseName);
      }
      item ??= bundledItemFor(baseName);
    }
    if (!item || item.ownsChrome !== false) {
      return {};
    }
    return {
      /**
       * @param {object} node the component's program node.
       */
      Program(node) {
        for (const element of rootElementsOf(node.body)) {
          const tokens = classTokensOf(element);
          const rounded = tokens.some((entry) => RADIUS.test(entry.core));
          for (const entry of tokens) {
            const frame = frameOf(entry.core, rounded);
            if (frame !== null) {
              context.report({
                node: entry.node,
                messageId: "frame",
                data: { token: entry.token, frame, name: item.name },
              });
            }
          }
        }
      },
    };
  },
};

export default blockChrome;
