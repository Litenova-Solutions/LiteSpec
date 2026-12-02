<script lang="ts">
  // The dialog of the LiteSpec shared UI package: one centered surface for a
  // short task, in the form and confirm variants. The route passes the title,
  // the submit action and the body; Cancel stays on the left and the submit
  // stays on the right. Focus handling, dismissal and Escape stay upstream
  // with the bits-ui dialog.
  import { Dialog as DialogPrimitive } from "bits-ui";
  import XIcon from "@lucide/svelte/icons/x";
  import { tv } from "tailwind-variants";
  import type { Snippet } from "svelte";
  import Button from "../fields/button.svelte";
  import { uiLabels } from "../labels";
  import type { Command, Label } from "../types";

  const panel = tv({
    base: "fixed left-1/2 top-1/2 z-50 grid w-full -translate-x-1/2 -translate-y-1/2 gap-4 rounded-lg border bg-background p-6 outline-none",
    variants: {
      variant: {
        form: "max-w-lg",
        confirm: "max-w-md",
      },
    },
    defaultVariants: { variant: "form" },
  });

  type Props = {
    open: boolean;
    onOpenChange?: ((open: boolean) => void) | undefined;
    title: Label;
    description?: Label | undefined;
    variant?: "form" | "confirm" | undefined;
    submit: Command;
    submitType?: "button" | "submit" | undefined;
    children?: Snippet | undefined;
  };

  let {
    open,
    onOpenChange,
    title,
    description,
    variant = "form",
    submit,
    submitType = "button",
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
    <DialogPrimitive.Content class={panel({ variant })}>
      <div class="grid gap-2">
        <DialogPrimitive.Title class="text-lg font-medium">{title}</DialogPrimitive.Title>
        {#if description !== undefined && description !== ""}
          <DialogPrimitive.Description class="text-sm text-muted-foreground">
            {description}
          </DialogPrimitive.Description>
        {/if}
      </div>
      {@render children?.()}
      <div class="flex items-center justify-between gap-2">
        <Button label={labels.cancel} tone="secondary" onSelect={() => onOpenChange?.(false)} />
        <Button
          label={submit.label}
          href={submit.href}
          onSelect={submit.onSelect}
          tone={submit.tone ?? (variant === "confirm" ? "danger" : "primary")}
          disabled={submit.disabled ?? false}
          type={submitType}
        />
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
