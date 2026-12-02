<script lang="ts">
  // The gallery lines editor page: the LinesEditor composite adding and
  // removing the receipt lines of one Claimwick expense.
  import { LinesEditor, MoneyField, TextField } from "@litespec/ui-svelte";

  type ExpenseLine = {
    description: string;
    amount: string;
  };

  let lines = $state<ExpenseLine[]>([
    { description: "Rail fare to client site", amount: "84.20" },
    { description: "Station coffee", amount: "4.60" },
  ]);

  function updateLine(index: number, value: ExpenseLine): void {
    const next = lines.slice();
    next[index] = value;
    lines = next;
  }

  function addLine(): void {
    lines = [...lines, { description: "", amount: "" }];
  }

  function removeLine(index: number): void {
    lines = lines.filter((_, position) => position !== index);
  }
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Lines Editor</h1>
  <p class="text-sm text-muted-foreground">The receipt lines of one Claimwick expense, added and removed one row at a time.</p>
  <LinesEditor
    title="Receipt lines"
    description="Each line names what the receipt covers and its amount."
    {lines}
    addLabel="Add expense line"
    removeLabel="Remove line"
    onAdd={addLine}
    onRemove={removeLine}
  >
    {#snippet editor(line: ExpenseLine, index: number)}
      <TextField
        id="line-{index}-description"
        label="Description"
        value={line.description}
        onInput={(value) => updateLine(index, { ...line, description: value })}
      />
      <MoneyField
        id="line-{index}-amount"
        label="Amount"
        currency="$"
        value={line.amount}
        onInput={(value) => updateLine(index, { ...line, amount: value })}
      />
    {/snippet}
  </LinesEditor>
</div>
