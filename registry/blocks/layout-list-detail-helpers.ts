/**
 * The pure rules of the list and detail layouts: when a list shows its pager,
 * and which state a master-detail pane is in. The layouts call these rules and
 * the tests pin them.
 */

/** The state of a master-detail pane beside its list. */
export type MasterDetailPaneState = 'hidden' | 'empty' | 'selected';

/**
 * A list shows its pager only when its rows need more than one page. With one
 * page or none, the pager would repeat the count the toolbar already shows. A
 * list with no page size (a query whose paging mode is none) has one page.
 */
export function showsPager(totalCount: number, pageSize: number | null): boolean {
	if (!Number.isInteger(totalCount) || totalCount < 0) {
		throw new RangeError('totalCount must be a whole number of at least 0.');
	}
	if (pageSize === null) {
		return false;
	}
	if (!Number.isInteger(pageSize) || pageSize < 1) {
		throw new RangeError('pageSize must be a whole number of at least 1.');
	}
	return totalCount > pageSize;
}

/**
 * A master-detail layout has no pane without a detail; a pane with no
 * selected item shows its empty text. Only a selected pane shows its footer.
 */
export function masterDetailPaneState(
	hasDetail: boolean,
	hasSelection: boolean
): MasterDetailPaneState {
	if (!hasDetail) return 'hidden';
	return hasSelection ? 'selected' : 'empty';
}

/**
 * A detail page's fact list leaves out the facts its header already shows, so
 * each fact is stated once. The header shows the record title and its status.
 * @param facts the facts of the detail screen, in record order.
 * @param shownInHeader the names of the facts the header shows.
 * @returns the facts the list shows, in the same order.
 */
export function factsToShow<T extends { name: string }>(
	facts: readonly T[],
	shownInHeader: readonly string[]
): T[] {
	return facts.filter((fact) => !shownInHeader.includes(fact.name));
}
