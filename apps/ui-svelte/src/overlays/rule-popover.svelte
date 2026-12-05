<script lang="ts">
  // The rule popover of the LiteSpec shared UI package: the arithmetic behind
  // one governed number, opened where the number appears. The trigger is a
  // question mark in the info-blue tone beside the governed heading, field or
  // metric; the panel states the rule title and body the route passes.
  // Positioning, dismissal and Escape stay upstream with the bits-ui popover.
  import { Popover as PopoverPrimitive } from "bits-ui";
  import { uiLabels } from "../labels";
  import type { Label } from "../types";

  type Props = {
    title: Label;
    body: Label;
    side?: "top" | "bottom" | "left" | "right" | undefined;
  };

  let { title, body, side = "top" }: Props = $props();

  const labels = uiLabels();
</script>

<PopoverPrimitive.Root>
  <PopoverPrimitive.Trigger>
    {#snippet child({ props })}
      <button
        type="button"
        aria-label={labels.showRule}
        class="inline-flex h-8 w-8 items-center justify-center rounded-full border border-blue-200 bg-blue-50 text-sm font-medium text-blue-900 outline-none focus-visible:ring-2 focus-visible:ring-ring"
        {...props}
      >
        ?
      </button>
    {/snippet}
  </PopoverPrimitive.Trigger>
  <PopoverPrimitive.Portal>
    <PopoverPrimitive.Content
      {side}
      sideOffset={8}
      class="z-50 grid w-72 gap-2 rounded-md border border-blue-200 bg-blue-50 p-4 text-blue-900 outline-none"
    >
      <p class="text-sm font-medium">{title}</p>
      <p class="text-sm">{body}</p>
    </PopoverPrimitive.Content>
  </PopoverPrimitive.Portal>
</PopoverPrimitive.Root>
