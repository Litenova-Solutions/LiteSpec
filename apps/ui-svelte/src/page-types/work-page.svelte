<script lang="ts">
  // The work page type of the LiteSpec shared UI package: the header, the
  // context pane with the surrounding facts, and the decision pane with the
  // route-backed mode tabs and the one active mode body below them. The route
  // passes one work region per prop; it never passes layout. A mode tab is an
  // address the route serves, so the strip reads the active mode from the
  // route and never keeps a selection of its own. A field with a value
  // outside its kind draws as plain text.
  import type { Snippet } from "svelte";
  import type { Command, Field, FieldGroup, Href, Label, LoadState, MoneyValue, StateValue } from "../types";
  import ActionBar from "../layout/action-bar.svelte";
  import Section from "../layout/section.svelte";
  import Subsection from "../layout/subsection.svelte";
  import Button from "../fields/button.svelte";
  import TextLink from "../fields/text-link.svelte";
  import DateTime from "../values/date-time.svelte";
  import Money from "../values/money.svelte";
  import StateBadge from "../values/state-badge.svelte";
  import { uiLabels } from "../labels";

  type WorkDocument = {
    title: Label;
    href: Href;
    openLabel: Label;
  };

  type WorkContext = {
    title: Label;
    document?: WorkDocument | undefined;
    groups?: FieldGroup[] | undefined;
  };

  type WorkMode = {
    key: string;
    label: Label;
    href: Href;
    commands: Command[];
  };

  type Props = {
    title: Label;
    description?: Label | undefined;
    context?: WorkContext | undefined;
    modes: WorkMode[];
    activeMode?: string | undefined;
    contextBody?: Snippet | undefined;
    modeBody?: Snippet<[string]> | undefined;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let {
    title,
    description,
    context,
    modes,
    activeMode,
    contextBody,
    modeBody,
    state: loadState,
    errorText,
    onRetry,
  }: Props = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();

  // The active tab follows the route while the page keeps one layout, so one
  // branch body renders at a time on the same workbench.
  const activeKey = $derived(activeMode ?? modes[0]?.key ?? "");
  const active = $derived(modes.find((mode) => mode.key === activeKey));

  const contextGroups = $derived(context?.groups ?? []);

  // The guards keep a field that breaks its kind drawing as plain text.
  function moneyOf(value: unknown): MoneyValue | null {
    if (typeof value !== "object" || value === null) return null;
    if (!("amount" in value) || !("currency" in value)) return null;
    const { amount, currency } = value;
    return typeof amount === "string" && typeof currency === "string" ? { amount, currency } : null;
  }

  function stateOf(value: unknown): StateValue | null {
    if (typeof value !== "object" || value === null) return null;
    if (!("label" in value) || !("tone" in value)) return null;
    const { label, tone } = value;
    if (typeof label !== "string") return null;
    if (tone === "info" || tone === "positive" || tone === "caution" || tone === "destructive") return { label, tone };
    return null;
  }

  function textOf(value: unknown): string {
    if (typeof value === "string") return value;
    if (typeof value === "number" || typeof value === "boolean") return String(value);
    return "";
  }
</script>

{#snippet fieldList(fields: Field[])}
  <dl class="grid gap-2">
    {#each fields as field (field.key)}
      {@const money = moneyOf(field.value)}
      {@const badge = stateOf(field.value)}
      <div class="flex items-baseline justify-between gap-4">
        <dt class="text-sm text-muted-foreground">{field.label}</dt>
        <dd class="text-right text-sm tabular-nums">
          {#if field.as === "money" && money !== null}
            <Money amount={money.amount} currency={money.currency} />
          {:else if field.as === "date" && typeof field.value === "string"}
            <DateTime value={field.value} />
          {:else if field.as === "stateBadge" && badge !== null}
            <StateBadge label={badge.label} tone={badge.tone} />
          {:else if field.as === "link" && typeof field.value === "string"}
            <TextLink label={field.value} href={field.value} />
          {:else}
            {textOf(field.value)}
          {/if}
        </dd>
      </div>
    {/each}
  </dl>
{/snippet}

<div data-page-type="WorkPage" class="ui-page-regions mx-auto grid w-full max-w-7xl gap-4">
  <header class="grid gap-4">
    <h1 class="text-2xl font-medium">{title}</h1>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
  </header>
  {#if loadState === "loading"}
    <p role="status" class="py-6 text-sm text-muted-foreground">{labels.loading}</p>
  {:else if loadState === "error"}
    <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
      <p role="alert" class="text-sm text-muted-foreground">{errorText}</p>
      {#if onRetry}
        <Button label={labels.retry} onSelect={onRetry} tone="secondary" />
      {/if}
    </div>
  {:else}
    <div class="grid items-start gap-4 lg:grid-cols-2">
      <div class="grid content-start gap-4">
        {#if context !== undefined}
          <Section heading={context.title}>
            {#if contextBody}
              {@render contextBody()}
            {:else}
              {#if context.document !== undefined}
                <TextLink label={context.document.openLabel} href={context.document.href} />
              {/if}
              {#if contextGroups.length === 1 && contextGroups[0] !== undefined}
                {@render fieldList(contextGroups[0].fields)}
              {:else}
                {#each contextGroups as group (group.title)}
                  <Subsection title={group.title}>
                    {@render fieldList(group.fields)}
                  </Subsection>
                {/each}
              {/if}
            {/if}
          </Section>
        {/if}
      </div>
      <div class="grid content-start gap-4">
        {#if modes.length > 0}
          <nav aria-label={title} class="flex flex-wrap items-center gap-2">
            {#each modes as mode (mode.key)}
              <a
                href={mode.href}
                aria-current={mode.key === activeKey ? "page" : undefined}
                class="inline-flex h-8 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring {mode.key === activeKey
                  ? "bg-secondary text-secondary-foreground"
                  : "text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground"}"
              >
                {mode.label}
              </a>
            {/each}
          </nav>
        {/if}
        {#if active !== undefined}
          <Section heading={active.label}>
            {#if modeBody}
              {@render modeBody(active.key)}
            {/if}
            {#if active.commands.length > 0}
              <ActionBar>
                {#each active.commands as command (command.label)}
                  <Button
                    label={command.label}
                    href={command.href}
                    onSelect={command.onSelect}
                    tone={command.tone ?? "secondary"}
                    disabled={command.disabled ?? false}
                  />
                {/each}
              </ActionBar>
            {/if}
          </Section>
        {/if}
      </div>
    </div>
  {/if}
</div>
