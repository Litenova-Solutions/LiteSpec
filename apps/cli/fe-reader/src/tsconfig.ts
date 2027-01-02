// Parsed tsconfig.json strict compiler flags for one frontend. The flags
// come from the parsed configuration, so a value an extended configuration
// sets counts the same as one the frontend tsconfig.json sets itself. A
// frontend without a tsconfig.json reads as null; a tsconfig.json that does
// not parse still names its file with every flag off, so the strictness
// check reports the drift instead of reading the frontend as unconfigured.

import * as ts from "typescript";
import { isFile, joinPath, readText, relativeTo, toPosix } from "./files";
import { ReaderContext, TsConfigFlagsFacts } from "./protocol";

const FLAG_NAMES = [
  "strict",
  "noUncheckedIndexedAccess",
  "noImplicitOverride",
  "noFallthroughCasesInSwitch",
  "verbatimModuleSyntax",
] as const;

type FlagName = (typeof FLAG_NAMES)[number];

function emptyFlags(file: string): TsConfigFlagsFacts {
  return {
    file,
    strict: false,
    noUncheckedIndexedAccess: false,
    noImplicitOverride: false,
    noFallthroughCasesInSwitch: false,
    verbatimModuleSyntax: false,
  };
}

function flagsFrom(file: string, read: (name: FlagName) => boolean): TsConfigFlagsFacts {
  const flags = emptyFlags(file);
  for (const name of FLAG_NAMES) flags[name] = read(name);
  return flags;
}

function rawCompilerOptions(text: string): Record<string, unknown> {
  try {
    const document: unknown = JSON.parse(text);
    if (typeof document !== "object" || document === null) return {};
    const options = (document as Record<string, unknown>)["compilerOptions"];
    return typeof options === "object" && options !== null ? options as Record<string, unknown> : {};
  } catch {
    return {};
  }
}

// The strict flags of a frontend root tsconfig.json, or null when the root
// holds none. The parsed options are authoritative, so an extends chain
// resolves; when the configuration cannot be parsed at all, the raw JSON
// compiler options are the fallback and a fully unparseable file reads as
// every flag off.
export function readTsConfigFlags(rootAbs: string, context: ReaderContext): TsConfigFlagsFacts | null {
  const configAbs = joinPath(rootAbs, "tsconfig.json");
  if (!isFile(configAbs)) return null;
  const file = relativeTo(context.root, configAbs) ?? toPosix(configAbs);
  const text = readText(configAbs);
  if (text === null) return emptyFlags(file);
  try {
    const read = ts.readConfigFile(configAbs, ts.sys.readFile);
    if (read.config !== undefined) {
      const parsed = ts.parseJsonConfigFileContent(read.config, ts.sys, rootAbs, undefined, configAbs);
      const options = parsed.options as unknown as Record<string, unknown>;
      return flagsFrom(file, name => options[name] === true);
    }
  } catch {
    // A configuration the parser rejects falls through to its raw options.
  }
  const raw = rawCompilerOptions(text);
  return flagsFrom(file, name => raw[name] === true);
}
