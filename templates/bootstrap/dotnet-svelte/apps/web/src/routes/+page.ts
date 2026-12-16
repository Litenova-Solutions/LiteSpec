// The load behind the screen/__SCOPE__-app.home route: warms the check-in list the
// home screen offers, so opening the list from home shows its rows at once.
import { prefetchHome } from "#lib/screens/home/prefetch.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent, fetch }) => {
  const { queryClient } = await parent();
  await prefetchHome(queryClient, fetch);
  return {};
};
