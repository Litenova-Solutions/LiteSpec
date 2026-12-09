# Svelte Web Components

**Stack:** svelte
**Concern:** frontend-ui

Every Svelte screen composes upstream primitives and owned blocks in hand-written markup. This page is for developers who type component boundaries, keep raw markup searchable, and hold decision logic in pure modules. A wrapper around a primitive hides the upstream API, and logic inside markup escapes unit tests.

## Concepts

### How Routes Meet Primitives and Blocks

Routes compose installed primitives with owned blocks and product domain components in hand-written markup, with each import naming its home and each boundary typed under strict mode. Class names merge through the cn helper beside the installed primitives, so variant and tone choices stay typed entries instead of scattered strings. The Claimwick expense list composes its table and filter from owned blocks with domain cells for money and status, and each prop, event, and snippet carries a type that strict mode checks.

### How Raw Content Stays Reviewable

Raw HTML passes through `{@html}`, the one template tag a search finds. Stored rich content renders under its recorded sanitization decision. A visible card, panel, or section title renders as a heading at its level, and the route suite resolves each as a heading.

The route suite checks keyboard reach, visible focus, target size, and status announcements on every route. Trusted Types in report-only mode comes first, with enforcement once every reported sink passes through the named policy.

### How Logic Leaves Components

Decision, filter, and mapping logic lives in pure `.ts` modules beside the component or under its use-case slice. The component renders through those modules with typed props, derived values, and runes state. The Claimwick expense status chip renders a tone computed in a pure module from the expense state, keeping the component to markup over the module result.

### How Blocks Size Themselves and Report Progress

A reusable block puts `@container` on its outer wrapper and switches at `@md:` or `@lg:`, never `@sm:`, and pairs any `overflow-x-auto` with `overflow-y-hidden` unless the element is a keyboard-focusable scroll region, as the [ui-package](ui-package.md) page states. Determinate progress renders through the stock `Progress` primitive with a clamped value and an accessible label, so a checklist or stepper announces the same figure it draws instead of a hand-drawn bar with an inline width.

### Which Control Owns a Panel

A trigger that governs its own panel is a tab: tabs carry `variant="line"` and each trigger owns one content panel. A selection that only filters rows or switches one view has no panel, so it renders as toggle buttons with `aria-pressed` inside a `role="group"`. The Claimwick expense list filters through pressed toggles, while a tabbed queue renders one panel per section trigger.

### How Page Layouts and Tab Strips Compose

Page layouts compose PageFrame with named slots for metrics, toolbars, content, pagination, aside, and footer actions, so a route fills slots and passes typed props instead of hand-drawing a page frame or a pagination bar. UnderlineTabs renders link items as plain navigation links and button items with roving tabindex, so a page section strip keeps one selected state without owning the panel content the caller renders for the selected item.

## Standards

### Keep Component Boundaries Typed

**ID:** `litespec/packs/svelte/components#keep-component-boundaries-typed`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A component MUST type its props, its events, and its snippets under strict mode.

**Rationale:** An untyped prop fails at the call site the next author writes, after the code that uses it. Strict mode turns that failure into a build error at the author's own call. Typed events and snippets do the same for what the component reports and what callers fill in.

**Example:** The Claimwick expense line types its props and derives its total. The snippet below shows typed props with derived state for an expense line.

```svelte
<script lang="ts">
  let { expenseId }: { expenseId: string } = $props();
  let quantity = $state(1);
  let unitPrice = $state(0);
  let total = $derived(quantity * unitPrice);
</script>
```

**Checked by:** `svelte-check` fails on an untyped Svelte prop, event, or snippet.

### Enforce Trusted Types on Raw Markup

**ID:** `litespec/packs/svelte/components#enforce-trusted-types-on-raw-markup`

**Strength:** advisory

**Applies to:** artifact: component

**Statement:** A web frontend SHOULD send `require-trusted-types-for 'script'` in its Content Security Policy and pass every raw markup string through one named policy that calls the recorded sanitizer.

**Deviation:** A frontend whose framework runtime or a required library writes markup through a sink the named policy cannot cover keeps the directive in report-only mode and records the sink in its sanitization decision.

**Rationale:** A recorded sanitizer protects only the calls that remember it. Trusted Types turns the browser into a second check: a raw string outside the named policy fails in testing instead of in a reader browser. A team ships report-only first, reads the reports, and enforces the policy once every reported sink passes through the named policy.

**Example:** The Claimwick expense note passes its sanitized HTML through the named policy that calls the recorded sanitizer, and the page sends the Trusted Types directive.

**Reviewed for:** Does every raw markup sink run inside the named policy, with the frontend sending the Trusted Types directive? Check the Content Security Policy header and the violation reports.

### Render Raw HTML Through the Stack Sink

**ID:** `litespec/packs/svelte/components#render-raw-html-through-the-stack-sink`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A component MUST pass raw HTML to the page only through `{@html}`.

**Rationale:** One named sink gives every raw HTML write a name a search finds, so review checks each use. Stored rich content renders under its recorded sanitization decision.

**Example:** The Claimwick expense note passes its sanitized HTML through `{@html}`, matching its recorded sanitization decision. Review finds the write by searching for the sink name.

**Reviewed for:** Does every raw HTML write go through the stated sink? Check for raw markup in the component files.

### Move Decision Logic from Components into Pure Modules

**ID:** `litespec/packs/svelte/components#move-decision-logic-from-components-into-pure-modules`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Components MUST delegate decision, filter, and mapping logic to pure `.ts` modules.

**Rationale:** An oversized component hides rules inside markup where unit tests do not reach. Each edit to the rule risks the markup around it. Pure modules hold the rule where tests call it directly, while the component keeps rendering through the module result.

**Example:** The Claimwick expense status chip renders a tone computed in a pure module from the expense state. The module holds the state-to-tone mapping, and the component binds the returned tone.

**Reviewed for:** Does any component hold decision, filter, or mapping logic outside pure modules? Check the component sources beside their `.ts` modules.

### Refuse Non-Const Assertions in Page Code

**ID:** `litespec/packs/svelte/components#refuse-non-const-assertions-in-page-code`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Route and module code MUST NOT use `as` assertions except `as const`.

**Rationale:** An unchecked assertion tells the compiler to trust the author's copy of the contract. The copy drifts from the published shape while the assertion hides the drift. Generated schemas and narrowing checks prove the shape instead, with `as const` left for literal values the compiler reads exactly.

**Example:** The Claimwick expense list keeps `as const` on its query key and narrows unknown payloads through the generated Zod schema instead of casting.

**Reviewed for:** Does any `as` assertion outside `as const` show in route or module code? Check the lint output the consumer's configuration produces in CI.

### Keep Unused Variable Checks Enabled

**ID:** `litespec/packs/svelte/components#keep-unused-variable-checks-enabled`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The frontend ESLint configuration MUST leave unused-variable checks enabled for route and module code.

**Rationale:** An unused import or binding signals a path the author stopped reading. Disabled checks pile such leftovers beside the live code, and each leftover hides the true dependencies. Enabled checks surface each unused name where its author removes it.

**Example:** The Claimwick web lint configuration keeps the unused-variable rule on, so an unused import in a route file shows in the lint output.

**Reviewed for:** Does the ESLint configuration leave unused-variable checks on, with no suppression in route or module code? Check the configuration and the lint output in CI.

### Never Double Wrap Self Labeled Domain Inputs

**ID:** `litespec/packs/svelte/components#never-double-wrap-self-labeled-domain-inputs`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A route or component MUST keep `MoneyInput`, `AccountField`, and `IbanField` free of outer `<Field>` wrappers and `<Alert.Description>` free of `<Button href>` links, with alert call to action buttons in `<Alert.Action>`.

**Rationale:** The domain input already owns its label, help text, and validation message, so an outer field doubles each one and shows two errors for one value. Description styling underlines links, so a button placed there reads as text while the action slot keeps its tone.

**Example:** The Claimwick credit form renders `<MoneyInput bind:value={line.amount} label={words.amount} />` directly in the row with no outer field, and puts its View entry button in `<Alert.Action>` beside the alert text.

**Reviewed for:** Does any route wrap `MoneyInput`, `AccountField`, or `IbanField` in an outer field, or place a `Button` with `href` inside `Alert.Description`? Check the form and alert call sites.

### Render Closed Set Enums as Localized Selects

**ID:** `litespec/packs/svelte/components#render-closed-set-enums-as-localized-selects`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A closed set enum field MUST render through a stock `<Select.Root>` or `<RadioGroup.Root>` showing localized human display labels, with the trigger showing the selected label or a muted placeholder and no raw wire code or free text input.

**Rationale:** A reader has no way to guess the internal kebab code a form expects, and a raw code in a closed control reads as a defect. Labels from the locale dictionaries read the same in every language the product ships.

**Example:** The Claimwick business form binds Legal form to a `<Select.Root>` whose items carry label and value from the screen dictionary, and the trigger renders the matched label or a muted placeholder instead of the code.

**Reviewed for:** Does any form bind a closed set enum to a text input, or render a `<Select.Value>` that can show a raw code? Check the settings and form routes.

### Reserve Tabs for Panels and Use Toggle Buttons for Filters

**ID:** `litespec/packs/svelte/components#reserve-tabs-for-panels-and-use-toggle-buttons-for-filters`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A control MUST use tabs with `variant="line"` only when each trigger governs its own tab panel, and a selection that only filters rows or switches one view MUST render as toggle buttons with `aria-pressed` inside a `role="group"`, never as `role="tab"` elements with no panel.

**Rationale:** Tab semantics promise a panel the reader can move to, so a panel-less tab strands keyboard and screen reader users on a control whose panel never arrives. Toggle buttons state the pressed filter honestly, and real tabs keep their arrow-key panel movement for the screens that actually hold panels.

**Example:** The Claimwick expense list renders its view filter as `aria-pressed` toggle buttons that re-query the list, while its tabbed queue renders `variant="line"` tabs with one content panel per section trigger.

**Reviewed for:** Does any control render `role="tab"` or a tabs list with no governing panel, or render a filter selection as tabs instead of pressed toggles? Check the filter bars and tabbed sections.

### Keep Blocks Free of Module and Route Imports

**ID:** `litespec/packs/svelte/components#keep-blocks-free-of-module-and-route-imports`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A block under `src/lib/components/blocks/**` MUST NOT import `#lib/modules/*` or `src/routes/*`, and MUST reach shared code only through installed primitives, the `cn` utility, the shared table helpers, and per-icon imports.

**Rationale:** A block that imports a module internal or a route couples copied source to one product tree, so the block stops copying cleanly into another frontend and a module rename breaks every screen that copied it. Primitive, utility, and helper imports keep the block movable while the route wires module data into it through props.

**Example:** The Claimwick expense table block imports its primitives, the `cn` helper, and the shared table helpers by relative path, and the expense route passes its rows and labels in as props instead of the block reaching into the spending module.

**Checked by:** `pnpm eslint` fails on a block import from `#lib/modules/*` or `src/routes/*` through `@litespec/block-imports`, and on a `<style>` element in route or block code through `@litespec/no-style-element`.

## Conventions

None.
