// The state of the check-in list screen of the __PROJECT__ web app: the
// query readback, the worded rows, and the page state the list route
// renders. The route stays thin and renders the template this state names.
import { createQuery } from "@tanstack/svelte-query";
import { screens } from "#lib/app/screen-contracts.generated.ts";
import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
import type { ListPageLabels, ListRow } from "#lib/components/blocks/ListPage.svelte";
import type { TemplateState } from "#lib/components/blocks/template-helpers.js";
import {
  SignInRequiredError,
  toListCheckInsRows,
} from "#lib/modules/health/index.ts";
import { listCheckInsQueryOptions } from "./queries.ts";
import { toListRowsWithStateLabels } from "./view.ts";

/**
 * The check-in list screen state the list route renders.
 * @returns the contract, labels, rows, page state, and row href of the list.
 */
export function checkInListScreen() {
  const words = readerWords();
  const contract = screens["screen/__SCOPE__-app.check-in-list"];
  const screen = $derived(words.current.screens["check-in-list"]);
  const common = $derived(words.current.common);

  const healthChecks = createQuery(() => listCheckInsQueryOptions());
  const stateLabels = $derived<Readonly<Record<string, string>>>(common.checkInStates);

  // The list draws a state as text, so each row carries the state's words.
  const rows = $derived<ListRow[]>(
    toListRowsWithStateLabels(toListCheckInsRows(healthChecks.data?.checkIns ?? []), stateLabels),
  );
  const pageState = $derived<TemplateState>(
    healthChecks.isPending
      ? "loading"
      : healthChecks.error instanceof SignInRequiredError
        ? "forbidden"
        : healthChecks.isError
          ? "error"
          : rows.length === 0
            ? "first-use"
            : "ready",
  );
  const labels = $derived<ListPageLabels>({
    ...screen,
    count: (count: number) => `${count} ${count === 1 ? screen.result : screen.results}`,
    zone: (zone: string) => `${screen.zone} ${zone}`,
  });

  function rowHref(row: ListRow): string {
    const checkInId = String(row.checkInId);
    return (
      contract.leadsTo["screen/__SCOPE__-app.check-in-record"]?.({ checkInId }) ??
      `/check-ins/${checkInId}`
    );
  }

  return {
    contract,
    get labels() {
      return labels;
    },
    get rows() {
      return rows;
    },
    get pageState() {
      return pageState;
    },
    rowHref,
  };
}
