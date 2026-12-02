<script lang="ts">
  // The gallery section page: the Claimwick expense record on the one flat
  // surface, with its lines past the subsection divider instead of a nested
  // card.
  import { PropertyList, Section, Subsection } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Section</h1>
  <p class="text-sm text-muted-foreground">
    The expense record card with its lines past the subsection divider.
  </p>
  <Section
    heading="Team lunch after the quarterly release review with the platform, finance and support teams"
    description="Expense e-1041 submitted by A. Okafor for approval and reimbursement."
    action={{ label: "Approve", href: "#approve-e-1041", tone: "primary" }}
    footer="Submitted on 2026-11-27 by company card."
  >
    <PropertyList
      items={[
        { key: "payer", label: "Payer", value: "A. Okafor" },
        { key: "spentOn", label: "Spent on", value: "2026-11-27" },
        { key: "amount", label: "Amount", value: "$132.00" },
        { key: "state", label: "State", value: "Submitted" },
      ]}
    />
    <Subsection title="Lines">
      <PropertyList
        items={[
          { key: "line-1", label: "Set menu for six", value: "$118.00" },
          { key: "line-2", label: "Service charge", value: "$14.00" },
        ]}
      />
    </Subsection>
  </Section>
</div>
