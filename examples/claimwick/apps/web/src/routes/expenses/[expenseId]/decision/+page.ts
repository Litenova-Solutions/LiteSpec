import { noop } from "@tanstack/svelte-query";
import { readExpenseQueryOptions } from "#lib/modules/spending/index.ts";
import type { PageLoad } from "./$types";

export const load: PageLoad = async ({ parent, params }) => {
  const { queryClient } = await parent();
  const expenseId = params.expenseId ?? "";
  const options = readExpenseQueryOptions({ expenseId });
  await queryClient.query({ queryKey: options.queryKey, queryFn: options.queryFn }).catch(noop);
  return { expenseId };
};
