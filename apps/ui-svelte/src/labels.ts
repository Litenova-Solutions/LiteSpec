// The words the package components show on their own: loading, retry, the
// page window. The app shell sets them once, translated, with setUiLabels;
// a component reads them with uiLabels and never hard-codes a word.
import { getContext, setContext } from "svelte";
import type { Label } from "./types";

export type UiLabels = {
  loading: Label;
  retry: Label;
  pagination: Label;
  previousPage: Label;
  nextPage: Label;
  pageOf: (page: number, pages: number) => Label;
  rangeOf: (first: number, last: number, total: number) => Label;
};

export const englishLabels: UiLabels = {
  loading: "Loading",
  retry: "Retry",
  pagination: "Pagination",
  previousPage: "Previous page",
  nextPage: "Next page",
  pageOf: (page, pages) => `Page ${page} of ${pages}`,
  rangeOf: (first, last, total) => `${first} to ${last} of ${total}`,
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
