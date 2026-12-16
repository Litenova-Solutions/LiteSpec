// The load behind the screen/__SCOPE__-app.check-in-record route: warms the query cache the page reads back,
// so the first paint already has its rows.
import { prefetchCheckInRecord } from "#lib/screens/check-in-record/prefetch.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent, params, fetch }) => {
  const { queryClient } = await parent();
  const checkInId = params.checkInId ?? "";
  await prefetchCheckInRecord(queryClient, checkInId, fetch);
  return { checkInId };
};
