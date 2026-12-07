<script lang="ts">
  // The section of the LiteSpec shared UI package: the one flat surface a
  // card may be, with its divided heading, its body, and its divided footer.
  // A route never nests a section inside another section; two labeled groups
  // share one section through a subsection divider. The area mark, meta pill,
  // source footer, and flush body are optional; heading, description, action,
  // and legacy footer keep working as before.
  import { ChevronRight } from "@lucide/svelte";
  import type { Snippet } from "svelte";
  import type { AreaRef, CardSource, Command, Label } from "../types";
  import Button from "../fields/button.svelte";

  type Props = {
    heading: Label;
    description?: Label | undefined;
    action?: Command | undefined;
    footer?: Label | undefined;
    area?: AreaRef | undefined;
    meta?: Label | undefined;
    source?: CardSource | undefined;
    flush?: boolean | undefined;
    children: Snippet;
  };

  let {
    heading,
    description,
    action,
    footer,
    area,
    meta,
    source,
    flush = false,
    children,
  }: Props = $props();

  // The source line wins over the legacy footer; the link shows only when it
  // carries both an address and a label.
  const footerText = $derived(source?.label ?? footer);
  const showFooter = $derived(footerText !== undefined && footerText !== "");
  const footerLink = $derived(
    source?.href !== undefined && source?.linkLabel !== undefined ? source : undefined,
  );
</script>

<section
  data-surface="card"
  data-area={area?.key}
  data-area-slot={area ? String(area.slot) : undefined}
  aria-label={heading}
  class="ui-card flex flex-col overflow-hidden rounded-lg border border-border bg-card text-card-foreground"
>
  <div class="ui-card-head flex min-h-17 items-center gap-3 px-5 py-3">
    {#if area !== undefined}
      <span aria-hidden="true" class="ui-area-indicator h-5 w-1.5 shrink-0 rounded-full"></span>
    {/if}
    <div class="min-w-0 flex-1">
      <h2 class="text-base font-semibold leading-snug">{heading}</h2>
      {#if description !== undefined && description !== ""}
        <p class="text-sm text-muted-foreground">{description}</p>
      {/if}
    </div>
    {#if meta !== undefined && meta !== ""}
      <span
        class="inline-flex min-h-6 shrink-0 items-center rounded-md border border-border bg-card px-2 text-xs font-medium whitespace-nowrap text-muted-foreground"
      >
        {meta}
      </span>
    {/if}
    {#if action !== undefined}
      <Button
        label={action.label}
        href={action.href}
        onSelect={action.onSelect}
        tone={action.tone ?? "secondary"}
        size="compact"
        disabled={action.disabled ?? false}
      />
    {/if}
  </div>
  <div class={flush ? "flex-1 min-w-0" : "flex-1 min-w-0 px-6 py-5"}>
    {@render children()}
  </div>
  {#if showFooter}
    <div
      class="ui-card-foot flex min-h-10 items-center justify-between gap-3 px-5 py-2 text-xs text-muted-foreground"
    >
      <span class="min-w-0 truncate">{footerText}</span>
      {#if footerLink !== undefined}
        <a
          href={footerLink.href}
          class="inline-flex shrink-0 items-center gap-1 font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring"
        >
          {footerLink.linkLabel}
          <ChevronRight size={14} aria-hidden="true" />
        </a>
      {/if}
    </div>
  {/if}
</section>
