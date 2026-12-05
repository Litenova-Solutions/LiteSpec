<script lang="ts">
  // The horizontal row of the LiteSpec shared UI package: one wrapping line
  // of controls with the gap from the token scale only. The route fills the
  // controls; it never sets the spacing.
  import type { Snippet } from "svelte";

  const gaps = {
    xs: "gap-1",
    sm: "gap-2",
    md: "gap-4",
    lg: "gap-6",
    xl: "gap-8",
  } as const;

  type Props = {
    gap?: keyof typeof gaps | undefined;
    children: Snippet;
  };

  let { gap = "sm", children }: Props = $props();
</script>

<div class="flex flex-wrap items-center {gaps[gap]}">
  {@render children()}
</div>
