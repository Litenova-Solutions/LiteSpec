<script lang="ts">
	import SettingsPage, {
		type SectionBodyContext,
		type SettingsContract,
		type SettingsPageLabels,
		type SettingsRefusal
	} from '#blocks/SettingsPage.svelte';
	import { Checkbox } from '#lib/components/ui/checkbox/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import type { FormValue, FormValues, TemplateCommand } from '#blocks/template-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const THRESHOLD = 'demo.change-threshold';
	const REMINDERS = 'demo.change-reminders';
	const DIGEST = 'demo.change-digest';
	const SCOPE = 'demo.change-scope';

	// Four sections: a money section, a section with a switch that applies at once, a section that saves all its fields,
	// and a section with no fields whose body is route-owned and marks the section changed.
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
				},
				{
					command: DIGEST,
					saveAll: true,
					fields: [
						{ name: 'frequency', kind: 'choice', required: true, choices: ['daily', 'weekly'] },
						{ name: 'includeApproved', kind: 'boolean', required: false }
					]
				},
				{ command: SCOPE }
			]
		},
		states: ['loading', 'submitting', 'refused', 'error', 'forbidden']
	};

	const labels: SettingsPageLabels = $derived({
		title: 'Settings',
		description: stress
			? 'Each section saves on its own. A change to one section never touches the draft of another.'
			: 'Each section saves on its own.',
		back: 'Back to expenses',
		railLabel: 'Settings sections',
		sections: {
			[THRESHOLD]: {
				title: stress ? 'Receipt threshold for every expense claim in the team and its sub-teams' : 'Receipt threshold',
				description: 'An expense above this amount needs its receipt.',
				save: 'Save threshold',
				saving: 'Saving threshold',
				saved: 'Threshold saved.',
				applying: 'Applying'
			},
			[REMINDERS]: {
				title: 'Reminders',
				description: 'Who receives the reminders and whether they receive them at all.',
				save: 'Save reminders',
				saving: 'Saving reminders',
				saved: 'Reminders saved.',
				applying: 'Applying the reminder setting'
			},
			[DIGEST]: {
				title: 'Summary email',
				description: 'How often the summary is sent.',
				save: 'Save summary',
				saving: 'Saving summary',
				saved: 'Summary saved.',
				applying: 'Applying'
			},
			[SCOPE]: {
				title: 'Scope',
				description: 'Which teams the summary covers. Its checkbox is drawn by the route, not by a field.',
				save: 'Save scope',
				saving: 'Saving scope',
				saved: 'Scope saved.',
				applying: 'Applying',
				discard: 'Discard changes'
			}
		},
		fields: {
			threshold: { label: 'Threshold', hint: 'The amount above which a receipt is needed.' },
			manager: { label: 'Manager', hint: 'The person who receives the reminders.' },
			receivesReminders: { label: 'Send me reminders' },
			reason: { label: 'Reason for the change', hint: 'Optional. Shown to the finance team.' },
			frequency: { label: 'How often', choices: { daily: 'Every day', weekly: 'Every week' } },
			includeApproved: { label: 'Include approved expenses' }
		},
		moneyParts: { amount: 'Amount', currency: 'Currency' },
		leave: {
			title: 'Leave without saving?',
			description: 'The changes in the sections you edited are lost.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			loading: { title: 'Loading settings' },
			forbidden: { title: 'Not available', description: 'You cannot change these settings.' },
			error: {
				title: 'The settings could not be loaded',
				description: 'Reload the page to try again.'
			}
		}
	});

	let values = $state<Record<string, FormValues>>({
		[THRESHOLD]: { threshold: { amount: '25.00', currency: 'EUR' } },
		[REMINDERS]: { manager: 'EMP-101', receivesReminders: true, reason: '' },
		[DIGEST]: { frequency: 'daily', includeApproved: false }
	});

	let refusals = $state<Record<string, SettingsRefusal>>({});
	let applied = $state('');

	const LIMIT = 50;

	// A threshold above the limit is refused beside its field and the draft stays as typed.
	async function onSave(sectionId: string, draft: FormValues): Promise<void> {
		if (sectionId === SCOPE) savedSubTeams = subTeams;
		const amount = draft.threshold;
		if (sectionId === THRESHOLD && typeof amount === 'object' && amount !== null && 'amount' in amount) {
			if (Number(amount.amount) > LIMIT) {
				refusals = {
					...refusals,
					[sectionId]: {
						field: 'threshold',
						text: stress
							? 'A threshold above EUR 50.00 needs approval from the finance team for every team in the company. Lower the threshold, or ask the finance team first, then save again.'
							: 'A threshold above EUR 50.00 needs approval from finance. Lower it, then save again.'
					}
				};
				return;
			}
		}
		refusals = Object.fromEntries(Object.entries(refusals).filter(([id]) => id !== sectionId));
	}

	// The scope section's body: one checkbox the route holds. Changing it marks the section changed; Discard puts it back.
	let subTeams = $state(false);
	let savedSubTeams = $state(false);

	function onDiscard(sectionId: string): void {
		if (sectionId === SCOPE) subTeams = savedSubTeams;
	}

	// The switch applies at once; the demo shows the value it applied.
	async function onChange(sectionId: string, name: string, value: FormValue): Promise<void> {
		applied = `${sectionId} ${name} is ${String(value)}`;
	}

	// The page asks before it leaves through its guard; the Leave command is the route's own navigation.
	let settings = $state<{ guard: (proceed: () => void) => void } | undefined>(undefined);
	let left = $state(false);

	const commands: TemplateCommand[] = [
		{ id: 'demo.leave', label: 'Leave the page', onclick: () => settings?.guard(() => (left = true)) },
		{ id: 'demo.export-settings', label: 'Export settings', href: '#export-settings' }
	];
</script>

{#snippet scopeBody(context: SectionBodyContext)}
	{#if context.sectionId === SCOPE}
		<div class="flex items-center gap-2">
			<Checkbox
				id="demo-include-sub-teams"
				checked={subTeams}
				disabled={context.disabled}
				class="min-h-11 min-w-11"
				onCheckedChange={(checked) => {
					subTeams = checked === true;
					context.markChanged();
				}}
			/>
			<Label for="demo-include-sub-teams">Include sub-teams</Label>
		</div>
	{/if}
{/snippet}

<SettingsPage
	bind:this={settings}
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
	{labels}
	bind:values
	{refusals}
	{commands}
	options={{ manager: [{ value: 'EMP-101', label: 'Ava Brandt' }, { value: 'EMP-102', label: 'Jonas Reyes' }] }}
	backHref="#back"
	sectionBody={scopeBody}
	{onSave}
	{onChange}
	{onDiscard}
/>

{#if left}
	<p class="mt-4 text-sm text-muted-foreground">Left the page.</p>
{/if}
<p class="mt-4 text-sm text-muted-foreground" role="status">{applied}</p>
