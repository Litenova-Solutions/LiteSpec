<script lang="ts">
  // The button of the LiteSpec shared UI package: the one way a page offers
  // an action, in the primary, secondary, and danger tones the route orders.
  // An action with an address renders a link; one with a selection renders a
  // button. Standard actions stand 36px tall, compact table actions 32px.
  import { tv } from "tailwind-variants";
  import type { LucideIcon } from "@lucide/svelte";
  import type { Href, Label } from "../types";

  const button = tv({
    base: "inline-flex items-center justify-center gap-2 whitespace-nowrap rounded-md px-4 py-2 text-sm font-medium transition-colors outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 disabled:pointer-events-none disabled:opacity-50",
    variants: {
      tone: {
        primary: "bg-primary text-primary-foreground hover:bg-primary/90",
        secondary: "bg-secondary text-secondary-foreground hover:bg-secondary/80",
        danger: "bg-destructive text-destructive-foreground hover:bg-destructive/90",
      },
      size: {
        standard: "h-9",
        compact: "h-8",
      },
    },
    defaultVariants: { tone: "primary", size: "standard" },
  });

  type Props = {
    label: Label;
    href?: Href | undefined;
    onSelect?: (() => void) | undefined;
    tone?: "primary" | "secondary" | "danger" | undefined;
    size?: "standard" | "compact" | undefined;
    disabled?: boolean | undefined;
    type?: "button" | "submit" | undefined;
    // Set on a button that shows and hides a region: whether it is shown,
    // and the id of the region.
    expanded?: boolean | undefined;
    controls?: string | undefined;
    // One Lucide icon drawn at 16px before the label, marking the action
    // without changing the button height.
    leadingIcon?: LucideIcon | undefined;
    // True while the action runs: the button keeps its label, renders
    // busy, and refuses a second press.
    pending?: boolean | undefined;
    // A toggle button's state, rendered as whether it is pressed.
    pressed?: boolean | undefined;
  };

  let {
    label,
    href,
    onSelect,
    tone = "primary",
    size = "standard",
    disabled = false,
    type = "button",
    expanded,
    controls,
    leadingIcon: LeadingIcon,
    pending = false,
    pressed,
  }: Props = $props();

  const busy = $derived(disabled || pending);
</script>

{#if href !== undefined && !busy}
  <a {href} class={button({ tone, size })} onclick={onSelect}>
    {#if LeadingIcon !== undefined}
      <LeadingIcon size={16} aria-hidden="true" />
    {/if}
    {label}
  </a>
{:else}
  <button
    {type}
    disabled={busy}
    aria-busy={pending ? true : undefined}
    aria-pressed={pressed}
    aria-expanded={expanded}
    aria-controls={controls}
    onclick={onSelect}
    class={button({ tone, size })}
  >
    {#if LeadingIcon !== undefined}
      <LeadingIcon size={16} aria-hidden="true" />
    {/if}
    {label}
  </button>
{/if}
