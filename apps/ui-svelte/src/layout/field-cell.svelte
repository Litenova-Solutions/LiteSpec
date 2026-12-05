<script lang="ts">
  // The field cell of the LiteSpec shared UI package: one field placed on
  // the field grid with the columns it spans. A cell fills the row on a
  // narrow screen and takes its span beside other fields on a wide screen.
  import type { Snippet } from "svelte";
  import type { FieldSpan } from "../types";

  // A field takes a quarter, a third, a half, two thirds or the whole row,
  // so fields line up on the twelve-column grid in every group.
  const spanClasses: Record<FieldSpan, string> = {
    3: "sm:col-span-3",
    4: "sm:col-span-4",
    6: "sm:col-span-6",
    8: "sm:col-span-8",
    12: "sm:col-span-12",
  };

  type Props = {
    span?: FieldSpan | undefined;
    children: Snippet;
  };

  let { span = 6, children }: Props = $props();

  const spanClass = $derived(spanClasses[span]);
</script>

<div class="col-span-12 {spanClass}">
  {@render children()}
</div>
