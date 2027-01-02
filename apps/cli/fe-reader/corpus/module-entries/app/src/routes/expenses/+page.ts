import type { ExpenseDraft } from "#lib/modules/spending/index.ts";

export async function load(): Promise<unknown> {
  const draft: ExpenseDraft = { note: "none" };
  return draft;
}
