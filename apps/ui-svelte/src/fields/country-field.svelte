<script lang="ts">
  // The country field of the LiteSpec shared UI package: the searchable
  // choice of one country for a Claimwick fact such as the country where a
  // travel expense was spent. Names come from Intl.DisplayNames in the label
  // locale, sorted by name; the value and the change carry the two-letter code.
  import Combobox from "./combobox.svelte";
  import { COUNTRY_CODES } from "./country-codes";
  import { uiLabels } from "../labels";
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    value: string | null;
    onChange: (value: string | null) => void;
    searchPlaceholder: Label;
    empty: Label;
    clearLabel?: Label | undefined;
    countries?: string[] | undefined;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
  };

  let {
    id,
    label,
    value,
    onChange,
    searchPlaceholder,
    empty,
    clearLabel,
    countries,
    hint,
    error,
    disabled = false,
    required = false,
  }: Props = $props();

  const labels = uiLabels();

  const options = $derived.by(() => {
    const names = new Intl.DisplayNames([labels.locale], { type: "region" });
    return (countries ?? COUNTRY_CODES)
      .map((code) => ({ value: code, label: names.of(code) ?? code }))
      .sort((a, b) => a.label.localeCompare(b.label, labels.locale));
  });
</script>

<Combobox
  {id}
  {label}
  {value}
  {options}
  onSelect={onChange}
  {searchPlaceholder}
  {empty}
  {clearLabel}
  {hint}
  {error}
  {disabled}
  {required}
/>
