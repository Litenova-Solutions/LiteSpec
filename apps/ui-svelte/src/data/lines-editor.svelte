<script lang="ts" generics="Row">
  // The lines editor of the LiteSpec shared UI package: one section holding
  // the rows of one list input, each with its own fields and a compact remove
  // action, and the action that adds a row. The route passes the rows and
  // every label; the editor snippet draws the fields of one row. Rows are
  // separated by dividers, never nested surfaces. From the sm breakpoint a
  // line lays its fields out side by side with the remove action at the end.
  import type { Snippet } from "svelte";
  import type { Label } from "../types";
  import Button from "../fields/button.svelte";
  import Section from "../layout/section.svelte";

  type Props<Row> = {
    title: Label;
    description?: Label | undefined;
    lines: Row[];
    addLabel: Label;
    removeLabel: Label;
    onAdd: () => void;
    onRemove: (index: number) => void;
    editor: Snippet<[Row, number]>;
  };

  let { title, description, lines, addLabel, removeLabel, onAdd, onRemove, editor }: Props<Row> = $props();
</script>

<Section heading={title} {description}>
  {#if lines.length > 0}
    <ol class="grid gap-4">
      {#each lines as line, index (index)}
        <li class="grid gap-2 border-t border-border pt-4 first:border-t-0 first:pt-0 sm:flex sm:items-end sm:gap-4">
          <div class="grid flex-1 gap-2 sm:grid-flow-col sm:auto-cols-fr sm:gap-4">
            {@render editor(line, index)}
          </div>
          <div class="flex justify-end">
            <Button label={removeLabel} onSelect={() => onRemove(index)} tone="secondary" size="compact" />
          </div>
        </li>
      {/each}
    </ol>
  {/if}
  <div>
    <Button label={addLabel} onSelect={onAdd} tone="secondary" />
  </div>
</Section>
