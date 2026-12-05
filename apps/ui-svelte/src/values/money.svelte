<script lang="ts">
  // The money amount of the LiteSpec shared UI package: the one way a page
  // shows a monetary amount, with its ISO 4217 currency and tabular
  // numerals so a column of amounts scans down.
  import { uiLabels } from "../labels";

  type Props = {
    amount: string;
    currency: string;
  };

  let { amount, currency }: Props = $props();

  const labels = uiLabels();

  const text = $derived(formatAmount(amount, currency, labels.locale));

  function formatAmount(amount: string, currency: string, locale: string): string {
    const numeric = Number(amount);
    if (!Number.isFinite(numeric)) return `${amount} ${currency}`;
    try {
      return new Intl.NumberFormat(locale, { style: "currency", currency }).format(numeric);
    } catch {
      return `${amount} ${currency}`;
    }
  }
</script>

<span class="whitespace-nowrap tabular-nums">{text}</span>
