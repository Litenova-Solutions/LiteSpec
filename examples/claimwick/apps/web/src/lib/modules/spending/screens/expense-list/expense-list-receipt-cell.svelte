<script lang="ts">
  // The receipt mark of the Claimwick expense list: the receipt state of one
  // list row. The route passes the words of its screen, so the mark stays in
  // the language the reader reads.
  import type { ListExpensesRow } from "../../expenses/list-expenses/types.ts";

  type Props = {
    row: ListExpensesRow;
    present: string;
    missing: string;
  };

  let { row, present, missing }: Props = $props();
</script>

<span>{row.hasReceipt ? present : missing}</span>
