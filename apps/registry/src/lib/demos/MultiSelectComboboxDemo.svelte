<script lang="ts">
	import MultiSelectCombobox from '#blocks/MultiSelectCombobox.svelte';
	import type { MultiSelectOption } from '#blocks/MultiSelectCombobox.svelte';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let values = $state<string[]>(['travel']);
	let countValues = $state<string[]>(['meals', 'supplies']);
	let limitedValues = $state<string[]>(['travel', 'lodging']);
	let errorValues = $state<string[]>([]);

	const options: MultiSelectOption[] = $derived(
		stress
			? [
					{ value: 'travel', label: 'Business travel, rail and air fares for a client visit across two regions', code: 'EXP-101', group: 'Travel' },
					{ value: 'lodging', label: 'Hotel lodging with a long description that must truncate on narrow screens', code: 'EXP-102', group: 'Travel' },
					{ value: 'meals', label: 'Client meals', code: 'EXP-103', group: 'Meals', disabled: true },
					{ value: 'supplies', label: 'Office supplies and printed materials for the quarterly review', code: 'EXP-104', group: 'Office' },
					{ value: 'software', label: 'Software subscriptions', code: 'EXP-105', group: 'Office' },
					{ value: 'training', label: 'Training courses', code: 'EXP-106', group: 'Office' },
					{ value: 'mileage', label: 'Mileage for a personal vehicle', code: 'EXP-107', group: 'Travel' }
				]
			: [
					{ value: 'travel', label: 'Travel', code: 'EXP-101', group: 'Travel' },
					{ value: 'lodging', label: 'Lodging', code: 'EXP-102', group: 'Travel' },
					{ value: 'meals', label: 'Client meals', code: 'EXP-103', group: 'Meals', disabled: true },
					{ value: 'supplies', label: 'Office supplies', code: 'EXP-104', group: 'Office' },
					{ value: 'software', label: 'Software', code: 'EXP-105', group: 'Office' }
				]
	);
</script>

<div class="max-w-md space-y-6">
	<div>
		<MultiSelectCombobox
			bind:values
			{options}
			label="Expense categories"
			description="Every category that applies to the claim."
			placeholder="Select categories"
			searchPlaceholder="Search categories"
			searchLabel="Search expense categories"
			chipDisplay="chips"
		/>
		<p class="mt-2 text-sm text-muted-foreground">
			Bound values: <span class="font-mono text-foreground">{values.join(', ') || '(none)'}</span>
		</p>
	</div>

	<MultiSelectCombobox
		bind:values={countValues}
		{options}
		label="Expense categories, count display"
		placeholder="Select categories"
		chipDisplay="count"
		countLabel={(count) => `${formatCountText(locale, count)} selected`}
		removeLabel={(label) => `Remove ${label}`}
		clearAllLabel="Clear all categories"
	/>

	<MultiSelectCombobox
		bind:values={limitedValues}
		{options}
		label="Expense categories, limit of two"
		placeholder="Select categories"
		maxSelected={2}
		maxSelectedLabel="A claim takes at most two categories"
	/>

	<MultiSelectCombobox
		bind:values={errorValues}
		{options}
		label="Expense categories, required"
		error="Choose at least one expense category."
		placeholder="Select categories"
	/>

	<MultiSelectCombobox
		{options}
		label="Expense categories, label hidden"
		hideLabel
		values={['supplies']}
		placeholder="Select categories"
	/>

	<MultiSelectCombobox
		{options}
		label="Expense categories, disabled"
		values={['travel', 'meals']}
		placeholder="Select categories"
		disabled
	/>

	<MultiSelectCombobox
		{options}
		label="Expense categories, loading"
		placeholder="Select categories"
		loading
		loadingLabel="Loading expense categories"
	/>
</div>
