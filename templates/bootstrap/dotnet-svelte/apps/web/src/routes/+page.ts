// The load behind the screen/__SCOPE__-app.home route: warms the check-in list the
// home screen offers, so opening the list from home shows its rows at once.
// A failed prefetch is ignored here; the list page shows its own problem state and retries.
import { noop } from "@tanstack/svelte-query";
import { listCheckInsQueryOptions } from "#lib/modules/health/index.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent }) => {
  const { queryClient } = await parent();
  const prefetchListCheckIns = listCheckInsQueryOptions();
  await queryClient.query({ queryKey: prefetchListCheckIns.queryKey, queryFn: prefetchListCheckIns.queryFn }).catch(noop);
  return {};
};
