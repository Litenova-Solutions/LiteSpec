<script lang="ts">
  // The frame of a custom screen in the LiteSpec shared UI package: the page
  // heading, the lead sentence and the width a screen record declares, with
  // the custom regions the route builds from package parts as children. A
  // custom route composes this frame as its root, so the page reads like
  // every page type and carries data-page-type="custom" for the geometry
  // sensors. The route passes the regions; it never passes layout.
  import type { Snippet } from "svelte";
  import type { Label } from "../types";
  import type { Width } from "../page-types.generated";

  type Props = {
    title: Label;
    description?: Label | undefined;
    width?: Width | undefined;
    actions?: Snippet | undefined;
    children: Snippet;
  };

  let { title, description, width = "wide", actions, children }: Props = $props();

  // The width a screen record declares, mapped as every page type maps it.
  const widths: Record<Width, string> = {
    form: "max-w-3xl",
    narrow: "max-w-5xl",
    medium: "max-w-6xl",
    wide: "max-w-7xl",
  };
</script>

<div data-page-type="custom" class="ui-page-regions mx-auto grid w-full gap-4 {widths[width]}">
  <header class="grid gap-4">
    <div class="flex flex-wrap items-center justify-between gap-2">
      <h1 class="text-2xl font-medium">{title}</h1>
      {#if actions}
        {@render actions()}
      {/if}
    </div>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
  </header>
  {@render children()}
</div>
