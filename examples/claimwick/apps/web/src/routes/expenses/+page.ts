import { noop } from "@tanstack/svelte-query";
import { listExpensesQueryKey, listExpensesQueryOptions } from "#lib/modules/spending/index.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent }) => {
  const { queryClient } = await parent();
  const options = listExpensesQueryOptions();
  await queryClient.query({ queryKey: listExpensesQueryKey, queryFn: options.queryFn }).catch(noop);
  return {};
};
