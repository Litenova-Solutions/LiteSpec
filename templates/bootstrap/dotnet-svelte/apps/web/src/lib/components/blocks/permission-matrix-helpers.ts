// Pure helpers of the PermissionMatrix item: grants as a map from each capability to the roles that hold it, the state of a row and a column for their tri-state boxes, the change of one cell, row or column that leaves locked cells alone, and the list of changes against a saved set.
// A grant is a fact of one capability and one role. A locked cell is a fixed or inherited grant: it cannot change here, and it carries the reason it is fixed.

/** A role: the id a grant names, and the label a reader sees. */
export interface MatrixRole {
	id: string;
	label: string;
}

/** A capability: the id a grant names, its label, and the group it is listed under when the matrix is grouped. */
export interface MatrixCapability {
	id: string;
	label: string;
	group?: string | undefined;
}

/** The roles that hold each capability, by capability id. A role that holds none is absent or listed nowhere. */
export type Grants = Record<string, readonly string[]>;

/** The cells that cannot change, by capability id and then role id, each with the reason it is fixed. */
export type LockedCells = Record<string, Record<string, string>>;

/** The state of a row or a column of cells: none granted, some granted (indeterminate), or all granted. */
export type GrantState = 'none' | 'some' | 'all';

/** One cell that differs from the saved set: its capability, its role and whether it is now granted. */
export interface GrantChange {
	capability: string;
	role: string;
	granted: boolean;
}

/** The capabilities of one group, in the order they were given. A capability without a group is in the group of an empty name. */
export interface CapabilityGroup {
	group: string;
	capabilities: MatrixCapability[];
}

/**
 * Whether a role holds a capability.
 * @param grants the grants of the matrix.
 * @param capabilityId the capability id.
 * @param roleId the role id.
 * @returns true when the role is in the capability's list.
 */
export function isGranted(grants: Grants, capabilityId: string, roleId: string): boolean {
	return grants[capabilityId]?.includes(roleId) ?? false;
}

/**
 * Whether a cell is locked.
 * @param locked the locked cells, or undefined when none are.
 * @param capabilityId the capability id.
 * @param roleId the role id.
 * @returns true when the cell has a reason in the locked cells.
 */
export function isLocked(locked: LockedCells | undefined, capabilityId: string, roleId: string): boolean {
	return locked?.[capabilityId]?.[roleId] !== undefined;
}

/**
 * Flips one cell. A locked cell returns the same grants object, so no change is made and no change is announced.
 * @param grants the grants before the change.
 * @param capabilityId the capability of the cell.
 * @param roleId the role of the cell.
 * @param locked the locked cells.
 * @returns a new grants object with the cell flipped, or the same object when the cell is locked.
 */
export function toggleGrant(grants: Grants, capabilityId: string, roleId: string, locked?: LockedCells): Grants {
	if (isLocked(locked, capabilityId, roleId)) return grants;
	return setCell(grants, capabilityId, roleId, !isGranted(grants, capabilityId, roleId));
}

/**
 * The state of a set of cells, counting every cell the list names. An empty list is none.
 * @param grants the grants of the matrix.
 * @param cells pairs of capability id and role id.
 * @returns none when no cell is granted, all when every cell is, and some otherwise.
 */
function stateOf(grants: Grants, cells: readonly { capability: string; role: string }[]): GrantState {
	if (cells.length === 0) return 'none';
	const granted = cells.filter((cell) => isGranted(grants, cell.capability, cell.role)).length;
	if (granted === 0) return 'none';
	return granted === cells.length ? 'all' : 'some';
}

/**
 * The state of one role's column over the capabilities given. Locked cells count, since they are granted or not like the others.
 * @param grants the grants of the matrix.
 * @param roleId the role id.
 * @param capabilityIds the capabilities of the matrix.
 * @returns the column state for the tri-state box of the column.
 */
export function columnState(grants: Grants, roleId: string, capabilityIds: readonly string[]): GrantState {
	return stateOf(grants, capabilityIds.map((capability) => ({ capability, role: roleId })));
}

/**
 * The state of one capability's row over the roles given. Locked cells count, as in columnState.
 * @param grants the grants of the matrix.
 * @param capabilityId the capability id.
 * @param roleIds the roles of the matrix.
 * @returns the row state for the tri-state box of the row.
 */
export function rowState(grants: Grants, capabilityId: string, roleIds: readonly string[]): GrantState {
	return stateOf(grants, roleIds.map((role) => ({ capability: capabilityId, role })));
}

/**
 * Sets one cell to a value. Used by the other changes; a locked cell is never passed here.
 * @param grants the grants before the change.
 * @param capabilityId the capability id.
 * @param roleId the role id.
 * @param granted the value the cell takes.
 * @returns a new grants object; the same object when the cell already has the value.
 */
function setCell(grants: Grants, capabilityId: string, roleId: string, granted: boolean): Grants {
	if (isGranted(grants, capabilityId, roleId) === granted) return grants;
	const current = grants[capabilityId] ?? [];
	const next = granted ? [...current, roleId] : current.filter((role) => role !== roleId);
	return { ...grants, [capabilityId]: next };
}

/**
 * Sets every unlocked cell of one role's column. Locked cells keep their value.
 * @param grants the grants before the change.
 * @param roleId the role id of the column.
 * @param capabilityIds the capabilities of the matrix.
 * @param granted the value each unlocked cell takes.
 * @param locked the locked cells.
 * @returns a new grants object, or the same object when no cell changes.
 */
export function setColumn(
	grants: Grants,
	roleId: string,
	capabilityIds: readonly string[],
	granted: boolean,
	locked?: LockedCells,
): Grants {
	return capabilityIds.reduce(
		(next, capabilityId) => (isLocked(locked, capabilityId, roleId) ? next : setCell(next, capabilityId, roleId, granted)),
		grants,
	);
}

/**
 * Sets every unlocked cell of one capability's row. Locked cells keep their value.
 * @param grants the grants before the change.
 * @param capabilityId the capability id of the row.
 * @param roleIds the roles of the matrix.
 * @param granted the value each unlocked cell takes.
 * @param locked the locked cells.
 * @returns a new grants object, or the same object when no cell changes.
 */
export function setRow(
	grants: Grants,
	capabilityId: string,
	roleIds: readonly string[],
	granted: boolean,
	locked?: LockedCells,
): Grants {
	return roleIds.reduce(
		(next, roleId) => (isLocked(locked, capabilityId, roleId) ? next : setCell(next, capabilityId, roleId, granted)),
		grants,
	);
}

/**
 * The cells that differ between a saved set and the current one. The order follows the capabilities of the saved set, then the new ones, and the roles as they are listed.
 * @param before the saved grants.
 * @param after the current grants.
 * @returns one change for each cell whose grant differs; an empty list when none does.
 */
export function diffGrants(before: Grants, after: Grants): GrantChange[] {
	const capabilityIds = [...new Set([...Object.keys(before), ...Object.keys(after)])];
	const changes: GrantChange[] = [];
	for (const capability of capabilityIds) {
		const roles = [...new Set([...(before[capability] ?? []), ...(after[capability] ?? [])])];
		for (const role of roles) {
			const granted = isGranted(after, capability, role);
			if (granted !== isGranted(before, capability, role)) changes.push({ capability, role, granted });
		}
	}
	return changes;
}

/**
 * The capabilities split into their groups, keeping the order of the groups and of the capabilities within them.
 * @param capabilities the capabilities of the matrix.
 * @returns one entry per group, in the order each group first appears.
 */
export function groupCapabilities(capabilities: readonly MatrixCapability[]): CapabilityGroup[] {
	const groups: CapabilityGroup[] = [];
	for (const capability of capabilities) {
		const name = capability.group ?? '';
		const existing = groups.find((group) => group.group === name);
		if (existing === undefined) groups.push({ group: name, capabilities: [capability] });
		else existing.capabilities.push(capability);
	}
	return groups;
}
