<script lang="ts">
  // The subsection of the LiteSpec shared UI package: the allowed divider
  // for one card that truly holds two labeled groups. Anything deeper nests
  // surfaces, so a second subsection inside one never appears.
  import type { Snippet } from "svelte";
  import type { Label } from "../types";

  type Props = {
    title: Label;
    children: Snippet;
  };

  let { title, children }: Props = $props();
</script>

<section aria-label={title} class="grid gap-4 border-t border-border pt-4">
  <h3 class="text-sm font-medium">{title}</h3>
  {@render children()}
</section>
