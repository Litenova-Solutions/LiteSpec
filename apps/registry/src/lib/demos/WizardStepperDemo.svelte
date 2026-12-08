<script lang="ts">
	import WizardStepper from '#blocks/WizardStepper.svelte';
	import type { WizardStep } from '#blocks/WizardStepper.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let currentStep = $state(2);

	const steps: WizardStep[] = $derived(
		stress
			? [
					{ id: 'details', title: 'Project details and workspace information', status: 'complete' },
					{ id: 'team', title: 'Team members', status: 'complete' },
					{ id: 'billing', title: 'Billing information', status: 'error' },
					{ id: 'review', title: 'Review and confirm everything', status: 'upcoming', optional: true },
					{ id: 'publish', title: 'Publish', status: 'disabled' }
				]
			: [
					{ id: 'details', title: 'Project details', status: 'complete' },
					{ id: 'team', title: 'Team members', status: 'complete' },
					{ id: 'billing', title: 'Billing', status: 'current' },
					{ id: 'review', title: 'Review', status: 'upcoming', optional: true },
					{ id: 'publish', title: 'Publish', status: 'upcoming' }
				]
	);
</script>

<WizardStepper
	{steps}
	{currentStep}
	finished={stress}
	onStepClick={(index) => (currentStep = index)}
/>
