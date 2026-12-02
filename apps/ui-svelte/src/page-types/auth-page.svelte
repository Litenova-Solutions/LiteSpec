<script lang="ts">
  // The auth page type of the LiteSpec shared UI package: the sign-in frame
  // with the access asked for and the allow and deny commands. The route
  // passes one auth region per prop; it never passes layout. A field with a
  // value outside its kind draws as plain text.
  import type { Command, Field, Label, LoadState, MoneyValue, StateValue } from "../types";
  import ActionBar from "../layout/action-bar.svelte";
  import Button from "../fields/button.svelte";
  import TextLink from "../fields/text-link.svelte";
  import DateTime from "../values/date-time.svelte";
  import Money from "../values/money.svelte";
  import StateBadge from "../values/state-badge.svelte";
  import { uiLabels } from "../labels";

  type Props = {
    title: Label;
    description?: Label | undefined;
    details?: Field[] | undefined;
    commands?: Command[] | undefined;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let {
    title,
    description,
    details,
    commands,
    state: loadState,
    errorText,
    onRetry,
  }: Props = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();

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

<div data-page-type="AuthPage" class="ui-page-regions mx-auto grid w-full max-w-3xl px-4 py-8">
  <section aria-label={title} class="grid gap-4 rounded-md border border-border bg-card p-6">
    <h1 class="text-2xl font-medium">{title}</h1>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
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
      {#if details !== undefined && details.length > 0}
        {@render fieldList(details)}
      {/if}
      {#if commands !== undefined && commands.length > 0}
        <ActionBar>
          {#each commands as command (command.label)}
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
    {/if}
  </section>
</div>
