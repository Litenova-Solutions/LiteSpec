// The refusal sentences of the Claimwick expense flows, read from the one
// locale dictionary, and the one command runner the expense routes share:
// each command posts its call and maps a refusal to the sentence its use
// case record states.
import { refusalSentence, refusalSentences } from "#lib/app/i18n/en.ts";

export type ExpenseCommand = "approve" | "refuse" | "attach" | "reimburse" | "erase" | "submit" | "threshold" | "reminder" | "export";

// The refusal sentence for a failed command, or the fallback when the
// failure is not a recorded refusal, such as a lost connection.
export function sentenceFor(action: ExpenseCommand, problem: unknown, fallback: string): string {
  return refusalSentence(problem, refusalSentences[action] ?? {}, fallback);
}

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
