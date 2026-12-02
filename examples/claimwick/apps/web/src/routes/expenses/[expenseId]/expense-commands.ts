// The one command runner of the Claimwick expense record: each decision
// posts its call and maps a refusal to the sentence its use-case record states.
import { sentenceFor, type ExpenseCommand } from "./refusals.ts";

export async function runExpenseCommand(
  action: ExpenseCommand,
  call: () => Promise<unknown>,
  fallback: string,
): Promise<string | null> {
  try {
    await call();
    return null;
  } catch (error) {
    return sentenceFor(action, error, fallback);
  }
}
