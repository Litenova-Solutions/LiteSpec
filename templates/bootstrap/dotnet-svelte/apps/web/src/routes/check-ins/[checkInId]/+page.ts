// The load behind the screen/__SCOPE__-app.check-in-record route: warms the query cache the page reads back,
// so the first paint already has its rows. A failed prefetch is ignored here;
// the page shows its own problem state and retries.
import { noop } from "@tanstack/svelte-query";
import { readCheckInQueryOptions } from "#lib/modules/health/index.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent, params }) => {
  const { queryClient } = await parent();
  const checkInId = params.checkInId ?? "";
  const options = readCheckInQueryOptions({ checkInId });
  await queryClient.query({ queryKey: options.queryKey, queryFn: options.queryFn }).catch(noop);
  return { checkInId };
};
