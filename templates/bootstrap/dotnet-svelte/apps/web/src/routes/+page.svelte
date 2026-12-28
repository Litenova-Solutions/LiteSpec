<script module lang="ts">
  import type { LiteSpecMark } from '#lib/app/litespec-records.ts';

  export const litespec = { implements: 'screen/__SCOPE__-web.expense-claims' } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { onMount } from 'svelte';
  import {
    approveExpenseClaim,
    listExpenseClaims,
    submitExpenseClaim,
    type ListExpenseClaimsResponseItem,
  } from '@__SCOPE__/api';
  import { Alert, AlertDescription, AlertTitle } from '#lib/components/ui/alert/index.js';
  import { Badge } from '#lib/components/ui/badge/index.js';
  import { Button } from '#lib/components/ui/button/index.js';
  import { Card, CardContent, CardHeader, CardTitle } from '#lib/components/ui/card/index.js';

  let claims = $state<ListExpenseClaimsResponseItem[]>([]);
  let loading = $state(true);
  let errorMessage = $state<string | null>(null);
  let busyClaimId = $state<string | null>(null);

  async function refreshClaims() {
    loading = true;
    errorMessage = null;
    const result = await listExpenseClaims();
    if (result.ok) {
      claims = result.data;
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not load expense claims.';
    }
    loading = false;
  }

  async function handleSubmit(claimId: string) {
    busyClaimId = claimId;
    errorMessage = null;
    const result = await submitExpenseClaim(claimId);
    if (result.ok) {
      await refreshClaims();
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not submit expense claim.';
    }
    busyClaimId = null;
  }

  async function handleApprove(claimId: string) {
    busyClaimId = claimId;
    errorMessage = null;
    const result = await approveExpenseClaim(claimId);
    if (result.ok) {
      await refreshClaims();
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not approve expense claim.';
    }
    busyClaimId = null;
  }

  onMount(() => {
    void refreshClaims();
  });
</script>

<svelte:head>
  <title>Expense Claims - __PROJECT__</title>
</svelte:head>

<section class="space-y-6">
  <div class="flex flex-wrap items-center justify-between gap-4">
    <div>
      <h1 class="text-2xl font-semibold tracking-tight">Expense Claims</h1>
      <p class="text-sm text-muted-foreground">
        Claims above EUR 25 require an attached receipt reference before submission.
      </p>
    </div>
    <Button href="/new">Draft Claim</Button>
  </div>

  {#if errorMessage}
    <Alert variant="destructive">
      <AlertTitle>Action refused</AlertTitle>
      <AlertDescription>{errorMessage}</AlertDescription>
    </Alert>
  {/if}

  {#if loading}
    <Card>
      <CardContent class="py-8 text-sm text-muted-foreground">Loading expense claims...</CardContent>
    </Card>
  {:else if claims.length === 0}
    <Card>
      <CardHeader>
        <CardTitle>No expense claims yet</CardTitle>
      </CardHeader>
      <CardContent class="text-sm text-muted-foreground">
        Draft your first expense claim to walk through receipt enforcement and manager approval.
      </CardContent>
    </Card>
  {:else}
    <div class="space-y-3">
      {#each claims as claim (claim.claimId)}
        <Card>
          <CardContent class="flex flex-wrap items-center justify-between gap-4 py-4">
            <div class="space-y-1">
              <div class="flex items-center gap-2">
                <span class="font-medium">{claim.title}</span>
                <Badge variant="outline">{claim.state}</Badge>
              </div>
              <p class="text-sm text-muted-foreground">
                {claim.currency} {claim.amount.toFixed(2)}
                {#if claim.receiptReference}
                  - Receipt: {claim.receiptReference}
                {:else}
                  - No receipt attached
                {/if}
              </p>
            </div>

            <div class="flex items-center gap-2">
              {#if claim.state === 'draft'}
                <Button
                  size="sm"
                  disabled={busyClaimId === claim.claimId}
                  onclick={() => handleSubmit(claim.claimId)}
                >
                  Submit
                </Button>
              {:else if claim.state === 'submitted'}
                <Button
                  size="sm"
                  disabled={busyClaimId === claim.claimId}
                  onclick={() => handleApprove(claim.claimId)}
                >
                  Approve
                </Button>
              {/if}
            </div>
          </CardContent>
        </Card>
      {/each}
    </div>
  {/if}
</section>
