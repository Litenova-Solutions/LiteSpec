<script lang="ts">
  // The metric delta of the LiteSpec shared UI package: the one way a page
  // shows a compact change beside a figure, as a neutral pill with its label.
  // A set tone colors the pill; without one the pill stays neutral.
  import type { Label } from "../types";

  type Props = {
    value: Label;
    label?: Label | undefined;
    tone?: "neutral" | "positive" | "caution" | "destructive" | undefined;
  };

  let { value, label, tone = "neutral" }: Props = $props();

  const badgeTone = {
    neutral: "border-border bg-secondary text-secondary-foreground",
    positive:
      "border-green-700 bg-green-100 text-green-900 dark:border-green-400 dark:bg-green-950 dark:text-green-100",
    caution:
      "border-amber-700 bg-amber-100 text-amber-900 dark:border-amber-400 dark:bg-amber-950 dark:text-amber-100",
    destructive: "border-destructive bg-destructive/10 text-destructive",
  } as const;
</script>

<span class="inline-flex items-center gap-2 text-sm text-muted-foreground">
  <span
    class="inline-flex items-center whitespace-nowrap rounded-full border px-2 py-0.5 text-xs font-medium {badgeTone[tone]}"
    >{value}</span
  >
  {#if label !== undefined && label !== ""}
    <span>{label}</span>
  {/if}
</span>
