<script lang="ts">
  // The gallery record page: the Claimwick expense record with its receipt
  // beside the facts, once submitted behind address-backed tabs and once as
  // a draft on flat sections, with the commands following the active mode.
  import { RecordPage } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Record page</h1>
  <p class="text-sm text-muted-foreground">
    Expense e-1041 submitted with its receipt beside the facts, and expense e-1042 as a draft on flat sections.
  </p>
  <RecordPage
    title="Team lunch after the quarterly release review with the platform, finance and support teams"
    recordState={{ label: "Submitted", tone: "info" }}
    modes={[
      {
        key: "draft",
        label: "Draft",
        commands: [
          { label: "Submit", href: "#submit-e-1041", tone: "primary" },
          { label: "Delete", href: "#delete-e-1041", tone: "danger" },
        ],
      },
      {
        key: "submitted",
        label: "Submitted",
        commands: [{ label: "Withdraw", href: "#withdraw-e-1041", tone: "secondary" }],
      },
    ]}
    activeMode="submitted"
    document={{ title: "Receipt scan", href: "#receipt-e-1041", openLabel: "Open receipt" }}
    tabs={[
      {
        key: "overview",
        label: "Overview",
        href: "#expenses-e-1041-overview",
        groups: [
          {
            title: "Details",
            fields: [
              { key: "payer", label: "Payer", value: "A. Okafor" },
              { key: "spentOn", label: "Spent on", value: "2026-11-27", as: "date" },
              { key: "amount", label: "Amount", value: { amount: "132.00", currency: "USD" }, as: "money" },
              { key: "method", label: "Method", value: "Company card" },
            ],
          },
          {
            title: "Approval",
            fields: [
              { key: "approver", label: "Approver", value: "M. Reyes" },
              { key: "state", label: "State", value: { label: "Submitted", tone: "info" }, as: "stateBadge" },
            ],
          },
        ],
      },
      {
        key: "payments",
        label: "Payments",
        href: "#expenses-e-1041-payments",
        groups: [
          {
            title: "Payments",
            fields: [
              { key: "paidOn", label: "Paid on", value: "2026-11-28", as: "date" },
              { key: "paidAmount", label: "Paid amount", value: { amount: "132.00", currency: "USD" }, as: "money" },
            ],
          },
        ],
      },
      {
        key: "history",
        label: "History",
        href: "#expenses-e-1041-history",
        groups: [
          {
            title: "History",
            fields: [
              { key: "submitted", label: "Submitted", value: "2026-11-27", as: "date" },
              { key: "approved", label: "Approved", value: "2026-11-28", as: "date" },
            ],
          },
        ],
      },
    ]}
    activeTab="overview"
    lines={[
      {
        key: "lines",
        title: "Expense lines",
        rows: [
          {
            title: "Set menu for six",
            fields: [
              { key: "description", label: "Description", value: "Set menu for six" },
              { key: "amount", label: "Amount", value: { amount: "118.00", currency: "USD" }, as: "money" },
            ],
          },
          {
            title: "Service charge",
            fields: [
              { key: "description", label: "Description", value: "Service charge" },
              { key: "amount", label: "Amount", value: { amount: "14.00", currency: "USD" }, as: "money" },
            ],
          },
        ],
      },
    ]}
    aside={[
      {
        title: "Audit trail",
        fields: [
          { key: "source", label: "Source", value: "Receipt scan" },
          { key: "enteredBy", label: "Entered by", value: "A. Okafor" },
        ],
      },
    ]}
    state="ready"
    errorText="The expense record failed to load."
  />
  <RecordPage
    title="Rail fare to client site"
    recordState={{ label: "Draft", tone: "info" }}
    commands={[
      { label: "Submit", href: "#submit-e-1042", tone: "primary" },
      { label: "Delete", href: "#delete-e-1042", tone: "danger" },
    ]}
    sections={[
      {
        title: "Details",
        fields: [
          { key: "payer", label: "Payer", value: "A. Okafor" },
          { key: "spentOn", label: "Spent on", value: "2026-11-28", as: "date" },
          { key: "amount", label: "Amount", value: { amount: "84.20", currency: "USD" }, as: "money" },
        ],
      },
      {
        title: "Payment",
        fields: [{ key: "method", label: "Method", value: "Company card" }],
      },
    ]}
    state="ready"
    errorText="The expense record failed to load."
  />
</div>
