<script lang="ts">
	import MultiSelectCombobox from '#blocks/MultiSelectCombobox.svelte';
	import type { MultiSelectOption } from '#blocks/MultiSelectCombobox.svelte';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let values = $state<string[]>(['alpha']);
	let countValues = $state<string[]>(['beta', 'delta']);

	const options: MultiSelectOption[] = $derived(
		stress
			? [
					{ value: 'alpha', label: 'Alpha project with a very long name', code: 'PRJ-001', group: 'Active projects' },
					{ value: 'beta', label: 'Beta project', code: 'PRJ-002', group: 'Active projects' },
					{ value: 'gamma', label: 'Gamma project', code: 'PRJ-003', group: 'Active projects', disabled: true },
					{ value: 'delta', label: 'Delta project', code: 'PRJ-004', group: 'Active projects' },
					{ value: 'epsilon', label: 'Epsilon project', code: 'PRJ-005', group: 'Active projects' },
					{ value: 'zeta', label: 'Zeta project', code: 'PRJ-006', group: 'Active projects' },
					{ value: 'eta', label: 'Eta archived project', code: 'PRJ-007', group: 'Archived projects' },
					{ value: 'theta', label: 'Theta archived project', code: 'PRJ-008', group: 'Archived projects' },
					{ value: 'iota', label: 'Iota archived project with a long name', code: 'PRJ-009', group: 'Archived projects' },
					{ value: 'kappa', label: 'Kappa project', code: 'PRJ-010', group: 'Active projects' }
				]
			: [
					{ value: 'alpha', label: 'Alpha project', code: 'PRJ-001', group: 'Active projects' },
					{ value: 'beta', label: 'Beta project', code: 'PRJ-002', group: 'Active projects' },
					{ value: 'gamma', label: 'Gamma project', code: 'PRJ-003', group: 'Active projects', disabled: true },
					{ value: 'delta', label: 'Delta project', code: 'PRJ-004', group: 'Active projects' },
					{ value: 'zeta', label: 'Zeta archived project', code: 'PRJ-006', group: 'Archived projects' }
				]
	);

	const selectedLabels = $derived(
		values.map((value) => options.find((option) => option.value === value)?.label ?? value)
	);
</script>

<div class="max-w-md space-y-5">
	<div class="space-y-2">
		<span class="text-sm font-medium">Projects (chips)</span>
		<MultiSelectCombobox
			bind:values
			{options}
			placeholder="Select projects"
			searchPlaceholder="Search projects"
			chipDisplay="chips"
		/>
		<p class="text-sm text-muted-foreground" aria-live="polite">
			{formatCountText(locale, values.length)} selected:
			<span class="text-foreground">{selectedLabels.join(', ') || '(none)'}</span>
		</p>
	</div>

	<div class="space-y-2">
		<span class="text-sm font-medium">Projects (count)</span>
		<MultiSelectCombobox
			bind:values={countValues}
			{options}
			placeholder="Select projects"
			searchPlaceholder="Search projects"
			chipDisplay="count"
			countLabel={(count) => `${formatCountText(locale, count)} selected`}
		/>
		<p class="text-sm text-muted-foreground" aria-live="polite">
			{formatCountText(locale, countValues.length)} selected in the count display.
		</p>
	</div>
</div>
