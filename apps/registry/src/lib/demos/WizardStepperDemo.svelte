<script lang="ts">
	import WizardStepper from '#blocks/WizardStepper.svelte';
	import type { WizardStep } from '#blocks/WizardStepper.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let currentStep = $state(2);

	const titles = $derived(
		stress
			? [
					'Project details and workspace information',
					'Team members',
					'Billing information',
					'Review and confirm everything',
					'Publish'
				]
			: ['Project details', 'Team members', 'Billing', 'Review', 'Publish']
	);

	// Statuses are recomputed from the current step on every render, so
	// clicking a completed step visibly moves the current marker back. The
	// wizard is never finished in this demo, so finished stays false even
	// while a step carries the error status under stress.
	const steps: WizardStep[] = $derived(
		titles.map((title, index) => ({
			id: ['details', 'team', 'billing', 'review', 'publish'][index] ?? `step-${index}`,
			title,
			optional: index === 3,
			status:
				index < currentStep
					? ('complete' as const)
					: index === currentStep
						? stress && index === 2
							? ('error' as const)
							: ('current' as const)
						: stress && index === titles.length - 1
							? ('disabled' as const)
							: ('upcoming' as const)
		}))
	);

	const currentTitle = $derived(titles[currentStep] ?? '');
</script>

<div class="space-y-3">
	<WizardStepper {steps} {currentStep} finished={false} onStepClick={(index) => (currentStep = index)} />

	<p class="text-sm text-muted-foreground" aria-live="polite">
		Current step: <span class="font-medium text-foreground">{currentTitle}</span>
	</p>

	<div class="flex flex-wrap gap-2">
		<Button
			variant="outline"
			size="sm"
			disabled={currentStep === 0}
			onclick={() => (currentStep = Math.max(0, currentStep - 1))}
		>
			Previous step
		</Button>
		<Button
			variant="outline"
			size="sm"
			disabled={currentStep >= titles.length - 1}
			onclick={() => (currentStep = Math.min(titles.length - 1, currentStep + 1))}
		>
			Next step
		</Button>
		<Button variant="ghost" size="sm" onclick={() => (currentStep = 2)}>Reset demo</Button>
	</div>
</div>
