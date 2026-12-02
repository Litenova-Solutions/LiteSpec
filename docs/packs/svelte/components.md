# Svelte Web Components

**Stack:** svelte
**Concern:** frontend-ui

Every Svelte screen draws with composites from one shared UI package. This page is for developers who write route and module code in a Svelte frontend. A hand-built element beside the composites splits the product into two looks, and review loses the single list of replacements.

## Concepts

### How Page Code Meets the Shared Package

The registry CLI writes the primitives into one folder that stays untouched by hand. The composites sit beside the primitives in the same shared package and import them. Page code declares layout and interaction through the composites, and each refusal in the table below names the composite to use.

| Refused | Use instead |
|:---|:---|
| `div`, `span` | `Stack`, `Inline`, `Columns`, `Section`, or a page type slot |
| `button` | `Button` from the shared package |
| `a` | `TextLink` or `ButtonLink` |
| `input`, `select`, `textarea` | a field from the shared form library |
| `form` | the shared form component |
| `table` | `DataTable` |
| `img` | the shared image component |

The table above lists every refused element with its replacement. Prose elements stay available for sentences: `p`, `h2`, `h3`, `em`, `strong`, `ul`, `ol`, and `li` carry sentences, not layout or interaction. The page type owns the `h1`, and a drawing outside the composites lives in a visual file instead of a new element.

### How Style and Raw Content Stay Reviewable

Class names merge through the one merge helper the shared package exports. Every merge or variant helper import lives inside that helper. The Claimwick expense status chip toggles its overdue tone with `class:overdue`.

Raw HTML passes through `{@html}`, the one template tag a search finds. Stored rich content renders under its recorded sanitization decision. A visible card, panel, or section title renders as a heading at its level, and the route suite resolves each as a heading.

The route suite checks keyboard reach, visible focus, target size, and status announcements on every route. Visual files draw with semantic theme tokens. Trusted Types in report-only mode comes first, with enforcement once every reported sink passes through the named policy.

### How Logic Leaves Components

Decision, filter, and mapping logic lives in pure `.ts` modules beside the component or under its use-case slice. The component renders through those modules with typed props, derived values, and the four fixed class and style bindings. The Claimwick expense status chip renders a tone computed in a pure module from the expense state, keeping the component to markup and bindings.

## Standards

### Refuse Page Code Violations with ESLint

**ID:** `litespec/packs/svelte/components#refuse-page-code-violations-with-eslint`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Route, module, and `*.visual.svelte` code MUST pass the ESLint `no-restricted-syntax` rules, with each refusal naming the composite to use.

**Rationale:** A refusal without a replacement leaves the author searching the shared package. A refusal that names the composite tells the author the replacement inside the error itself. A visual file keeps the drawing boundary, but its suffix disables no restricted-syntax rule: the file draws through `<svg` or `<canvas` and holds no form or layout element.

**Example:** The Claimwick expense form uses `Button` from the shared package instead of `button`, so the page-code rule passes with no refusal.

**Reviewed for:** Does any refused element, binding, or layout utility show in the consumer's lint output in route, module, or visual-file code? Check the lint output the consumer's configuration produces in CI.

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

### Use the Stack Class and Style Bindings

**ID:** `litespec/packs/svelte/components#use-the-stack-class-and-style-bindings`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A class or style binding MUST use `class`, `class:`, `style`, or `style:`.

**Rationale:** Fixed forms keep styling in one vocabulary. The lint and a reviewer read the same four bindings on every component.

**Example:** The Claimwick expense status chip toggles its overdue tone with `class:overdue`. The binding reads as a class toggle beside the chip markup.

**Reviewed for:** Does every class or style binding use the stated form? Check the component markup.

### Name Visual Files with the Stack Suffix

**ID:** `litespec/packs/svelte/components#name-visual-files-with-the-stack-suffix`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A file that holds a drawing no composite makes MUST end with `.visual.svelte`.

**Rationale:** The suffix marks the one place outside the composites. A search over the suffix finds every custom drawing in one pass.

**Example:** The Claimwick receipt sparkline lives in `ExpenseSparkline.visual.svelte` and contains `<svg`. The suffix tells review that the file draws outside the composites, while the ESLint rules keep form and layout elements out of it.

**Reviewed for:** Does every file holding a custom drawing end with the stated suffix, contain `<svg` or `<canvas`, and hold no form or layout element? Check the component folders and lint output.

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

## Conventions

None.
