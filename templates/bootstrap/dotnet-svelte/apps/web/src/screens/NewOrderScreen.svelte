<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/__SCOPE__-web.new-order" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { placeOrder } from "@__SCOPE__/api";

  interface Props {
    readonly onNavigate: (to: string) => void;
  }

  let { onNavigate }: Props = $props();

  let reference = $state("");
  let subtotal = $state("100.00");
  let submitting = $state(false);
  let errorMessage = $state<string | null>(null);

  async function handleSubmit(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    submitting = true;
    errorMessage = null;

    const parsedSubtotal = Number.parseFloat(subtotal);
    if (!Number.isFinite(parsedSubtotal) || parsedSubtotal <= 0) {
      errorMessage = "Enter a positive EUR net subtotal.";
      submitting = false;
      return;
    }

    const result = await placeOrder({
      reference,
      subtotal: parsedSubtotal,
      currencyCode: "EUR",
    });

    if (result.ok) {
      onNavigate("/");
      return;
    }

    errorMessage = result.problem.detail ?? result.problem.title ?? "Could not place order.";
    submitting = false;
  }
</script>

<section aria-labelledby="new-order-heading">
  <h1 id="new-order-heading">New Order</h1>
  <p>Enter the net subtotal in EUR. VAT is calculated at checkout using half-up minor-unit rounding.</p>

  {#if errorMessage !== null}
    <p role="alert">{errorMessage}</p>
  {/if}

  <form onsubmit={handleSubmit}>
    <div>
      <label for="order-reference">Order reference</label>
      <input
        id="order-reference"
        name="reference"
        required
        maxlength={160}
        placeholder="ORD-2026-0042"
        bind:value={reference}
      />
    </div>

    <div>
      <label for="order-subtotal">Net subtotal (EUR)</label>
      <input
        id="order-subtotal"
        name="subtotal"
        type="number"
        min="0.01"
        step="0.01"
        required
        bind:value={subtotal}
      />
    </div>

    <div>
      <button type="submit" disabled={submitting}>
        {submitting ? "Placing..." : "Place Order"}
      </button>
      <a
        href="/"
        onclick={(event) => {
          event.preventDefault();
          onNavigate("/");
        }}
      >
        Cancel
      </a>
    </div>
  </form>
</section>
