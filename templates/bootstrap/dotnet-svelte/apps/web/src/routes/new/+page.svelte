<script module lang="ts">
  import type { LiteSpecMark } from '#lib/app/litespec-records.ts';

  export const litespec = { implements: 'screen/__SCOPE__-web.new-order' } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from '$app/navigation';
  import { placeOrder } from '@__SCOPE__/api';
  import { Alert, AlertDescription, AlertTitle } from '#lib/components/ui/alert/index.js';
  import { Button } from '#lib/components/ui/button/index.js';
  import { Card, CardContent, CardHeader, CardTitle } from '#lib/components/ui/card/index.js';
  import { Input } from '#lib/components/ui/input/index.js';
  import { Label } from '#lib/components/ui/label/index.js';

  let reference = $state('');
  let subtotal = $state('100.00');
  let submitting = $state(false);
  let errorMessage = $state<string | null>(null);

  async function handleSubmit(event: SubmitEvent) {
    event.preventDefault();
    submitting = true;
    errorMessage = null;

    const parsedSubtotal = Number.parseFloat(subtotal);
    if (!Number.isFinite(parsedSubtotal) || parsedSubtotal <= 0) {
      errorMessage = 'Enter a positive EUR net subtotal.';
      submitting = false;
      return;
    }

    const result = await placeOrder({
      reference,
      subtotal: parsedSubtotal,
      currencyCode: 'EUR',
    });

    if (result.ok) {
      await goto('/');
      return;
    }

    errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not place order.';
    submitting = false;
  }
</script>

<svelte:head>
  <title>New Order - __PROJECT__</title>
</svelte:head>

<section class="max-w-xl space-y-6">
  <div>
    <h1 class="text-2xl font-semibold tracking-tight">New Order</h1>
    <p class="text-sm text-muted-foreground">
      Enter the net subtotal in EUR. VAT is calculated at checkout using half-up minor-unit rounding.
    </p>
  </div>

  {#if errorMessage}
    <Alert variant="destructive">
      <AlertTitle>Could not place order</AlertTitle>
      <AlertDescription>{errorMessage}</AlertDescription>
    </Alert>
  {/if}

  <Card>
    <CardHeader>
      <CardTitle>Order details</CardTitle>
    </CardHeader>
    <CardContent>
      <form class="space-y-4" onsubmit={handleSubmit}>
        <div class="space-y-2">
          <Label for="order-reference">Order reference</Label>
          <Input
            id="order-reference"
            name="reference"
            required
            maxlength={160}
            placeholder="ORD-2026-0042"
            bind:value={reference}
          />
        </div>

        <div class="space-y-2">
          <Label for="order-subtotal">Net subtotal (EUR)</Label>
          <Input
            id="order-subtotal"
            name="subtotal"
            type="number"
            min="0.01"
            step="0.01"
            required
            bind:value={subtotal}
          />
        </div>

        <div class="flex items-center gap-3 pt-2">
          <Button type="submit" disabled={submitting}>
            {submitting ? 'Placing...' : 'Place Order'}
          </Button>
          <Button variant="outline" href="/">Cancel</Button>
        </div>
      </form>
    </CardContent>
  </Card>
</section>
