<script lang="ts">
  // The notice of the LiteSpec shared UI package: one outcome or warning in
  // the tone its severity names, or one neutral note scoped to a domain area.
  // The heading and body the route passes are already translated, with the
  // optional action under them. The route owns every word; this component
  // adds none of its own.
  import { CircleAlert, CircleCheck, Info, TriangleAlert } from "@lucide/svelte";
  import type { AreaRef, Command, Label } from "../types";
  import Button from "../fields/button.svelte";

  type ToneProps = {
    tone: "info" | "success" | "warning" | "danger";
    area?: never;
    heading: Label;
    body?: Label | undefined;
    action?: Command | undefined;
  };

  type AreaProps = {
    area: AreaRef;
    tone?: never;
    heading: Label;
    body?: Label | undefined;
    action?: Command | undefined;
  };

  type Props = ToneProps | AreaProps;

  let props: Props = $props();

  const icons = {
    info: Info,
    success: CircleCheck,
    warning: TriangleAlert,
    danger: CircleAlert,
  } as const;

  const iconTone = {
    info: "text-secondary-foreground",
    success: "text-green-700 dark:text-green-400",
    warning: "text-amber-700 dark:text-amber-400",
    danger: "text-destructive",
  } as const;

  const ToneIcon = $derived("area" in props ? Info : icons[props.tone]);
  const toneRole = $derived(
    "area" in props ? "status" : props.tone === "danger" || props.tone === "warning" ? "alert" : "status",
  );
  const toneClass = $derived("area" in props ? iconTone.info : iconTone[props.tone]);
</script>

{#if "area" in props}
  <div
    role="status"
    data-area={props.area.key}
    data-area-slot={String(props.area.slot)}
    class="ui-area-notice grid gap-2 rounded-md border border-area-edge bg-area-soft px-4 py-2 text-area-text"
  >
    <p class="flex items-center gap-2 text-sm font-medium">
      <Info size={16} class="text-area-text" aria-hidden="true" />
      {props.heading}
    </p>
    {#if props.body !== undefined && props.body !== ""}
      <p class="text-sm">{props.body}</p>
    {/if}
    {#if props.action}
      <div>
        <Button
          label={props.action.label}
          href={props.action.href}
          onSelect={props.action.onSelect}
          tone={props.action.tone ?? "secondary"}
          disabled={props.action.disabled ?? false}
        />
      </div>
    {/if}
  </div>
{:else}
  <div
    role={toneRole}
    class="grid gap-2 rounded-md border border-border bg-card px-4 py-2 text-card-foreground"
  >
    <p class="flex items-center gap-2 text-sm font-medium">
      <ToneIcon size={16} class={toneClass} aria-hidden="true" />
      {props.heading}
    </p>
    {#if props.body !== undefined && props.body !== ""}
      <p class="text-sm text-muted-foreground">{props.body}</p>
    {/if}
    {#if props.action}
      <div>
        <Button
          label={props.action.label}
          href={props.action.href}
          onSelect={props.action.onSelect}
          tone={props.action.tone ?? "secondary"}
          disabled={props.action.disabled ?? false}
        />
      </div>
    {/if}
  </div>
{/if}
