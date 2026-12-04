<script lang="ts">
  // The subsection of the LiteSpec shared UI package: the allowed divider
  // for one card that truly holds two labeled groups. Anything deeper nests
  // surfaces, so a second subsection inside one never appears. A subsection
  // whose title opens another screen links the title, as a record line row
  // does for the screen its item opens.
  import type { Snippet } from "svelte";
  import type { Href, Label } from "../types";
  import TextLink from "../fields/text-link.svelte";

  type Props = {
    title: Label;
    href?: Href | undefined;
    children: Snippet;
  };

  let { title, href = undefined, children }: Props = $props();
</script>

<section aria-label={title} class="grid gap-4 border-t border-border pt-4">
  <h3 class="text-sm font-medium">
    {#if href !== undefined}
      <TextLink label={title} {href} />
    {:else}
      {title}
    {/if}
  </h3>
  {@render children()}
</section>
