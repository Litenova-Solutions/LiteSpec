<script lang="ts">
	import SettingsPage, {
		type SectionBodyContext,
		type SettingsContract,
		type SettingsPageLabels,
		type SettingsRefusal
	} from '#blocks/SettingsPage.svelte';
	import ConditionBuilder, { type ConditionBuilderLabels, type ConditionField, type ConditionGroup } from '#blocks/ConditionBuilder.svelte';
	import { incompleteConditions } from '#blocks/condition-helpers.js';
	import PermissionMatrix, {
		type Grants,
		type MatrixCapability,
		type MatrixRole,
		type PermissionMatrixLabels
	} from '#blocks/PermissionMatrix.svelte';
	import type { FormValues } from '#blocks/template-helpers.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const THRESHOLD = 'use-case/spending.change-receipt-threshold';
	const REMINDERS = 'use-case/spending.change-reminder-preference';
	const ROLES = 'use-case/spending.change-role-capabilities';
	const AUTOMATIC = 'use-case/spending.change-automatic-approval-rule';
	const APPROVE = 'approveTeam';

	// The sections of the settings screen: the four commands the screen offers, in record order.
	// The two last sections have no fields: their route-owned body draws the matrix and the rule.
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
				{ command: ROLES },
				{ command: AUTOMATIC }
			]
		},
		states: ['submitting', 'refused', 'error']
	};

	const labels: SettingsPageLabels = {
		title: 'Settings',
		description: 'Set the receipt threshold for the company, what each role may do, and whether you get approval reminders.',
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
			},
			[ROLES]: {
				title: 'Roles',
				description: 'What each role may do in expense claims.',
				save: 'Save roles',
				saving: 'Saving roles',
				saved: 'Roles saved.',
				applying: 'Applying',
				discard: 'Discard changes'
			},
			[AUTOMATIC]: {
				title: 'Automatic approval',
				description: 'An expense that matches this rule skips manual approval.',
				save: 'Save rule',
				saving: 'Saving rule',
				saved: 'Rule saved.',
				applying: 'Applying',
				discard: 'Discard changes'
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

	// The roles: the roles of the matrix, and the capabilities of the expense product they may hold.
	const roles: MatrixRole[] = [
		{ id: 'employee', label: 'Employee' },
		{ id: 'manager', label: 'Manager' },
		{ id: 'finance', label: 'Finance' }
	];
	const capabilities: MatrixCapability[] = [
		{ id: 'request', label: 'Request an expense' },
		{ id: APPROVE, label: 'Approve team expenses up to the threshold' },
		{ id: 'reject', label: 'Reject an expense with a reason' },
		{ id: 'reimburse', label: 'Mark an expense reimbursed' },
		{ id: 'export', label: 'Export expenses to CSV' },
		{ id: 'changeThreshold', label: 'Change the approval threshold' }
	];
	const matrixLabels: PermissionMatrixLabels = {
		caption: 'Expense capabilities by role',
		capability: 'Capability',
		cellName: (role, capability) => `${role}: ${capability}`,
		rowName: (capability) => `Grant ${capability} to every role`,
		columnName: (role) => `Grant every capability to ${role}`,
		granted: 'Granted',
		notGranted: 'Not granted',
		roleSelect: 'Role',
		changes: (count) => (count === 1 ? '1 change' : `${count} changes`),
		noChanges: 'No changes',
		empty: 'No roles.'
	};
	const initialGrants: Grants = {
		request: ['employee', 'manager', 'finance'],
		[APPROVE]: ['manager'],
		reject: ['manager'],
		reimburse: ['finance'],
		export: ['finance'],
		changeThreshold: ['finance']
	};
	const lockedCells = { request: { employee: 'Every employee may request an expense, by policy.' } };
	let grants = $state<Grants>({ ...initialGrants });
	let savedGrants = $state<Grants>({ ...initialGrants });
	// Remounts the matrix after a save or discard, so its change summary counts from the saved grants.
	let matrixVersion = $state(0);

	// The automatic approval rule: a small expense with a receipt and a meal skips manual approval.
	const ruleFields: ConditionField[] = [
		{ name: 'Amount', kind: 'money' },
		{ name: 'Category', kind: 'choice', choices: ['Travel', 'Meals', 'Lodging'] },
		{ name: 'Receipt', kind: 'boolean' }
	];
	const ruleLabels: ConditionBuilderLabels = {
		matchBefore: 'Match',
		matchAfter: 'of the following',
		matchAll: 'all',
		matchAny: 'any',
		matchSelect: 'Match all or any',
		field: 'Field',
		operator: 'Operator',
		value: 'Value',
		from: 'From',
		to: 'To',
		choose: 'Choose',
		operators: {
			is: 'is',
			'is-not': 'is not',
			contains: 'contains',
			'starts-with': 'starts with',
			equals: 'equals',
			'not-equals': 'does not equal',
			'greater-than': 'is greater than',
			'less-than': 'is less than',
			between: 'is between',
			on: 'is on',
			before: 'is before',
			after: 'is after',
			'is-any-of': 'is any of',
			'is-true': 'is true',
			'is-false': 'is false'
		},
		and: 'and',
		or: 'or',
		blank: 'no value',
		nothing: 'no conditions',
		group: {
			all: (items) => `all of these: ${items}`,
			any: (items) => `any of these: ${items}`
		},
		emptyGroup: 'No conditions yet.',
		addCondition: 'Add condition',
		addGroup: 'Add group',
		depthLimit: (max) => `Groups go up to ${max} levels deep.`,
		conditionLimit: (max) => `A rule holds up to ${max} conditions.`,
		groupTitle: (position) => `Group ${position}`,
		untitled: 'Choose a field',
		remove: (title) => `Remove ${title}`,
		moveUp: (title) => `Move ${title} up`,
		moveDown: (title) => `Move ${title} down`,
		removed: (title) => `${title} removed.`,
		undo: 'Undo',
		incomplete: (count) => (count === 1 ? '1 condition needs a value.' : `${count} conditions need a value.`)
	};
	const initialRule: ConditionGroup = {
		id: 'rule',
		match: 'all',
		children: [
			{ id: 'rule-amount', field: 'Amount', operator: 'less-than', value: '50.00' },
			{ id: 'rule-category', field: 'Category', operator: 'is', value: 'Meals' },
			{ id: 'rule-receipt', field: 'Receipt', operator: 'is-true', value: null }
		]
	};
	let rule = $state<ConditionGroup>($state.snapshot(initialRule) as ConditionGroup);
	let savedRule = $state<ConditionGroup>($state.snapshot(initialRule) as ConditionGroup);

	// Refusals the route sets when a save of its own body is refused.
	let bodyRefusals = $state<Record<string, SettingsRefusal>>({});

	// The refusal of the threshold, beside the field it governs. The draft keeps the value that was refused.
	const refusals = $derived<Record<string, SettingsRefusal>>({
		...(stateProp === 'refused'
			? {
					[THRESHOLD]: {
						field: 'threshold',
						text: 'A threshold above USD 50.00 needs the finance team to approve it. Enter a lower amount, then save again.'
					}
				}
			: {}),
		...bodyRefusals
	});

	function withRefusal(sectionId: string, refusal: SettingsRefusal | undefined): void {
		const rest = Object.fromEntries(Object.entries(bodyRefusals).filter(([id]) => id !== sectionId));
		bodyRefusals = refusal === undefined ? rest : { ...rest, [sectionId]: refusal };
	}

	// Saves the section of the route's body. A refused save keeps the draft and says why above the section.
	function onSave(sectionId: string): void {
		if (sectionId === ROLES) {
			if ((grants[APPROVE] ?? []).length === 0) {
				withRefusal(sectionId, { text: 'At least one role must approve team expenses. Grant the capability, then save again.' });
				return;
			}
			savedGrants = $state.snapshot(grants) as Grants;
			matrixVersion += 1;
			withRefusal(sectionId, undefined);
		}
		if (sectionId === AUTOMATIC) {
			if (incompleteConditions(rule, ruleFields).length > 0) {
				withRefusal(sectionId, { text: 'Every condition needs a value before the rule saves. Fill in the values, then save again.' });
				return;
			}
			savedRule = $state.snapshot(rule) as ConditionGroup;
			withRefusal(sectionId, undefined);
		}
	}

	// Discard puts the route's body back to the saved state, and clears its refusal.
	function onDiscard(sectionId: string): void {
		if (sectionId === ROLES) {
			grants = $state.snapshot(savedGrants) as Grants;
			matrixVersion += 1;
		}
		if (sectionId === AUTOMATIC) rule = $state.snapshot(savedRule) as ConditionGroup;
		withRefusal(sectionId, undefined);
	}
</script>

{#snippet sectionBody(context: SectionBodyContext)}
	{#if context.sectionId === ROLES}
		{#key matrixVersion}
			<PermissionMatrix
				{roles}
				{capabilities}
				bind:grants
				locked={lockedCells}
				labels={matrixLabels}
				disabled={context.disabled}
				onChange={() => context.markChanged()}
			/>
		{/key}
	{:else if context.sectionId === AUTOMATIC}
		<ConditionBuilder
			bind:value={rule}
			fields={ruleFields}
			labels={ruleLabels}
			disabled={context.disabled}
			onChange={() => context.markChanged()}
		/>
	{/if}
{/snippet}

<SettingsPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
	{labels}
	bind:values
	{refusals}
	state={stateProp}
	options={{ manager: managers }}
	backHref="#expenses"
	{sectionBody}
	{onSave}
	onChange={() => undefined}
	{onDiscard}
/>
