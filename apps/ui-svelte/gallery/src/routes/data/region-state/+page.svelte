<script lang="ts">
  // The gallery region state page: the RegionState composite in its loading,
  // error, forbidden, and ready states with Claimwick expense sentences.
  import { RegionState } from "@litespec/ui-svelte";
  import type { LoadState } from "@litespec/ui-svelte";

  let expensesState: LoadState | "forbidden" = $state("error");
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Region State</h1>
  <p class="text-sm text-muted-foreground">The loading, error, forbidden, and ready states of one expense region.</p>
  <section class="grid gap-4">
    <h2 class="text-lg font-medium">Loading</h2>
    <RegionState
      state="loading"
      errorText="The expense region failed to load."
      forbiddenText="This expense region is limited to approvers."
    >
      <p class="text-sm">Never shown while loading.</p>
    </RegionState>
  </section>
  <section class="grid gap-4">
    <h2 class="text-lg font-medium">Error with retry</h2>
    <RegionState
      state={expensesState}
      errorText="The expense region failed to load."
      forbiddenText="This expense region is limited to approvers."
      onRetry={() => (expensesState = "ready")}
    >
      <p class="text-sm">Rail fare to client site, $84.20, submitted 2026-11-28.</p>
    </RegionState>
  </section>
  <section class="grid gap-4">
    <h2 class="text-lg font-medium">Forbidden</h2>
    <RegionState
      state="forbidden"
      errorText="The expense region failed to load."
      forbiddenText="This expense region is limited to approvers."
    >
      <p class="text-sm">Never shown without approval rights.</p>
    </RegionState>
  </section>
  <section class="grid gap-4">
    <h2 class="text-lg font-medium">Ready</h2>
    <RegionState
      state="ready"
      errorText="The expense region failed to load."
      forbiddenText="This expense region is limited to approvers."
    >
      <p class="text-sm">Taxi from the airport, $46.50, reimbursed 2026-11-25.</p>
    </RegionState>
  </section>
</div>
