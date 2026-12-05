<script lang="ts">
  // The steps of the LiteSpec shared UI package: the progress of a guided
  // flow as an ordered list, with the finished, open and coming steps the
  // route order names. The route passes every label translated and the key of
  // the open step; this component adds no words of its own.
  import { Check } from "@lucide/svelte";
  import type { Href, Label } from "../types";

  type Step = {
    key: string;
    label: Label;
    href?: Href | undefined;
  };

  type Props = {
    steps: Step[];
    current: string;
    label: Label;
  };

  let { steps, current, label }: Props = $props();

  const position = $derived(steps.findIndex((step) => step.key === current));

  function stateOf(index: number): "done" | "current" | "upcoming" {
    if (position === -1) return "upcoming";
    if (index < position) return "done";
    if (index === position) return "current";
    return "upcoming";
  }

  const circle = {
    done: "border-transparent bg-primary text-primary-foreground",
    current: "border-primary text-foreground",
    upcoming: "border-border text-muted-foreground",
  } as const;
</script>

<ol aria-label={label} class="flex flex-wrap items-center gap-2">
  {#each steps as step, index (step.key)}
    {@const state = stateOf(index)}
    <li class="flex items-center gap-2" aria-current={state === "current" ? "step" : undefined}>
      <span
        class="flex h-6 w-6 flex-none items-center justify-center rounded-full border text-xs tabular-nums {circle[state]}"
      >
        {#if state === "done"}
          <Check size={16} aria-hidden="true" />
        {:else}
          {index + 1}
        {/if}
      </span>
      {#if step.href !== undefined && state !== "current"}
        <a
          href={step.href}
          class="inline-flex h-8 items-center rounded-md text-sm underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-ring {state === 'upcoming'
            ? 'text-muted-foreground'
            : 'text-foreground'}"
        >
          {step.label}
        </a>
      {:else}
        <span
          class="text-sm {state === 'current'
            ? 'font-medium text-foreground'
            : state === 'done'
              ? 'text-foreground'
              : 'text-muted-foreground'}"
        >
          {step.label}
        </span>
      {/if}
    </li>
    {#if index + 1 < steps.length}
      <li aria-hidden="true" class="h-px w-8 flex-none bg-border"></li>
    {/if}
  {/each}
</ol>
