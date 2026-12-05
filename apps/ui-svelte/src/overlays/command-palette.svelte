<script lang="ts" module>
  // The item and group shapes the command palette reads: one address or
  // selection per command, gathered under an optional area heading. The route
  // passes them; the palette only filters and renders.
  import type { Href, Label } from "../types";

  export type PaletteItem = {
    value: string;
    label: Label;
    href?: Href | undefined;
    onSelect?: (() => void) | undefined;
    keywords?: string[] | undefined;
    disabled?: boolean | undefined;
  };

  export type PaletteGroup = {
    heading?: Label | undefined;
    items: PaletteItem[];
  };
</script>

<script lang="ts">
  // The command palette of the LiteSpec shared UI package: one search over
  // the workspace commands, grouped by area. The route passes the groups and
  // holds the query; filtering and keyboard movement stay upstream with the
  // bits-ui command inside a bits-ui dialog, so Escape and dismissal match
  // every other overlay.
  import { Command as CommandPrimitive, Dialog as DialogPrimitive } from "bits-ui";
  import SearchIcon from "@lucide/svelte/icons/search";
  import { uiLabels } from "../labels";

  type Props = {
    open: boolean;
    onOpenChange?: ((open: boolean) => void) | undefined;
    query?: string | undefined;
    onQuery?: ((query: string) => void) | undefined;
    groups: PaletteGroup[];
  };

  let { open, onOpenChange, query = $bindable(""), onQuery, groups }: Props = $props();

  const labels = uiLabels();

  function handleOpenChange(value: boolean): void {
    onOpenChange?.(value);
  }

  function choose(item: PaletteItem): void {
    item.onSelect?.();
    onOpenChange?.(false);
  }
</script>

<DialogPrimitive.Root {open} onOpenChange={handleOpenChange}>
  <DialogPrimitive.Portal>
    <DialogPrimitive.Overlay class="fixed inset-0 z-50 bg-black/50" />
    <DialogPrimitive.Content
      class="fixed left-1/2 top-16 z-50 max-h-96 w-full max-w-lg -translate-x-1/2 overflow-hidden rounded-lg border bg-popover outline-none"
    >
      <DialogPrimitive.Title class="sr-only">{labels.commandSearch}</DialogPrimitive.Title>
      <CommandPrimitive.Root label={labels.commandSearch}>
        <div class="flex items-center gap-2 border-b px-4">
          <SearchIcon size={16} />
          <CommandPrimitive.Input
            bind:value={query}
            oninput={(event) => onQuery?.(event.currentTarget.value)}
            placeholder={labels.commandSearch}
            class="h-9 w-full bg-transparent text-sm outline-none"
          />
        </div>
        <CommandPrimitive.List class="max-h-72 overflow-y-auto p-2">
          <CommandPrimitive.Empty class="py-6 text-center text-sm text-muted-foreground">
            {labels.commandEmpty}
          </CommandPrimitive.Empty>
          {#each groups as group, index (group.heading ?? index)}
            <CommandPrimitive.Group value={group.heading ?? `group-${index}`}>
              {#if group.heading !== undefined && group.heading !== ""}
                <CommandPrimitive.GroupHeading
                  class="px-4 py-2 text-sm font-medium text-muted-foreground"
                >
                  {group.heading}
                </CommandPrimitive.GroupHeading>
              {/if}
              <CommandPrimitive.GroupItems>
                {#each group.items as item (item.value)}
                  {#if item.href !== undefined}
                    <CommandPrimitive.LinkItem
                      href={item.href}
                      value={item.value}
                      keywords={item.keywords ?? []}
                      disabled={item.disabled ?? false}
                      onSelect={() => choose(item)}
                      class="flex h-9 items-center gap-2 rounded-md px-4 py-2 text-sm outline-none aria-selected:bg-accent aria-selected:text-accent-foreground"
                    >
                      {item.label}
                    </CommandPrimitive.LinkItem>
                  {:else}
                    <CommandPrimitive.Item
                      value={item.value}
                      keywords={item.keywords ?? []}
                      disabled={item.disabled ?? false}
                      onSelect={() => choose(item)}
                      class="flex h-9 items-center gap-2 rounded-md px-4 py-2 text-sm outline-none aria-selected:bg-accent aria-selected:text-accent-foreground"
                    >
                      {item.label}
                    </CommandPrimitive.Item>
                  {/if}
                {/each}
              </CommandPrimitive.GroupItems>
            </CommandPrimitive.Group>
          {/each}
        </CommandPrimitive.List>
      </CommandPrimitive.Root>
    </DialogPrimitive.Content>
  </DialogPrimitive.Portal>
</DialogPrimitive.Root>
