<script lang="ts">
	import SettingsPage, { type SettingsContract, type SettingsPageLabels, type SettingsRefusal } from '#blocks/SettingsPage.svelte';
	import type { FormValues } from '#blocks/template-helpers.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const THRESHOLD = 'use-case/spending.change-receipt-threshold';
	const REMINDERS = 'use-case/spending.change-reminder-preference';

	// The sections of the settings screen: the two commands the screen offers, in record order.
	const contract: SettingsContract = {
		settings: {
			sections: [
				{ command: THRESHOLD, fields: [{ name: 'threshold', kind: 'money', required: true }] },
				{
					command: REMINDERS,
					fields: [
						{ name: 'manager', kind: 'id', required: true, identifies: 'actor/manager' },
						{ name: 'receivesReminders', kind: 'boolean', required: true },
						{ name: 'reason', kind: 'text', required: false }
					]
				}
			]
		},
		states: ['submitting', 'refused', 'error']
	};

	const labels: SettingsPageLabels = {
		title: 'Settings',
		description: 'Set the receipt threshold for the company and whether you get approval reminders.',
		back: 'Back to expenses',
		railLabel: 'Settings sections',
		sections: {
			[THRESHOLD]: {
				title: 'Receipt threshold',
				description: 'An expense above this amount needs its receipt attached.',
				save: 'Save threshold',
				saving: 'Saving threshold',
				saved: 'Threshold saved.',
				applying: 'Applying'
			},
			[REMINDERS]: {
				title: 'Approval reminders',
				description: 'Who receives the reminders, and whether you receive them.',
				save: 'Save reminders',
				saving: 'Saving reminders',
				saved: 'Reminders saved.',
				applying: 'Applying the reminder setting'
			}
		},
		fields: {
			threshold: { label: 'Threshold', hint: 'Amount in USD, such as 25.00.' },
			manager: { label: 'Manager', hint: 'The manager who approves your expenses.' },
			receivesReminders: { label: 'Send me approval reminders' },
			reason: { label: 'Reason for the change', hint: 'Optional. Shown to the finance team.' }
		},
		moneyParts: { amount: 'Amount', currency: 'Currency' },
		leave: {
			title: 'Leave without saving?',
			description: 'The changes in the sections you edited are lost.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			error: {
				title: 'The settings could not be saved',
				description: 'Every entry is still here. Save the section again.'
			}
		}
	};

	const managers = [
		{ value: 'MGR-201', label: 'Ava Brandt' },
		{ value: 'MGR-202', label: 'Jonas Reyes' }
	];

	let values = $state<Record<string, FormValues>>({
		[THRESHOLD]: { threshold: { amount: '25.00', currency: 'USD' } },
		[REMINDERS]: { manager: 'MGR-201', receivesReminders: true, reason: '' }
	});

	// The refused state holds the amount that was refused; the other states hold the saved amount.
	$effect(() => {
		values[THRESHOLD] = { threshold: { amount: stateProp === 'refused' ? '75.00' : '25.00', currency: 'USD' } };
	});

	// The refusal of the threshold, beside the field it governs. The draft keeps the value that was refused.
	const refusals = $derived<Record<string, SettingsRefusal>>(
		stateProp === 'refused'
			? {
					[THRESHOLD]: {
						field: 'threshold',
						text: 'A threshold above USD 50.00 needs the finance team to approve it. Enter a lower amount, then save again.'
					}
				}
			: {}
	);
</script>

<SettingsPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
	{labels}
	bind:values
	{refusals}
	state={stateProp}
	options={{ manager: managers }}
	backHref="#expenses"
	onSave={() => undefined}
	onChange={() => undefined}
/>
