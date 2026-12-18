# Web Structure

**Stack:** svelte
**Concern:** frontend-ui

A Svelte frontend keeps one folder layout across frame, routes, and modules. This page is for developers who place cross-route values, route entries, and use-case modules in that tree. A value outside its folder hides from readers, and a mark outside its file hides from the type check.

## Concepts

### How the Tree Fits Together

Each address keeps one thin route entry, imports point from routes toward shared packages, shared packages expose explicit entry points, and tests sit at their ownership boundary. The Svelte stack adds the tree, frame, mark, records file, and route tree rules this page states. The Claimwick web frontend follows the frame, routes, and modules shape with unit, route, and evidence tests beside it.

```text
apps/{frontend}/
  src/
    routes/    one folder per address, with a page per folder
    lib/
      app/       the frame: client configuration, session, language, permissions, formatting, shell data
      components/product/  shared product components
      screens/   one folder per screen slice, with unprefixed commands, queries, and view files
      modules/   one folder per backend module and use case
      hooks/     shared hooks
  tests/
    unit/      logic tests
    routes/    the route contract suite
    e2e/       evidence specifications
  vite.config.ts
  package.json
```

The tree above shows the frame with client configuration, session, language, permissions, formatting, and shell data. Modules mirror the backend use cases, and generated route artifacts, build output, and dependency folders stay untracked. SvelteKit configuration lives in `vite.config.ts`, with no `svelte.config.js`.

Under `apps/web/src/lib/`, only five top-level folders exist: `app`, `components`, `modules`, `screens`, and `hooks`. No flat file sits beside them, so a reader who opens `src/lib/` sees the whole whitelist and nothing else. A non-generated `.svelte` component file and a non-generated `.ts` logic file outside `+page.svelte` holds at most 300 lines; a file past the budget splits by the role it mixes, with decision logic moving to its pure `.ts` module.

### How the Frame Groups Its Values

The frame groups cross-route values by capability: `session/` for the session read and permissions, `i18n/` for the language choice, `api/` for client configuration and API access, and `ui/` for formatting and shell data. Each grouping names the capability its values serve. Three generated files sit in the frame (`litespec-records.ts` from `litespec model render`, plus `navigation.generated.ts` and `screen-contracts.generated.ts` from `litespec sync`), and when `paths.apiClient` is configured, shared `refusals.ts`, `permissions.ts`, and `use-case-hooks.generated.ts` sit once in `<apiClient>/src/litespec/` while each frontend frame holds its entry-point-scoped `capabilities.ts`. Each frontend's `litespec-records.ts` scopes `UseCaseId`, `ScreenId`, and `ProofTargetId` to that app's entry point and emits `LiteSpecFacets` and `LiteSpecFacetedMark<Id>` for compile-time facet checks.

A browser API reached from a use-case module lives in the frame as well. The module renders and reads data, while the frame holds the browser access beside the client configuration. The Claimwick web frontend holds its session read and permissions in `session/`, its dictionaries in `i18n/`, its client setup in `api/`, and its formatting and shell data in `ui/`.

### How Locale Dictionaries Stay Checked

`I18nDictionaryChecks` compares the flat locale files under `src/lib/app/i18n/` (`<locale>.ts`, with `reader-words.svelte.ts` beside them) with the browser entry point's `languages`. It checks key parity across locales, duplicate keys inside one locale, and translation keys used at call sites that no dictionary declares. A message-key type widened to `` `${string}.${string}` `` also fails, because it defeats the unknown-key check.

### How Marks Tie Screens to Use Cases

A use-case folder mirrors its backend use case in path and carries a typed `litespec` constant with the use case it serves. The constant fails the type check when the identifier drifts from the generated union. Route files import the module instead of restating the identifier. Module file names favor global unambiguity over brevity, as `litespec/core/agent#prefer-globally-unambiguous-names` states: one fixed file name per role, with no coexisting legacy spellings.

A route entry exports the same typed constant from the `<script module>` of its `+page.svelte`. The mark sits where the address is declared, so the builder and the check read one place. Layouts, error surfaces, and route groups draw no screen and carry no mark.

### How Modules Separate API Slices from Components

A module folder holds verb-named use-case API slices beside UI component and panel folders under `src/lib/modules/{module}/{aggregate}/`. Each use-case slice holds `command.ts` for a command or `query.ts` for a query with `types.ts` and `litespec.ts`; routes read the slice through the module entry point and never import a composition hook past it.

Screen slices live under `src/lib/screens/{screen}/` as unprefixed `commands.ts`, `queries.ts`, `view.ts`, `state.svelte.ts`, `prefetch.ts`, and `{part}-cell.svelte`, alongside sync-owned `queries.generated.ts`, `commands.generated.ts`, `prefetch.generated.ts`, and `forms.generated.svelte.ts` when `screen-data-slices` and `screen-forms` targets are active. Hand-written slice parts may carry `FrontendPart` facet marks (`use-case/<id>#query | #mutation | #form | #refusal-handler` or `screen/<id>#route | #cell | #permission-gate | #prefetch`), and `litespec sync` deletes orphaned `*.generated.ts` and `*.generated.svelte.ts` files under `src/lib/screens/`.

### How Routes Stay Thin

A route entry composes its screen and reads back the query state its loader filled. Decision, filter, and mapping logic lives in pure `.ts` modules under its use-case slice, which the route reads through the module entry point, where unit tests reach it without rendering. The Claimwick expense list reads back its filled list key in `+page.svelte` and maps rows through `toListExpensesRows` from the spending entry point.

Custom drawings live in the component that needs them and hold no form, field, button, or link element.

### Facet-Stripping, Route Marks, and Lint

A route mark carries only the screen facet it proves; facet-stripping removes any facet beyond the screen from a route mark. A `+layout.svelte` file is scoped in `screen-offers-drift` to the screen it serves, so a layout offers no commands of its own. One-hop tracing follows `lib/screens/<screen>/queries*.ts` to the screen's query without crossing further modules.

`@litespec/eslint-plugin` enforces `thin-route-script` (forbidding data calls, `$state`, function declarations, and `createForm` in `+page.svelte` instance scripts), `route-template` (accepting either the contract `template` or non-null `shell`), `route-permission-gate` (resolving `{screenBase}Permissions` from `./queries.generated.ts` across `screen.permissions`), `exhaustive-refusal-handling` (a switch on a refusal code, status, kind, state, or problem value that omits a declared case or hides one behind a bare `default:` branch, or an else-if chain on one refusal code with no final `else` naming the remaining case), `use-shared-form-creator` (accepting `./forms.generated.svelte.ts` and checking schema binding on hand `createForm` calls), glob and app-relative `allowFiles`, and `createRecommendedConfig` / `recommendedWith` helpers.

## Standards

### Use the Frontend Application Tree

**ID:** `litespec/packs/svelte/structure#use-the-frontend-application-tree`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend MUST use the frame, routes, and modules layout its stack page states, with only `app`, `components`, `modules`, `screens`, and `hooks` under `apps/web/src/lib/` and no flat file beside them.

**Rationale:** The frame, routes, and modules layout gives every file one predictable home. Cross-route values sit in the frame, each address maps to one route file or folder, and use-case code sits under the module that owns it. A reader moves from a use case to its code by path alone.

**Example:** The Claimwick frontend follows the tree in the Concepts section above. Its frame holds shared values, its routes hold one page per address, and its modules mirror the backend use cases.

**Reviewed for:** Does every frontend tree follow the frame, routes, and modules layout its stack page states? Check the frontend tree.

### Mark Each Use-Case Module with Its Use Case

**ID:** `litespec/packs/svelte/structure#mark-each-use-case-module-with-its-use-case`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend use-case folder MUST export one `litespec` constant whose `implements` names its use case, typed against the generated union of use-case identifiers.

**Rationale:** A folder path shows a reader where to look, while a tool reads nothing from a path. A typed constant gives the tool the same link the reader sees. A mistyped identifier fails the type check against the generated union, and `litespec model check` reports it where no type check ran.

**Example:** The list-expenses module in the Claimwick web frontend exports its mark. The snippet below shows the constant with the backend use case it serves.

```ts
// src/lib/modules/spending/expenses/list-expenses/litespec.ts
import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

export const litespec = { implements: "use-case/spending.list-expenses" } as const satisfies LiteSpecMark;
```

**Checked by:** `litespec model check` reports `mark-missing` (level S) for a use-case folder exporting no `litespec` constant, `mark-unknown` (level S) for one naming no written use case, and `code-placement-drift` (level S) for a folder whose path does not mirror its marked use case.

### Generate the Records File into the Frame

**ID:** `litespec/packs/svelte/structure#generate-the-records-file-into-the-frame`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend's generated `litespec-records.ts` MUST sit in its frame folder and hold only the use cases and screens of that frontend's own entry points.

**Rationale:** The records file is a cross-route value, so it sits with the other cross-route values in the frame. A union per frontend turns a cross-frontend mark into a type error. The render writes the file before any screen exists, so a new web app runs the render once at creation.

**Example:** `litespec model render` writes `apps/web/src/lib/app/litespec-records.ts` for the Claimwick web frontend. Its `UseCaseId` holds the use cases its entry point reaches and nothing else.

**Checked by:** `litespec model render` writes each frontend's file into its frame from its own entry points, and `litespec model check` reports `mark-unknown` (level S) for a mark naming a use case or screen outside its frontend's entry points.

### Check Locale Dictionaries Against Entry Points

**ID:** `litespec/packs/svelte/structure#check-locale-dictionaries-against-entry-points`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend MUST pass `I18nDictionaryChecks` for its declared locales, dictionary keys, translation call sites, and message-key types.

**Rationale:** A dictionary can look complete while a locale file is missing, one key is duplicated, or a call site names a key no locale declares. A widened message-key type hides the same defect from TypeScript. One model check compares every locale and call site with the entry point's `languages` before a missing translation reaches a reader.

**Example:** The Claimwick web frontend declares English and Dutch, keeps the same expense keys in the flat `en.ts` and `nl.ts` files under `src/lib/app/i18n/`, and uses literal key types so an unknown key fails the model check.

**Checked by:** `litespec model check` runs `I18nDictionaryChecks` and reports `ui-i18n-locale-missing`, `ui-i18n-key-missing`, `ui-i18n-key-duplicate`, `ui-i18n-key-unknown`, and `ui-i18n-key-wide` (all level G) for missing locale files, missing or extra keys, duplicate keys, unknown call-site keys, and widened message-key types.

### Refuse Stack-Specific Folder Names

**ID:** `litespec/packs/svelte/structure#refuse-stack-specific-folder-names`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A Svelte folder under `src/lib` MUST NOT be named `stores`.

**Rationale:** A `stores` folder gathers shared state in one place outside the frame. The rules place shared state in the frame or beside its readers. Refusing the name keeps each value in the one place the rules give it.

**Example:** The Claimwick web frontend holds its session read in `src/lib/app/session/` and its formatting in `src/lib/app/ui/`, with no `stores/` folder.

**Reviewed for:** Does any Svelte folder under `src/lib` take the name `stores`? Check the frontend tree.

### Locate the Frame in the App Folder

**ID:** `litespec/packs/svelte/structure#locate-the-frame-in-the-app-folder`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend MUST place cross-route values in the frame folder its stack page states: client configuration, session read, language choice, permissions, formatting, and shell data.

**Rationale:** Client configuration, session read, language choice, permissions, formatting, and shell data cross every route. A copy per route multiplies copies to keep equal. One frame folder gives each value one home, including browser uses reached from use-case modules.

**Example:** The Claimwick web frontend holds client configuration in `src/lib/app/api/`, its session read in `src/lib/app/session/`, and its formatting in `src/lib/app/ui/`.

**Reviewed for:** Do all cross-route values and browser uses sit in the frame folder their stack page names? Check the frame folder and the route and module sources.

### Group the Web Frame by Capability

**ID:** `litespec/packs/svelte/structure#group-the-web-frame-by-capability`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A web frontend MUST group its frame folder into `session/`, `i18n/`, `api/`, and `ui/`, with no other folder.

**Rationale:** One flat frame folder reads as one long listing. A reader finds a value by search alone, and review misses what the frame holds. Each grouping names the capability its values serve, so a reader finds a value by what it is for.

**Example:** The Claimwick web frontend holds its session read and permissions in `session/`, its language dictionaries in `i18n/`, its API client setup in `api/`, and its formatting and shell data in `ui/`. Each value sits under the capability it serves.

**Checked by:** `litespec model check` reports `folder-ungrouped` for a frame folder that holds a folder outside `session/`, `i18n/`, `api/`, and `ui/`.

### Use the Stack File Extension

**ID:** `litespec/packs/svelte/structure#use-the-stack-file-extension`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A shared component file MUST use the file extension `.svelte`, with pure logic in `.ts` modules.

**Rationale:** One extension for components lets the compiler, the lint, and a search treat every shared component the same way. A second component extension forces every tool to guess twice, while pure logic stays in `.ts` modules beside them.

**Example:** The Claimwick console holds its expense total as `ExpenseTotal.svelte`. The extension marks it as a shared component in the `src` tree.

**Reviewed for:** Does every shared component file use the stated extension, with pure logic in `.ts` modules? Check the `src` tree of the web frontend.

### Mark Each Web Route Entry with Its Screen

**ID:** `litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route entry MUST export its screen mark as the same typed constant a use-case module exports, from the `<script module>` of `+page.svelte`.

**Rationale:** A mark where the address is declared ties the address to its use case in one link. The builder and the check read that one place. A wrong identifier fails the type check against the generated union.

**Example:** The Claimwick expense list exports its mark from the `<script module>` of its `+page.svelte`. The constant matches the shape a use-case module exports.

**Reviewed for:** Does every route entry export its screen mark from the stated place? Check each route entry.

### Keep Web Layouts, Error Surfaces, and Route Groups Unmarked

**ID:** `litespec/packs/svelte/structure#keep-web-layouts-error-surfaces-and-route-groups-unmarked`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A layout, an error surface, or a route group MUST NOT carry a screen mark.

**Rationale:** A layout, an error surface, or a group draws no screen of its own. A mark belongs on the entry that draws the screen, so these files carry none.

**Example:** The Claimwick `+layout.svelte` carries no screen mark. Its child route entries carry the marks for their screens.

**Reviewed for:** Do any layouts, error surfaces, or route groups carry a screen mark? Check the non-entry files under `src/routes`.

### Separate Use-Case API Slices from Component Folders

**ID:** `litespec/packs/svelte/structure#separate-use-case-api-slices-from-component-folders`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module MUST hold verb-named use-case API slices apart from UI component and panel folders under `src/lib/modules/{module}/{aggregate}/`.

**Rationale:** An API slice and a component answer different questions: the slice names the verb it runs, while the component names the UI job it draws. Mixed folders force each reader to guess which files run calls and which files draw markup. Apart, each folder lists one kind of thing under the name its reader looks for.

**Example:** The Claimwick `src/lib/modules/spending/expenses/` folder holds the `list-expenses/` API slice beside the expense table component folder. The slice carries the query call for its verb, and the component folder carries the table markup.

**Reviewed for:** Does any module folder mix use-case API calls with component markup in one folder? Check the folders under `src/lib/modules`.

### Keep One Fixed File Name per Module Role

**ID:** `litespec/packs/svelte/structure#keep-one-fixed-file-name-per-module-role`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A use-case slice under `modules/{module}/{aggregate}/{use-case}/` MUST hold `command.ts` or `query.ts` with `types.ts` and `litespec.ts`, while a screen slice under `src/lib/screens/{screen}/` holds unprefixed `commands.ts`, `queries.ts`, `view.ts`, `state.svelte.ts`, `prefetch.ts`, `{part}-cell.svelte`, and generated `queries.generated.ts`, `commands.generated.ts`, `prefetch.generated.ts`, and `forms.generated.svelte.ts` files, with no legacy `action.ts`, `queries.ts`, singular `*-command.ts` or `*-query.ts`, screen-prefixed slice file names, or `{aggregate}/*-screen/` folders.

**Rationale:** Two spellings for one role force every reader and every check to handle both, so the retired spelling spreads by copy. One fixed name per role lets the check decide placement from the path alone, and the plural command and query slices read as the collections they hold. Screens gather their slices in one folder under `src/lib/screens/{screen}/` so a reader finds every call a screen makes without opening aggregate internals, and the folder name states the screen, so the files inside need no prefix.

**Example:** The Claimwick `spending/expenses/submit-expense/` slice holds `command.ts`, `types.ts`, and `litespec.ts`, and the `src/lib/screens/expense-list/` slice holds `commands.ts`, `queries.ts`, `view.ts`, and `row-cell.svelte`, with no `*-screen/` folder under `spending/expenses/` and no `expense-list-` prefix on its files.

**Checked by:** `litespec model check` reports `code-placement-drift` for `action.ts`, `queries.ts`, singular `*-command.ts` or `*-query.ts`, and for a `*-screen/` folder under a module aggregate folder.

### Expose One Public Entry Point per Module

**ID:** `litespec/packs/svelte/structure#expose-one-public-entry-point-per-module`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module MUST expose exactly one public entry point at its `index.ts` for use-case API slices.

**Rationale:** One entry point gives routes one import path per module. Direct imports into slice internals couple each route to files that change with the verb. The entry point keeps the internal layout free to change while the import path stays still.

**Example:** The Claimwick `src/lib/modules/spending/index.ts` re-exports the list-expenses query options for routes. A route imports the spending entry point instead of the slice file.

**Reviewed for:** Does every module expose exactly one public `index.ts` entry point for its API slices? Check each module folder under `src/lib/modules`.

### Reach Other Modules Only Through Entry Points

**ID:** `litespec/packs/svelte/structure#reach-other-modules-only-through-entry-points`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Module code MUST import other modules only through their public entry points.

**Rationale:** An import past the entry point pins the reader to an internal file of another module. The next edit inside that module breaks the importing route. Entry-point imports keep each module free to reshape its slices while its readers stay on the public path.

**Example:** A Claimwick report route imports the spending list query through the spending entry point, with no import that reaches past it into the `list-expenses/` internals.

**Checked by:** `pnpm eslint` reports `@litespec/module-entry-imports` for an import in a module or screen file that reaches into another module past its `index` entry point, or into another screen slice.

### Keep Routes Thin

**ID:** `litespec/packs/svelte/structure#keep-routes-thin`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A `+page.svelte` route entry MUST compose its screen and read back query state, with decision, filter, and mapping logic in pure `.ts` modules under its use-case slice, read through the module entry point.

**Rationale:** A route that computes its own rules hides them where unit tests do not reach. Pure modules keep that logic testable while the route stays a composition the reader checks at a glance.

**Example:** The Claimwick expense list page keeps its query readback concise, with row mapping in `toListExpensesRows`, a pure function that the spending entry point exports.

**Checked by:** `pnpm eslint` reports `@litespec/thin-route-script` for a data call, `createForm` call, `$state` declaration, or function declaration in a `+page.svelte` instance script.

### Refuse Generic Utility Folder Names

**ID:** `litespec/packs/svelte/structure#refuse-generic-utility-folder-names`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A shared package MUST NOT contain a folder named `utils`.

**Rationale:** A `utils` folder gathers unrelated helpers under one name that describes none of them. Each reader opens it to learn what it holds, and each addition fits because everything fits. Purpose-named folders state what each helper does before the reader opens the file.

**Example:** The Claimwick web frontend holds number formatting in `numbers/` and theme styles in `styles/`, with no `utils/` folder. A reader finds formatting by its capability name.

**Reviewed for:** Does any shared package hold a folder named `utils`? Check the shared package tree.

### Apply Strict TypeScript Flags

**ID:** `litespec/packs/svelte/structure#apply-strict-typescript-flags`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend `tsconfig.json` MUST set `noUncheckedIndexedAccess`, `noImplicitOverride`, `noFallthroughCasesInSwitch`, and `verbatimModuleSyntax`.

**Rationale:** Strict flags turn silent guesses into build errors at the author's own file. An unchecked index read and a loose optional field pass review and fail in the reader's browser. The flags keep each such guess visible before the code ships. `exactOptionalPropertyTypes` stays off: the upstream primitives and the prop types of their component library pass `T | undefined` to optional props and fail under it in nine primitive files, and a project does not edit those files.

**Example:** The Claimwick web app, the starter, and the UI Registry Preview each set the four listed flags, so an unchecked index read fails the build beside the line that reads it.

**Checked by:** `litespec model check` reports `tsconfig-strictness-drift` (level S) for a declared frontend `tsconfig.json` that omits a required strict compiler flag.

### Name Route Variables Apart from Rune Names

**ID:** `litespec/packs/svelte/structure#name-route-variables-apart-from-rune-names`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST NOT declare a variable named `state`, `derived`, `effect`, `props`, `bindable`, `inspect`, or `host`.

**Rationale:** When a route declares `state` and also calls `$state(...)`, `svelte-check` reads `$state` as a store subscription of the variable and reports the rune call as used before its declaration, although the compiler accepts the file. A name for what the variable holds, such as `pageState`, keeps the check quiet and states the intent.

**Example:** The starter list names its template state `pageState` and passes `state={pageState}` to `ListPage`, so a route of the same shape can also hold form values with `$state`.

**Checked by:** `svelte-check` reports the error "Block-scoped variable '$state' used before its declaration" for each use of a rune in a route file that declares a variable of the same name.

### Report Dead Exports with Knip

**ID:** `litespec/packs/svelte/structure#report-dead-exports-with-knip`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend MUST report dead exports with `knip` in continuous integration.

**Rationale:** A dead export reads as public surface while nothing imports it. Each kept export adds review load and hides the true entry points. A `knip` report in the pipeline names each unimported export where the team removes it.

**Example:** The Claimwick web pipeline runs `knip` and removes an exported helper that no route imports. The public surface keeps the entry points and the slices they re-export.

**Reviewed for:** Is a `knip` step part of the web gate, and does its last run list no unused export, file or dependency? Check the gate command list and the latest `knip` output.

### Use the Generated Route Tree

**ID:** `litespec/packs/svelte/structure#use-the-generated-route-tree`

**Strength:** required

**Applies to:** artifact: route

**Statement:** The typed route artifacts from the files under `src/routes` MUST be generated with the router's own command and kept untracked.

**Rationale:** The typed route artifacts derive from the files under `src/routes`. Generating them with the router command and leaving them untracked keeps one source of truth. Committed artifacts form a second copy that goes stale on rename.

**Reviewed for:** Does every build and type-check script run the router's generate command, with no generated artifact staying tracked? Check the package scripts and the version control status.

## Conventions

None.
