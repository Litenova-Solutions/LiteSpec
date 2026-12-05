<script lang="ts">
  // The receipt mark of the Claimwick expense list: the receipt state of one
  // list row, read from the screen dictionary.
  import { words } from "#lib/app/i18n/en.ts";
  import type { ListExpensesRow } from "../../expenses/list-expenses/types.ts";

  type Props = {
    row: ListExpensesRow;
  };

  let { row }: Props = $props();

  const screen = words.screens["expense-list"];
</script>

<span>{row.hasReceipt ? screen.cells.receipt.present : screen.cells.receipt.missing}</span>
