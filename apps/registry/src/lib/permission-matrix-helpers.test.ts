import { describe, expect, it } from 'vitest';
import {
	columnState,
	diffGrants,
	groupCapabilities,
	isGranted,
	isLocked,
	rowState,
	setColumn,
	setRow,
	toggleGrant,
	type Grants,
	type LockedCells
} from '#blocks/permission-matrix-helpers.js';

const grants: Grants = {
	request: ['employee', 'manager'],
	approve: ['manager'],
	export: []
};
const locked: LockedCells = {
	request: { employee: 'Fixed by policy.' }
};

describe('isGranted', () => {
	it('is true for a listed role', () => {
		expect(isGranted(grants, 'request', 'employee')).toBe(true);
	});
	it('is false for an unlisted role and for an empty list', () => {
		expect(isGranted(grants, 'approve', 'employee')).toBe(false);
		expect(isGranted(grants, 'export', 'manager')).toBe(false);
	});
	it('is false for a capability the grants do not name', () => {
		expect(isGranted(grants, 'unknown', 'manager')).toBe(false);
	});
});

describe('isLocked', () => {
	it('is true only for a cell with a reason', () => {
		expect(isLocked(locked, 'request', 'employee')).toBe(true);
		expect(isLocked(locked, 'request', 'manager')).toBe(false);
	});
	it('is false when no cells are locked', () => {
		expect(isLocked(undefined, 'request', 'employee')).toBe(false);
	});
});

describe('toggleGrant', () => {
	it('grants a cell that is not granted, in a new object', () => {
		const next = toggleGrant(grants, 'approve', 'senior');
		expect(next).not.toBe(grants);
		expect(isGranted(next, 'approve', 'senior')).toBe(true);
		expect(isGranted(grants, 'approve', 'senior')).toBe(false);
	});
	it('revokes a granted cell', () => {
		expect(isGranted(toggleGrant(grants, 'request', 'manager'), 'request', 'manager')).toBe(false);
	});
	it('returns the same object for a locked cell, granted or not', () => {
		expect(toggleGrant(grants, 'request', 'employee', locked)).toBe(grants);
		expect(isGranted(toggleGrant(grants, 'request', 'employee', locked), 'request', 'employee')).toBe(true);
	});
	it('flips a cell of the same capability that is not locked', () => {
		expect(isGranted(toggleGrant(grants, 'request', 'manager', locked), 'request', 'manager')).toBe(false);
	});
});

describe('columnState and rowState', () => {
	it('is none for an empty list of cells', () => {
		expect(columnState(grants, 'manager', [])).toBe('none');
		expect(rowState(grants, 'request', [])).toBe('none');
	});
	it('is all when every cell is granted, some when only part is, none when no cell is', () => {
		expect(columnState(grants, 'manager', ['request', 'approve'])).toBe('all');
		expect(columnState(grants, 'manager', ['request', 'export'])).toBe('some');
		expect(columnState(grants, 'employee', ['approve', 'export'])).toBe('none');
	});
	it('reads a row across the roles given', () => {
		expect(rowState(grants, 'request', ['employee', 'manager'])).toBe('all');
		expect(rowState(grants, 'request', ['employee', 'finance'])).toBe('some');
		expect(rowState(grants, 'export', ['manager'])).toBe('none');
	});
});

describe('setColumn and setRow', () => {
	it('sets every unlocked cell of a column and leaves locked cells alone', () => {
		const granted = setColumn(grants, 'employee', ['request', 'approve'], true, locked);
		expect(isGranted(granted, 'request', 'employee')).toBe(true);
		expect(isGranted(granted, 'approve', 'employee')).toBe(true);
		const revoked = setColumn(grants, 'employee', ['request'], false, locked);
		expect(isGranted(revoked, 'request', 'employee')).toBe(true);
	});
	it('returns the same object when no cell changes', () => {
		expect(setColumn(grants, 'manager', ['request', 'approve'], true)).toBe(grants);
		expect(setColumn(grants, 'manager', [], true)).toBe(grants);
	});
	it('sets every unlocked cell of a row and leaves locked cells alone', () => {
		const granted = setRow(grants, 'request', ['employee', 'manager', 'finance'], true, locked);
		expect(isGranted(granted, 'request', 'employee')).toBe(true);
		expect(isGranted(granted, 'request', 'finance')).toBe(true);
		const revoked = setRow(grants, 'request', ['employee', 'manager'], false, locked);
		expect(isGranted(revoked, 'request', 'employee')).toBe(true);
		expect(isGranted(revoked, 'request', 'manager')).toBe(false);
	});
	it('returns the same object for a row whose cells already hold the value', () => {
		expect(setRow(grants, 'export', ['manager'], false)).toBe(grants);
	});
});

describe('diffGrants', () => {
	it('is empty when the grants are the same', () => {
		expect(diffGrants(grants, { ...grants })).toEqual([]);
	});
	it('lists each cell that differs, granted or revoked', () => {
		const after = toggleGrant(toggleGrant(grants, 'approve', 'senior'), 'request', 'manager');
		expect(diffGrants(grants, after)).toEqual([
			{ capability: 'request', role: 'manager', granted: false },
			{ capability: 'approve', role: 'senior', granted: true }
		]);
	});
	it('reads an empty list and a missing capability as the same', () => {
		expect(diffGrants({ export: [] }, {})).toEqual([]);
	});
	it('reports a grant that is removed from a capability the other side does not name', () => {
		expect(diffGrants({ approve: ['manager'] }, {})).toEqual([{ capability: 'approve', role: 'manager', granted: false }]);
	});
});

describe('groupCapabilities', () => {
	const capabilities = [
		{ id: 'request', label: 'Request', group: 'Expenses' },
		{ id: 'approve', label: 'Approve', group: 'Approval' },
		{ id: 'cancel', label: 'Cancel', group: 'Expenses' },
		{ id: 'loose', label: 'Loose' }
	];
	it('keeps the order of the groups and of the capabilities in each', () => {
		expect(groupCapabilities(capabilities).map((group) => [group.group, group.capabilities.map((item) => item.id)])).toEqual([
			['Expenses', ['request', 'cancel']],
			['Approval', ['approve']],
			['', ['loose']]
		]);
	});
	it('returns no groups for an empty list', () => {
		expect(groupCapabilities([])).toEqual([]);
	});
	it('puts one capability with no group under the empty group name', () => {
		expect(groupCapabilities([{ id: 'loose', label: 'Loose' }])).toEqual([{ group: '', capabilities: [{ id: 'loose', label: 'Loose' }] }]);
	});
});
