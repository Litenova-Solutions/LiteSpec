// The load behind the screen/__SCOPE__-app.check-in-list route: warms the query cache the page reads back,
// so the first paint already has its rows.
import { prefetchCheckInList } from "#lib/screens/check-in-list/prefetch.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent }) => {
  const { queryClient } = await parent();
  await prefetchCheckInList(queryClient);
  return {};
};
