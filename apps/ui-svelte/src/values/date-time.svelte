<script lang="ts">
  // The date of the LiteSpec shared UI package: the one way a page shows a
  // calendar date, with the time beside it when asked, in tabular numerals
  // so a column of dates scans down.
  import { uiLabels } from "../labels";

  type Props = {
    value: string;
    withTime?: boolean | undefined;
  };

  let { value, withTime = false }: Props = $props();

  const labels = uiLabels();

  const text = $derived(formatDate(value, withTime, labels.locale));

  function formatDate(value: string, withTime: boolean, locale: string): string {
    if (Number.isNaN(Date.parse(value))) return value;
    const options: Intl.DateTimeFormatOptions =
      withTime === true ? { dateStyle: "medium", timeStyle: "short" } : { dateStyle: "medium" };
    return new Intl.DateTimeFormat(locale, options).format(new Date(value));
  }
</script>

<time datetime={value} class="whitespace-nowrap tabular-nums">{text}</time>
