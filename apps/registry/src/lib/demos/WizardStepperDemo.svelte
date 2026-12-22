<script lang="ts">
	import WizardStepper from '#blocks/WizardStepper.svelte';
	import type { WizardStep, WizardStepStatus } from '#blocks/WizardStepper.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let currentStep = $state(2);
	let finished = $state(false);
	let skipTeam = $state(false);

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

	const ids = ['details', 'team', 'billing', 'review', 'publish'];

	// Statuses are recomputed from the current step on every render, so
	// clicking a completed step visibly moves the current marker back. Under
	// stress the billing step carries the error status and the last step is
	// disabled. Skipping the team step writes an explicit skipped status.
	const steps: WizardStep[] = $derived(
		titles.map((title, index): WizardStep => {
			let status: WizardStepStatus = 'upcoming';
			if (index === 1 && skipTeam) {
				status = 'skipped';
			} else if (index < currentStep) {
				status = 'complete';
			} else if (index === currentStep) {
				status = stress && index === 2 ? 'error' : 'current';
			} else if (stress && index === titles.length - 1) {
				status = 'disabled';
			}
			return {
				id: ids[index] ?? `step-${index}`,
				title,
				optional: index === 3,
				status
			};
		})
	);

	const currentTitle = $derived(titles[currentStep] ?? '');

	// Nine steps show that the percentage and the bar count the same steps.
	const longSteps: WizardStep[] = Array.from(
		{ length: 9 },
		(_, index): WizardStep => ({
			id: `long-${index}`,
			title: `Step title ${index + 1}`,
			status: index < 3 ? 'complete' : index === 3 ? 'current' : 'upcoming'
		})
	);
</script>

<div class="space-y-8">
	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Wizard with navigation</h3>
		<WizardStepper
			{steps}
			{currentStep}
			{finished}
			onStepClick={(index) => {
				currentStep = index;
				finished = false;
			}}
		/>

		<p class="text-sm text-muted-foreground" aria-live="polite">
			Current step: <span class="font-medium text-foreground">{currentTitle}</span>
		</p>

		<div class="flex flex-wrap gap-2">
			<Button
				variant="outline"
				size="sm"
				disabled={currentStep === 0 || finished}
				onclick={() => (currentStep = Math.max(0, currentStep - 1))}
			>
				Previous step
			</Button>
			<Button
				variant="outline"
				size="sm"
				disabled={currentStep >= titles.length - 1 || finished}
				onclick={() => (currentStep = Math.min(titles.length - 1, currentStep + 1))}
			>
				Next step
			</Button>
			<Button
				variant="outline"
				size="sm"
				aria-pressed={finished}
				onclick={() => (finished = !finished)}
			>
				{finished ? 'Reopen wizard' : 'Finish wizard'}
			</Button>
			<Button
				variant="outline"
				size="sm"
				aria-pressed={skipTeam}
				onclick={() => (skipTeam = !skipTeam)}
			>
				{skipTeam ? 'Include team step' : 'Skip team step'}
			</Button>
			<Button variant="ghost" size="sm" onclick={() => { currentStep = 2; finished = false; skipTeam = false; }}>
				Reset demo
			</Button>
		</div>
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Nine steps</h3>
		<WizardStepper steps={longSteps} currentStep={3} ariaLabel="Nine step progress" />
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Custom labels</h3>
		<WizardStepper
			steps={[
				{ id: 'a', title: 'Account', status: 'complete' },
				{ id: 'b', title: 'Address', status: 'error', description: 'Postal code is missing' },
				{ id: 'c', title: 'Preferences', status: 'current', optional: true }
			]}
			ariaLabel="Setup progress"
			stepOfLabel={(current, total) => `Part ${current} of ${total}`}
			goToStepLabel={(title) => `Open part: ${title}`}
			failedLabel="Needs fixing"
			optionalLabel="Optional part"
		/>
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">No steps</h3>
		<WizardStepper steps={[]} />
		<p class="text-sm text-muted-foreground">With no steps, the stepper draws nothing.</p>
	</section>
</div>
