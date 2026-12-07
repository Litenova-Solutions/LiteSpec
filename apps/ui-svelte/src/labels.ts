// The words the package components show on their own (loading, retry, the
// page window) and the locale they format values in. The app shell sets
// them once, translated, with setUiLabels; a component reads them with
// uiLabels and never hard-codes a word or a locale.
import { getContext, setContext } from "svelte";
import type { Label } from "./types";

export type UiLabels = {
  // The BCP 47 locale every amount, date and figure is formatted in.
  locale: string;
  loading: Label;
  retry: Label;
  pagination: Label;
  previousPage: Label;
  nextPage: Label;
  pageOf: (page: number, pages: number) => Label;
  rangeOf: (first: number, last: number, total: number) => Label;
  close: Label;
  cancel: Label;
  commandSearch: Label;
  commandEmpty: Label;
  showRule: Label;
  moreFilters: Label;
  all: Label;
  tableView: Label;
  chartView: Label;
};

export const englishLabels: UiLabels = {
  locale: "en-US",
  loading: "Loading",
  retry: "Retry",
  pagination: "Pagination",
  previousPage: "Previous page",
  nextPage: "Next page",
  pageOf: (page, pages) => `Page ${page} of ${pages}`,
  rangeOf: (first, last, total) => `${first} to ${last} of ${total}`,
  close: "Close",
  cancel: "Cancel",
  commandSearch: "Search commands",
  commandEmpty: "No matching commands.",
  showRule: "Show rule",
  moreFilters: "More filters",
  all: "All",
  tableView: "Table view",
  chartView: "Chart view",
};

const key = Symbol("litespec-ui-labels");

/** Sets the translated package words for every component below the caller. */
export function setUiLabels(labels: Partial<UiLabels>): void {
  setContext(key, { ...englishLabels, ...labels });
}

/** Reads the package words the app shell set, or the English words. */
export function uiLabels(): UiLabels {
  return getContext<UiLabels | undefined>(key) ?? englishLabels;
}
