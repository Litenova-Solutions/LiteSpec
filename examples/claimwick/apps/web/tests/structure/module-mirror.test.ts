import { readdirSync, readFileSync, statSync } from "node:fs";
import { dirname, join, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { expect, test } from "vitest";
import { proves } from "../../src/lib/app/litespec-records.ts";

// Marks what this file proves for the model reader; Vitest ignores the annotation.
proves("litespec/packs/svelte/structure#expose-one-public-entry-point-per-module");

const here = dirname(fileURLToPath(import.meta.url));
const appRoot = join(here, "..", "..", "src");
const applicationRoot = join(here, "..", "..", "..", "api", "src", "Modules");

const refusedNames = new Set([
  "shared",
  "common",
  "utils",
  "util",
  "helpers",
  "misc",
  "components",
  "hooks",
  "types",
  "services",
]);

const kebabCase = /^[a-z0-9]+(-[a-z0-9]+)*$/;

function isDirectory(path: string): boolean {
  try {
    return statSync(path).isDirectory();
  } catch {
    return false;
  }
}

function isFile(path: string): boolean {
  try {
    return statSync(path).isFile();
  } catch {
    return false;
  }
}

function pascalCase(segment: string): string {
  return segment
    .split("-")
    .map((part) => part.slice(0, 1).toUpperCase() + part.slice(1))
    .join("");
}

function checkUseCase(
  useCaseDir: string,
  module: string,
  useCase: string,
  applicationDir: string,
  violations: string[],
): void {
  const backendDir = join(applicationDir, pascalCase(useCase));
  if (!isDirectory(backendDir)) {
    violations.push(`use-case folder '${useCaseDir}' names no backend folder '${backendDir}'`);
  }
  const markFile = join(useCaseDir, "litespec.ts");
  if (!isFile(markFile)) {
    violations.push(`use-case folder '${useCaseDir}' holds no litespec.ts mark`);
  } else if (!readFileSync(markFile, "utf8").includes(`implements: "use-case/${module}.${useCase}"`)) {
    violations.push(`use-case folder '${useCaseDir}' marks no use-case/${module}.${useCase}`);
  }
  for (const name of readdirSync(useCaseDir)) {
    if (isDirectory(join(useCaseDir, name))) {
      violations.push(`use-case folder '${useCaseDir}' holds a subfolder '${name}' instead of files only`);
    }
  }
}

function checkModuleStructure(appRoot: string, applicationRoot: string): string[] {
  const violations: string[] = [];

  // The one sanctioned generic folder: the inline upstream primitives and the
  // copied registry blocks live under src/lib/components by the UI standard.
  const componentsRoot = join(appRoot, "lib", "components");
  const visit = (dir: string): void => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name);
      if (!isDirectory(path)) {
        continue;
      }
      if (refusedNames.has(name) && path !== componentsRoot) {
        violations.push(`refused folder name '${name}' at '${path}'`);
      }
      visit(path);
    }
  };
  visit(appRoot);

  const backendModuleDir = (module: string): string | null => {
    for (const name of readdirSync(applicationRoot)) {
      if (!isDirectory(join(applicationRoot, name))) {
        continue;
      }
      const last = name.split(".").pop() ?? "";
      if (last.toLowerCase() === module) {
        return join(applicationRoot, name);
      }
    }
    return null;
  };

  const modulesRoot = join(appRoot, "lib", "modules");
  for (const module of readdirSync(modulesRoot)) {
    const moduleDir = join(modulesRoot, module);
    if (!isDirectory(moduleDir)) {
      continue;
    }
    if (!kebabCase.test(module)) {
      violations.push(`module folder '${moduleDir}' is not kebab-case`);
    }
    const backend = backendModuleDir(module);
    if (backend === null) {
      violations.push(`module folder '${moduleDir}' names no backend module`);
      continue;
    }
    for (const child of readdirSync(moduleDir)) {
      const childDir = join(moduleDir, child);
      if (!isDirectory(childDir)) {
        continue;
      }
      if (!kebabCase.test(child)) {
        violations.push(`folder '${childDir}' is not kebab-case`);
      }
      if (isFile(join(childDir, "litespec.ts"))) {
        checkUseCase(childDir, module, child, join(backend, "Application"), violations);
      } else {
        const aggregateDir = join(backend, "Application", pascalCase(child));
        if (!isDirectory(aggregateDir)) {
          violations.push(`aggregate folder '${childDir}' names no backend folder '${aggregateDir}'`);
        }
        for (const useCase of readdirSync(childDir)) {
          const useCaseDir = join(childDir, useCase);
          if (!isDirectory(useCaseDir)) {
            continue;
          }
          if (!kebabCase.test(useCase)) {
            violations.push(`folder '${useCaseDir}' is not kebab-case`);
          }
          checkUseCase(useCaseDir, module, useCase, aggregateDir, violations);
        }
      }
    }
  }

  return violations;
}

test("every module folder names a backend use case, and no folder is named for nothing", () => {
  expect(checkModuleStructure(appRoot, applicationRoot)).toEqual([]);
});

const routesRoot = join(appRoot, "routes");
const frameRoot = join(appRoot, "lib", "app");
const modulesRoot = join(appRoot, "lib", "modules");

function readSourceFiles(folder: string, extensions: string[]): string[] {
  const found: string[] = [];
  const visit = (dir: string): void => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name);
      if (isDirectory(path)) {
        visit(path);
      } else if (extensions.some((extension) => name.endsWith(extension))) {
        found.push(path);
      }
    }
  };
  visit(folder);
  return found;
}

test("every module exposes one public index.ts entry point", () => {
  const violations: string[] = [];
  for (const module of readdirSync(modulesRoot)) {
    const moduleDir = join(modulesRoot, module);
    if (isDirectory(moduleDir) && !isFile(join(moduleDir, "index.ts"))) {
      violations.push(`module folder '${moduleDir}' holds no index.ts entry point`);
    }
  }
  expect(violations).toEqual([]);
});

test("use-case API slices hold no component markup and no hand-written contract mirrors", () => {
  const violations: string[] = [];
  for (const file of readSourceFiles(modulesRoot, [".ts", ".svelte"])) {
    const content = readFileSync(file, "utf8");
    if (file.endsWith(".svelte")) {
      // A screen folder holds its named cell components beside its queries:
      // <screen>-<part>.svelte mirrors the screen folder it sits in.
      const parts = file.split(sep);
      const screensIndex = parts.lastIndexOf("screens");
      const screenDir = screensIndex >= 0 ? parts[screensIndex + 1] : undefined;
      const base = parts[parts.length - 1] ?? "";
      if (screenDir === undefined || !base.startsWith(`${screenDir}-`)) {
        violations.push(`svelte markup '${file}' lives inside a use-case API slice`);
      }
    }
    if (/(^|[/\\])[^/\\]*(Request|Response)[^/\\]*\.ts$/.test(file)) {
      violations.push(`hand-written contract mirror '${file}' copies the generated product package`);
    }
    if (content.includes("decodeContract")) {
      violations.push(`unchecked contract wrapper in '${file}' hides the generated schema`);
    }
    for (const [index, line] of content.split("\n").entries()) {
      if (line.includes("{#each") || line.includes("{/each}")) {
        continue;
      }
      if (/^\s*export\s/.test(line)) {
        continue;
      }
      const cast = line.match(/\sas\s+(?!const\b)([A-Z][A-Za-z0-9_]*)/);
      if (cast !== null) {
        violations.push(`unchecked cast '${cast[0].trim()}' in '${file}' at line ${index + 1}`);
      }
    }
  }
  expect(violations).toEqual([]);
});

test("the frame groups cross-route values by capability with no other folder", () => {
  const allowed = new Set([
    "api",
    "i18n",
    "session",
    "ui",
    "litespec-records.ts",
    "navigation.generated.ts",
    "screen-contracts.generated.ts",
  ]);
  const actual = new Set(readdirSync(frameRoot));
  expect([...actual].sort()).toEqual([...allowed].sort());
});

test("every route entry stays thin", () => {
  const violations: string[] = [];
  for (const file of readSourceFiles(routesRoot, ["+page.svelte"])) {
    const lines = readFileSync(file, "utf8").split("\n").length;
    if (lines > 120) {
      violations.push(`route entry '${file}' holds ${lines} lines, past the 120-line budget`);
    }
  }
  expect(violations).toEqual([]);
});

test("shared state lives in Svelte context and reads use runes getters", () => {
  const violations: string[] = [];
  for (const file of readSourceFiles(join(appRoot, "lib"), [".ts", ".svelte"])) {
    const content = readFileSync(file, "utf8");
    if (content.includes("$app/stores") || content.includes("toStore(")) {
      violations.push(`legacy store read in '${file}'; use Svelte 5 $app/state getters`);
    }
    if (file.endsWith(".ts") && !file.endsWith(".svelte.ts") && /\$(state|derived|props|effect)\(/.test(content)) {
      violations.push(`runes call in plain module '${file}'; keep request state in Svelte context`);
    }
  }
  expect(violations).toEqual([]);
});

test("every locale dictionary lives in the one i18n home", () => {
  const violations: string[] = [];
  for (const file of readSourceFiles(join(appRoot, "lib"), [".ts"])) {
    if (!file.startsWith(join(frameRoot, "i18n")) && /words|dictionary|locale/i.test(file)) {
      violations.push(`scattered dictionary '${file}' lives outside src/lib/app/i18n/`);
    }
  }
  for (const file of readSourceFiles(routesRoot, [".ts"])) {
    if (/words|dictionary|locale/i.test(file)) {
      violations.push(`scattered dictionary '${file}' lives outside src/lib/app/i18n/`);
    }
  }
  expect(violations).toEqual([]);
});
