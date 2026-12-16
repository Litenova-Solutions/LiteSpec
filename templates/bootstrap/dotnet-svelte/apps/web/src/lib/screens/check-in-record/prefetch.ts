// The prefetch of the check-in record screen of the __PROJECT__ web app:
// warms the query cache the record page reads back, so the first paint
// already has its record. A failed prefetch is ignored here; the page shows
// its own problem state and retries.
import { type QueryClient } from "@tanstack/svelte-query";
import { readCheckInQueryOptions } from "./queries.ts";

/**
 * Warms the check-in record query in the shared query client.
 * @param queryClient the query client the route load received.
 * @param checkInId the routed check-in identifier.
 * @param fetchFn SvelteKit's fetch for SSR-aware requests.
 */
export async function prefetchCheckInRecord(
  queryClient: QueryClient,
  checkInId: string,
  fetchFn?: typeof fetch,
): Promise<void> {
  const options = readCheckInQueryOptions({ checkInId, fetchFn });
  await queryClient.prefetchQuery(options).catch(() => undefined);
}
