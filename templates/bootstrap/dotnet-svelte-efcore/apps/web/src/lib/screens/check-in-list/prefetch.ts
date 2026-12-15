// The prefetch of the check-in list screen of the __PROJECT__ web app:
// warms the query cache the list page reads back, so the first paint
// already has its rows. A failed prefetch is ignored here; the page shows
// its own problem state and retries.
import { noop, type QueryClient } from "@tanstack/svelte-query";
import { listCheckInsQueryOptions } from "./queries.ts";

/**
 * Warms the check-in list query in the shared query client.
 * @param queryClient the query client the route load received.
 */
export async function prefetchCheckInList(queryClient: QueryClient): Promise<void> {
  const options = listCheckInsQueryOptions();
  await queryClient
    .query({ queryKey: options.queryKey, queryFn: options.queryFn })
    .catch(noop);
}
