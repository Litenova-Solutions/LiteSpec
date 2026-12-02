<script lang="ts">
  // The gallery work page: the WorkPage page type with the Claimwick flagged
  // expense review, its surrounding facts beside the decision, and the match,
  // split, and reject branches behind route-backed tabs with one active form.
  import { Textarea, WorkPage } from "@litespec/ui-svelte";

  let matchNote = $state("");
  let splitNote = $state("");
  let rejectReason = $state("");
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Work page</h1>
  <p class="text-sm text-muted-foreground">
    Flagged expense e-1037 with its receipt beside the facts, and the match, split, and reject branches behind tabs.
  </p>
  <WorkPage
    title="Clear flagged expense e-1037"
    description="Decide which branch clears the flagged expense."
    context={{
      title: "Flagged expense",
      document: { title: "Receipt scan", href: "#receipt-e-1037", openLabel: "Open receipt" },
      groups: [
        {
          title: "Details",
          fields: [
            { key: "payer", label: "Payer", value: "A. Okafor" },
            { key: "spentOn", label: "Spent on", value: "2026-11-23", as: "date" },
            { key: "amount", label: "Amount", value: { amount: "9.80", currency: "USD" }, as: "money" },
            { key: "state", label: "State", value: { label: "Flagged", tone: "caution" }, as: "stateBadge" },
          ],
        },
        {
          title: "Flag",
          fields: [
            { key: "rule", label: "Rule", value: "Duplicate of e-1031" },
            { key: "method", label: "Method", value: "Company card" },
          ],
        },
      ],
    }}
    modes={[
      {
        key: "match",
        label: "Match",
        href: "#approvals-e-1037-match",
        commands: [
          { label: "Confirm match", href: "#confirm-match-e-1037", tone: "primary" },
          { label: "Keep flagged", href: "#keep-flagged-e-1037", tone: "secondary" },
        ],
      },
      {
        key: "split",
        label: "Split",
        href: "#approvals-e-1037-split",
        commands: [
          { label: "Confirm split", href: "#confirm-split-e-1037", tone: "primary" },
          { label: "Keep flagged", href: "#keep-flagged-e-1037", tone: "secondary" },
        ],
      },
      {
        key: "reject",
        label: "Reject",
        href: "#approvals-e-1037-reject",
        commands: [
          { label: "Confirm rejection", href: "#confirm-reject-e-1037", tone: "danger" },
          { label: "Keep flagged", href: "#keep-flagged-e-1037", tone: "secondary" },
        ],
      },
    ]}
    activeMode="match"
    state="ready"
    errorText="The flagged expense failed to load."
  >
    {#snippet modeBody(mode: string)}
      {#if mode === "match"}
        <Textarea
          id="work-match-note"
          label="Match note"
          value={matchNote}
          onInput={(value) => (matchNote = value)}
          placeholder="Why this expense matches e-1031."
          hint="The note is stored with the match decision."
        />
      {:else if mode === "split"}
        <Textarea
          id="work-split-note"
          label="Split note"
          value={splitNote}
          onInput={(value) => (splitNote = value)}
          placeholder="How the amount splits across reports."
          hint="The note is stored with the split decision."
        />
      {:else}
        <Textarea
          id="work-reject-reason"
          label="Rejection reason"
          value={rejectReason}
          onInput={(value) => (rejectReason = value)}
          placeholder="Why the expense cannot be cleared."
          hint="The reason is stored with the rejection."
        />
      {/if}
    {/snippet}
  </WorkPage>
</div>
