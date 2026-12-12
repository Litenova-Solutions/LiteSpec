// The block chrome rule. An item whose usage contract says it owns no chrome
// (`meta.ownsChrome` is false in registry/registry.json) leaves the frame to
// the region it sits in, so its root draws no border, shadow, ring, or card
// background with a radius. An item with no `ownsChrome` value is not checked.
// The registry is the option `registryPath`, or the registry/registry.json
// found by walking up from the linted file. The item is matched by the linted
// file's path, relative to the folder that holds `registry/`, against each
// item's `files[].path`.

import { existsSync, readFileSync } from "node:fs";
import path from "node:path";
import { classTokensOf, fileNameOf, isBlockFile, rootElementsOf } from "./markup.js";

/** Item lists read so far, keyed by registry file. */
const registries = new Map();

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
    const registryFile = registryFileFor(absolute, (context.options[0] ?? {}).registryPath);
    if (registryFile === null) {
      return {};
    }
    const root = path.dirname(path.dirname(registryFile));
    const relative = path.relative(root, absolute).split(path.sep).join("/");
    const item = itemsOf(registryFile).find((candidate) =>
      (candidate.files ?? []).some((file) => file.path === relative),
    );
    if (!item || item.meta?.ownsChrome !== false) {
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
