# Four-Layer UI Factory

LiteSpec turns slim screen records into typed contracts, products build idiomatic Svelte screens from inline `shadcn-svelte` plus minimal LiteSpec blocks, and synced skills guide agents; verification checks contracts, accessibility, runtime health, structure, and end-to-end flows instead of pixels. A Claimwick expense-list screen names its job, route, archetype, offered use cases, states, and reachable screens, then `litespec sync` emits `screen-contracts.generated.ts`; the route composes `PageFrame` and `DataTable` with expense domain pieces.

## Context

Screens need enough shared structure for agents to build consistently, but products need editable components, product-specific domain behavior, and idiomatic Svelte rather than generated opaque wrappers. Behavioral information architecture can be checked without specifying visual layout. LiteSpec needs pure generated contracts that fail in `svelte-check`, verbatim upstream components, reusable blocks only for real invariants, portable registry source, and skills that teach agents the framework and LiteSpec wiring without repeating each other.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Build the four-layer UI software factory: slim typed screens, generated contracts, inline shadcn-svelte, minimal registry blocks, synced skills, high-signal verification | Domain behavior and contracts stay checked; routes remain idiomatic; components stay editable; agents share one non-overlapping instruction set; verification checks observable harm without pixel noise. | Requires restraint on blocks, hand-written composition, synced skill drift checks, and consumer responsibility for product domain design. |
| Keep layout data, generated routes, wrapper packages, style pipelines, and pixel policing | One generated layout per screen type and prescribed rendered geometry. | Constrains products, hides source in wrappers, duplicates framework concerns, creates drift, and checks appearance details instead of contracts and runtime harm. |
| Hand-write every route with no generated contract glue or synced skills | No synced artifacts or skill package to maintain. | Repeats scaffolding, loses compile-time checks for routes, permissions, use cases, refusals, navigation, and i18n keys, and leaves agents to invent inconsistent patterns. |

## Decision

Build LiteSpec as a four-layer UI software factory: slim semantic screen contracts; verbatim upstream `shadcn-svelte` v1 plus minimal LiteSpec registry blocks; three-tier agent skills; and a three-tier verification pyramid.

### Layer 1: Semantic Screen Contracts

Keep screen records to behavioral information architecture: `id`, `route`, `title`, `summary`, `job`, `archetype`, `offers`, `serves`, `fulfills`, `leadsTo`, `states`, `detailLevel`, and `terms`. `archetype` is advisory intent taxonomy, never a generated component binding. Its values are `home`, `list`, `detail`, `form`, `workbench`, `wizard`, `report`, `settings`, `auth`, `outcome`, `landing`, and `custom`. LiteSpec has no layout DSL, numeric region coupling, visual styling fields, or custom layout registry.

`litespec sync` emits no `.svelte` routes, no CSS, no style output, and no wrapper components. It emits `navigation.generated.ts`, `screen-contracts.generated.ts`, `capabilities.ts`, `permissions.ts`, `refusals.ts`, `closed-sets.ts`, and `cast.ts`. Each screen contract binds `id`, `route`, `archetype`, typed route-parameter href builders for `route`, typed `leadsTo` href builders, offered use-case identifiers, and required permissions. A change to a use case, permission, refusal code, route parameter, or i18n key fails `svelte-check` while `.svelte` routes remain handcrafted `shadcn-svelte`.

Claimwick expense list keeps `screen/claimwick-app.expense-list`, route `/expenses`, archetype `list`, offered use cases `use-case/spending.list-expenses` and `use-case/spending.submit-expense`, reachable expense record and new-expense screens, and its served flow step and fulfilled requirements. The route chooses components for scanning expenses, opening one, or starting a new one; it does not receive generated layout.

### Layer 2: Upstream Components and LiteSpec Block Registry

Single-web-app products, including Claimwick, install verbatim upstream `shadcn-svelte` v1 primitives in `apps/web/src/lib/components/ui/`, plus `cn()` in `utils.ts`. No LiteSpec wrapper package, generated source lock, private component build, extra workspace hack, or custom CSS boundary sits between the product and upstream. Multi-app monorepos may extract source-only workspace packages; cross-repo sharing uses a standard `shadcn-svelte` registry.

Plain Tailwind v4 uses one OKLCH light and dark palette and `@theme inline` in `apps/web/src/app.css`, paired with `mode-watcher`. There is no custom styling token compiler, token source or generated token stylesheet, DTCG JSON, `view-transitions.css`, manual font-metric override, extra stylesheet, or raw color literal outside `app.css`. There is no view-coupling style axis or bridge variable. Verification checks rendered accessibility and runtime health, not pixel geometry.

Only minimal blocks in `apps/web/src/lib/components/blocks/`, and matching `registry/registry.json` entries, encapsulate real stateful or behavioral complexity or strict cross-screen invariants. `AppShell`, `PageFrame`, `DataTable`, `FilterBar`, `ConfirmDialog`, `StatusBadge`, `Combobox`, `DatePicker`, and `ChartCard` cover shell, frame, table, filter, confirmation, state, picker, calendar, and chart needs. `PageFrame` owns one `h1`, header travel and actions, four-action limit, empty-state restraint, and `loading`, `empty`, `signedOut`, `noBusiness`, `forbidden`, `error`, and `ready` states. `DataTable`, `FilterBar`, `ConfirmDialog`, `StatusBadge`, `Combobox`, `DatePicker`, `ChartCard`, `Alert`, `Card`, `Sheet`, and semantic `<dl>` are composed directly rather than wrapped in prop-bag aliases.

`PageFrame` requires one visible `h1` per state. `DataTable` uses `@tanstack/svelte-table`, `tabular-nums`, right-aligned money, `rowHref`, trailing kebab `DropdownMenu` for two or more row actions, bulk selection, pagination, and skeleton, empty, and error states. Destructive actions use `ConfirmDialog`. Zero Card-in-Card nesting and no `Card` inside `Card` hold on every route. `ConfirmDialog`, `StatusBadge`, `Combobox`, `DatePicker`, `ChartCard`, and `FilterBar` add shared behavior only.

LiteSpec publishes source-owned `litespec-shell-sidebar`, `litespec-shell-topbar`, `litespec-shell-auth`, `litespec-page-frame`, `litespec-data-table`, `litespec-filter-bar`, `litespec-confirm-dialog`, `litespec-combobox`, `litespec-date-picker`, `litespec-status-badge`, and `litespec-chart-card` registry items. App shell uses `sidebar-07`, breadcrumbs, workspace switching, detail-level switching, `Cmd+K`, theme toggle, mobile sheet, and skip link. Consumers copy source and keep local edits.

### Layer 3: Synced Skills and Golden Blueprints

Use three strictly non-overlapping tiers. Tier A official external skills `svelte-code-writer` and `shadcn-svelte` teach Svelte 5, snippets, Tailwind v4, `@theme`, shadcn-svelte CLI, and `bits-ui`. Tier B `litespec-svelte-design`, synced by `litespec agent sync` for `stacks: [svelte]`, is one unified LiteSpec skill copied to `.agents/skills/litespec-svelte-design/`. It carries `generated-by: litespec` and `__LITESPEC_RELEASE_METADATA__`, is drift-checked by `litespec agent sync --check`, and teaches generated contracts, `PageFrame`, queries, mutations, Zod, refusal mapping, `== null`, i18n parity, module boundaries, no orphaned exports, inline `ui/*`, `blocks/*`, domain pieces, registry blocks, no Card-in-Card, no extra CSS, neutral money, kebab rows, golden blueprints, and shortcuts to refuse. Tier C is a short consumer-owned domain UI skill listing only product facts, such as Claimwick expense vocabulary, reimbursement states, domain components, and disclosure rules.

Six living golden blueprints calibrate recurrence: home with anonymous landing; list, detail, and form; workbench; multi-tab hub; report with chart; settings, auth, and error. Claimwick expense list starts from the list blueprint. New routes clone the matching archetype; product improvements to a blueprint are proposed separately rather than hand-tuned on one route.

### Layer 4: High-Signal Verification

Tier 1 runs `svelte-check`, `litespec model check`, `litespec sync --check`, `litespec agent sync --check`, `knip`, `eslint`, `no-raw-color`, simplified `route-imports`, and `no-non-const-assertions`. Tier 2 runs `litespec ui audit` and `route-health.spec.ts` on seeded local routes in `light` and `dark`, `1440x900` and `390x844`, `en` and `nl`, `anonymous` and `authenticated`. It checks no uncaught exceptions, no console errors, no failed same-origin requests, no `axe-core` `critical` or `serious` violations, one `h1`, no horizontal overflow, no Card-in-Card, no leaked raw i18n keys, raw UUIDs, `undefined`, `NaN`, `[object Object]`, matching `document.documentElement.lang`, and `Escape`, scroll-unlock, focus-restore, and focus-visible behavior. Tier 3 runs `filmstrip.mjs`, which renders key routes in `light`, `dark`, desktop, and mobile from `.litespec/cast.yaml` and a frozen `today:` clock into `.agents/ui-preview/index.html`, and `journeys.spec.ts`, which runs real product journeys.

Model checks keep slim `ScreenIaChecks`: reachability, dead ends, `offers`, `serves`, `leadsTo`, `states`, default detail-level coverage, anonymous entry behavior, `frontend-refusal-unknown`, `frontend-permission-unknown`, `screen-command-limit`, `route-line-limit`, and `I18nDictionaryChecks`. Backend, domain, persistence, outbox, audit-trail, rulebook, proof, and non-UI checks stay intact. LiteSpec adds no custom styling token compiler, opaque wrapper package, YAML-to-Svelte emitter, pixel CSS policing, or replacement for runtime accessibility.

## Consequences

Screen records stay small and portable; generated artifacts are inspectable TypeScript; routes remain idiomatic `shadcn-svelte`; reusable blocks remain source-owned and minimal; agents receive framework, LiteSpec, and product skills without duplication; verification reports broken contracts, inaccessible or inconsistent rendered states, runtime failures, and broken journeys instead of pixel differences. Consumers own product domain design, local copy, product-specific domain components, and registry adaptations. The Claimwick expense list checks its generated contract, `PageFrame`, `DataTable`, expense domain pieces, `en`/`nl` dictionary, keyboard and accessibility behavior, list-detail-form journey, and screenshots for human review, not generated-layout conformance.

This decision replaces generated layout routes, layout-coupled screen records, wrapper-package composition, style-token generation, pixel policing, and inconsistent agent guidance. It supersedes `decision/0102-draw-platform-composites-with-native-elements`: dialogs, sheets, popovers, and tabs come from verbatim `shadcn-svelte` and `bits-ui`, so no product chooses between a native element and a shared wrapper. It keeps `decision/0089-specify-the-ui-as-a-blueprint` to brand, voice, refusal sentences, languages, and formats, and it keeps `decision/0129-job-first-ui-ia-disclosure-and-dashboards` for jobs-derived structure.

## Revisit Conditions

Reopen this when evidence shows screens cannot express required behavior without new contract fields, generated pure contracts cannot support `svelte-check`, verbatim shadcn-svelte plus minimal blocks cannot hold a real cross-screen invariant, synced skills overlap or drift, golden blueprints fail repeated archetypes, registry blocks accumulate no-op wrappers, or verification misses shipped faults runtime accessibility and contract checks cannot catch. Reopen also when a product job has no `archetype` value with evidence, or when another LiteSpec layer already provides a check or generated fact.
