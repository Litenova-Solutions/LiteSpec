<script lang="ts">
  // The currency field of the LiteSpec shared UI package: the searchable
  // choice of one ISO 4217 currency for a Claimwick fact such as the currency
  // of a travel expense. The list comes from Intl.supportedValuesOf with names
  // from Intl.DisplayNames in the label locale, sorted in that locale; the
  // value and the change carry the three-letter code.
  import Combobox from "./combobox.svelte";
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
    common?: string[] | undefined;
    commonLabel?: Label | undefined;
    currencies?: string[] | undefined;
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
    common,
    commonLabel,
    currencies,
    hint,
    error,
    disabled = false,
    required = false,
  }: Props = $props();

  const labels = uiLabels();

  // The common codes draw first as their own group in the order given; the
  // remaining codes follow sorted by their translated name. A common code
  // outside the allowed list is dropped.
  const options = $derived.by(() => {
    const names = new Intl.DisplayNames([labels.locale], { type: "currency" });
    const allowed = currencies ?? Intl.supportedValuesOf("currency");
    const favored = new Set(common ?? []);
    const labelOf = (code: string): Label => names.of(code) ?? code;
    const favoredOptions = (common ?? [])
      .filter((code) => allowed.includes(code))
      .map((code) => ({ value: code, label: labelOf(code), group: commonLabel }));
    const restOptions = allowed
      .filter((code) => !favored.has(code))
      .map((code) => ({ value: code, label: labelOf(code) }))
      .sort((left, right) => left.label.localeCompare(right.label, labels.locale));
    return [...favoredOptions, ...restOptions];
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
