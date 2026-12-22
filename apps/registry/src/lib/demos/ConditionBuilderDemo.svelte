<script lang="ts">
	import ConditionBuilder, {
		type ConditionBuilderLabels,
		type ConditionField,
		type ConditionGroup
	} from '#blocks/ConditionBuilder.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();
	const dutch = $derived(locale === 'nl');

	// The fields of a Claimwick expense segment. A field name is the data key a rule stores, so it stays the same in every locale;
	// the words around it are localized. Stress mode adds a field with a long name.
	const segmentFields: ConditionField[] = [
		{ name: 'Amount', kind: 'money' },
		{ name: 'State', kind: 'choice', choices: ['draft', 'submitted', 'approved', 'rejected'] },
		{ name: 'Submitted', kind: 'date' },
		{ name: 'Category', kind: 'choice', choices: ['Travel', 'Meals', 'Lodging'] },
		{ name: 'Receipt', kind: 'boolean' },
		{ name: 'Note', kind: 'text' }
	];
	const longField: ConditionField = { name: 'Amount claimed for the travel, meals and lodging of the whole trip', kind: 'money' };
	const fields = $derived<ConditionField[]>(stress ? [...segmentFields, longField] : segmentFields);

	const labels = $derived<ConditionBuilderLabels>(
		dutch
			? {
				matchBefore: 'Voldoe aan',
				matchAfter: 'van de volgende',
				matchAll: 'alle',
				matchAny: 'een van',
				matchSelect: 'Alle of een van de regels',
				field: 'Veld',
				operator: 'Vergelijking',
				value: 'Waarde',
				from: 'Vanaf',
				to: 'Tot',
				choose: 'Kies',
				operators: {
					is: 'is',
					'is-not': 'is niet',
					contains: 'bevat',
					'starts-with': 'begint met',
					equals: 'is gelijk aan',
					'not-equals': 'is niet gelijk aan',
					'greater-than': 'is groter dan',
					'less-than': 'is kleiner dan',
					between: 'ligt tussen',
					on: 'is op',
					before: 'is voor',
					after: 'is na',
					'is-any-of': 'is een van',
					'is-true': 'is waar',
					'is-false': 'is onwaar'
				},
				and: 'en',
				or: 'of',
				blank: 'geen waarde',
				nothing: 'geen regels',
				group: {
					all: (items) => `alle van deze: ${items}`,
					any: (items) => `een van deze: ${items}`
				},
				emptyGroup: 'Nog geen regels.',
				addCondition: 'Regel toevoegen',
				addGroup: 'Groep toevoegen',
				depthLimit: (max) => `Groepen gaan tot ${max} niveaus diep.`,
				conditionLimit: (max) => `Een regel heeft maximaal ${max} voorwaarden.`,
				groupTitle: (position) => `Groep ${position}`,
				untitled: 'Kies een veld',
				remove: (title) => `${title} verwijderen`,
				moveUp: (title) => `${title} omhoog`,
				moveDown: (title) => `${title} omlaag`,
				removed: (title) => `${title} verwijderd.`,
				undo: 'Ongedaan maken',
				incomplete: (count) => (count === 1 ? '1 voorwaarde heeft nog een waarde nodig.' : `${count} voorwaarden hebben nog een waarde nodig.`)
			}
			: {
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
			}
	);

	// The segment: amount above a figure, state is one of two, submitted between two dates, and a nested any-of group.
	let segment = $state<ConditionGroup>({
		id: 'segment',
		match: 'all',
		children: [
			{ id: 'segment-amount', field: 'Amount', operator: 'greater-than', value: '100' },
			{ id: 'segment-state', field: 'State', operator: 'is-any-of', value: ['submitted', 'approved'] },
			{ id: 'segment-date', field: 'Submitted', operator: 'between', value: ['2026-01-01', '2026-03-31'] },
			{
				id: 'segment-any',
				match: 'any',
				children: [
					{ id: 'segment-travel', field: 'Category', operator: 'is', value: 'Travel' },
					{ id: 'segment-meals', field: 'Category', operator: 'is', value: 'Meals' }
				]
			}
		]
	});

	let empty = $state<ConditionGroup>({ id: 'empty', match: 'all', children: [] });

	// Two conditions with no value and a value that is not a date, with the message each node draws.
	let incomplete = $state<ConditionGroup>({
		id: 'incomplete',
		match: 'all',
		children: [
			{ id: 'incomplete-amount', field: 'Amount', operator: 'greater-than', value: '' },
			{ id: 'incomplete-date', field: 'Submitted', operator: 'before', value: '2026-3-31' }
		]
	});
	const incompleteErrors = $derived<Record<string, string>>(
		dutch
			? { 'incomplete-amount': 'Vul een bedrag in.', 'incomplete-date': 'Vul een geldige datum in.' }
			: { 'incomplete-amount': 'Enter an amount.', 'incomplete-date': 'Enter a valid date.' }
	);

	// A rule that reaches the depth limit of 2: the add group control of the nested group is unavailable.
	let deep = $state<ConditionGroup>({
		id: 'deep',
		match: 'all',
		children: [
			{ id: 'deep-state', field: 'State', operator: 'is', value: 'approved' },
			{
				id: 'deep-group',
				match: 'any',
				children: [{ id: 'deep-category', field: 'Category', operator: 'is', value: 'Lodging' }]
			}
		]
	});

	let locked = $state<ConditionGroup>({
		id: 'locked',
		match: 'any',
		children: [{ id: 'locked-receipt', field: 'Receipt', operator: 'is-true', value: null }]
	});
</script>

<div class="grid gap-6">
	<section class="grid gap-2">
		<p class="text-sm font-medium">{dutch ? 'Segment van declaraties' : 'Expense segment'}</p>
		<ConditionBuilder bind:value={segment} {fields} {labels} />
	</section>
	<section class="grid gap-2">
		<p class="text-sm font-medium">{dutch ? 'Lege regel' : 'Empty rule'}</p>
		<ConditionBuilder bind:value={empty} {fields} {labels} maxConditions={3} />
	</section>
	<section class="grid gap-2">
		<p class="text-sm font-medium">{dutch ? 'Onvolledige regel met fouten' : 'Incomplete rule with errors'}</p>
		<ConditionBuilder bind:value={incomplete} {fields} {labels} errors={incompleteErrors} />
	</section>
	<section class="grid gap-2">
		<p class="text-sm font-medium">{dutch ? 'Maximale diepte bereikt' : 'Depth limit reached'}</p>
		<ConditionBuilder bind:value={deep} {fields} {labels} maxDepth={2} />
	</section>
	<section class="grid gap-2">
		<p class="text-sm font-medium">{dutch ? 'Uitgeschakeld' : 'Disabled'}</p>
		<ConditionBuilder bind:value={locked} {fields} {labels} disabled />
	</section>
</div>
