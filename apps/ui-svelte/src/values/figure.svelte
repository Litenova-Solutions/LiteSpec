<script lang="ts">
  // The figure of the LiteSpec shared UI package: the one way a page shows
  // a plain number such as a total, in tabular numerals so a column of
  // figures scans down. The optional currency appends its code after the
  // figure, and split decimals draws the fraction smaller and muted.
  import { uiLabels } from "../labels";

  type Props = {
    value: number | string;
    currency?: string | undefined;
    splitDecimals?: boolean | undefined;
  };

  let { value, currency, splitDecimals = false }: Props = $props();

  const labels = uiLabels();

  const formatted = $derived(
    typeof value === "number" ? new Intl.NumberFormat(labels.locale).format(value) : value,
  );

  function splitNumber(val: number, locale: string): { integer: string; fraction: string } {
    const parts = new Intl.NumberFormat(locale).formatToParts(val);
    const decimalIndex = parts.findIndex((part) => part.type === "decimal");
    if (decimalIndex === -1) return { integer: parts.map((part) => part.value).join(""), fraction: "" };
    return {
      integer: parts
        .slice(0, decimalIndex)
        .map((part) => part.value)
        .join(""),
      fraction: parts
        .slice(decimalIndex)
        .map((part) => part.value)
        .join(""),
    };
  }

  function splitText(val: string): { integer: string; fraction: string } {
    const match = val.match(/([.,]\d{2})$/);
    const fraction = match?.[1];
    if (fraction === undefined) return { integer: val, fraction: "" };
    return { integer: val.slice(0, -fraction.length), fraction };
  }

  const split = $derived(
    !splitDecimals
      ? null
      : typeof value === "number"
        ? splitNumber(value, labels.locale)
        : splitText(value),
  );

  const hasCurrency = $derived(currency !== undefined && currency !== "");
</script>

{#if split === null}
  <span class="whitespace-nowrap tabular-nums"
    >{formatted}{#if hasCurrency}
      {" "}{currency}{/if}</span
  >
{:else}
  <span class="whitespace-nowrap tabular-nums"
    >{split.integer}{#if split.fraction !== ""}<span
        class="ui-fig-dec text-sm font-medium text-muted-foreground">{split.fraction}</span
      >{/if}{#if hasCurrency}
      {" "}{currency}{/if}</span
  >
{/if}
