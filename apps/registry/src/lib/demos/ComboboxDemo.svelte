<script lang="ts">
	import Combobox from '#blocks/Combobox.svelte';
	import type { ComboboxOption } from '#blocks/Combobox.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let value = $state('travel');
	let loadingValue = $state('');
	let errorValue = $state('');

	const options: ComboboxOption[] = $derived(
		stress
			? [
					{ value: 'travel', label: 'Business travel, rail and air fares for a client visit across two regions', code: 'EXP-101', group: 'Travel' },
					{ value: 'lodging', label: 'Hotel lodging with a long description that must truncate on narrow screens', code: 'EXP-102', group: 'Travel' },
					{ value: 'meals', label: 'Client meals', code: 'EXP-103', group: 'Meals', disabled: true },
					{ value: 'supplies', label: 'Office supplies and printed materials for the quarterly review', code: 'EXP-104', group: 'Office' },
					{ value: 'software', label: 'Software subscriptions', code: 'EXP-105', group: 'Office' }
				]
			: [
					{ value: 'travel', label: 'Travel', code: 'EXP-101', group: 'Travel' },
					{ value: 'lodging', label: 'Lodging', code: 'EXP-102', group: 'Travel' },
					{ value: 'meals', label: 'Client meals', code: 'EXP-103', group: 'Meals', disabled: true },
					{ value: 'supplies', label: 'Office supplies', code: 'EXP-104', group: 'Office' }
				]
	);
</script>

<div class="max-w-sm space-y-6">
	<div>
		<Combobox
			bind:value
			{options}
			label="Expense category"
			description="Pick the category that matches the receipt."
			placeholder="Select a category"
			searchPlaceholder="Search categories"
			searchLabel="Search expense categories"
			clearable
		/>
		<p class="mt-2 text-sm text-muted-foreground">
			Bound value: <span class="font-mono text-foreground">{value || '(none)'}</span>
		</p>
	</div>

	<Combobox
		bind:value={errorValue}
		{options}
		label="Expense category"
		description="Required before the claim is submitted."
		error="Choose an expense category before you submit."
		placeholder="Select a category"
	/>

	<Combobox
		{options}
		label="Expense category, label hidden"
		hideLabel
		value="lodging"
		placeholder="Select a category"
	/>

	<Combobox
		{options}
		label="Expense category, aria invalid without a message"
		ariaInvalid
		placeholder="Select a category"
	/>

	<Combobox
		{options}
		label="Expense category, small"
		size="sm"
		value="supplies"
		clearable
		placeholder="Select a category"
	/>

	<Combobox
		bind:value={loadingValue}
		{options}
		label="Expense category, loading"
		placeholder="Select a category"
		loading
		loadingLabel="Loading expense categories"
	/>

	<Combobox
		{options}
		label="Expense category, disabled"
		value="travel"
		placeholder="Select a category"
		disabled
	/>

	<Combobox
		options={[]}
		label="Expense category, no options"
		placeholder="Select a category"
		emptyText="No expense categories are set up yet."
	/>
</div>
