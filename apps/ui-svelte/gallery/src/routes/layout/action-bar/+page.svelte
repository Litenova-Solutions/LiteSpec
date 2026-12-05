<script lang="ts">
  // The gallery action bar page: the Claimwick approval bar with its single
  // primary beside Cancel, and the rework bar with its danger action.
  import { ActionBar, Button } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Action Bar</h1>
  <p class="text-sm text-muted-foreground">
    The approval bar shows Approve before Cancel with Approve as the single primary.
  </p>
  <h2 class="text-lg font-medium">Approval</h2>
  <ActionBar>
    <Button label="Approve" href="#approve-e-1041" tone="primary" />
    <Button label="Cancel" href="#expenses" tone="secondary" />
  </ActionBar>
  <h2 class="text-lg font-medium">Rework</h2>
  <ActionBar>
    <Button label="Request changes" href="#request-changes-e-1041" tone="primary" />
    <Button label="Refuse expense" href="#refuse-e-1041" tone="danger" />
  </ActionBar>
</div>
