<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/web.invoice-list" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import PageFrame from "$lib/components/blocks/page-frame.svelte";
  import Money from "#lib/domain/money.svelte";
  import { screens } from "#lib/app/screen-contracts.generated.ts";
  import { loadInvoices } from "#lib/modules/billing/list-invoices/client.ts";

  const rows = loadInvoices();
  const href = screens["screen/web.invoice-list"].href;

  function retry(): void {
    void goto("/invoices");
  }
</script>

<PageFrame>
  <a href="/invoices/new">New invoice</a>
  <Money amount={1} />
</PageFrame>
