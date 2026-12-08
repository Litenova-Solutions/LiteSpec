<script lang="ts">
  import { cn } from "#lib/utils.js";
  import { getAlertDialogState } from "./context.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children }: { class?: string; children?: Snippet } = $props();

  const dialog = getAlertDialogState();
  let panel: HTMLDivElement | null = $state(null);
  let previousFocus: Element | null = null;
  let previousOverflow = "";

  $effect(() => {
    if (!dialog.open) return;
    previousFocus = document.activeElement;
    previousOverflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    panel?.focus();
    const onKey = (event: KeyboardEvent): void => {
      if (event.key === "Escape") {
        event.stopPropagation();
        dialog.requestClose();
      }
    };
    document.addEventListener("keydown", onKey, true);
    return () => {
      document.removeEventListener("keydown", onKey, true);
      document.body.style.overflow = previousOverflow;
      if (previousFocus instanceof HTMLElement) previousFocus.focus();
    };
  });
</script>

{#if dialog.open}
  <div data-slot="alert-dialog-overlay" class="fixed inset-0 z-50 bg-black/50"></div>
  <div
    bind:this={panel}
    role="alertdialog"
    aria-modal="true"
    tabindex="-1"
    data-slot="alert-dialog-content"
    class={cn(
      "bg-background fixed top-[50%] left-[50%] z-50 grid w-full max-w-[calc(100%-2rem)] translate-x-[-50%] translate-y-[-50%] gap-4 rounded-lg border p-6 shadow-lg outline-none sm:max-w-lg",
      className,
    )}
  >
    {@render children?.()}
  </div>
{/if}
