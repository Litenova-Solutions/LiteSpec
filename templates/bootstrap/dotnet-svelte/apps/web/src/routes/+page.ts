// The load behind the screen/__SCOPE__-app.home route: warms the query cache the page reads back,
// so the first paint already has its rows. A failed prefetch is ignored here;
// the page shows its own problem state and retries.
import { noop } from "@tanstack/svelte-query";
import { listCheckInsQueryOptions } from "#lib/modules/health/index.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent }) => {
  const { queryClient } = await parent();
  const prefetchListCheckIns = listCheckInsQueryOptions();
  await queryClient.query({ queryKey: prefetchListCheckIns.queryKey, queryFn: prefetchListCheckIns.queryFn }).catch(noop);
  return {};
};
