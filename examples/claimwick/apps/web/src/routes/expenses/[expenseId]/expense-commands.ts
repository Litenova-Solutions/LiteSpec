// The one command runner of the Claimwick expense record: each decision
// posts its call, refreshes the cached expense list, and maps a refusal to
// the sentence its use-case record states.
import type { QueryClient } from "@tanstack/svelte-query";
import { listExpensesQueryKey } from "#lib/modules/spending/index.ts";
import { sentenceFor, type ExpenseCommand } from "./refusals.ts";

export async function runExpenseCommand(
  queryClient: QueryClient,
  action: ExpenseCommand,
  call: () => Promise<unknown>,
  fallback: string,
): Promise<string | null> {
  try {
    await call();
    await queryClient.invalidateQueries({ queryKey: listExpensesQueryKey });
    return null;
  } catch (error) {
    return sentenceFor(action, error, fallback);
  }
}
