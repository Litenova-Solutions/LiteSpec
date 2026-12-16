// The prefetch of the check-in list screen of the __PROJECT__ web app:
// warms the query cache the list page reads back, so the first paint
// already has its rows. A failed prefetch is ignored here; the page shows
// its own problem state and retries.
import { type QueryClient } from "@tanstack/svelte-query";
import { listCheckInsQueryOptions } from "./queries.ts";

/**
 * Warms the check-in list query in the shared query client.
 * @param queryClient the query client the route load received.
 * @param fetchFn SvelteKit's fetch for SSR-aware requests.
 */
export async function prefetchCheckInList(
  queryClient: QueryClient,
  fetchFn?: typeof fetch,
): Promise<void> {
  const options = listCheckInsQueryOptions(fetchFn);
  await queryClient.prefetchQuery(options).catch(() => undefined);
}
