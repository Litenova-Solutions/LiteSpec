import { describe, expect, it } from 'vitest';
import {
	addCondition,
	addGroup,
	conditionFor,
	depthOf,
	describeRule,
	findNode,
	incompleteConditions,
	insertNode,
	isComplete,
	moveNode,
	operatorsOf,
	positionOf,
	removeNode,
	setMatch,
	updateCondition,
	valueForOperator,
	valueShapeOf,
	type Condition,
	type ConditionField,
	type ConditionGroup,
	type RuleWords
} from '#blocks/condition-helpers.js';

const amount: ConditionField = { name: 'Amount', kind: 'money' };
const state: ConditionField = { name: 'State', kind: 'choice', choices: ['draft', 'submitted', 'approved'] };
const submitted: ConditionField = { name: 'Submitted', kind: 'date' };
const fields = [amount, state, submitted];

function idSequence(prefix = 'n'): () => string {
	let next = 0;
	return () => `${prefix}${++next}`;
}

const emptyRoot: ConditionGroup = { id: 'root', match: 'all', children: [] };

const words: RuleWords = {
	operator: (operator) => `[${operator}]`,
	and: 'and',
	or: 'or',
	blank: '_',
	nothing: 'nothing',
	group: { all: (items) => `all of (${items})`, any: (items) => `any of (${items})` }
};

function condition(id: string, field: string, operator: string, value: string | string[] | null): Condition {
	return { id, field, operator, value };
}

describe('operatorsOf', () => {
	it('offers the operators of each kind, between for numbers, money and dates only', () => {
		expect(operatorsOf('text')).toEqual(['is', 'is-not', 'contains', 'starts-with']);
		expect(operatorsOf('money')).toContain('between');
		expect(operatorsOf('number')).toContain('between');
		expect(operatorsOf('date')).toEqual(['on', 'before', 'after', 'between']);
		expect(operatorsOf('choice')).toEqual(['is', 'is-any-of']);
		expect(operatorsOf('text')).not.toContain('between');
		expect(operatorsOf('boolean')).toEqual(['is-true', 'is-false']);
	});
});

describe('valueShapeOf and valueForOperator', () => {
	it('gives the boolean operators no value and between a pair, and keeps a value of the right shape', () => {
		expect(valueShapeOf('is-true')).toBe('none');
		expect(valueShapeOf('between')).toBe('pair');
		expect(valueShapeOf('is-any-of')).toBe('list');
		expect(valueShapeOf('greater-than')).toBe('single');
		expect(valueForOperator('12', 'is-true')).toBeNull();
		expect(valueForOperator(null, 'between')).toEqual(['', '']);
		expect(valueForOperator(['1', '2'], 'between')).toEqual(['1', '2']);
		expect(valueForOperator('draft', 'is-any-of')).toEqual([]);
		expect(valueForOperator(['draft'], 'is')).toEqual('');
		expect(valueForOperator(null, 'is')).toEqual('');
	});
});

describe('conditionFor', () => {
	it('starts a condition on the first operator of its field with an empty value', () => {
		expect(conditionFor(amount, 'c1')).toEqual({ id: 'c1', field: 'Amount', operator: 'equals', value: '' });
		expect(conditionFor(state, 'c2')).toEqual({ id: 'c2', field: 'State', operator: 'is', value: '' });
		expect(conditionFor({ name: 'Receipt', kind: 'boolean' }, 'c3')).toEqual({ id: 'c3', field: 'Receipt', operator: 'is-true', value: null });
	});
});

describe('addCondition', () => {
	it('adds a condition to the group named and leaves the others alone', () => {
		const tree = addCondition(emptyRoot, 'root', amount, { newId: idSequence(), maxConditions: 5 });
		expect(tree.children).toEqual([{ id: 'n1', field: 'Amount', operator: 'equals', value: '' }]);
		expect(emptyRoot.children).toEqual([]);
	});

	it('refuses past the condition limit with the same rule', () => {
		const full = addCondition(emptyRoot, 'root', amount, { newId: idSequence(), maxConditions: 1 });
		expect(addCondition(full, 'root', state, { newId: idSequence('x'), maxConditions: 1 })).toBe(full);
	});

	it('accepts a condition at one below the limit and refuses one at the limit', () => {
		const one = addCondition(emptyRoot, 'root', amount, { newId: idSequence(), maxConditions: 2 });
		expect(one.children).toHaveLength(1);
		const two = addCondition(one, 'root', state, { newId: idSequence('x'), maxConditions: 2 });
		expect(two.children).toHaveLength(2);
		expect(addCondition(two, 'root', state, { newId: idSequence('y'), maxConditions: 2 })).toBe(two);
	});

	it('returns the same rule for an unknown group', () => {
		expect(addCondition(emptyRoot, 'missing', amount, { newId: idSequence(), maxConditions: 5 })).toBe(emptyRoot);
	});
});

describe('addGroup and depthOf', () => {
	it('counts the root as depth 1 and refuses a group past the depth limit', () => {
		const second = addGroup(emptyRoot, 'root', { newId: idSequence('g'), maxDepth: 3 });
		expect(depthOf(second, 'root')).toBe(1);
		expect(depthOf(second, 'g1')).toBe(2);
		const third = addGroup(second, 'g1', { newId: idSequence('h'), maxDepth: 3 });
		expect(depthOf(third, 'h1')).toBe(3);
		expect(addGroup(third, 'h1', { newId: idSequence('k'), maxDepth: 3 })).toBe(third);
	});

	it('accepts a group that reaches the limit exactly and refuses one that would pass it', () => {
		const two = addGroup(emptyRoot, 'root', { newId: idSequence('g'), maxDepth: 2 });
		expect(depthOf(two, 'g1')).toBe(2);
		expect(addGroup(two, 'g1', { newId: idSequence('h'), maxDepth: 2 })).toBe(two);
	});

	it('uses a limit of 3 when none is given, and returns depth 0 for an unknown group', () => {
		const deep = addGroup(addGroup(addGroup(emptyRoot, 'root', { newId: idSequence('a') }), 'a1', { newId: idSequence('b') }), 'b1', { newId: idSequence('c') });
		expect(depthOf(deep, 'b1')).toBe(3);
		expect(depthOf(deep, 'nope')).toBe(0);
		expect(addGroup(emptyRoot, 'missing', { newId: idSequence('z') })).toBe(emptyRoot);
	});
});

describe('removeNode, positionOf and insertNode (Undo)', () => {
	const tree: ConditionGroup = {
		id: 'root',
		match: 'all',
		children: [
			condition('c1', 'Amount', 'greater-than', '100'),
			{ id: 'g1', match: 'any', children: [condition('c2', 'State', 'is', 'draft')] },
			condition('c3', 'Submitted', 'before', '2026-03-31')
		]
	};

	it('removes a condition and a group with everything in it', () => {
		expect(removeNode(tree, 'c1').children.map((child) => child.id)).toEqual(['g1', 'c3']);
		expect(findNode(removeNode(tree, 'g1'), 'c2')).toBeUndefined();
	});

	it('refuses to remove the root or an unknown node', () => {
		expect(removeNode(tree, 'root')).toBe(tree);
		expect(removeNode(tree, 'missing')).toBe(tree);
	});

	it('finds where a node stands, and Undo puts it back at the same index', () => {
		const position = positionOf(tree, 'c1');
		expect(position).toEqual({ parentId: 'root', index: 0 });
		const removed = removeNode(tree, 'c1');
		expect(insertNode(removed, 'root', 0, condition('c1', 'Amount', 'greater-than', '100'))).toEqual(tree);
	});

	it('clamps an index past the end when it puts a node back', () => {
		const back = insertNode(removeNode(tree, 'c3'), 'root', 99, condition('c3', 'Submitted', 'before', '2026-03-31'));
		expect(back.children.map((child) => child.id)).toEqual(['c1', 'g1', 'c3']);
	});

	it('gives no position to the root or an unknown node', () => {
		expect(positionOf(tree, 'root')).toBeUndefined();
		expect(positionOf(tree, 'missing')).toBeUndefined();
	});
});

describe('moveNode', () => {
	const tree: ConditionGroup = {
		id: 'root',
		match: 'all',
		children: [
			condition('c1', 'Amount', 'greater-than', '100'),
			{ id: 'g1', match: 'any', children: [{ id: 'g2', match: 'all', children: [] }] }
		]
	};

	it('moves a condition into another group at an index', () => {
		const moved = moveNode(tree, 'c1', 'g2', 0);
		expect(findNode(moved, 'g2')).toMatchObject({ children: [{ id: 'c1' }] });
		expect(moved.children.map((child) => child.id)).toEqual(['g1']);
	});

	it('refuses to move a group into itself or into its own groups, the root, or an unknown group', () => {
		expect(moveNode(tree, 'g1', 'g2', 0)).toBe(tree);
		expect(moveNode(tree, 'g1', 'g1', 0)).toBe(tree);
		expect(moveNode(tree, 'root', 'g1', 0)).toBe(tree);
		expect(moveNode(tree, 'c1', 'missing', 0)).toBe(tree);
		expect(moveNode(tree, 'c1', 'c1', 0)).toBe(tree);
	});

	it('moves a condition one place up in its own group', () => {
		const swapped = moveNode(tree, 'g1', 'root', 0);
		expect(swapped.children.map((child) => child.id)).toEqual(['g1', 'c1']);
	});
});

describe('setMatch and updateCondition', () => {
	it('sets the match of a group and changes nothing else', () => {
		const tree = setMatch(emptyRoot, 'root', 'any');
		expect(tree.match).toBe('any');
		expect(setMatch(tree, 'root', 'any')).toBe(tree);
		expect(setMatch(tree, 'missing', 'all')).toBe(tree);
	});

	it('replaces the parts of one condition', () => {
		const tree: ConditionGroup = { id: 'root', match: 'all', children: [condition('c1', 'Amount', 'greater-than', '100')] };
		expect(updateCondition(tree, 'c1', { value: '250' }).children[0]).toEqual(condition('c1', 'Amount', 'greater-than', '250'));
		expect(updateCondition(tree, 'missing', { value: '1' })).toBe(tree);
	});
});

describe('isComplete and incompleteConditions', () => {
	it('accepts a set value that fits its kind and refuses blank or badly typed values', () => {
		expect(isComplete(condition('c1', 'Amount', 'greater-than', '100.50'), fields)).toBe(true);
		expect(isComplete(condition('c1', 'Amount', 'greater-than', ''), fields)).toBe(false);
		expect(isComplete(condition('c1', 'Amount', 'greater-than', '1,5'), fields)).toBe(false);
		expect(isComplete(condition('c1', 'Amount', 'greater-than', '-3'), fields)).toBe(true);
		expect(isComplete(condition('c2', 'Submitted', 'before', '2026-3-31'), fields)).toBe(false);
		expect(isComplete(condition('c2', 'Submitted', 'before', '2026-03-31'), fields)).toBe(true);
	});

	it('refuses an unknown field and an operator the field does not offer', () => {
		expect(isComplete(condition('c1', 'Unknown', 'is', 'x'), fields)).toBe(false);
		expect(isComplete(condition('c1', 'Amount', 'contains', '5'), fields)).toBe(false);
	});

	it('needs a list of known choices for is-any-of, and a pair of valid dates for between', () => {
		expect(isComplete(condition('c1', 'State', 'is-any-of', ['draft', 'approved']), fields)).toBe(true);
		expect(isComplete(condition('c1', 'State', 'is-any-of', []), fields)).toBe(false);
		expect(isComplete(condition('c1', 'State', 'is-any-of', ['lost']), fields)).toBe(false);
		expect(isComplete(condition('c2', 'Submitted', 'between', ['2026-01-01', '2026-03-31']), fields)).toBe(true);
		expect(isComplete(condition('c2', 'Submitted', 'between', ['2026-01-01', '']), fields)).toBe(false);
		expect(isComplete(condition('c2', 'Submitted', 'between', ['2026-01-01']), fields)).toBe(false);
	});

	it('takes a boolean operator as complete with no value', () => {
		expect(isComplete(condition('c1', 'Receipt', 'is-true', null), [...fields, { name: 'Receipt', kind: 'boolean' }])).toBe(true);
	});

	it('needs a group to hold conditions, all of them complete', () => {
		const empty: ConditionGroup = { id: 'g', match: 'all', children: [] };
		expect(isComplete(empty, fields)).toBe(false);
		const mixed: ConditionGroup = {
			id: 'g',
			match: 'any',
			children: [condition('c1', 'Amount', 'greater-than', '1'), condition('c2', 'Amount', 'less-than', '')]
		};
		expect(isComplete(mixed, fields)).toBe(false);
		expect(incompleteConditions({ id: 'root', match: 'all', children: [mixed, condition('c3', 'Amount', 'equals', '5')] }, fields)).toEqual(['c2']);
	});
});

describe('describeRule', () => {
	it('describes an empty rule with the nothing word', () => {
		expect(describeRule(emptyRoot, words)).toBe('nothing');
	});

	it('joins the conditions of a group with the and word and wraps them by the match', () => {
		const tree: ConditionGroup = {
			id: 'root',
			match: 'all',
			children: [condition('c1', 'Amount', 'greater-than', '100'), condition('c2', 'State', 'is', 'draft')]
		};
		expect(describeRule(tree, words)).toBe('all of (Amount [greater-than] 100 and State [is] draft)');
	});

	it('joins a between pair with and and an any-of list with or, and draws a blank value', () => {
		const tree: ConditionGroup = {
			id: 'root',
			match: 'any',
			children: [
				condition('c1', 'Submitted', 'between', ['2026-01-01', '2026-03-31']),
				condition('c2', 'State', 'is-any-of', ['draft', 'approved']),
				condition('c3', 'Amount', 'equals', '')
			]
		};
		expect(describeRule(tree, words)).toBe(
			'any of (Submitted [between] 2026-01-01 and 2026-03-31 or State [is-any-of] draft or approved or Amount [equals] _)'
		);
	});

	it('nests a group inside the sentence of its parent', () => {
		const tree: ConditionGroup = {
			id: 'root',
			match: 'all',
			children: [{ id: 'g1', match: 'any', children: [condition('c1', 'State', 'is', 'draft')] }]
		};
		expect(describeRule(tree, words)).toBe('all of (any of (State [is] draft))');
	});
});
