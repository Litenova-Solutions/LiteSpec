<script lang="ts">
  // The side sheet of the LiteSpec shared UI package: one full-height surface
  // at the right edge, in the default and wide sizes. The default sheet holds
  // short edits beside the parent list; the wide sheet holds side-by-side
  // inspection and decision. Cancel stays on the left and the submit stays on
  // the right. Focus handling, dismissal and Escape stay upstream with the
  // bits-ui dialog.
  import { Dialog as DialogPrimitive } from "bits-ui";
  import XIcon from "@lucide/svelte/icons/x";
  import { tv } from "tailwind-variants";
  import type { Snippet } from "svelte";
  import Button from "../fields/button.svelte";
  import { uiLabels } from "../labels";
  import type { Command, Label } from "../types";

  const panel = tv({
    base: "fixed inset-y-0 right-0 z-50 flex h-full w-full flex-col gap-4 border-l bg-background p-6 outline-none",
    variants: {
      size: {
        default: "max-w-md",
        wide: "max-w-2xl",
      },
    },
    defaultVariants: { size: "default" },
  });

  type Props = {
    open: boolean;
    onOpenChange?: ((open: boolean) => void) | undefined;
    title: Label;
    description?: Label | undefined;
    size?: "default" | "wide" | undefined;
    submit?: Command | undefined;
    children?: Snippet | undefined;
  };

  let {
    open,
    onOpenChange,
    title,
    description,
    size = "default",
    submit,
    children,
  }: Props = $props();

  const labels = uiLabels();

  function handleOpenChange(value: boolean): void {
    onOpenChange?.(value);
  }
</script>

<DialogPrimitive.Root {open} onOpenChange={handleOpenChange}>
  <DialogPrimitive.Portal>
    <DialogPrimitive.Overlay class="fixed inset-0 z-50 bg-black/50" />
    <DialogPrimitive.Content class={panel({ size })}>
      <div class="grid gap-2">
        <DialogPrimitive.Title class="text-lg font-medium">{title}</DialogPrimitive.Title>
        {#if description !== undefined && description !== ""}
          <DialogPrimitive.Description class="text-sm text-muted-foreground">
            {description}
          </DialogPrimitive.Description>
        {/if}
      </div>
      <div class="grid flex-1 gap-4 overflow-y-auto">
        {@render children?.()}
      </div>
      <div class="flex items-center justify-between gap-2 border-t pt-4">
        <Button label={labels.cancel} tone="secondary" onSelect={() => onOpenChange?.(false)} />
        {#if submit}
          <Button
            label={submit.label}
            href={submit.href}
            onSelect={submit.onSelect}
            tone={submit.tone ?? "primary"}
            disabled={submit.disabled ?? false}
          />
        {/if}
      </div>
      <DialogPrimitive.Close>
        {#snippet child({ props })}
          <button
            type="button"
            aria-label={labels.close}
            class="absolute right-4 top-4 inline-flex h-8 w-8 items-center justify-center rounded-md text-muted-foreground outline-none hover:bg-accent hover:text-accent-foreground focus-visible:ring-2 focus-visible:ring-ring"
            {...props}
          >
            <XIcon size={16} />
          </button>
        {/snippet}
      </DialogPrimitive.Close>
    </DialogPrimitive.Content>
  </DialogPrimitive.Portal>
</DialogPrimitive.Root>
