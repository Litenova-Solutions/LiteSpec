// The state of the check-in record screen of the __PROJECT__ web app: the
// query readback, the record, and the page state the record route renders.
// The route stays thin and renders the template this state names.
import { createQuery } from "@tanstack/svelte-query";
import { screens } from "#lib/app/screen-contracts.generated.ts";
import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
import type { DetailPageLabels, DetailRecord } from "#lib/components/blocks/DetailPage.svelte";
import { checkInStateTone } from "#lib/components/product/check-in-state.ts";
import { SignInRequiredError, toReadCheckInRecord } from "#lib/modules/health/index.ts";
import { readCheckInQueryOptions } from "./queries.ts";
import { recordPageStateOf } from "./view.ts";

/**
 * The check-in record screen state the record route renders.
 * @param checkInIdOf reads the routed check-in identifier as it changes.
 * @returns the contract, labels, record, page state, and back href.
 */
export function checkInRecordScreen(checkInIdOf: () => string) {
  const words = readerWords();
  const contract = screens["screen/__SCOPE__-app.check-in-record"];
  const screen = $derived(words.current.screens["check-in-record"]);
  const common = $derived(words.current.common);
  const listHref = $derived(
    contract.leadsTo["screen/__SCOPE__-app.check-in-list"]?.() ?? "/check-ins",
  );

  const healthCheck = createQuery(() => readCheckInQueryOptions({ checkInId: checkInIdOf() }));
  const record = $derived<DetailRecord | null>(
    healthCheck.data == null ? null : toReadCheckInRecord(healthCheck.data),
  );
  const pageState = $derived(
    recordPageStateOf({
      pending: healthCheck.isPending,
      forbidden: healthCheck.error instanceof SignInRequiredError,
      error: healthCheck.isError,
      hasRecord: record != null,
    }),
  );
  const labels = $derived<DetailPageLabels>({
    ...screen,
    documentTitle: record == null ? undefined : `${screen.title} ${record.checkInId}`,
    retry: common.retry,
    choices: { state: common.checkInStates },
    tones: { state: { recorded: checkInStateTone("recorded") } },
  });

  return {
    contract,
    get labels() {
      return labels;
    },
    get record() {
      return record;
    },
    get pageState() {
      return pageState;
    },
    get backHref() {
      return listHref;
    },
  };
}
