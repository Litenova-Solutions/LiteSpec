// The version 2 fact collections of one frontend, composed behind one entry
// point beside the module, route, call and browser-test readers the entry
// point already calls. The collections carry safe empty defaults when their
// sources are absent: no Vitest files, no invalidation or refusal sites, no
// loader prefetches, and no tsconfig.json to parse.

import { joinPath, parentDir } from "./files";
import { readInvalidations, readRefusalSwitches } from "./calls";
import { readPrefetchCatches, screensRootOf } from "./svelte";
import { readVitestTests } from "./tests";
import { readTsConfigFlags } from "./tsconfig";
import { InvalidationFacts, PrefetchFacts, ReaderContext, RefusalSwitchFacts, TsConfigFlagsFacts, VitestTestFacts } from "./protocol";

export { clearSemanticPrograms, getSemanticProgram, hasSemanticTsconfig, semanticCallBinding, semanticCallSitesOf, SemanticCallBinding, SemanticCallSite } from "./program";
export { readInvalidations, readRefusalSwitches } from "./calls";
export { readModules, readPrefetchCatches, readSvelteRoutes, screensRootOf } from "./svelte";
export { readTests, readVitestTests } from "./tests";
export { readTsConfigFlags } from "./tsconfig";

export interface FrontendV2Facts {
  vitestTests: VitestTestFacts[];
  invalidations: InvalidationFacts[];
  refusalSwitches: RefusalSwitchFacts[];
  prefetchCatches: PrefetchFacts[];
  tsconfigFlags: TsConfigFlagsFacts | null;
}

export interface FrontendV2Roots {
  routesAbs: string;
  modulesAbs: string;
  testRootsAbs: string[];
}

function uniqueRoots(roots: (string | null)[]): string[] {
  const seen = new Set<string>();
  const result: string[] = [];
  for (const root of roots) {
    if (root === null || root === "" || seen.has(root)) continue;
    seen.add(root);
    result.push(root);
  }
  return result;
}

// Every version 2 fact collection of one frontend. Invalidations scan the
// modules and screens roots, refusal switches scan those roots and the
// routes, prefetches scan the route loaders, Vitest tests scan the test
// roots and the src folder, and the tsconfig flags parse the frontend root
// tsconfig.json.
export function readFrontendV2Facts(roots: FrontendV2Roots, context: ReaderContext): FrontendV2Facts {
  const sliceRoots = sliceRootsOf(roots.modulesAbs);
  return {
    vitestTests: readVitestTests(roots.testRootsAbs, context),
    invalidations: readInvalidations(sliceRoots, context),
    refusalSwitches: readRefusalSwitches(uniqueRoots([...sliceRoots, roots.routesAbs]), context),
    prefetchCatches: readPrefetchCatches(roots.routesAbs, context),
    tsconfigFlags: readTsConfigFlags(context.root, context),
  };
}

// The slice roots beside one root: the root itself, the screens root beside
// it, and the modules root beside it, without duplicates. A caller that
// holds only one of the two roots names both the same way.
export function sliceRootsOf(modulesAbs: string): string[] {
  const parent = parentDir(modulesAbs);
  return uniqueRoots([modulesAbs, joinPath(parent, "screens"), joinPath(parent, "modules")]);
}
