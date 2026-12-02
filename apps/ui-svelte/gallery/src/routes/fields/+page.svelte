<script lang="ts">
  // The gallery fields page: every field of the package with Claimwick expense
  // data, including a long title and a full option list as stress content.
  import {
    Button,
    Checkbox,
    Combobox,
    DateField,
    MoneyField,
    RadioGroup,
    SegmentedControl,
    Select,
    Switch,
    TextField,
    TextLink,
    Textarea,
  } from "@litespec/ui-svelte";

  let title = $state("Team lunch after the quarterly release review with the platform, finance and support teams");
  let notes = $state("Twelve covers, one receipt stapled to the claim.");
  let amount = $state("132.00");
  let spentOn = $state("2026-11-27");
  let expenseState = $state<string | null>("Submitted");
  let payer = $state<string | null>("a-owusu");
  let reimbursable = $state(true);
  let approval = $state<string | null>("manager");
  let urgent = $state(false);
  let view = $state("waiting");

  const states = [
    { value: "", label: "No state" },
    { value: "Submitted", label: "Submitted" },
    { value: "Approved", label: "Approved" },
    { value: "Reimbursed", label: "Reimbursed" },
    { value: "Refused", label: "Refused" },
  ];

  const payers = [
    { value: "a-owusu", label: "Ama Owusu" },
    { value: "j-novak", label: "Jan Novak" },
    { value: "l-garcia", label: "Lucia Garcia" },
    { value: "t-haddad", label: "Tarek Haddad" },
  ];

  const approvals = [
    { value: "manager", label: "Manager" },
    { value: "finance", label: "Finance" },
    { value: "automatic", label: "Automatic" },
  ];

  const views = [
    { value: "all", label: "All" },
    { value: "waiting", label: "Waiting" },
    { value: "approved", label: "Approved" },
  ];
</script>

<div class="mx-auto grid w-full max-w-3xl gap-6">
  <header class="grid gap-4">
    <h1 class="text-2xl font-medium">Fields</h1>
    <p class="text-sm text-muted-foreground">Every input of the package, filled with one Claimwick expense.</p>
  </header>
  <SegmentedControl
    label="Expense view"
    name="expense-view"
    value={view}
    options={views}
    onSelect={(next) => {
      view = next;
    }}
  />
  <TextField
    id="expense-title"
    label="Title"
    value={title}
    hint="What the money bought."
    onInput={(next) => {
      title = next;
    }}
  />
  <Textarea
    id="expense-notes"
    label="Notes"
    value={notes}
    onInput={(next) => {
      notes = next;
    }}
  />
  <MoneyField
    id="expense-amount"
    label="Amount"
    currency="$"
    value={amount}
    hint="The total on the receipt."
    onInput={(next) => {
      amount = next;
    }}
  />
  <DateField
    id="expense-spent-on"
    label="Spent on"
    value={spentOn}
    onInput={(next) => {
      spentOn = next;
    }}
  />
  <Select
    id="expense-state"
    label="State"
    value={expenseState}
    options={states}
    onSelect={(next) => {
      expenseState = next;
    }}
  />
  <Combobox
    id="expense-payer"
    label="Payer"
    value={payer}
    options={payers}
    searchPlaceholder="Search teammates"
    empty="No teammate matches this search."
    clearLabel="Clear payer"
    hint="Who paid and claims the expense."
    onSelect={(next) => {
      payer = next;
    }}
  />
  <Checkbox
    id="expense-reimbursable"
    label="Reimbursable"
    checked={reimbursable}
    hint="Whether the payer gets the money back."
    onChange={(next) => {
      reimbursable = next;
    }}
  />
  <RadioGroup
    label="Approval"
    name="expense-approval"
    value={approval}
    options={approvals}
    onSelect={(next) => {
      approval = next;
    }}
  />
  <Switch
    id="expense-urgent"
    label="Urgent"
    checked={urgent}
    hint="Whether the expense skips the queue."
    onChange={(next) => {
      urgent = next;
    }}
  />
  <TextLink label="Open the receipt" href="#receipt-e-1041" />
  <div>
    <Button label="Save expense" onSelect={() => {}} />
  </div>
</div>
