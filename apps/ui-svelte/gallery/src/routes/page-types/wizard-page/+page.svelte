<script lang="ts">
  // The gallery wizard page: the WizardPage page type with the Claimwick
  // expense report draft, its facts and amount steps, and the closing review
  // with its non-editable summary.
  import { WizardPage } from "@litespec/ui-svelte";
  import type { FieldGroup } from "@litespec/ui-svelte";

  let reportTitle = $state("Client site visits");
  let spentOn = $state("2026-11-28");
  let category = $state<string | null>("travel");
  let amount = $state("84.20");
  let reimbursable = $state(true);
  let note = $state("");
  let submitted = $state(false);

  const categories = [
    { value: "", label: "Choose a category" },
    { value: "travel", label: "Travel" },
    { value: "meals", label: "Meals" },
    { value: "supplies", label: "Supplies" },
    { value: "lodging", label: "Lodging" },
  ];

  const categoryLabel = $derived(categories.find((option) => option.value === category)?.label ?? "");

  const summary = $derived<FieldGroup[]>([
    {
      title: "Report facts",
      fields: [
        { key: "title", label: "Title", value: reportTitle },
        { key: "spentOn", label: "Spent on", value: spentOn, as: "date" },
        { key: "category", label: "Category", value: categoryLabel },
      ],
    },
    {
      title: "Amount",
      fields: [
        { key: "amount", label: "Amount", value: { amount: amount === "" ? "0.00" : amount, currency: "USD" }, as: "money" },
        { key: "reimbursable", label: "Reimbursable", value: reimbursable ? "Yes" : "No" },
        { key: "note", label: "Note", value: note === "" ? "No note." : note },
      ],
    },
  ]);
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Wizard page</h1>
  <p class="text-sm text-muted-foreground">
    Expense report draft filed in ordered steps, with the entered facts read back on the closing review.
  </p>
  <WizardPage
    title="New expense report"
    description="File one expense report in ordered steps."
    stepsLabel="Expense report progress"
    steps={[
      {
        key: "facts",
        label: "Report facts",
        sections: [
          {
            title: "Report facts",
            description: "What the report covers and when it was spent.",
            fields: [
              {
                kind: "text",
                id: "report-title",
                label: "Title",
                value: reportTitle,
                onInput: (value: string) => (reportTitle = value),
                placeholder: "Client site visits",
                required: true,
                span: 12,
              },
              {
                kind: "date",
                id: "report-spent-on",
                label: "Spent on",
                value: spentOn,
                onInput: (value: string) => (spentOn = value),
                required: true,
              },
              {
                kind: "select",
                id: "report-category",
                label: "Category",
                value: category,
                options: categories,
                onSelect: (value: string | null) => (category = value),
                required: true,
              },
            ],
          },
        ],
      },
      {
        key: "amount",
        label: "Amount",
        sections: [
          {
            title: "Amount",
            description: "What the report claims and whether it is reimbursable.",
            fields: [
              {
                kind: "money",
                id: "report-amount",
                label: "Amount",
                currency: "$",
                value: amount,
                onInput: (value: string) => (amount = value),
                placeholder: "0.00",
                required: true,
              },
              {
                kind: "checkbox",
                id: "report-reimbursable",
                label: "Reimbursable",
                hint: "The finance team reimburses checked reports.",
                checked: reimbursable,
                onChange: (checked: boolean) => (reimbursable = checked),
              },
              {
                kind: "textarea",
                id: "report-note",
                label: "Note",
                value: note,
                onInput: (value: string) => (note = value),
                placeholder: "Client visit for the quarterly review.",
                span: 12,
              },
            ],
          },
        ],
      },
    ]}
    backLabel="Back"
    continueLabel="Continue"
    reviewLabel="Review"
    review="Check the entered facts before filing the report."
    {summary}
    command={{ label: "File report", onSelect: () => (submitted = true) }}
    state="ready"
    errorText="The expense report failed to load."
  />
</div>

{#if submitted}
  <p role="status" class="mx-auto w-full max-w-3xl text-sm text-muted-foreground">
    The expense report was filed for approval.
  </p>
{/if}
