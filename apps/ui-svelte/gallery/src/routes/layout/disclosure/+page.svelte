<script lang="ts">
  // The gallery disclosure page: the Claimwick expense line detail and the
  // receipt note, each behind its own labeled trigger.
  import { Disclosure, PropertyList } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Disclosure</h1>
  <p class="text-sm text-muted-foreground">
    The line detail and the receipt note for expense e-1041, each behind its own trigger.
  </p>
  <Disclosure title="Line detail" description="Two lines charged against the November team budget.">
    <PropertyList
      items={[
        { key: "line-1", label: "Set menu for six", value: "$118.00" },
        { key: "line-2", label: "Service charge", value: "$14.00" },
      ]}
    />
  </Disclosure>
  <Disclosure title="Receipt note">
    <p class="text-sm text-muted-foreground">
      The card receipt lists the set menu and the service charge on one slip, kept with the November statements.
    </p>
  </Disclosure>
</div>
