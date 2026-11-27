// The refusal sentences of the Claimwick expense record, read from the one
// locale dictionary.
import { refusalSentence, refusalSentences } from "#lib/app/i18n/en.ts";

export type ExpenseCommand = "approve" | "refuse" | "attach" | "reimburse" | "erase";

// The refusal sentence for a failed command, or the fallback when the
// failure is not a recorded refusal, such as a lost connection.
export function sentenceFor(action: ExpenseCommand, problem: unknown, fallback: string): string {
  return refusalSentence(problem, refusalSentences[action] ?? {}, fallback);
}
