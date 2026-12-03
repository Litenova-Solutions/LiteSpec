<script lang="ts">
  // The combobox of the LiteSpec shared UI package: the searchable choice of
  // one Claimwick option such as the payer of an expense. Typing narrows the
  // translated options; choosing one reports its value and clears the search.
  // An option names a group label to draw under that group heading, in the
  // order given, while typing still filters across the groups.
  import type { Label } from "../types";

  type Option = { value: string; label: Label; group?: Label | undefined };

  type Section = { name: Label | undefined; options: Option[] };

  type Props = {
    id: string;
    label: Label;
    value: string | null;
    options: Option[];
    onSelect: (value: string | null) => void;
    searchPlaceholder: Label;
    empty: Label;
    clearLabel?: Label | undefined;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
  };

  let {
    id,
    label,
    value,
    options,
    onSelect,
    searchPlaceholder,
    empty,
    clearLabel,
    hint,
    error,
    disabled = false,
    required = false,
  }: Props = $props();

  let query = $state("");
  let open = $state(false);

  const matches = $derived(
    options.filter((option) => option.label.toLowerCase().includes(query.trim().toLowerCase())),
  );

  // Groups follow the order the options name them in, and the options of one
  // group keep the order given; options without a group draw with no heading
  // in the position they appear in.
  const sections = $derived.by<Section[]>(() => {
    const ordered: Section[] = [];
    const byName = new Map<string, Section>();
    for (const option of matches) {
      if (option.group === undefined) {
        const loose = ordered.find((section) => section.name === undefined);
        if (loose === undefined) {
          ordered.push({ name: undefined, options: [option] });
        } else {
          loose.options.push(option);
        }
        continue;
      }
      const named = byName.get(option.group);
      if (named === undefined) {
        const section: Section = { name: option.group, options: [option] };
        byName.set(option.group, section);
        ordered.push(section);
      } else {
        named.options.push(option);
      }
    }
    return ordered;
  });

  const selectedLabel = $derived(options.find((option) => option.value === value)?.label);

  function choose(next: string | null): void {
    onSelect(next);
    query = "";
    open = false;
  }
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="font-medium">{label}</label>
  {#if selectedLabel !== undefined}
    <p class="text-sm text-muted-foreground">{selectedLabel}</p>
  {/if}
  <input
    {id}
    type="search"
    role="combobox"
    aria-expanded={open}
    aria-controls="{id}-options"
    {disabled}
    {required}
    placeholder={searchPlaceholder}
    value={query}
    oninput={(event) => {
      query = event.currentTarget.value;
      open = true;
    }}
    onfocus={() => {
      open = true;
    }}
    onkeydown={(event) => {
      if (event.key === "Escape") open = false;
    }}
    class="h-9 w-full rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
  />
  {#snippet optionButton(option: Option)}
    <button
      type="button"
      role="option"
      aria-selected={option.value === value}
      onclick={() => choose(option.value)}
      class="inline-flex h-8 items-center justify-start gap-2 rounded-md px-4 py-2 text-left text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring {option.value === value
        ? 'bg-secondary text-secondary-foreground'
        : 'text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground'}"
    >
      {option.label}
    </button>
  {/snippet}

  {#if open && !disabled}
    <div id="{id}-options" role="listbox" class="grid gap-1 rounded-md border border-input bg-background px-4 py-2">
      {#if matches.length === 0}
        <p class="py-2 text-sm text-muted-foreground">{empty}</p>
      {:else}
        {#each sections as section (section.name ?? "")}
          {#if section.name === undefined}
            {#each section.options as option (option.value)}
              {@render optionButton(option)}
            {/each}
          {:else}
            <div role="group" aria-label={section.name} class="grid gap-1">
              <p role="presentation" class="px-4 pt-1 text-xs font-medium text-muted-foreground">{section.name}</p>
              {#each section.options as option (option.value)}
                {@render optionButton(option)}
              {/each}
            </div>
          {/if}
        {/each}
      {/if}
    </div>
  {/if}
  {#if clearLabel !== undefined && value !== null}
    <button
      type="button"
      onclick={() => choose(null)}
      class="inline-flex h-8 w-fit items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium text-muted-foreground outline-none hover:bg-secondary/80 hover:text-secondary-foreground focus-visible:ring-2 focus-visible:ring-ring"
    >
      {clearLabel}
    </button>
  {/if}
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
