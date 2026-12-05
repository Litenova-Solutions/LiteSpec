<script lang="ts">
  // The record page type of the LiteSpec shared UI package: the title with
  // its state badge, the commands the active mode allows, the carried
  // document in a column of equal width beside the facts, and the tab strip
  // or the flat sections with the lines and the aside below. The route passes
  // one record region per prop; it never passes layout. A field with a cell
  // snippet renders that snippet with the record, and a field with a value
  // outside its kind draws as plain text.
  import type {
    Command,
    Field,
    FieldGroup,
    FileUpload,
    Href,
    Label,
    LoadState,
    MoneyValue,
    StateValue,
  } from "../types";
  import { stateValueOf } from "../values/state-value";
  import ActionBar from "../layout/action-bar.svelte";
  import MetricGrid from "../layout/metric-grid.svelte";
  import Section from "../layout/section.svelte";
  import Subsection from "../layout/subsection.svelte";
  import Button from "../fields/button.svelte";
  import FileField from "../fields/file-field.svelte";
  import TextLink from "../fields/text-link.svelte";
  import DateTime from "../values/date-time.svelte";
  import Money from "../values/money.svelte";
  import StateBadge from "../values/state-badge.svelte";
  import { uiLabels } from "../labels";

  type Mode = {
    key: string;
    label: Label;
    commands: Command[];
  };

  type Tab = {
    key: string;
    label: Label;
    href: Href;
    groups: FieldGroup[];
  };

  type Document = {
    title: Label;
    href: Href;
    openLabel: Label;
  };

  type Metric = {
    key: string;
    label: Label;
    value: Label | MoneyValue;
  };

  type LineRow = FieldGroup & {
    href?: Href | undefined;
  };

  type LineBlock = {
    key: string;
    title: Label;
    rows: LineRow[];
  };

  type Props = {
    title: Label;
    recordState?: StateValue | undefined;
    metrics?: Metric[] | undefined;
    commands?: Command[] | undefined;
    uploads?: FileUpload[] | undefined;
    exports?: Command[] | undefined;
    modes?: Mode[] | undefined;
    activeMode?: string | undefined;
    document?: Document | undefined;
    tabs?: Tab[] | undefined;
    activeTab?: string | undefined;
    sections?: FieldGroup[] | undefined;
    lines?: LineBlock[] | undefined;
    aside?: FieldGroup[] | undefined;
    fullWidthMain?: boolean | undefined;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let {
    title,
    recordState,
    metrics,
    commands,
    uploads,
    exports: exportCommands,
    modes,
    activeMode,
    document,
    tabs,
    activeTab,
    sections,
    lines,
    aside,
    fullWidthMain,
    state: loadState,
    errorText,
    onRetry,
  }: Props = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();

  // The commands follow the active mode while the page keeps one layout, so a
  // record in another mode offers other commands on the same page.
  const visibleCommands = $derived(modes?.find((mode) => mode.key === activeMode)?.commands ?? commands);

  // A tab is an address the route serves, so the strip reads the active tab
  // from the route and never keeps a selection of its own.
  const activeTabKey = $derived(activeTab ?? tabs?.[0]?.key);
  const tabGroups = $derived(tabs?.find((tab) => tab.key === activeTabKey)?.groups ?? []);

  // Tabs and sections never appear together. The tab strip wins when the
  // route passes it, and the flat sections show otherwise.
  const contentGroups = $derived(tabs !== undefined && tabs.length > 0 ? tabGroups : (sections ?? []));

  // The guards keep a field that breaks its kind drawing as plain text.
  function moneyOf(value: unknown): MoneyValue | null {
    if (typeof value !== "object" || value === null) return null;
    if (!("amount" in value) || !("currency" in value)) return null;
    const { amount, currency } = value;
    return typeof amount === "string" && typeof currency === "string" ? { amount, currency } : null;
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
      {@const badge = stateValueOf(field.value)}
      <div class="flex items-baseline justify-between gap-4">
        <dt class="text-sm text-muted-foreground">{field.label}</dt>
        <dd class="text-right text-sm tabular-nums">
          {#if field.cell}
            {@render field.cell()}
          {:else if field.as === "money" && money !== null}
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

<div data-page-type="RecordPage" class="ui-page-regions grid w-full">
  <header class="grid gap-4">
    <div class="flex flex-wrap items-center justify-between gap-2">
      <div class="flex flex-wrap items-center gap-2">
        <h1 class="text-2xl font-medium">{title}</h1>
        {#if recordState !== undefined}
          <StateBadge label={recordState.label} tone={recordState.tone} />
        {/if}
      </div>
      {#if (visibleCommands !== undefined && visibleCommands.length > 0) || (uploads !== undefined && uploads.length > 0) || (exportCommands !== undefined && exportCommands.length > 0)}
        <ActionBar>
          {#each visibleCommands ?? [] as command}
            <Button
              label={command.label}
              href={command.href}
              onSelect={command.onSelect}
              tone={command.tone ?? "secondary"}
              disabled={command.disabled ?? false}
            />
          {/each}
          {#each exportCommands ?? [] as exportCommand}
            <Button
              label={exportCommand.label}
              href={exportCommand.href}
              onSelect={exportCommand.onSelect}
              tone={exportCommand.tone ?? "secondary"}
              disabled={exportCommand.disabled ?? false}
            />
          {/each}
        </ActionBar>
        {#each uploads ?? [] as upload, index}
          <FileField
            id={`record-upload-${index}`}
            label={upload.label}
            dropPrompt={upload.dropPrompt}
            chosenLabel={upload.chosenLabel}
            onFiles={upload.onFiles}
            accept={upload.accept}
            multiple={upload.multiple ?? false}
            error={upload.error}
            disabled={upload.disabled ?? false}
          />
          <Button
            label={upload.label}
            onSelect={upload.onSend}
            tone="secondary"
            disabled={upload.disabled ?? false}
            pending={upload.pending ?? false}
          />
        {/each}
      {/if}
    </div>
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
    {#if metrics !== undefined && metrics.length > 0}
      <MetricGrid items={metrics} />
    {/if}
    <div class="grid items-start gap-4 {document !== undefined && fullWidthMain !== true ? "md:grid-cols-2" : ""}">
      {#if document !== undefined}
        <div class="grid content-start gap-4 self-start md:sticky md:top-4">
          <Section heading={document.title}>
            <TextLink label={document.openLabel} href={document.href} />
          </Section>
        </div>
      {/if}
      <div class="grid content-start gap-4">
        {#if tabs !== undefined && tabs.length > 0}
          <nav aria-label={title} class="flex flex-wrap items-center gap-2">
            {#each tabs as tab (tab.key)}
              <a
                href={tab.href}
                aria-current={tab.key === activeTabKey ? "page" : undefined}
                class="inline-flex h-8 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring {tab.key === activeTabKey
                  ? "bg-secondary text-secondary-foreground"
                  : "text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground"}"
              >
                {tab.label}
              </a>
            {/each}
          </nav>
        {/if}
        {#each contentGroups as group (group.title)}
          <Section heading={group.title}>
            {@render fieldList(group.fields)}
          </Section>
        {/each}
        {#each lines ?? [] as block (block.key)}
          <Section heading={block.title}>
            {#each block.rows as row (row.title)}
              <Subsection title={row.title} href={row.href}>
                {@render fieldList(row.fields)}
              </Subsection>
            {/each}
          </Section>
        {/each}
      </div>
    </div>
    {#if aside !== undefined && aside.length > 0}
      {#each aside as group (group.title)}
        <Section heading={group.title}>
          {@render fieldList(group.fields)}
        </Section>
      {/each}
    {/if}
  {/if}
</div>
