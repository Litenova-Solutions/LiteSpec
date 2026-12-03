<script lang="ts">
  // The gallery fields page: every field of the package with Claimwick expense
  // data, including a long title and a full option list as stress content.
  import {
    Button,
    Checkbox,
    Combobox,
    CountryField,
    CurrencyField,
    DateField,
    FileField,
    MoneyField,
    RadioGroup,
    SegmentedControl,
    Select,
    Switch,
    TextField,
    TextLink,
    Textarea,
  } from "@litespec/ui-svelte";
  import PlusIcon from "#lib/plus-icon.svelte";

  let title = $state("Team lunch after the quarterly release review with the platform, finance and support teams");
  let notes = $state("Twelve covers, one receipt stapled to the claim.");
  let amount = $state("132.00");
  let spentOn = $state("2026-11-27");
  let expenseState = $state<string | null>("Submitted");
  let payer = $state<string | null>("a-owusu");
  let payerEmail = $state("ama.owusu@example.com");
  let country = $state<string | null>("CZ");
  let currency = $state<string | null>("USD");
  let category = $state<string | null>("rail");
  let receiptCount = $state(0);
  let flagged = $state(true);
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

  const categories = [
    { value: "rail", label: "Rail fares", group: "Travel" },
    { value: "flights", label: "Flights", group: "Travel" },
    { value: "hotels", label: "Hotels", group: "Travel" },
    { value: "meals", label: "Team meals", group: "Office" },
    { value: "supplies", label: "Office supplies", group: "Office" },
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
  <TextField
    id="expense-payer-email"
    label="Payer email"
    type="email"
    autocomplete="email"
    inputmode="email"
    value={payerEmail}
    hint="Where the reimbursement confirmation goes."
    onInput={(next) => {
      payerEmail = next;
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
  <CountryField
    id="expense-country"
    label="Country of purchase"
    value={country}
    searchPlaceholder="Search countries"
    empty="No country matches this search."
    clearLabel="Clear country"
    hint="Where the money was spent."
    onChange={(next) => {
      country = next;
    }}
  />
  <CurrencyField
    id="expense-currency"
    label="Currency"
    value={currency}
    searchPlaceholder="Search currencies"
    empty="No currency matches this search."
    clearLabel="Clear currency"
    common={["USD", "EUR", "GBP"]}
    commonLabel="Common currencies"
    hint="The currency the receipt totals."
    onChange={(next) => {
      currency = next;
    }}
  />
  <Combobox
    id="expense-category"
    label="Category"
    value={category}
    options={categories}
    searchPlaceholder="Search categories"
    empty="No category matches this search."
    clearLabel="Clear category"
    hint="The kind of cost this expense claims."
    onSelect={(next) => {
      category = next;
    }}
  />
  <FileField
    id="expense-receipt"
    label="Receipt photo"
    dropPrompt="Drop the receipt photo here or choose a file."
    chosenLabel="Chosen files"
    accept="image/*"
    hint={receiptCount === 0
      ? "Add a photo of the receipt for this expense."
      : receiptCount === 1
        ? "1 receipt photo attached to this expense."
        : `${receiptCount} receipt photos attached to this expense.`}
    onFiles={(files) => {
      receiptCount = files.length;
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
  <div>
    <Button label="New expense" leadingIcon={PlusIcon} onSelect={() => {}} />
  </div>
  <div>
    <Button label="Saving expense" pending onSelect={() => {}} />
  </div>
  <div>
    <Button
      label="Flag expense"
      tone="secondary"
      pressed={flagged}
      onSelect={() => {
        flagged = !flagged;
      }}
    />
  </div>
</div>
