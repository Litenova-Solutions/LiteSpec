// The prefetch of the home screen of the __PROJECT__ web app: warms the
// check-in list the home screen offers, so opening the list from home
// shows its rows at once. A failed prefetch is ignored here; the list
// page shows its own problem state and retries.
import { noop, type QueryClient } from "@tanstack/svelte-query";
import { listCheckInsQueryOptions } from "./queries.ts";

/**
 * Warms the check-in list query in the shared query client.
 * @param queryClient the query client the route load received.
 */
export async function prefetchHome(queryClient: QueryClient): Promise<void> {
  const options = listCheckInsQueryOptions();
  await queryClient
    .query({ queryKey: options.queryKey, queryFn: options.queryFn })
    .catch(noop);
}
