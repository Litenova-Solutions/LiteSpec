// Pure helpers of the ConditionBuilder item: the rule tree, its operators, its edits and its sentence.
// A rule is a tree of groups and conditions. Every node carries an id that the item keys its rows and focus by.
// Nothing here draws text: the sentence takes its words from the consumer.

/** The kinds of field a rule can test. Each kind has its own operators and value control. */
export type ConditionFieldKind = 'text' | 'number' | 'money' | 'date' | 'choice' | 'boolean';

/** A field a rule can test. Its name is also the text the item draws for it. */
export interface ConditionField {
	name: string;
	kind: ConditionFieldKind;
	/** The values of a choice field. */
	choices?: readonly string[] | undefined;
}

/** One test: a field, an operator of its kind and the value it compares with. */
export interface Condition {
	id: string;
	field: string;
	operator: string;
	/** Text for one value, a list for is-any-of and between, and null when the operator takes no value. */
	value: string | string[] | null;
}

/** A group: its conditions and groups, joined by all or by any. */
export interface ConditionGroup {
	id: string;
	match: ConditionMatch;
	children: (Condition | ConditionGroup)[];
}

export type ConditionMatch = 'all' | 'any';

/** The words of the sentence that describes a rule. The consumer supplies them localized. */
export interface RuleWords {
	/** Text of an operator by its id, such as "is greater than". */
	operator: (operator: string) => string;
	/** Joins two or more values of one test with the word for all, such as "and". */
	and: string;
	/** Joins two or more values of one test with the word for any, such as "or". */
	or: string;
	/** Drawn in place of a value that is not set yet. */
	blank: string;
	/** Drawn for a group with no conditions. */
	nothing: string;
	/** Wraps the joined sentences of a group by its match. */
	group: Record<ConditionMatch, (items: string) => string>;
}

/** Operators of each field kind, in the order the operator select draws them. */
export const operatorsByKind: Record<ConditionFieldKind, readonly string[]> = {
	text: ['is', 'is-not', 'contains', 'starts-with'],
	number: ['equals', 'not-equals', 'greater-than', 'less-than', 'between'],
	money: ['equals', 'not-equals', 'greater-than', 'less-than', 'between'],
	date: ['on', 'before', 'after', 'between'],
	choice: ['is', 'is-any-of'],
	boolean: ['is-true', 'is-false']
};

/**
 * The operators a field kind offers.
 * @param kind the kind of the field.
 * @returns the operator ids, the first of which is the default.
 */
export function operatorsOf(kind: ConditionFieldKind): readonly string[] {
	return operatorsByKind[kind];
}

/** The shape of the value an operator takes: none, one text, a list of texts, or a pair of texts. */
export type ValueShape = 'none' | 'single' | 'list' | 'pair';

/**
 * The value shape an operator takes.
 * @param operator the operator id.
 * @returns none for the boolean operators, pair for between, list for is-any-of, and single otherwise.
 */
export function valueShapeOf(operator: string): ValueShape {
	if (operator === 'is-true' || operator === 'is-false') return 'none';
	if (operator === 'between') return 'pair';
	if (operator === 'is-any-of') return 'list';
	return 'single';
}

/**
 * The value an operator starts with, keeping the value a condition already holds when its shape still fits.
 * @param current the value the condition holds now.
 * @param operator the operator the condition changes to.
 * @returns a value of the operator's shape: null, an empty text, an empty list, or two empty texts.
 */
export function valueForOperator(current: string | string[] | null, operator: string): string | string[] | null {
	const shape = valueShapeOf(operator);
	if (shape === 'none') return null;
	if (shape === 'pair') return Array.isArray(current) && current.length === 2 ? current : ['', ''];
	if (shape === 'list') return Array.isArray(current) ? current : [];
	return typeof current === 'string' ? current : '';
}

/**
 * A new condition on a field, with the field's first operator and an empty value.
 * @param field the field the condition tests.
 * @param id the id of the new condition.
 * @returns the condition.
 */
export function conditionFor(field: ConditionField, id: string): Condition {
	const operator = operatorsOf(field.kind)[0] ?? 'is';
	return { id, field: field.name, operator, value: valueForOperator(null, operator) };
}

/** Whether a node is a group. */
export function isGroup(node: Condition | ConditionGroup): node is ConditionGroup {
	return 'children' in node;
}

/**
 * Finds a node by id.
 * @param root the rule.
 * @param id the id of the node.
 * @returns the node, or undefined when no node has the id.
 */
export function findNode(root: ConditionGroup, id: string): Condition | ConditionGroup | undefined {
	if (root.id === id) return root;
	for (const child of root.children) {
		if (child.id === id) return child;
		if (isGroup(child)) {
			const found = findNode(child, id);
			if (found !== undefined) return found;
		}
	}
	return undefined;
}

/**
 * The group that holds a node, and the position of the node in it.
 * @param root the rule.
 * @param id the id of the node.
 * @returns the parent id and index, or undefined for the root and for an unknown id.
 */
export function positionOf(root: ConditionGroup, id: string): { parentId: string; index: number } | undefined {
	for (const group of groupsOf(root)) {
		const index = group.children.findIndex((child) => child.id === id);
		if (index !== -1) return { parentId: group.id, index };
	}
	return undefined;
}

/** Every group of the rule, the root first, in reading order. */
export function groupsOf(root: ConditionGroup): ConditionGroup[] {
	const groups: ConditionGroup[] = [root];
	for (const child of root.children) {
		if (isGroup(child)) groups.push(...groupsOf(child));
	}
	return groups;
}

/**
 * The depth of a group: the root is 1, a group in it is 2, and so on.
 * @param root the rule.
 * @param groupId the id of the group.
 * @returns the depth, or 0 when no group has the id.
 */
export function depthOf(root: ConditionGroup, groupId: string): number {
	const depth = (group: ConditionGroup, level: number): number => {
		if (group.id === groupId) return level;
		for (const child of group.children) {
			if (isGroup(child)) {
				const found = depth(child, level + 1);
				if (found !== 0) return found;
			}
		}
		return 0;
	};
	return depth(root, 1);
}

/**
 * The number of conditions in the rule, at every depth.
 * @param root the rule.
 * @returns the count of conditions.
 */
export function conditionCount(root: ConditionGroup): number {
	return root.children.reduce((count, child) => count + (isGroup(child) ? conditionCount(child) : 1), 0);
}

/** Replaces the node with the id through a pure rebuild of its ancestors. */
function mapGroup(root: ConditionGroup, groupId: string, edit: (group: ConditionGroup) => ConditionGroup): ConditionGroup {
	if (root.id === groupId) return edit(root);
	let changed = false;
	const children = root.children.map((child) => {
		if (!isGroup(child)) return child;
		const next = mapGroup(child, groupId, edit);
		if (next !== child) changed = true;
		return next;
	});
	return changed ? { ...root, children } : root;
}

/**
 * Adds a condition on a field to the end of a group.
 * @param root the rule.
 * @param groupId the group that gets the condition.
 * @param field the field the condition tests.
 * @param options the id of the new condition, and the most conditions the rule may hold.
 * @returns the rule with the condition, or the same rule when the group is unknown or the rule is full.
 */
export function addCondition(
	root: ConditionGroup,
	groupId: string,
	field: ConditionField,
	options: { newId: () => string; maxConditions: number }
): ConditionGroup {
	if (conditionCount(root) >= options.maxConditions) return root;
	const target = findNode(root, groupId);
	if (target === undefined || !isGroup(target)) return root;
	const condition = conditionFor(field, options.newId());
	return mapGroup(root, groupId, (group) => ({ ...group, children: [...group.children, condition] }));
}

/**
 * Adds an empty group to the end of a group, unless that would pass the depth limit.
 * @param root the rule.
 * @param groupId the group that gets the new group.
 * @param options the id of the new group, and the deepest a group may sit.
 * @returns the rule with the group, or the same rule when the depth limit is reached or the group is unknown.
 */
export function addGroup(
	root: ConditionGroup,
	groupId: string,
	options: { newId: () => string; maxDepth?: number | undefined }
): ConditionGroup {
	const maxDepth = options.maxDepth ?? 3;
	const depth = depthOf(root, groupId);
	if (depth === 0 || depth + 1 > maxDepth) return root;
	const group: ConditionGroup = { id: options.newId(), match: 'all', children: [] };
	return mapGroup(root, groupId, (parent) => ({ ...parent, children: [...parent.children, group] }));
}

/**
 * Removes a condition or a group, with everything in a group. The root cannot be removed.
 * @param root the rule.
 * @param nodeId the id of the node.
 * @returns the rule without the node, or the same rule when the node is the root or unknown.
 */
export function removeNode(root: ConditionGroup, nodeId: string): ConditionGroup {
	if (root.id === nodeId) return root;
	const position = positionOf(root, nodeId);
	if (position === undefined) return root;
	return mapGroup(root, position.parentId, (group) => ({
		...group,
		children: group.children.filter((child) => child.id !== nodeId)
	}));
}

/**
 * Puts a node back into a group at an index, as Undo does after a removal.
 * @param root the rule.
 * @param parentId the group that gets the node.
 * @param index the position in the group, clamped to its children.
 * @param node the node to put back.
 * @returns the rule with the node, or the same rule when the group is unknown.
 */
export function insertNode(root: ConditionGroup, parentId: string, index: number, node: Condition | ConditionGroup): ConditionGroup {
	if (findNode(root, parentId) === undefined) return root;
	return mapGroup(root, parentId, (group) => {
		const children = [...group.children];
		children.splice(Math.max(0, Math.min(index, children.length)), 0, node);
		return { ...group, children };
	});
}

/**
 * Moves a node into a group at an index. A group cannot move into itself or into one of its own groups.
 * @param root the rule.
 * @param nodeId the node to move. The root cannot move.
 * @param toGroupId the group that receives it.
 * @param index the position in the receiving group after the node has left its old place.
 * @returns the rule with the node moved, or the same rule when the move is refused.
 */
export function moveNode(root: ConditionGroup, nodeId: string, toGroupId: string, index: number): ConditionGroup {
	const node = findNode(root, nodeId);
	if (node === undefined || nodeId === root.id) return root;
	if (isGroup(node) && (node.id === toGroupId || findNode(node, toGroupId) !== undefined)) return root;
	const target = findNode(root, toGroupId);
	if (target === undefined || !isGroup(target)) return root;
	return insertNode(removeNode(root, nodeId), toGroupId, index, node);
}

/**
 * Sets the match of a group.
 * @param root the rule.
 * @param groupId the group.
 * @param match all or any.
 * @returns the rule with the match, or the same rule when the group is unknown.
 */
export function setMatch(root: ConditionGroup, groupId: string, match: ConditionMatch): ConditionGroup {
	return mapGroup(root, groupId, (group) => (group.match === match ? group : { ...group, match }));
}

/**
 * Replaces the field, operator or value of a condition.
 * @param root the rule.
 * @param conditionId the condition.
 * @param patch the parts to replace.
 * @returns the rule with the condition changed, or the same rule when no condition has the id.
 */
export function updateCondition(
	root: ConditionGroup,
	conditionId: string,
	patch: Partial<Pick<Condition, 'field' | 'operator' | 'value'>>
): ConditionGroup {
	const position = positionOf(root, conditionId);
	if (position === undefined) return root;
	return mapGroup(root, position.parentId, (group) => ({
		...group,
		children: group.children.map((child) =>
			child.id === conditionId && !isGroup(child) ? { ...child, ...patch } : child
		)
	}));
}

/** Whether a text is a decimal number such as 12 or -3.50. */
const DECIMAL_TEXT = /^-?\d+(\.\d+)?$/;
/** Whether a text is an ISO calendar day such as 2026-03-31. */
const ISO_DAY = /^\d{4}-\d{2}-\d{2}$/;

/** Whether one value text is set and fits its kind. */
function valueTextIsComplete(kind: ConditionFieldKind, text: string): boolean {
	if (text.trim() === '') return false;
	if (kind === 'number' || kind === 'money') return DECIMAL_TEXT.test(text);
	if (kind === 'date') return ISO_DAY.test(text);
	return true;
}

/**
 * Whether a condition is complete for its field: the field is known, the operator is one of the field's, and the value is set and fits the kind.
 * @param condition the condition.
 * @param fields the fields the rule can test.
 * @returns true when the condition can be applied.
 */
export function isConditionComplete(condition: Condition, fields: readonly ConditionField[]): boolean {
	const field = fields.find((candidate) => candidate.name === condition.field);
	if (field === undefined || !operatorsOf(field.kind).includes(condition.operator)) return false;
	const shape = valueShapeOf(condition.operator);
	if (shape === 'none') return true;
	if (shape === 'single') return typeof condition.value === 'string' && valueTextIsComplete(field.kind, condition.value);
	if (shape === 'list') {
		return Array.isArray(condition.value) && condition.value.length > 0 && condition.value.every((text) => (field.choices ?? []).includes(text));
	}
	return Array.isArray(condition.value) && condition.value.length === 2 && condition.value.every((text) => valueTextIsComplete(field.kind, text));
}

/**
 * Whether a node is complete: a condition by isConditionComplete, a group when it has conditions and every child is complete.
 * @param node the node.
 * @param fields the fields the rule can test.
 * @returns true when the node can be applied.
 */
export function isComplete(node: Condition | ConditionGroup, fields: readonly ConditionField[]): boolean {
	if (!isGroup(node)) return isConditionComplete(node, fields);
	return node.children.length > 0 && node.children.every((child) => isComplete(child, fields));
}

/**
 * The conditions of the rule that are not complete, in reading order.
 * @param root the rule.
 * @param fields the fields the rule can test.
 * @returns the ids of the incomplete conditions.
 */
export function incompleteConditions(root: ConditionGroup, fields: readonly ConditionField[]): string[] {
	return root.children.flatMap((child) =>
		isGroup(child) ? incompleteConditions(child, fields) : isConditionComplete(child, fields) ? [] : [child.id]
	);
}

/** The text of one value, or the blank word when it is not set. */
function valueSentence(condition: Condition, words: RuleWords): string {
	const value = condition.value;
	if (value === null) return '';
	if (typeof value === 'string') return value === '' ? words.blank : value;
	if (value.length === 0) return words.blank;
	const joiner = valueShapeOf(condition.operator) === 'pair' ? words.and : words.or;
	return value.map((text) => (text === '' ? words.blank : text)).join(` ${joiner} `);
}

/**
 * The sentence of a rule, such as "Match all of these: Amount is greater than 100".
 * @param root the rule.
 * @param words the words the sentence is built from.
 * @returns the sentence, with the group words wrapping each group.
 */
export function describeRule(root: ConditionGroup, words: RuleWords): string {
	return describeGroup(root, words);
}

function describeGroup(group: ConditionGroup, words: RuleWords): string {
	if (group.children.length === 0) return words.nothing;
	const parts = group.children.map((child) =>
		isGroup(child) ? describeGroup(child, words) : `${child.field} ${words.operator(child.operator)} ${valueSentence(child, words)}`.trim()
	);
	const joiner = group.match === 'all' ? words.and : words.or;
	return words.group[group.match](parts.join(` ${joiner} `));
}
