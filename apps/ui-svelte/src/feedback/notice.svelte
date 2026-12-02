<script lang="ts">
  // The notice of the LiteSpec shared UI package: one outcome or warning in
  // the tone its severity names, with the heading and body the route passes
  // already translated and the optional action under them. The route owns
  // every word; this component adds none of its own.
  import { CircleAlert, CircleCheck, Info, TriangleAlert } from "@lucide/svelte";
  import type { Command, Label } from "../types";
  import Button from "../fields/button.svelte";

  type Props = {
    tone: "info" | "success" | "warning" | "danger";
    heading: Label;
    body?: Label | undefined;
    action?: Command | undefined;
  };

  let { tone, heading, body, action }: Props = $props();

  const icons = {
    info: Info,
    success: CircleCheck,
    warning: TriangleAlert,
    danger: CircleAlert,
  } as const;

  const iconTone = {
    info: "text-blue-600 dark:text-blue-400",
    success: "text-green-600 dark:text-green-400",
    warning: "text-amber-600 dark:text-amber-400",
    danger: "text-destructive",
  } as const;

  const Icon = $derived(icons[tone]);
</script>

<div
  role={tone === "danger" || tone === "warning" ? "alert" : "status"}
  class="grid gap-2 rounded-md border border-border bg-card px-4 py-2 text-card-foreground"
>
  <p class="flex items-center gap-2 text-sm font-medium">
    <Icon size={16} class={iconTone[tone]} aria-hidden="true" />
    {heading}
  </p>
  {#if body !== undefined && body !== ""}
    <p class="text-sm text-muted-foreground">{body}</p>
  {/if}
  {#if action}
    <div>
      <Button
        label={action.label}
        href={action.href}
        onSelect={action.onSelect}
        tone={action.tone ?? "secondary"}
        disabled={action.disabled ?? false}
      />
    </div>
  {/if}
</div>
