import { describe, expect, it } from 'vitest';
import {
	appShellContextKey,
	currentEntryIndex,
	hasCount,
	rolledUpAttention,
	rolledUpCount
} from '#blocks/shell-helpers.js';

// Expected values come from the specification: one sidebar has exactly one
// current item (the aria-current item), a path matches an href on a segment
// boundary, and the most specific href wins.

describe('appShellContextKey', () => {
	it('is the one key the shell sets and the auth shell reads', () => {
		expect(appShellContextKey).toBe('litespec.app-shell');
	});
});

describe('currentEntryIndex without a path', () => {
	it('positive: returns the entry flagged active', () => {
		expect(currentEntryIndex([{ label: 'Inbox' }, { label: 'Team', active: true }])).toBe(1);
	});

	it('negative: returns -1 when no entry is flagged active', () => {
		expect(currentEntryIndex([{ label: 'Inbox' }, { label: 'Team', active: false }])).toBe(-1);
	});

	it('boundary: two flagged entries yield the first one only', () => {
		expect(currentEntryIndex([{ active: true }, { active: true }])).toBe(0);
	});
});

describe('currentEntryIndex with a path', () => {
	it('positive: returns the entry whose href equals the path', () => {
		expect(currentEntryIndex([{ href: '#overview' }, { href: '#reports' }], '#reports')).toBe(1);
	});

	it('two entries with the same matching href still yield one current entry, the first', () => {
		expect(currentEntryIndex([{ href: '/team' }, { href: '/team' }], '/team')).toBe(0);
	});

	it('nested path: a path under an href matches that href', () => {
		expect(currentEntryIndex([{ href: '/reports' }], '/reports/2026/annual')).toBe(0);
	});

	it('negative: returns -1 when no href matches the path', () => {
		expect(currentEntryIndex([{ href: '/reports' }], '/settings')).toBe(-1);
	});

	it('negative: an entry with no href never matches a path', () => {
		expect(currentEntryIndex([{}], '/anything')).toBe(-1);
	});

	it('trailing slash on the href: matches the path without it', () => {
		expect(currentEntryIndex([{ href: '/team/' }], '/team')).toBe(0);
	});

	it('trailing slash on the path: matches the href without it', () => {
		expect(currentEntryIndex([{ href: '/team' }], '/team/')).toBe(0);
	});

	it('prefix of another href: the longer, more specific href wins', () => {
		expect(currentEntryIndex([{ href: '/reports' }, { href: '/reports/monthly' }], '/reports/monthly/june')).toBe(1);
	});

	it('boundary: an href that is a text prefix of the path, not a segment prefix, does not match', () => {
		expect(currentEntryIndex([{ href: '/reports' }], '/reports-archive')).toBe(-1);
	});

	it('boundary: the root href matches only the root path', () => {
		expect(currentEntryIndex([{ href: '/' }], '/reports')).toBe(-1);
		expect(currentEntryIndex([{ href: '/' }], '/')).toBe(0);
	});

	it('a path overrides the active flags', () => {
		expect(currentEntryIndex([{ href: '/a', active: true }, { href: '/b' }], '/b')).toBe(1);
	});
});

describe('rolledUpCount', () => {
	it('positive: sums the children counts when the parent has none', () => {
		expect(rolledUpCount({ children: [{ badgeCount: 2 }, { badgeCount: 3 }] })).toBe(5);
	});

	it('negative: returns undefined when there is no count and no child count', () => {
		expect(rolledUpCount({ children: [{}] })).toBeUndefined();
	});

	it('boundary: zero child counts sum to no count, and a zero parent count is kept', () => {
		expect(rolledUpCount({ children: [{ badgeCount: 0 }] })).toBeUndefined();
		expect(rolledUpCount({ badgeCount: 0, children: [{ badgeCount: 4 }] })).toBe(0);
	});
});

describe('rolledUpAttention', () => {
	it('positive: a child with attention gives the parent attention', () => {
		expect(rolledUpAttention({ children: [{ attention: true }] })).toBe(true);
	});

	it('negative: no attention on the parent or its children gives none', () => {
		expect(rolledUpAttention({ children: [{ attention: false }] })).toBe(false);
	});

	it('boundary: the parent flag overrides a child with attention', () => {
		expect(rolledUpAttention({ attention: false, children: [{ attention: true }] })).toBe(false);
	});
});

describe('hasCount', () => {
	it('positive: a count above zero shows', () => {
		expect(hasCount(1)).toBe(true);
	});

	it('negative: no count does not show', () => {
		expect(hasCount(undefined)).toBe(false);
	});

	it('boundary: zero does not show', () => {
		expect(hasCount(0)).toBe(false);
	});
});
