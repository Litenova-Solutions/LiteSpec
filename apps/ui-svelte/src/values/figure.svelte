<script lang="ts">
  // The figure of the LiteSpec shared UI package: the one way a page shows
  // a plain number such as a total, in tabular numerals so a column of
  // figures scans down.
  import { uiLabels } from "../labels";

  type Props = {
    value: number | string;
  };

  let { value }: Props = $props();

  const labels = uiLabels();

  const text = $derived(typeof value === "number" ? new Intl.NumberFormat(labels.locale).format(value) : value);
</script>

<span class="whitespace-nowrap tabular-nums">{text}</span>
