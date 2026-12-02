<script lang="ts" generics="Row extends RowData">
  // The settings page of the LiteSpec shared UI package: the title, the
  // facet navigation beside the content on a wide screen and above it as a
  // select on a narrow screen, and one section per setting group. The route
  // passes one facet per sub-route with its sibling facets; each group shows
  // either field groups or a table, never both, with the command that writes
  // it. A column with a cell snippet renders its own cell.
  import type { RowData } from "@tanstack/table-core";
  import type { Column, Command, Field, FieldGroup, Href, Label, LoadState, MoneyValue, StateValue } from "../types";
  import DataTable from "../data/data-table.svelte";
  import Button from "../fields/button.svelte";
  import Select from "../fields/select.svelte";
  import TextLink from "../fields/text-link.svelte";
  import Section from "../layout/section.svelte";
  import Subsection from "../layout/subsection.svelte";
  import DateTime from "../values/date-time.svelte";
  import Money from "../values/money.svelte";
  import StateBadge from "../values/state-badge.svelte";
  import { uiLabels } from "../labels";

  type Facet = {
    key: string;
    label: Label;
    href: Href;
    active: boolean;
  };

  type FieldsGroup = {
    kind: "fields";
    key: string;
    title: Label;
    description?: Label | undefined;
    fields: FieldGroup[];
    command?: Command | undefined;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  type ColumnsGroup<Row> = {
    kind: "columns";
    key: string;
    title: Label;
    description?: Label | undefined;
    columns: Column<Row>[];
    rows: Row[];
    rowKey: (row: Row) => string;
    rowHref?: ((row: Row) => Href) | undefined;
    command?: Command | undefined;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  type SettingsGroup<Row> = FieldsGroup | ColumnsGroup<Row>;

  type Props<Row> = {
    title: Label;
    description?: Label | undefined;
    facet: Label;
    facetsLabel: Label;
    facets: Facet[];
    groups: SettingsGroup<Row>[];
  };

  let { title, description, facet, facetsLabel, facets, groups }: Props<Row> = $props();

  const labels = uiLabels();

  // The address of the facet this sub-route shows, for the mobile select.
  const activeHref = $derived(facets.find((item) => item.active)?.href ?? "");
  const facetId = $props.id();

  function onFacet(href: string | null): void {
    if (href !== null && href !== "") window.location.assign(href);
  }

  // The column types hold a money or state value to its kind; these guards
  // keep a field that breaks the type drawing as plain text.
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

  // The facet rows read as the current one through the shared secondary
  // surface, the same surface the list page presets use.
  const navLinkBase =
    "flex min-h-9 w-full items-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none transition-colors duration-150 motion-reduce:transition-none focus-visible:ring-2 focus-visible:ring-ring";
  const navLinkActive = "bg-secondary text-secondary-foreground";
  const navLinkResting = "text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground";
</script>

{#snippet fieldValue(field: Field)}
  {@const money = moneyOf(field.value)}
  {@const badge = stateOf(field.value)}
  {#if field.as === "money" && money !== null}
    <Money amount={money.amount} currency={money.currency} />
  {:else if field.as === "date" && typeof field.value === "string"}
    <DateTime value={field.value} />
  {:else if field.as === "stateBadge" && badge !== null}
    <StateBadge label={badge.label} tone={badge.tone} />
  {:else if field.as === "link" && typeof field.value === "string" && field.value !== ""}
    <TextLink label={field.label} href={field.value} />
  {:else}
    {textOf(field.value)}
  {/if}
{/snippet}

{#snippet fieldList(fields: Field[])}
  <dl class="grid gap-2">
    {#each fields as field (field.key)}
      <div class="flex items-baseline justify-between gap-4">
        <dt class="text-sm text-muted-foreground">{field.label}</dt>
        <dd class="text-right text-sm tabular-nums">{@render fieldValue(field)}</dd>
      </div>
    {/each}
  </dl>
{/snippet}

<div data-page-type="SettingsPage" class="ui-page-regions mx-auto grid w-full max-w-5xl gap-4">
  <header class="grid gap-4">
    <h1 class="text-2xl font-medium">{title}</h1>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
  </header>
  <div class="lg:hidden">
    <Select
      id={facetId}
      label={facetsLabel}
      value={activeHref}
      options={facets.map((item) => ({ value: item.href, label: item.label }))}
      onSelect={onFacet}
    />
  </div>
  <div class="grid gap-4 lg:grid-cols-4">
    <nav aria-label={facetsLabel} class="hidden self-start lg:sticky lg:top-4 lg:block">
      <ul class="grid gap-1">
        {#each facets as item (item.key)}
          <li>
            <a
              href={item.href}
              aria-current={item.active ? "page" : undefined}
              class="{navLinkBase} {item.active ? navLinkActive : navLinkResting}"
            >
              {item.label}
            </a>
          </li>
        {/each}
      </ul>
    </nav>
    <div class="grid content-start gap-4 lg:col-span-3">
      <h2 class="text-lg font-medium">{facet}</h2>
      {#each groups as group (group.key)}
        <Section heading={group.title} description={group.description} action={group.command}>
          {#if group.state === "loading"}
            <p role="status" class="py-6 text-sm text-muted-foreground">{labels.loading}</p>
          {:else if group.state === "error"}
            <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
              <p role="alert" class="text-sm text-muted-foreground">{group.errorText}</p>
              {#if group.onRetry}
                <Button label={labels.retry} onSelect={group.onRetry} tone="secondary" />
              {/if}
            </div>
          {:else if group.kind === "fields"}
            {#if group.fields.length === 1 && group.fields[0] !== undefined}
              {@render fieldList(group.fields[0].fields)}
            {:else}
              {#each group.fields as fieldGroup (fieldGroup.title)}
                <Subsection title={fieldGroup.title}>
                  {@render fieldList(fieldGroup.fields)}
                </Subsection>
              {/each}
            {/if}
          {:else}
            <DataTable
              caption={group.title}
              columns={group.columns}
              rows={group.rows}
              rowKey={group.rowKey}
              rowHref={group.rowHref}
            />
          {/if}
        </Section>
      {/each}
    </div>
  </div>
</div>
