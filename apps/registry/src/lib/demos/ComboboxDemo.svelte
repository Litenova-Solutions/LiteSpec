<script lang="ts">
	import Combobox from '#blocks/Combobox.svelte';
	import type { ComboboxOption } from '#blocks/Combobox.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let value = $state('alpha');
	let loadingValue = $state('');

	const options: ComboboxOption[] = $derived(
		stress
			? [
					{ value: 'alpha', label: 'Alpha project with a very long name for wrapping', code: 'PRJ-001', group: 'Active projects' },
					{ value: 'beta', label: 'Beta project', code: 'PRJ-002', group: 'Active projects' },
					{ value: 'gamma', label: 'Gamma project', code: 'PRJ-003', group: 'Active projects', disabled: true },
					{ value: 'delta', label: 'Delta project', code: 'PRJ-004', group: 'Active projects' },
					{ value: 'epsilon', label: 'Epsilon project', code: 'PRJ-005', group: 'Active projects' },
					{ value: 'zeta', label: 'Zeta archived project', code: 'PRJ-006', group: 'Archived projects' },
					{ value: 'eta', label: 'Eta archived project', code: 'PRJ-007', group: 'Archived projects' },
					{ value: 'theta', label: 'Theta archived project', code: 'PRJ-008', group: 'Archived projects' }
				]
			: [
					{ value: 'alpha', label: 'Alpha project', code: 'PRJ-001', group: 'Active projects' },
					{ value: 'beta', label: 'Beta project', code: 'PRJ-002', group: 'Active projects' },
					{ value: 'gamma', label: 'Gamma project', code: 'PRJ-003', group: 'Active projects', disabled: true },
					{ value: 'zeta', label: 'Zeta project', code: 'PRJ-006', group: 'Archived projects' }
				]
	);
</script>

<div class="max-w-sm space-y-5">
	<div class="space-y-2">
		<span class="text-sm font-medium">Project</span>
		<Combobox bind:value {options} placeholder="Select a project" searchPlaceholder="Search projects" clearable />
		<p class="text-sm text-muted-foreground">
			Selected value: <span class="font-mono text-foreground">{value || '(none)'}</span>
		</p>
	</div>

	<div class="space-y-2">
		<span class="text-sm font-medium">Loading options</span>
		<Combobox
			bind:value={loadingValue}
			{options}
			placeholder="Select a project"
			loading={true}
			loadingLabel="Loading projects"
		/>
	</div>

	<div class="space-y-2">
		<span class="text-sm font-medium">Disabled</span>
		<Combobox {options} value="alpha" placeholder="Select a project" disabled={true} />
	</div>
</div>
