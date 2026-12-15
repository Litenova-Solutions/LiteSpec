// The prefetch of the check-in record screen of the __PROJECT__ web app:
// warms the query cache the record page reads back, so the first paint
// already has its record. A failed prefetch is ignored here; the page
// shows its own problem state and retries.
import { noop, type QueryClient } from "@tanstack/svelte-query";
import { readCheckInQueryOptions } from "./queries.ts";

/**
 * Warms the check-in record query in the shared query client.
 * @param queryClient the query client the route load received.
 * @param checkInId the routed check-in identifier.
 */
export async function prefetchCheckInRecord(
  queryClient: QueryClient,
  checkInId: string,
): Promise<void> {
  const options = readCheckInQueryOptions({ checkInId });
  await queryClient
    .query({ queryKey: options.queryKey, queryFn: options.queryFn })
    .catch(noop);
}
