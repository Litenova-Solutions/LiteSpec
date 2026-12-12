/**
 * The pure rules of the list and detail layouts: when a list shows its pager,
 * and which state a master-detail pane is in. The layouts call these rules and
 * the tests pin them.
 */

/** The state of a master-detail pane beside its list. */
export type MasterDetailPaneState = 'hidden' | 'empty' | 'selected';

/**
 * A list shows its pager only when its rows need more than one page. With one
 * page or none, the pager would repeat the count the toolbar already shows.
 */
export function showsPager(totalCount: number, pageSize: number): boolean {
	if (!Number.isInteger(pageSize) || pageSize < 1) {
		throw new RangeError('pageSize must be a whole number of at least 1.');
	}
	if (!Number.isInteger(totalCount) || totalCount < 0) {
		throw new RangeError('totalCount must be a whole number of at least 0.');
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
