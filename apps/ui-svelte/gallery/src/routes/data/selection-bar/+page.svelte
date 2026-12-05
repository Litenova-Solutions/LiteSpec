<script lang="ts">
  // The gallery selection bar page: the SelectionBar composite running the
  // approval actions on the selected Claimwick expense rows.
  import { Button, SelectionBar } from "@litespec/ui-svelte";

  type Expense = {
    id: string;
    title: string;
    state: string;
  };

  const expenses: Expense[] = [
    { id: "e-1042", title: "Rail fare to client site", state: "Submitted" },
    { id: "e-1041", title: "Team lunch after the quarterly review", state: "Submitted" },
    { id: "e-1040", title: "Printer paper for the office", state: "Submitted" },
  ];

  let selected = $state<string[]>(["e-1042", "e-1041"]);
  let notice = $state<string | null>(null);

  const summary = $derived(
    selected.length === 0
      ? "No expenses selected"
      : `${selected.length} of ${expenses.length} expenses selected`,
  );

  function toggle(id: string): void {
    notice = null;
    selected = selected.includes(id) ? selected.filter((entry) => entry !== id) : [...selected, id];
  }

  function approve(): void {
    notice = `${selected.length} expenses approved.`;
    selected = [];
  }

  function reject(): void {
    notice = `${selected.length} expenses rejected.`;
    selected = [];
  }
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Selection Bar</h1>
  <p class="text-sm text-muted-foreground">The approval actions on the selected Claimwick expense rows.</p>
  {#if selected.length > 0}
    <SelectionBar
      {summary}
      actions={[
        { label: "Approve", tone: "primary", onSelect: approve },
        { label: "Reject", tone: "danger", onSelect: reject },
      ]}
      clear={{ label: "Clear selection", onSelect: () => (selected = []) }}
    />
  {:else}
    <p class="text-sm text-muted-foreground">{summary}</p>
  {/if}
  {#if notice !== null}
    <p role="status" class="text-sm">{notice}</p>
  {/if}
  <ul class="grid gap-2">
    {#each expenses as expense (expense.id)}
      <li class="flex flex-wrap items-center justify-between gap-2 rounded-md border border-border px-4 py-2">
        <p class="text-sm"><span class="font-medium">{expense.title}</span> {expense.state}</p>
        <Button
          label={selected.includes(expense.id) ? "Deselect" : "Select"}
          onSelect={() => toggle(expense.id)}
          tone="secondary"
          size="compact"
        />
      </li>
    {/each}
  </ul>
</div>
