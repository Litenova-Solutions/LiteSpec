<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-web.orders" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { onMount } from "svelte";
  import {
    confirmOrder,
    listOrders,
    refundOrder,
    type ListOrdersResponseItem,
  } from "@__SCOPE__/api";

  interface Props {
    readonly onNavigate: (to: string) => void;
  }

  let { onNavigate }: Props = $props();

  let orders = $state<ListOrdersResponseItem[]>([]);
  let loading = $state(true);
  let errorMessage = $state<string | null>(null);
  let busyOrderId = $state<string | null>(null);

  function remainingRefundable(order: ListOrdersResponseItem): number {
    return Math.max(0, Number((order.grossTotal - order.refundedAmount).toFixed(2)));
  }

  async function refreshOrders(): Promise<void> {
    loading = true;
    errorMessage = null;
    const result = await listOrders();
    if (result.ok) {
      orders = result.data;
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? "Could not load orders.";
    }
    loading = false;
  }

  async function handleConfirm(orderId: string): Promise<void> {
    busyOrderId = orderId;
    errorMessage = null;
    const result = await confirmOrder(orderId);
    if (result.ok) {
      await refreshOrders();
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? "Could not confirm order.";
    }
    busyOrderId = null;
  }

  async function handleRefund(orderId: string, amount: number): Promise<void> {
    busyOrderId = orderId;
    errorMessage = null;
    const result = await refundOrder(orderId, { amount });
    if (result.ok) {
      await refreshOrders();
    } else {
      errorMessage = result.problem.detail ?? result.problem.title ?? "Could not refund order.";
    }
    busyOrderId = null;
  }

  onMount(() => {
    void refreshOrders();
  });
</script>

<section aria-labelledby="orders-heading">
  <h1 id="orders-heading">Orders</h1>
  <p>Orders calculate VAT at placement and cap cumulative refunds at the captured gross total.</p>
  <a
    href="/new"
    onclick={(event) => {
      event.preventDefault();
      onNavigate("/new");
    }}
  >
    Place Order
  </a>

  {#if errorMessage !== null}
    <p role="alert">{errorMessage}</p>
  {/if}

  {#if loading}
    <p>Loading orders...</p>
  {:else if orders.length === 0}
    <p>No orders yet. Place your first order to walk through VAT calculation, confirmation, and capped refunds.</p>
  {:else}
    <ul>
      {#each orders as order (order.orderId)}
        <li>
          <strong>{order.reference}</strong> ({order.state}) - Net {order.currency} {order.subtotal.toFixed(2)} + VAT {order.currency} {order.vatAmount.toFixed(2)} = Gross {order.currency} {order.grossTotal.toFixed(2)}
          {#if order.refundedAmount > 0}
            - Refunded {order.currency} {order.refundedAmount.toFixed(2)}
          {/if}
          {#if order.state === "draft"}
            <button
              type="button"
              disabled={busyOrderId === order.orderId}
              onclick={() => void handleConfirm(order.orderId)}
            >
              Confirm
            </button>
          {:else if order.state === "confirmed" && remainingRefundable(order) > 0}
            <button
              type="button"
              disabled={busyOrderId === order.orderId}
              onclick={() => void handleRefund(order.orderId, remainingRefundable(order))}
            >
              Refund {order.currency} {remainingRefundable(order).toFixed(2)}
            </button>
          {/if}
        </li>
      {/each}
    </ul>
  {/if}
</section>
