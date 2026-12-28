<script module lang="ts">
  import type { LiteSpecMark } from '#lib/app/litespec-records.ts';

  export const litespec = { implements: 'screen/__SCOPE__-web.new-expense-claim' } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from '$app/navigation';
  import { draftExpenseClaim } from '@__SCOPE__/api';
  import { Alert, AlertDescription, AlertTitle } from '#lib/components/ui/alert/index.js';
  import { Button } from '#lib/components/ui/button/index.js';
  import { Card, CardContent, CardHeader, CardTitle } from '#lib/components/ui/card/index.js';
  import { Input } from '#lib/components/ui/input/index.js';
  import { Label } from '#lib/components/ui/label/index.js';

  let title = $state('');
  let amount = $state('42.50');
  let receiptReference = $state('');
  let submitting = $state(false);
  let errorMessage = $state<string | null>(null);

  async function handleSubmit(event: SubmitEvent) {
    event.preventDefault();
    submitting = true;
    errorMessage = null;

    const parsedAmount = Number.parseFloat(amount);
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      errorMessage = 'Enter a positive EUR amount.';
      submitting = false;
      return;
    }

    const result = await draftExpenseClaim({
      title,
      amount: parsedAmount,
      currencyCode: 'EUR',
      receiptReference: receiptReference.trim() || null,
    });

    if (result.ok) {
      await goto('/');
      return;
    }

    errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not save expense claim.';
    submitting = false;
  }
</script>

<svelte:head>
  <title>New Expense Claim - __PROJECT__</title>
</svelte:head>

<section class="max-w-xl space-y-6">
  <div>
    <h1 class="text-2xl font-semibold tracking-tight">New Expense Claim</h1>
    <p class="text-sm text-muted-foreground">
      Include a receipt reference for any expense strictly above EUR 25.
    </p>
  </div>

  {#if errorMessage}
    <Alert variant="destructive">
      <AlertTitle>Could not draft claim</AlertTitle>
      <AlertDescription>{errorMessage}</AlertDescription>
    </Alert>
  {/if}

  <Card>
    <CardHeader>
      <CardTitle>Claim details</CardTitle>
    </CardHeader>
    <CardContent>
      <form class="space-y-4" onsubmit={handleSubmit}>
        <div class="space-y-2">
          <Label for="claim-title">Title</Label>
          <Input
            id="claim-title"
            name="title"
            required
            maxlength={160}
            placeholder="Client visit train fare"
            bind:value={title}
          />
        </div>

        <div class="space-y-2">
          <Label for="claim-amount">Amount (EUR)</Label>
          <Input
            id="claim-amount"
            name="amount"
            type="number"
            min="0.01"
            step="0.01"
            required
            bind:value={amount}
          />
        </div>

        <div class="space-y-2">
          <Label for="claim-receipt">Receipt reference (optional for claims up to EUR 25)</Label>
          <Input
            id="claim-receipt"
            name="receiptReference"
            placeholder="receipt-2026-0615"
            bind:value={receiptReference}
          />
        </div>

        <div class="flex items-center gap-3 pt-2">
          <Button type="submit" disabled={submitting}>
            {submitting ? 'Saving...' : 'Draft Claim'}
          </Button>
          <Button variant="outline" href="/">Cancel</Button>
        </div>
      </form>
    </CardContent>
  </Card>
</section>
