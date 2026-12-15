// The check-in list view of the __PROJECT__ web app: the display rows of
// the list, with each stored state worded through the dictionary labels
// the reader language carries.
import type { ListRow } from "#lib/components/blocks/ListPage.svelte";
import type { ListCheckInsRow } from "#lib/modules/health/index.ts";

/**
 * The list rows with their state wording applied: a stored state token
 * reads as its dictionary word when one exists, and keeps the token
 * itself when it does not.
 * @param rows the display rows as the module types them.
 * @param stateLabels the state words by stored token.
 * @returns the rows the list template draws.
 */
export function toListRowsWithStateLabels(
  rows: readonly ListCheckInsRow[],
  stateLabels: Readonly<Record<string, string>>,
): ListRow[] {
  return rows.map((row) => ({
    ...row,
    state: stateLabels[row.state] ?? row.state,
  }));
}
