import { describe, expect, it } from 'vitest';
import {
	attentionChipsWithoutLink,
	dashboardHasAttention,
	navigationNeedsGuard,
	settingsActiveId,
	unloadNeedsWarning,
	wizardCompletedCount,
	wizardIsLastStep,
	wizardShowsBack,
	wizardSubmitLabel
} from '#blocks/layout-flow-helpers.js';

// Expected values come from the specification: a wizard is on its last step
// when it is finished or the current step is the final one, a counted
// attention chip links to the list it counts, a settings link asks before it
// leaves unsaved changes, and a section that does not exist falls back to the
// first section.

describe('wizardIsLastStep', () => {
	it('positive: the final step of four is the last step', () => {
		expect(wizardIsLastStep(3, 4, false)).toBe(true);
	});

	it('negative: a middle step is not the last step', () => {
		expect(wizardIsLastStep(1, 4, false)).toBe(false);
	});

	it('boundary: a finished wizard is on its last step at step zero', () => {
		expect(wizardIsLastStep(0, 4, true)).toBe(true);
	});
});

describe('wizardShowsBack', () => {
	it('positive: a later step with a Back handler shows Back', () => {
		expect(wizardShowsBack(2, true, false)).toBe(true);
	});

	it('negative: the first step hides Back unless the route asks for it', () => {
		expect(wizardShowsBack(0, true, false)).toBe(false);
	});

	it('boundary: the first step shows Back when the route asks and has a handler', () => {
		expect(wizardShowsBack(0, true, true)).toBe(true);
		expect(wizardShowsBack(0, false, true)).toBe(false);
	});
});

describe('wizardSubmitLabel', () => {
	it('positive: a running submit shows the pending label', () => {
		expect(wizardSubmitLabel(true, 'Submit', 'Creating project')).toBe('Creating project');
	});

	it('negative: an idle submit shows the submit label', () => {
		expect(wizardSubmitLabel(false, 'Submit', 'Creating project')).toBe('Submit');
	});

	it('boundary: a running submit without a pending label keeps the submit label', () => {
		expect(wizardSubmitLabel(true, 'Submit', undefined)).toBe('Submit');
	});
});

describe('wizardCompletedCount', () => {
	it('positive: two completed steps of four stay two', () => {
		expect(wizardCompletedCount(2, 4)).toBe(2);
	});

	it('negative: a negative count is held at zero', () => {
		expect(wizardCompletedCount(-1, 4)).toBe(0);
	});

	it('boundary: a count above the step count is held at the step count', () => {
		expect(wizardCompletedCount(9, 4)).toBe(4);
	});
});

describe('settingsActiveId', () => {
	it('positive: a section that exists stays the active section', () => {
		expect(settingsActiveId(['profile', 'billing'], 'billing')).toBe('billing');
	});

	it('negative: an unknown section falls back to the first section', () => {
		expect(settingsActiveId(['profile', 'billing'], 'removed')).toBe('profile');
	});

	it('boundary: an empty list has no active section', () => {
		expect(settingsActiveId([], 'profile')).toBe('');
	});
});

describe('navigationNeedsGuard', () => {
	it('positive: a link with unsaved changes asks before it leaves', () => {
		expect(navigationNeedsGuard(true, '/settings/billing')).toBe(true);
	});

	it('negative: a link with no unsaved changes goes straight through', () => {
		expect(navigationNeedsGuard(false, '/settings/billing')).toBe(false);
	});

	it('boundary: a section button or an empty link never asks, because it does not leave', () => {
		expect(navigationNeedsGuard(true, undefined)).toBe(false);
		expect(navigationNeedsGuard(true, '')).toBe(false);
	});
});

describe('unloadNeedsWarning', () => {
	it('positive: closing the tab with unsaved changes warns', () => {
		expect(unloadNeedsWarning(true, false)).toBe(true);
	});

	it('negative: closing the tab with no unsaved changes does not warn', () => {
		expect(unloadNeedsWarning(false, false)).toBe(false);
	});

	it('boundary: a page that is already leaving after the user chose Leave does not warn again', () => {
		expect(unloadNeedsWarning(true, true)).toBe(false);
	});
});

describe('dashboardHasAttention', () => {
	it('positive: one chip is enough for the attention row', () => {
		expect(dashboardHasAttention(1, false)).toBe(true);
	});

	it('negative: no chips and no action hide the attention row', () => {
		expect(dashboardHasAttention(0, false)).toBe(false);
	});

	it('boundary: an action alone shows the attention row', () => {
		expect(dashboardHasAttention(0, true)).toBe(true);
	});
});

describe('attentionChipsWithoutLink', () => {
	it('positive: a counted chip with a link is not reported', () => {
		expect(
			attentionChipsWithoutLink([{ id: 'syncs', label: 'Failed syncs', countText: '3', href: '#queue' }])
		).toEqual([]);
	});

	it('negative: a counted chip with no link is reported', () => {
		expect(attentionChipsWithoutLink([{ id: 'syncs', label: 'Failed syncs', countText: '3' }])).toEqual([
			'syncs'
		]);
	});

	it('boundary: a chip without a count is a status label and needs no link', () => {
		expect(attentionChipsWithoutLink([{ id: 'invites', label: 'Open invitations' }])).toEqual([]);
	});
});
