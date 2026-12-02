<script lang="ts">
  // The gallery form page: the FormPage page type with the Claimwick expense
  // form, its receipt lines, the submit row with cancel, and the mileage claim
  // variant that submits its own command with its own trip section.
  import { FormPage } from "@litespec/ui-svelte";

  let expenseTitle = $state("");
  let spentOn = $state("2026-11-28");
  let category = $state<string | null>(null);
  let amount = $state("");
  let note = $state("");
  let reimbursable = $state(true);
  let submitted = $state(false);
  let kind = $state<string | null>(null);
  let tripRoute = $state("");
  let tripDate = $state("2026-11-28");
  let distance = $state("");

  type ReceiptLine = { description: string | null; lineAmount: string | null };

  let receiptLines = $state<ReceiptLine[]>([
    { description: "Rail fare to client site", lineAmount: "84.20" },
  ]);

  function updateLine(index: number, key: keyof ReceiptLine, value: string | null): void {
    const next = receiptLines.slice();
    const current = next[index];
    if (current === undefined) return;
    next[index] = { ...current, [key]: value };
    receiptLines = next;
  }

  function addLine(): void {
    receiptLines = [...receiptLines, { description: null, lineAmount: null }];
  }

  function removeLine(index: number): void {
    receiptLines = receiptLines.filter((_, position) => position !== index);
  }
</script>

<FormPage
  title="New expense"
  description="Submit one expense with its receipt lines."
  command={{ label: "Submit expense", onSelect: () => (submitted = true) }}
  cancelTo={{ label: "Cancel", href: "/page-types/list-page" }}
  sections={[
    {
      title: "Expense facts",
      description: "What the expense was and when it was spent.",
      fields: [
        {
          kind: "text",
          id: "expense-title",
          label: "Title",
          value: expenseTitle,
          onInput: (value: string) => (expenseTitle = value),
          placeholder: "Rail fare to client site",
          required: true,
          span: 12,
        },
        {
          kind: "date",
          id: "expense-spent-on",
          label: "Spent on",
          value: spentOn,
          onInput: (value: string) => (spentOn = value),
          required: true,
        },
        {
          kind: "select",
          id: "expense-category",
          label: "Category",
          value: category,
          options: [
            { value: "", label: "Choose a category" },
            { value: "travel", label: "Travel" },
            { value: "meals", label: "Meals" },
            { value: "supplies", label: "Supplies" },
            { value: "lodging", label: "Lodging" },
          ],
          onSelect: (value: string | null) => (category = value),
          required: true,
        },
        {
          kind: "money",
          id: "expense-amount",
          label: "Amount",
          currency: "$",
          value: amount,
          onInput: (value: string) => (amount = value),
          placeholder: "0.00",
          required: true,
        },
        {
          kind: "checkbox",
          id: "expense-reimbursable",
          label: "Reimbursable",
          hint: "The finance team reimburses checked expenses.",
          checked: reimbursable,
          onChange: (checked: boolean) => (reimbursable = checked),
        },
      ],
    },
    {
      title: "Note",
      description: "Anything the approver needs beside the receipt.",
      fields: [
        {
          kind: "textarea",
          id: "expense-note",
          label: "Note",
          value: note,
          onInput: (value: string) => (note = value),
          placeholder: "Client visit for the quarterly review.",
          span: 12,
        },
      ],
    },
  ]}
  lines={{
    title: "Receipt lines",
    description: "Each line names what the receipt covers and its amount.",
    columns: [
      { key: "description", label: "Description", kind: "text", placeholder: "What the receipt covers" },
      { key: "lineAmount", label: "Amount", kind: "money", currency: "$", placeholder: "0.00" },
    ],
    rows: receiptLines,
    addLabel: "Add receipt line",
    removeLabel: "Remove line",
    onAdd: addLine,
    onRemove: removeLine,
    onInput: (index: number, key: string, value: string | null) => {
      if (key === "description" || key === "lineAmount") updateLine(index, key, value);
    },
  }}
  variants={{
    label: "Kind",
    baseLabel: "Expense",
    value: kind,
    onSelect: (value: string | null) => (kind = value),
    options: [
      {
        value: "mileage",
        label: "Mileage claim",
        command: { label: "Submit mileage claim", onSelect: () => (submitted = true) },
        sections: [
          {
            title: "Trip",
            description: "Where the car went and how far.",
            fields: [
              {
                kind: "text",
                id: "trip-route",
                label: "Route",
                value: tripRoute,
                onInput: (value: string) => (tripRoute = value),
                placeholder: "Head office to client site and back",
                required: true,
                span: 12,
              },
              {
                kind: "date",
                id: "trip-date",
                label: "Driven on",
                value: tripDate,
                onInput: (value: string) => (tripDate = value),
                required: true,
              },
              {
                kind: "text",
                id: "trip-distance",
                label: "Distance in kilometres",
                value: distance,
                onInput: (value: string) => (distance = value),
                placeholder: "42",
                required: true,
              },
            ],
          },
        ],
      },
    ],
  }}
  state="ready"
  errorText="The expense form failed to load."
/>

{#if submitted}
  <p role="status" class="mx-auto w-full max-w-3xl text-sm text-muted-foreground">
    {kind === "mileage" ? "The mileage claim was submitted for approval." : "The expense was submitted for approval."}
  </p>
{/if}
