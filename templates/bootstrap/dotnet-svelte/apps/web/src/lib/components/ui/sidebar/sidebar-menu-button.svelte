<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let {
    isActive = false,
    tooltipContent,
    child,
    children,
    class: className = "",
    ...rest
  }: {
    isActive?: boolean;
    tooltipContent?: string;
    child?: Snippet<[{ props: Record<string, unknown> }]>;
    children?: Snippet;
    class?: string;
  } = $props();

  const classes = cn(
    "flex w-full items-center gap-2 overflow-hidden rounded-md p-2 text-left text-sm transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
    isActive && "bg-accent font-medium text-accent-foreground",
    className,
  );
</script>

{#if child}
  {@render child({ props: { class: classes, title: tooltipContent } })}
{:else}
  <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- fallback only -->
  <div data-slot="sidebar-menu-button" class={classes} title={tooltipContent} {...rest}>
    {@render children?.()}
  </div>
{/if}
