# Web Data and State

**Stack:** svelte
**Concern:** frontend-data

A Svelte frontend generates its client from the published contract instead of copying it by hand. This page is for developers who wire reads, copy, and forms in a Svelte frontend. A hand copy of the contract drifts from the API, and a form on its own library drifts from every other form.

## Concepts

### How the Client Maps Failure

```ts
type Problem = {
  status: number;
  code: string;
  detail: string;
  traceId?: string;
  fields: { field: string; code: string; message: string }[];
};
```

Every failure becomes one project-owned problem with the same fields. The page branches on the `code` field, not on message text that rewording changes. An unknown code still maps through the presence of the code, not through a list of known codes.

The client invents codes for what the API leaves unanswered: `client.unreachable` for a request with no response, `client.unauthenticated` for refused authentication, and `client.http-<status>` for an unmapped status. The problem carries the `traceId` from the body or the `X-Trace-Id` header. The headline states the message and the detail shows the identifier in copyable form, so the reader pastes it to support.

### How Reads and Forms Reach the API

```json
{
  "plugins": ["@hey-api/client-fetch", "@hey-api/typescript", "@hey-api/sdk", "zod"]
}
```

```ts
zRedeliverOrderRequestModel.extend({ reason: zRedeliverOrderRequestModel.shape.reason.trim().min(1, words.ui.required) })
```

```svelte
<ProblemAlert error={mutation.error} describe={describe} />
```

The generator runs the hey-api plugins with the zod plugin against the published contract and adds the TanStack Query plugin for Svelte. When a frontend declares an OpenAPI client contract and `paths.apiClient`, `litespec sync` emits a HeyAPI composition module at `packages/api/src/litespec/use-case-hooks.generated.ts` (keeping the standalone descriptor file only as a day-one pre-OpenAPI fallback). That module imports generated SDK functions, `*Options`, `*Mutation`, `*QueryKey`, and Zod schemas (`z*Response`, `z*Request`) by `x-litespec-use-case`, parses at the edge with Zod, brands IDs from `x-litespec-id`, mints `crypto.randomUUID()` for keyed commands, narrows errors to `ApiProblem<UseCaseRefusalCode>`, invalidates every query in `invalidates` via HeyAPI query keys, and applies `audience` transport profiles (`session`, `capability-token`, `device-key`, `static`) with `AbortSignal.any`.

A refusal renders through the shared problem alert beside the refused record or control, and `litespec model check` reports `frontend-refusal-unhandled` when a refusal switch misses a declared refusal or `frontend-hooks-disabled` when a frontend declares a client contract with `svelte-use-case-hooks` disabled. State ownership stays with the narrowest owner, copy resolves through locale dictionaries (with `refusals.ts` emitting `Record<RefusalCode, string>` meanings and per-use-case refusal dictionary skeletons), and every form builds on the shared form creator.

### How a List Pages on the Server or in the Client

A list whose rows live on the server pages on the server: the route sends every filter axis, the sort, and the page request through its generated query options, and the answer carries the page rows with the matched total, so the pagination bar binds its page index, page size, and total count to server figures. A cursor list appends through the table load-more props (`hasMore`, `loadingMore`, `onLoadMore`) against the server cursor, and controlled sorting passes `onSortChange` so the server re-sorts instead of the client reordering one page. Slicing a server page in the client and showing the slice size as the total understates the result set, so server lists never page locally.

A list whose whole dataset sits in memory pages in the client through `createClientTableQuery` from `client-table-query.svelte.ts`, which owns search, facets, numeric range, sorting, grouping, hidden columns, density, and page index and size, and derives filtered, sorted, and paged rows with groups, summary cells, and counts. That helper pages bounded in-memory data only and never accepts `hasMore`, because a held dataset has no next server page. Fetching every row to page it locally defeats server paging, so an unbounded list stays on the server contract and exports through the server export endpoint, while a held list serializes its rows with the shared CSV helpers.

Each table column has one kind (`money`, `quantity`, `date`, `date-time`, `status`, `id`, or `text`), which fixes its alignment, numerals, truncation, sort, and totals. Money and quantity totals add exact decimal text, never floats.

### How the Browser Keeps the Session

Tokens stay behind the API, and the browser holds no token value. The browser calls same-origin endpoints and the session cookie travels with each call. Write calls carry the marker header beside the cookie.

A 401 answer means the session has ended. The page returns the person to sign in, with the current address kept for return after sign in. Reads retry after sign in, and writes wait for the person to resubmit.

### How Contracts Stay Generated

The product API package exports generated Zod schemas, TanStack Query options and keys, and the HeyAPI composition hooks in `src/litespec/use-case-hooks.generated.ts` alongside shared `refusals.ts` and `permissions.ts`, while each frontend frame keeps its entry-point-scoped `capabilities.ts`, `navigation.generated.ts`, and `screen-contracts.generated.ts` (parsing both `[param]` and `{param}` route segments, typing `RowFor<C>` by column kind, carrying `permissions` on navigation entries, and recording `shell`, `transport`, `offlineCapable`, and `searchParameters` on each screen contract). Routes and modules read types, schemas, keys, composition hooks, and screen contracts from those artifacts, so a renamed use case, permission, route parameter, or language key fails `svelte-check` at compile time.

### How Screen Data Slices Wire Queries, Commands, and Loaders

When `screen-data-slices` is configured, `litespec sync` writes per-screen slice files under `src/lib/screens/{screen}/` (or the configured `{screen}` target path) and the route loader `+page.ts`. `queries.generated.ts` exports `{camel}QueryOptions(params, auth?)`, `{Pascal}Params`, `{screenBase}Permissions` (`as const`), and re-exports `{camel}Contract`, `{camel}Keys`, and `{Pascal}RefusalCode`. `commands.generated.ts` carries `implements: "use-case/<id>#mutation"` marks, exports `{camel}MutationOptions(queryClient)` spreading `{camel}Mutation()` and invalidating affected queries via `{queryCamel}Keys.all`, plus `refusalCodeOf{Pascal}(error)` and an exhaustive `refusalCopyFor{Pascal}(code)` switch.

`prefetch.generated.ts` exports `prefetch{Screen}(queryClient, params, auth?)`, catching errors per query so failed prefetches stay on the page error surface. When a screen has a route, at least one offered query, `transport` not equal to `server-session`, and `offlineCapable` not `true`, sync generates `+page.ts` to validate UUID route parameters (`error(404)`), parse declared `searchParameters` (`string`, `integer`, `boolean`, and `choice` with `choices` and `default`) from `url.searchParams`, and call `queryClient.prefetchQuery(...).catch(() => undefined)`.

The generated slice and loader follow the frontend `audience` profile: `session` forwards `{ fetch }`, `capability-token` sends `{ secret: capabilityToken }` as a bearer header, `device-key` sends `{ secret: deviceKey }` in `X-Device-Key` inside a `browser` guard, and `static` omits query builders and `+page.ts` (reporting a sync error if a static-frontend screen offers an HTTP query). Screens that set `slices: custom` opt out of slice generation, while `transport: server-session` (for BFF cookie-session screens) and `offlineCapable: true` (for hand-owned offline queues) emit only typed route parameter helpers and `{screenBase}Permissions` in `queries.generated.ts`.

### How Headless Form Controllers Bind Schemas and Refusals

When `screen-forms` is configured and `@tanstack/svelte-form` is in `package.json`, `litespec sync` writes `forms.generated.svelte.ts` under `src/lib/screens/{screen}/` for `form`, `wizard`, and `settings` screens. Each exported `create{Pascal}Form(queryClient, options?)` runes controller binds `@tanstack/svelte-form`'s `createForm` to HeyAPI's Zod body schema (`zodExportPattern`, defaulting to `z{Pascal}Body`) with an optional `extendSchema` hook, `validateOnChange`, `initial` values, and `fromRoute` seeding from `options.pathParams` or `page.params`.

Each controller wires `createMutation(() => {camel}MutationOptions(queryClient))`, tracks `$state` `refusalCode`, `problem`, and `fieldErrors`, derives `refusalCopy` through `refusalCopyFor{Pascal}`, extracts RFC 7807 field errors (`fieldErrorsFromProblem`), calls `options.applyFieldProblems(form, error)`, and exposes `isSubmitting`, `isDirty`, `submit()`, `reset()`, and `leadsToHref()` (for `form` and `wizard` screens, returning `undefined` until required target parameters exist, and omitted on `settings` screens). Screens setting `forms: custom` (or `slices: custom` when `forms` is unset), `transport: server-session`, or `offlineCapable: true`, as well as non-form archetypes such as `workbench`, `list`, `detail`, and `report`, omit `forms.generated.svelte.ts`.

### How State Stays per Request

Shared state that varies by request or by tree lives in Svelte context for that tree. Components read navigation and server state through Svelte 5 app state getters, and values computed from other state derive from them. The Claimwick expense record lookup keeps the active record name in context, so two open record pages keep separate values.

## Standards

### Add the Stack Query Plugin to the Client Generator

**ID:** `litespec/packs/svelte/data#add-the-stack-query-plugin-to-the-client-generator`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The client generator MUST add `@tanstack/svelte-query`.

**Rationale:** The plugin gives every generated read a query key. One key shape lets loads prefetch and pages read back through the same cache entries.

**Example:** The Claimwick client generator adds `@tanstack/svelte-query`, giving each generated read a query key. The expense list load and the expense page read share that key.

**Reviewed for:** Does the client generator configuration add the stated query plugin? Check the generator configuration of the Svelte frontend.

### Resolve Copy Through the Stack Dictionary Library

**ID:** `litespec/packs/svelte/data#resolve-copy-through-the-stack-dictionary-library`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The dictionary library MUST meet the locale-dictionary contract that the frontend data page states.

**Rationale:** One contract keeps every sentence in one dictionary per language. Fill, plural, and fallback behave the same in every language the product ships.

**Example:** The Claimwick console renders its receipt-required sentence through `svelte-i18n`, in every language it ships. Each copy call site uses fill, plural, typed keys, and a declared fallback.

**Reviewed for:** Does every copy call site use the dictionary library with fill, plural, typed keys, and a declared fallback? Check the copy call sites under `src`.

### Build a Web Form on the Shared Form Entry Point

**ID:** `litespec/packs/svelte/data#build-a-web-form-on-the-shared-form-entry-point`

**Strength:** required

**Applies to:** artifact: form

**Statement:** A web form MUST build on the shared Zod-backed form creator.

**Rationale:** One entry point gives every form the same field setup. Refusal display on a field matches across forms because it comes from the same creator. A Zod-backed creator validates each field against the generated schema extended with app rules.

**Example:** The Claimwick expense form builds on the shared Zod-backed form creator, with no form library of its own. Its fields validate against the generated schema extended with app rules.

**Checked by:** `pnpm eslint` reports `@litespec/use-shared-form-creator` for a form element in a route, screen, or module component whose file imports no shared form creator.

### Expose Generated Schemas and Query Options from the Product Package

**ID:** `litespec/packs/svelte/data#expose-generated-schemas-and-query-options-from-the-product-package`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The product API package MUST export generated Zod schemas and TanStack Query query options and keys.

**Rationale:** Generated artifacts give every reader one source for types, validation, and cache keys. A hand copy beside the export drifts from the contract on the next change. Exports beside the client keep the generated client, its schemas, and its keys in one place.

**Example:** The Claimwick API package exports generated Zod schemas and query options beside its client, so the expense list and the expense page share one list key.

**Reviewed for:** Does the product API package export generated Zod schemas and query options and keys? Check the package exports and the generated files.

### Use Generated Contracts Directly in Routes and Modules

**ID:** `litespec/packs/svelte/data#use-generated-contracts-directly-in-routes-and-modules`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Route and module code MUST read contract types, Zod schemas, and query keys and options only from generated artifacts, with no hand-written request or response mirrors, manual query keys, or unchecked cast wrappers.

**Rationale:** A hand-written mirror states the contract twice, and the copy drifts from the published shape. Manual keys split the cache so a prefetch misses its readback. Unchecked cast wrappers hide that drift behind a type assertion. Generated reads keep one contract across forms, loads, and pages.

**Example:** The Claimwick expense list validates its filter form against the generated schema and reads back the generated list key, with no copied request type or hand-written key.

**Checked by:** `pnpm eslint` reports `@litespec/no-manual-query-keys` for a hand-written query key array in a route, screen, or module file, and `litespec model check` reports `cache-invalidation-missing` (level S) for a frontend command slice that omits invalidation for a query its generated `invalidates` list names.

### Keep Dictionaries in One Folder per Locale

**ID:** `litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A frontend MUST hold every locale dictionary in `src/lib/app/i18n/` as one flat file per locale (`src/lib/app/i18n/<locale>.ts`) beside `reader-words.svelte.ts`, with no other dictionary home; a locale may split into `src/lib/app/i18n/<locale>/<area>.ts` files only when that locale exceeds 200 keys.

**Rationale:** Scattered dictionaries force each author to guess which home holds a sentence, and each extra home holds another copy of the same fill and fallback rules. One flat file per locale gives each sentence one home, keeps every file short enough to review, and lets the key check compare the same file across locales. The split stays available for a locale past 200 keys, where one file stops staying reviewable.

**Example:** The Claimwick web frontend holds `src/lib/app/i18n/en.ts` and `src/lib/app/i18n/nl.ts` beside `reader-words.svelte.ts`, and the expense form reads its required-field sentence from the reader's locale file.

**Reviewed for:** Does every dictionary live as a flat `<locale>.ts` file under `src/lib/app/i18n/` beside `reader-words.svelte.ts`, with a `<locale>/<area>.ts` split only past 200 keys? Check the frame tree and the copy call sites.

### Keep Request State in Svelte Context

**ID:** `litespec/packs/svelte/data#keep-request-state-in-svelte-context`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Shared state that varies by request or by tree MUST live in Svelte context, with no module-level mutable `$state`.

**Rationale:** A module-level mutable value outlives the request that set it under server rendering. The next request reads the previous request's value, which leaks one reader's data to another. Context scoping keeps each tree on its own value for the life of its request.

**Example:** The Claimwick expense record lookup stores the active record name in context for its tree, so two open record pages keep separate values.

**Reviewed for:** Does any module-level `$state` hold shared mutable state? Check the module and frame sources for state outside context.

### Read Server State Through App State Getters

**ID:** `litespec/packs/svelte/data#read-server-state-through-app-state-getters`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Components MUST read navigation and server state through Svelte 5 `$app/state` and runes getters, with no `$app/stores` or `toStore` reads.

**Rationale:** Store reads and store conversions split server state across two reactivity models. Each synced copy adds a place where the value goes stale. App state getters expose the same value through runes, so each component reads one model.

**Example:** The Claimwick expense console reads the current address through `$app/state` with a runes getter, with no store subscription in the component.

**Checked by:** `pnpm eslint` reports `@litespec/no-legacy-svelte-stores` for an import from `svelte/store` or `$app/stores`.

### Derive Synced Values from Source State

**ID:** `litespec/packs/svelte/data#derive-synced-values-from-source-state`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A value computed from other state MUST use `$derived`, with no state-syncing `$effect` blocks.

**Rationale:** A syncing block copies one value into another on every change, and each copy adds a render where the pair disagrees. Derivation states the relation once, so the value follows its sources without a copy step. Blocks stay for actions outside what derivation states, such as writes after a value settles.

**Example:** The Claimwick expense list derives its filtered rows with `$derived` from the cached entries and the filter value, with no syncing block between them.

**Checked by:** `pnpm eslint` reports `@litespec/no-state-sync-effect` for an `$effect` whose whole body assigns one value into a `$state` variable instead of deriving it.

### Name Every Filter Axis in Query Keys

**ID:** `litespec/packs/svelte/data#name-every-filter-axis-in-query-keys`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A TanStack Query option factory MUST take every client filter axis as an explicit parameter with each axis in its query key and no implicit global read, with screens reading each server projection instead of rebuilding it client side.

**Rationale:** An implicit page address read lets a global badge follow the wrong view, and a filter axis missing from the key lets one view render another view rows. A total rebuilt client side drifts from the server figure, while the query key and the server projection keep one source for the cache and the figure.

**Example:** The Claimwick expense list passes view, search, from, and to into `listExpensesQueryOptions({ view, search, from, to })` with each value in the query key, and its contact detail reads open items and role straight from the server counterparty projection.

**Reviewed for:** Does any query factory read page address or window location, omit a filter axis from its query key, or recompute a total, balance, open item set, or role the server already projects? Check the query and view modules.

### Page a List on the Server or in the Client, Never Both

**ID:** `litespec/packs/svelte/data#page-a-list-on-the-server-or-in-the-client-never-both`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A list MUST page on the server when its rows live on the server, binding its page index, page size, total count, and controlled sort to the server answer, and page in the client through `createClientTableQuery` only when the whole bounded dataset already sits in memory, with no client slicing of a server page presented as a total and no `hasMore` on the client query.

**Rationale:** A server page holds only the rows the server sent, so slicing it client side counts the page instead of the result set and hides every later row behind a wrong total. A held dataset has the opposite shape: its client query derives honest filtered, sorted, and paged rows from rows already present, and asking it for a next server page names a page that does not exist.

**Example:** The Claimwick expense list pages on the server, keying its query by view, search, from, and to and binding its pagination to the matched total the server returns, while a small held lookup list pages through `createClientTableQuery` over the rows already loaded, with no load-more props on either side mixed in.

**Reviewed for:** Does any screen slice a server page client side and present the slice as the total, pass `hasMore` to a client table query, fetch a whole server list to page it locally, or sort a server page locally while claiming server order? Check the list screens and their query modules.

### Prefetch Route Data Without Failing the Load

**ID:** `litespec/packs/svelte/data#prefetch-route-data-without-failing-the-load`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route load that prefetches its read into the query cache MUST catch the rejection of that read, so a failed read reaches the page's own error state and not the error surface.

**Rationale:** A load that rejects replaces the whole page with the error surface, which has no retry, no frame and no state of the screen. A caught rejection leaves the cache empty, and the page reads the same query, draws its error state with the trace identifier and offers Try again.

**Example:** The Claimwick expense list load calls `queryClient.query({ queryKey: options.queryKey, queryFn: options.queryFn }).catch(noop)` and returns `{}`, so a failed list read draws the list's error state with its retry command.

**Checked by:** `litespec model check` reports `prefetch-uncaught` (level S) for a frontend `+page.ts` prefetch call that omits rejection handling.

### Keep Generated Screen Data Slices Authoritative

**ID:** `litespec/packs/svelte/data#keep-generated-screen-data-slices-authoritative`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A screen served by a `screen-data-slices` target without `slices: custom`, `transport: server-session`, or `offlineCapable: true` MUST read its queries, mutations, invalidations, prefetches, and `searchParameters` route loading from its generated `queries.generated.ts`, `commands.generated.ts`, `prefetch.generated.ts`, and `+page.ts` files instead of hand-written copies.

**Rationale:** Hand-written query option wrappers, manual invalidation lists, and duplicated search-parameter parsers drift from use-case inputs, refusal codes, and OpenAPI types whenever the backend contract changes. Generated slices keep query keys, mutation invalidations, exhaustive refusal switches, audience headers, and `searchParameters` defaults synchronized with the records, while `slices: custom`, `transport: server-session`, and `offlineCapable: true` preserve explicit opt-outs for BFF and offline screens.

**Example:** Claimwick's expense list route reads `listExpensesQueryOptions` and `expenseListPermissions` from `src/lib/screens/expense-list/queries.generated.ts` and receives parsed `searchParameters` from its generated `+page.ts` loader, while an offline check-in screen sets `offlineCapable: true` to keep its IndexedDB queue hand-owned.

**Checked by:** `litespec model check` reports `sync-drift` (level S) when generated screen slice or loader files are missing or edited away from `litespec sync` output, and `pnpm eslint` reports `@litespec/route-permission-gate` when a route does not pass `{screenBase}Permissions` from `queries.generated.ts` to its permission gate.

### Bind Form Controllers to Generated Schemas and Field Problems

**ID:** `litespec/packs/svelte/data#bind-form-controllers-to-generated-schemas-and-field-problems`

**Strength:** required

**Applies to:** artifact: form

**Statement:** A `form`, `wizard`, or `settings` screen served by a `screen-forms` target without `forms: custom`, `slices: custom`, `transport: server-session`, or `offlineCapable: true` MUST drive submission through `forms.generated.svelte.ts` bound to HeyAPI's Zod body schema and RFC 7807 field problem mapping, extending client rules only through `extendSchema` and `applyFieldProblems`.

**Rationale:** Hand-written form states reimplement Zod parsing, route parameter seeding, mutation error mapping, and `leadsTo` href building differently on every screen. Generated runes controllers share one `@tanstack/svelte-form` and `z{Pascal}Body` pipeline, map server RFC 7807 field errors onto fields via `applyFieldProblems`, and keep `leadsToHref()` synchronized with target route parameters.

**Example:** Claimwick's new-expense form calls `createSubmitExpenseForm(queryClient, { extendSchema, applyFieldProblems })` from `src/lib/screens/expense-new/forms.generated.svelte.ts` to add client description trimming on top of `zSubmitExpenseBody` and navigate with `leadsToHref()` after submission.

**Checked by:** `pnpm eslint` reports `@litespec/use-shared-form-creator` for unvalidated `createForm` calls outside `./forms.generated.svelte.ts`, and `litespec model check` reports `sync-drift` (level S) when `forms.generated.svelte.ts` diverges from `litespec sync` output.

## Conventions

### Read Route Words in the Reader's Language

**ID:** `litespec/packs/svelte/data#read-route-words-in-the-readers-language`

**Strength:** default

**Applies to:** artifact: route

**Default:** A scaffolded route reads its screen through `readerWords()` from `#lib/app/i18n/reader-words.svelte.ts` with `const words = readerWords();` once during initialization and `const screen = $derived(words.current.screens["<screen-name>"]);`, where `readerWords()` returns an object whose `current` getter yields the whole dictionary of the reader's current language in the shape of the first language's `words` and reads the language reactively so a deriving route follows a language change.

**Replacement:** A project that holds its copy outside the locale dictionaries names its own reader.

**Rationale:** An import of one locale file freezes every screen in that language for readers of the other languages. One reader entry point gives every route the reader's language, so each label follows a language change with no route edit.

**Example:** The Claimwick expense list reads `const words = readerWords();` and derives `words.current.screens["expense-list"]`, so a Dutch reader sees the list in Dutch and an English reader sees it in English.

**Reviewed for:** Does every scaffolded route read its screen through `readerWords` with no locale file import? Check the route imports under `src/routes`.

### Export the Generated Route Helpers from the Module Entry Point

**ID:** `litespec/packs/svelte/data#export-the-generated-route-helpers-from-the-module-entry-point`

**Strength:** default

**Applies to:** artifact: route

**Default:** The module entry point `#lib/modules/<module>/index.ts` exports each product cell component `<Name>` a column or field names in `as: cell:<Name>` and one helper per use case a scaffolded route names, named from the use case, and the route imports these from that entry point and no other module helper: `<useCase>QueryOptions(input?)` holds the TanStack query options with the route parameters and filter values keyed by input name, `<useCase>Command(input)` runs the command with the inputs the route passes, supplies each input the screen query also takes from the source of the query helper, and resolves with its output, `<useCase>Download(input)` saves the answer of an export query as a file, `to<UseCase>Rows(output)` with type `<UseCase>Row` shapes a list answer into rows, and `to<UseCase>Record(output)` with type `<UseCase>Record` shapes a detail answer into the page record.

**Replacement:** A project that writes its routes by hand names its own exports.

**Rationale:** When each module invents its own exports, a generated route imports names that no page states. Names from the use case carry the intent through every layer, so each module answers the same imports in the same shape.

**Example:** The Claimwick spending entry point exports `listExpensesQueryOptions`, `toListExpensesRows` with type `ListExpensesRow`, `toListExpensesRecord` with type `ListExpensesRecord`, and the `ReceiptMark` cell component the expense list renders in its receipt column, so the expense list and the expense record read their rows, their record, and their receipt cell from one naming rule.

**Reviewed for:** Does each scaffolded route import only the stated helpers and the named cell components from the module entry point? Check the route imports under `src/routes`.

### Supply the Idempotency Key Value in Generated Routes

**ID:** `litespec/packs/svelte/data#supply-the-idempotency-key-value-in-generated-routes`

**Strength:** default

**Applies to:** artifact: route

**Default:** In a scaffolded route, an identifier input named in the use case idempotency key that no route parameter and no field supplies is created with `crypto.randomUUID()` once per command run; an input a list `filters` or `moreFilters` entry names travels as the filter value, or `undefined` when unset, so the module helper applies the list query default; an input the screen query takes, or one identifying a record in the entry point `session.holds`, is left to the module helper; a record screen reads an input its loaded record holds as a top-level field from that record; and any other unsupplied input fails sync naming the screen, the command and the input.

**Replacement:** A project that writes its routes by hand names its own supply.

**Rationale:** A heuristic that creates every unsupplied identifier hides a missing value behind a random one, so a call needing an existing record sends a new identifier instead of failing. Reading the key states which value the caller creates fresh, so each created value is the retry key and each other missing value fails loud.

**Example:** The Claimwick expense record runs attach-receipt in place with the expense from the address, the receipt created once per run, and the claimant's account from the spending module helper that also reads the expense, so a retried attach carries the same receipt. The library desk session holds the branch the librarian chose, so a generated renew-loan route leaves the branch to the module helper.

**Reviewed for:** Does each scaffolded route create only key inputs and fail loud on other unsupplied inputs? Check the route command calls under `src/routes`.
