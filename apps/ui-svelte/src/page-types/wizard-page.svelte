<script lang="ts">
  // The wizard page type of the LiteSpec shared UI package: the numbered
  // stepper, one step of sections with its inputs on the field grid, and the
  // closing review with its non-editable summary, moving one step at a time.
  // The route passes one wizard region per prop; it never passes layout. An
  // unfinished wizard stays in the load state until its record arrives.
  import type { Command, Field, FieldGroup, FieldSpan, Label, LoadState, MoneyValue, StateValue } from "../types";
  import ActionBar from "../layout/action-bar.svelte";
  import FieldCell from "../layout/field-cell.svelte";
  import FieldGrid from "../layout/field-grid.svelte";
  import Section from "../layout/section.svelte";
  import Subsection from "../layout/subsection.svelte";
  import Steps from "../feedback/steps.svelte";
  import Button from "../fields/button.svelte";
  import Checkbox from "../fields/checkbox.svelte";
  import Combobox from "../fields/combobox.svelte";
  import DateField from "../fields/date-field.svelte";
  import MoneyField from "../fields/money-field.svelte";
  import RadioGroup from "../fields/radio-group.svelte";
  import SegmentedControl from "../fields/segmented-control.svelte";
  import Select from "../fields/select.svelte";
  import Switch from "../fields/switch.svelte";
  import TextField from "../fields/text-field.svelte";
  import Textarea from "../fields/textarea.svelte";
  import DateTime from "../values/date-time.svelte";
  import Money from "../values/money.svelte";
  import StateBadge from "../values/state-badge.svelte";
  import TextLink from "../fields/text-link.svelte";
  import { uiLabels } from "../labels";

  // One input of a wizard step. The kind names the field component that
  // draws it, and the route passes the value with its translated label, hint,
  // and error. A group holds at most 6 fields.
  type FormFieldBase = {
    id: string;
    label: Label;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
    span?: FieldSpan | undefined;
  };

  type FormField =
    | (FormFieldBase & {
        kind: "text";
        value: string;
        onInput: (value: string) => void;
        placeholder?: Label | undefined;
        type?: "text" | "email" | "tel" | "url" | undefined;
      })
    | (FormFieldBase & {
        kind: "textarea";
        value: string;
        onInput: (value: string) => void;
        placeholder?: Label | undefined;
        rows?: number | undefined;
      })
    | (FormFieldBase & {
        kind: "money";
        currency: Label;
        value: string;
        onInput: (value: string) => void;
        placeholder?: Label | undefined;
      })
    | (FormFieldBase & {
        kind: "date";
        value: string;
        onInput: (value: string) => void;
        min?: string | undefined;
        max?: string | undefined;
      })
    | (FormFieldBase & {
        kind: "select";
        value: string | null;
        options: { value: string; label: Label }[];
        onSelect: (value: string | null) => void;
      })
    | (FormFieldBase & {
        kind: "combobox";
        value: string | null;
        options: { value: string; label: Label }[];
        onSelect: (value: string | null) => void;
        searchPlaceholder: Label;
        empty: Label;
        clearLabel?: Label | undefined;
      })
    | (FormFieldBase & { kind: "checkbox"; checked: boolean; onChange: (checked: boolean) => void })
    | (FormFieldBase & { kind: "switch"; checked: boolean; onChange: (checked: boolean) => void })
    | (FormFieldBase & {
        kind: "radio";
        value: string | null;
        options: { value: string; label: Label }[];
        onSelect: (value: string) => void;
      })
    | (FormFieldBase & {
        kind: "segmented";
        value: string;
        options: { value: string; label: Label }[];
        onSelect: (value: string) => void;
      });

  type FormSection = {
    title: Label;
    description?: Label | undefined;
    fields: FormField[];
  };

  // One named step of the wizard, with the field groups of the command the
  // step shows. The closing review is not a step: the component appends it
  // after the last named step.
  type WizardStep = {
    key: string;
    label: Label;
    sections: FormSection[];
  };

  type Props = {
    title: Label;
    description?: Label | undefined;
    stepsLabel: Label;
    steps: WizardStep[];
    backLabel: Label;
    continueLabel: Label;
    reviewLabel: Label;
    review: Label;
    summary: FieldGroup[];
    command: Command;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let {
    title,
    description,
    stepsLabel,
    steps,
    backLabel,
    continueLabel,
    reviewLabel,
    review,
    summary,
    command,
    state: loadState,
    errorText,
    onRetry,
  }: Props = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();
  const stepperId = $props.id();

  // The open position moves one step at a time: each named step in order,
  // then the closing review. The stepper offers no addresses, so a position
  // is reached only through Back and Continue.
  let position = $state(0);
  const last = $derived(steps.length);
  const open = $derived(Math.min(Math.max(position, 0), last));
  const onReview = $derived(open === last);

  const reviewKey = $derived(`${stepperId}-review`);
  const entries = $derived([
    ...steps.map((step) => ({ key: step.key, label: step.label })),
    { key: reviewKey, label: reviewLabel },
  ]);
  const current = $derived(entries[open]?.key ?? reviewKey);

  function handleSubmit(event: SubmitEvent): void {
    event.preventDefault();
    if (onReview) command.onSelect?.();
    else position = Math.min(open + 1, last);
  }

  function goBack(): void {
    position = Math.max(open - 1, 0);
  }

  // The guards keep a summary field that breaks its kind drawing as plain
  // text.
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

<div data-page-type="WizardPage" class="ui-page-regions mx-auto grid w-full max-w-3xl">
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
    <Steps steps={entries} current={current} label={stepsLabel} />
    {#if onReview}
      <Section heading={reviewLabel}>
        <p class="text-sm text-muted-foreground">{review}</p>
        {#each summary as group (group.title)}
          <Subsection title={group.title}>
            {@render fieldList(group.fields)}
          </Subsection>
        {/each}
      </Section>
    {:else}
      {@const step = steps[open]}
      {#if step !== undefined}
        {#each step.sections as section (section.title)}
          <Section heading={section.title} description={section.description}>
            <FieldGrid>
              {#each section.fields as field (field.id)}
                <FieldCell span={field.span}>
                  {#if field.kind === "text"}
                    <TextField
                      id={field.id}
                      label={field.label}
                      value={field.value}
                      onInput={field.onInput}
                      placeholder={field.placeholder}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                      required={field.required ?? false}
                      type={field.type ?? "text"}
                    />
                  {:else if field.kind === "textarea"}
                    <Textarea
                      id={field.id}
                      label={field.label}
                      value={field.value}
                      onInput={field.onInput}
                      placeholder={field.placeholder}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                      required={field.required ?? false}
                      rows={field.rows ?? 3}
                    />
                  {:else if field.kind === "money"}
                    <MoneyField
                      id={field.id}
                      label={field.label}
                      currency={field.currency}
                      value={field.value}
                      onInput={field.onInput}
                      placeholder={field.placeholder}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                      required={field.required ?? false}
                    />
                  {:else if field.kind === "date"}
                    <DateField
                      id={field.id}
                      label={field.label}
                      value={field.value}
                      onInput={field.onInput}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                      required={field.required ?? false}
                      min={field.min}
                      max={field.max}
                    />
                  {:else if field.kind === "select"}
                    <Select
                      id={field.id}
                      label={field.label}
                      value={field.value}
                      options={field.options}
                      onSelect={field.onSelect}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                      required={field.required ?? false}
                    />
                  {:else if field.kind === "combobox"}
                    <Combobox
                      id={field.id}
                      label={field.label}
                      value={field.value}
                      options={field.options}
                      onSelect={field.onSelect}
                      searchPlaceholder={field.searchPlaceholder}
                      empty={field.empty}
                      clearLabel={field.clearLabel}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                      required={field.required ?? false}
                    />
                  {:else if field.kind === "checkbox"}
                    <Checkbox
                      id={field.id}
                      label={field.label}
                      checked={field.checked}
                      onChange={field.onChange}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                      required={field.required ?? false}
                    />
                  {:else if field.kind === "switch"}
                    <Switch
                      id={field.id}
                      label={field.label}
                      checked={field.checked}
                      onChange={field.onChange}
                      hint={field.hint}
                      disabled={field.disabled ?? false}
                    />
                  {:else if field.kind === "radio"}
                    <RadioGroup
                      label={field.label}
                      name={field.id}
                      value={field.value}
                      options={field.options}
                      onSelect={field.onSelect}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                    />
                  {:else}
                    <SegmentedControl
                      label={field.label}
                      name={field.id}
                      value={field.value}
                      options={field.options}
                      onSelect={field.onSelect}
                      hint={field.hint}
                      error={field.error}
                      disabled={field.disabled ?? false}
                    />
                  {/if}
                </FieldCell>
              {/each}
            </FieldGrid>
          </Section>
        {/each}
      {/if}
    {/if}
    <form onsubmit={handleSubmit} class="grid gap-4">
      <ActionBar>
        {#if open > 0}
          <Button label={backLabel} onSelect={goBack} tone="secondary" />
        {/if}
        {#if onReview}
          <Button
            label={command.label}
            href={command.href}
            onSelect={command.onSelect}
            type="submit"
            tone={command.tone ?? "primary"}
            disabled={command.disabled ?? false}
          />
        {:else}
          <Button label={continueLabel} type="submit" tone="primary" />
        {/if}
      </ActionBar>
    </form>
  {/if}
</div>
