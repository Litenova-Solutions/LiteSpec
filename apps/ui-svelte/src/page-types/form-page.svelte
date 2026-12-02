<script lang="ts">
  // The form page type of the LiteSpec shared UI package: the header, the
  // section cards with their inputs on the field grid, the repeated
  // collection lines, and the footer action bar with submit plus cancel. The
  // route passes one form region per prop; it never passes layout. An edit
  // form stays in the load state until its record arrives.
  import type { Command, FieldSpan, Href, Label, LoadState } from "../types";
  import ActionBar from "../layout/action-bar.svelte";
  import FieldCell from "../layout/field-cell.svelte";
  import FieldGrid from "../layout/field-grid.svelte";
  import Section from "../layout/section.svelte";
  import LinesEditor from "../data/lines-editor.svelte";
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
  import { uiLabels } from "../labels";

  // One input of a form section. The kind names the field component that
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

  // One input column of the repeated collection lines. A line row holds one
  // string per column key, and the route updates, adds, and removes rows.
  type FormLineColumn =
    | { key: string; label: Label; kind: "text"; placeholder?: Label | undefined }
    | { key: string; label: Label; kind: "money"; currency: Label; placeholder?: Label | undefined }
    | { key: string; label: Label; kind: "date"; min?: string | undefined; max?: string | undefined }
    | {
        key: string;
        label: Label;
        kind: "select";
        options: { value: string; label: Label }[];
      };

  type FormLines = {
    title: Label;
    description?: Label | undefined;
    columns: FormLineColumn[];
    rows: Record<string, string | null>[];
    addLabel: Label;
    removeLabel: Label;
    onAdd: () => void;
    onRemove: (index: number) => void;
    onInput: (index: number, key: string, value: string | null) => void;
  };

  // The other kinds the same form can submit, such as a periodical beside a
  // book. The page's own command is the base kind; each of the 1 to 3
  // variants names its own command and sections, and the lines of the base
  // command show only while it is picked. The value is null while the base
  // kind is picked.
  type FormVariants = {
    label: Label;
    baseLabel: Label;
    options: { value: string; label: Label; command: Command; sections: FormSection[] }[];
    value: string | null;
    onSelect: (value: string | null) => void;
  };

  type Props = {
    title: Label;
    description?: Label | undefined;
    command: Command;
    cancelTo: { label: Label; href: Href };
    sections: FormSection[];
    lines?: FormLines | undefined;
    variants?: FormVariants | undefined;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let {
    title,
    description,
    command,
    cancelTo,
    sections,
    lines,
    variants,
    state: loadState,
    errorText,
    onRetry,
  }: Props = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();
  const baseKind = "base";
  const variantId = $props.id();

  const picked = $derived(
    variants === undefined || variants.value === null
      ? undefined
      : variants.options.find((option) => option.value === variants.value),
  );
  const activeCommand = $derived(picked?.command ?? command);
  const activeSections = $derived(picked?.sections ?? sections);
  const kindOptions = $derived(
    variants === undefined
      ? []
      : [
          { value: baseKind, label: variants.baseLabel },
          ...variants.options.map((option) => ({ value: option.value, label: option.label })),
        ],
  );

  function pickKind(value: string): void {
    variants?.onSelect(value === baseKind ? null : value);
  }

  function submit(event: SubmitEvent): void {
    event.preventDefault();
    activeCommand.onSelect?.();
  }

  function lineText(row: Record<string, string | null>, key: string): string {
    return row[key] ?? "";
  }

  function lineSelection(row: Record<string, string | null>, key: string): string | null {
    return row[key] ?? null;
  }
</script>

<div data-page-type="FormPage" class="ui-page-regions mx-auto grid w-full max-w-3xl">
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
    <form onsubmit={submit} class="grid gap-4">
      {#if variants !== undefined}
        <SegmentedControl
          label={variants.label}
          name="kind-{variantId}"
          value={variants.value ?? baseKind}
          options={kindOptions}
          onSelect={pickKind}
        />
      {/if}
      {#each activeSections as section (section.title)}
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
      {#if lines !== undefined && picked === undefined}
        <LinesEditor
          title={lines.title}
          description={lines.description}
          lines={lines.rows}
          addLabel={lines.addLabel}
          removeLabel={lines.removeLabel}
          onAdd={lines.onAdd}
          onRemove={lines.onRemove}
        >
          {#snippet editor(row, index)}
            {#each lines.columns as column (column.key)}
              {#if column.kind === "text"}
                <TextField
                  id="line-{index}-{column.key}"
                  label={column.label}
                  value={lineText(row, column.key)}
                  onInput={(value) => lines.onInput(index, column.key, value)}
                  placeholder={column.placeholder}
                />
              {:else if column.kind === "money"}
                <MoneyField
                  id="line-{index}-{column.key}"
                  label={column.label}
                  currency={column.currency}
                  value={lineText(row, column.key)}
                  onInput={(value) => lines.onInput(index, column.key, value)}
                  placeholder={column.placeholder}
                />
              {:else if column.kind === "date"}
                <DateField
                  id="line-{index}-{column.key}"
                  label={column.label}
                  value={lineText(row, column.key)}
                  onInput={(value) => lines.onInput(index, column.key, value)}
                  min={column.min}
                  max={column.max}
                />
              {:else}
                <Select
                  id="line-{index}-{column.key}"
                  label={column.label}
                  value={lineSelection(row, column.key)}
                  options={column.options}
                  onSelect={(value) => lines.onInput(index, column.key, value)}
                />
              {/if}
            {/each}
          {/snippet}
        </LinesEditor>
      {/if}
      <ActionBar>
        <Button
          label={activeCommand.label}
          href={activeCommand.href}
          type="submit"
          tone={activeCommand.tone ?? "primary"}
          disabled={activeCommand.disabled ?? false}
        />
        <Button label={cancelTo.label} href={cancelTo.href} tone="secondary" />
      </ActionBar>
    </form>
  {/if}
</div>
