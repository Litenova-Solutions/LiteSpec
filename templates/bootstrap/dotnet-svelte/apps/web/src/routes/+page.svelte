<script module lang="ts">
  import type { LiteSpecMark } from '#lib/app/litespec-records.ts';

  export const litespec = { implements: 'screen/__SCOPE__-web.orders' } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { onMount } from 'svelte';
  import {
    confirmOrder,
    listOrders,
    refundOrder,
    type ListOrdersResponseItem,
  } from '@__SCOPE__/api';
  import { Alert, AlertDescription, AlertTitle } from '#lib/components/ui/alert/index.js';
  import { Badge } from '#lib/components/ui/badge/index.js';
  import { Button } from '#lib/components/ui/button/index.js';
  import { Card, CardContent, CardHeader, CardTitle } from '#lib/components/ui/card/index.js';

  let orders = $state<ListOrdersResponseItem[]>([]);
  let loading = $state(true);
  let errorMessage = $state<string | null>(null);
  let busyOrderId = $state<string | null>(null);

  async function refreshOrders() {
    loading = true;
    errorMessage = null;
    const result = await listOrders();
    if (result.ok) {
      orders = result.data;
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not load orders.';
    }
    loading = false;
  }

  async function handleConfirm(orderId: string) {
    busyOrderId = orderId;
    errorMessage = null;
    const result = await confirmOrder(orderId);
    if (result.ok) {
      await refreshOrders();
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not confirm order.';
    }
    busyOrderId = null;
  }

  async function handleRefund(orderId: string, amount: number) {
    busyOrderId = orderId;
    errorMessage = null;
    const result = await refundOrder(orderId, { amount });
    if (result.ok) {
      await refreshOrders();
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? 'Could not refund order.';
    }
    busyOrderId = null;
  }

  onMount(() => {
    void refreshOrders();
  });
</script>

<svelte:head>
  <title>Orders - __PROJECT__</title>
</svelte:head>

<section class="space-y-6">
  <div class="flex flex-wrap items-center justify-between gap-4">
    <div>
      <h1 class="text-2xl font-semibold tracking-tight">Orders</h1>
      <p class="text-sm text-muted-foreground">
        Orders calculate VAT at placement and cap cumulative refunds at the captured gross total.
      </p>
    </div>
    <Button href="/new">Place Order</Button>
  </div>

  {#if errorMessage}
    <Alert variant="destructive">
      <AlertTitle>Action refused</AlertTitle>
      <AlertDescription>{errorMessage}</AlertDescription>
    </Alert>
  {/if}

  {#if loading}
    <Card>
      <CardContent class="py-8 text-sm text-muted-foreground">Loading orders...</CardContent>
    </Card>
  {:else if orders.length === 0}
    <Card>
      <CardHeader>
        <CardTitle>No orders yet</CardTitle>
      </CardHeader>
      <CardContent class="text-sm text-muted-foreground">
        Place your first order to walk through VAT calculation, confirmation, and capped refunds.
      </CardContent>
    </Card>
  {:else}
    <div class="space-y-3">
      {#each orders as order (order.orderId)}
        {@const remaining = Math.max(0, Number((order.grossTotal - order.refundedAmount).toFixed(2)))}
        <Card>
          <CardContent class="flex flex-wrap items-center justify-between gap-4 py-4">
            <div class="space-y-1">
              <div class="flex items-center gap-2">
                <span class="font-medium">{order.reference}</span>
                <Badge variant="outline">{order.state}</Badge>
              </div>
              <p class="text-sm text-muted-foreground">
                Net {order.currency} {order.subtotal.toFixed(2)} + VAT {order.currency} {order.vatAmount.toFixed(2)} = Gross {order.currency} {order.grossTotal.toFixed(2)}
                {#if order.refundedAmount > 0}
                  - Refunded {order.currency} {order.refundedAmount.toFixed(2)}
                {/if}
              </p>
            </div>

            <div class="flex items-center gap-2">
              {#if order.state === 'draft'}
                <Button
                  size="sm"
                  disabled={busyOrderId === order.orderId}
                  onclick={() => handleConfirm(order.orderId)}
                >
                  Confirm
                </Button>
              {:else if order.state === 'confirmed' && remaining > 0}
                <Button
                  size="sm"
                  variant="outline"
                  disabled={busyOrderId === order.orderId}
                  onclick={() => handleRefund(order.orderId, remaining)}
                >
                  Refund {order.currency} {remaining.toFixed(2)}
                </Button>
              {/if}
            </div>
          </CardContent>
        </Card>
      {/each}
    </div>
  {/if}
</section>
