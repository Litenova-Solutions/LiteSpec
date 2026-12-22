import { describe, expect, it } from 'vitest';
import {
	attentionChipsWithoutLink,
	homeHasAttention,
	settingsChangedIds,
	settingsHasSave,
	settingsSectionAnchorOf,
	wizardCompletedCount,
	wizardIsLastStep,
	wizardShowsBack,
	wizardSubmitLabel
} from '#blocks/layout-flow-helpers.js';

// Expected values come from the specification: a wizard is on its last step
// when it is finished or the current step is the final one, a counted
// attention chip links to the list it counts, a settings section is changed
// only by a field its Save sends, and a settings section with a Save button
// has a field that is saved rather than applied at once.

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

describe('settingsSectionAnchorOf', () => {
	it('positive: a use case id becomes a DOM id with its slashes and dots replaced', () => {
		expect(settingsSectionAnchorOf('use-case/spending.change-receipt-threshold')).toBe(
			'settings-use-case-spending-change-receipt-threshold'
		);
	});

	it('negative: the id never keeps a slash or a dot, which a DOM id cannot hold in a link', () => {
		expect(settingsSectionAnchorOf('a/b.c')).not.toMatch(/[/.]/);
	});

	it('boundary: a plain id keeps its letters and hyphens', () => {
		expect(settingsSectionAnchorOf('profile')).toBe('settings-profile');
	});
});

const threshold = {
	command: 'use-case/spending.change-receipt-threshold',
	fields: [{ name: 'threshold', kind: 'money', required: true }]
} as const;
const reminders = {
	command: 'use-case/spending.change-reminder-preference',
	fields: [
		{ name: 'manager', kind: 'id', required: true, identifies: 'actor/manager' },
		{ name: 'receivesReminders', kind: 'boolean', required: true },
		{ name: 'reason', kind: 'text', required: false }
	]
} as const;

describe('settingsChangedIds', () => {
	it('positive: only the section whose draft differs from its saved value is changed', () => {
		const saved = {
			[threshold.command]: { threshold: { amount: '25.00', currency: 'EUR' } },
			[reminders.command]: { manager: 'EMP-101', receivesReminders: true, reason: '' }
		};
		const values = {
			[threshold.command]: { threshold: { amount: '30.00', currency: 'EUR' } },
			[reminders.command]: { manager: 'EMP-101', receivesReminders: true, reason: '' }
		};
		expect(settingsChangedIds([threshold, reminders], saved, values)).toEqual([threshold.command]);
	});

	it('negative: a draft equal to its saved value is not changed, so no section asks to be saved', () => {
		const draft = { [threshold.command]: { threshold: { amount: '25.00', currency: 'EUR' } } };
		expect(settingsChangedIds([threshold], draft, draft)).toEqual([]);
	});

	it('boundary: a switch that applies at once does not make its section changed, and a save-all section counts its boolean', () => {
		const saved = { [reminders.command]: { manager: 'EMP-101', receivesReminders: true, reason: '' } };
		const switched = { [reminders.command]: { manager: 'EMP-101', receivesReminders: false, reason: '' } };
		expect(settingsChangedIds([reminders], saved, switched)).toEqual([]);
		const saveAll = { ...reminders, saveAll: true };
		expect(settingsChangedIds([saveAll], saved, switched)).toEqual([reminders.command]);
	});
});

describe('settingsHasSave', () => {
	it('positive: a section with a text or money field has a Save button', () => {
		expect(settingsHasSave(threshold)).toBe(true);
	});

	it('negative: a section whose only field is a switch has nothing to save', () => {
		expect(settingsHasSave({ command: 'demo.toggle', fields: [{ name: 'on', kind: 'boolean', required: false }] })).toBe(
			false
		);
	});

	it('boundary: a switch-only section that saves all its fields keeps its Save button', () => {
		expect(
			settingsHasSave({
				command: 'demo.toggle',
				fields: [{ name: 'on', kind: 'boolean', required: false }],
				saveAll: true
			})
		).toBe(true);
	});

	it('boundary: a section with hideSave hides its Save button even with fields or saveAll', () => {
		expect(settingsHasSave({ ...threshold, hideSave: true })).toBe(false);
		expect(
			settingsHasSave({
				command: 'demo.toggle',
				fields: [{ name: 'on', kind: 'boolean', required: false }],
				saveAll: true,
				hideSave: true
			})
		).toBe(false);
	});
});

describe('homeHasAttention', () => {
	it('positive: one chip is enough for the attention row', () => {
		expect(homeHasAttention(1, false)).toBe(true);
	});

	it('negative: no chips and no action hide the attention row', () => {
		expect(homeHasAttention(0, false)).toBe(false);
	});

	it('boundary: an action alone shows the attention row', () => {
		expect(homeHasAttention(0, true)).toBe(true);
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
