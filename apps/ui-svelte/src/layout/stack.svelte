<script lang="ts">
  // The vertical stack of the LiteSpec shared UI package: one column of
  // regions with the gap from the token scale only. The route fills the
  // regions; it never sets the spacing.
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

  let { gap = "md", children }: Props = $props();
</script>

<div class="grid {gaps[gap]}">
  {@render children()}
</div>
