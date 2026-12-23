// The prefetch of the home screen of the __PROJECT__ web app: warms the
// check-in list the home screen offers, so opening the list from home
// shows its rows at once. A failed prefetch is ignored here; the list
// page shows its own problem state and retries.
import { type QueryClient } from "@tanstack/svelte-query";
import { listCheckInsQueryOptions } from "./queries.ts";

/**
 * Warms the check-in list query in the shared query client.
 * @param queryClient the query client the route load received.
 * @param fetchFn SvelteKit's fetch for SSR-aware requests.
 */
export async function prefetchHome(
  queryClient: QueryClient,
  fetchFn?: typeof fetch,
): Promise<void> {
  const options = listCheckInsQueryOptions(fetchFn);
  await queryClient.prefetchQuery(options).catch(() => undefined);
}
