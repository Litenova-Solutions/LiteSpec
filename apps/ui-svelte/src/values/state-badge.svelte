<script lang="ts">
  // The state badge of the LiteSpec shared UI package: the one way a page
  // shows a record state, in its tone with its bearer icon at 16px. The
  // icon carries the meaning the tone alone cannot.
  import { CircleCheck, CircleDashed, CircleX, Info, TriangleAlert } from "@lucide/svelte";
  import { tv } from "tailwind-variants";
  import type { Label } from "../types";

  const badge = tv({
    base: "inline-flex items-center gap-1 rounded-md px-2 py-1 text-xs font-medium whitespace-nowrap outline-none focus-visible:ring-2 focus-visible:ring-ring",
    variants: {
      tone: {
        neutral: "bg-muted text-muted-foreground",
        info: "bg-secondary text-secondary-foreground",
        positive: "bg-green-100 text-green-900 dark:bg-green-950 dark:text-green-100",
        caution: "bg-amber-100 text-amber-900 dark:bg-amber-950 dark:text-amber-100",
        destructive: "bg-destructive/10 text-destructive",
      },
    },
    defaultVariants: { tone: "info" },
  });

  type Props = {
    label: Label;
    tone: "neutral" | "info" | "positive" | "caution" | "destructive";
  };

  let { label, tone }: Props = $props();
</script>

<span class={badge({ tone })}>
  {#if tone === "neutral"}
    <CircleDashed size={16} aria-hidden="true" />
  {:else if tone === "info"}
    <Info size={16} aria-hidden="true" />
  {:else if tone === "positive"}
    <CircleCheck size={16} aria-hidden="true" />
  {:else if tone === "caution"}
    <TriangleAlert size={16} aria-hidden="true" />
  {:else}
    <CircleX size={16} aria-hidden="true" />
  {/if}
  {label}
</span>
