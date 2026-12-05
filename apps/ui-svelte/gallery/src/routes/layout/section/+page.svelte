<script lang="ts">
  // The gallery section page: the Claimwick expense record on the one flat
  // surface, with its lines past the subsection divider instead of a nested
  // card. The two area examples below add the bank area mark, the meta pill,
  // and the source footer, once on the outlined surface and once on the
  // filled surface.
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
  <h2 class="text-lg font-medium">Outlined surface with area</h2>
  <div data-surface="outlined" class="grid gap-6">
    <Section
      heading="Bank card charges awaiting review"
      description="Three bank card lines scoped to the bank area."
      meta="3 lines"
      area={{ key: "bank", slot: 1 }}
      source={{
        label: "Policy travel-04 governs bank card lines.",
        href: "#policy-travel-04",
        linkLabel: "Read policy",
      }}
    >
      <PropertyList
        items={[
          { key: "taxi", label: "Airport taxi", value: "$46.50" },
          { key: "rail", label: "Rail fare", value: "$38.20" },
          { key: "meal", label: "Client lunch", value: "$64.00" },
        ]}
      />
    </Section>
  </div>
  <h2 class="text-lg font-medium">Filled surface with area</h2>
  <div data-surface="filled" class="grid gap-6">
    <Section
      heading="Client entertaining total for November"
      description="One bank area total with its source line and policy link."
      meta="Updated Nov 2026"
      area={{ key: "bank", slot: 1 }}
      source={{
        label: "Per-diem caps follow the 2026 table.",
        href: "#per-diem-2026",
        linkLabel: "View table",
      }}
    >
      <PropertyList
        items={[
          { key: "total", label: "Total", value: "$176.80" },
          { key: "receipts", label: "Receipts", value: "3 of 3 attached" },
        ]}
      />
    </Section>
  </div>
</div>
