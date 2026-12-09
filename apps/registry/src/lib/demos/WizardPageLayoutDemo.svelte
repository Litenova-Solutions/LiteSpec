<script lang="ts">
	import WizardPageLayout from '#blocks/WizardPageLayout.svelte';
	import ActionBannerStrip from '#blocks/ActionBannerStrip.svelte';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let currentStep = $state(0);
	let finished = $state(false);
	let submitting = $state(false);
	let status = $state('');

	let projectName = $state('Website redesign');
	let workspaceName = $state('Registry workspace');
	let billingEmail = $state('finance@example.com');

	const stepTitles = $derived(
		stress
			? [
					'Project details and workspace information',
					'Team members and invitations',
					'Billing information',
					'Review and confirm everything'
				]
			: ['Project details', 'Team members', 'Billing', 'Review']
	);

	const steps = $derived(
		stepTitles.map((title, index) => ({
			id: ['details', 'team', 'billing', 'review'][index] ?? `step-${index}`,
			title,
			optional: index === 1
		}))
	);

	const readinessSteps = $derived(
		stepTitles.map((title, index) => ({
			id: `ready-${index}`,
			label: title,
			state: index < currentStep || finished ? ('done' as const) : ('todo' as const)
		}))
	);

	async function submit(): Promise<void> {
		submitting = true;
		await new Promise((resolve) => setTimeout(resolve, 700));
		submitting = false;
		finished = true;
		status = `Created ${projectName || 'the project'} in this demo.`;
	}

	function goToStep(index: number): void {
		currentStep = index;
		finished = false;
		status = '';
	}
</script>

<WizardPageLayout
	title={stress ? 'Create a project in the complete workspace' : 'Create a project'}
	description="Complete every step, then submit. Completed steps can be revisited from the stepper."
	variant="split-aside"
	{steps}
	{currentStep}
	{finished}
	onStepClick={goToStep}
	readiness={{
		title: 'Readiness',
		progressLabel: finished
			? `${steps.length} of ${steps.length} steps complete`
			: `${currentStep} of ${steps.length} steps complete`,
		completedCount: finished ? steps.length : currentStep,
		totalCount: steps.length,
		steps: readinessSteps
	}}
	onBack={() => {
		currentStep = Math.max(0, currentStep - 1);
		finished = false;
		status = '';
	}}
	onNext={() => {
		currentStep = Math.min(steps.length - 1, currentStep + 1);
		status = '';
	}}
	onSubmit={() => void submit()}
	{submitting}
	submitPendingLabel="Creating project"
>
	{#snippet alert()}
		{#if stress}
			<ActionBannerStrip
				variant="inline-alert"
				tone="caution"
				title="Billing information is incomplete"
				description="Add a billing email on the Billing step before submitting."
			/>
		{/if}
	{/snippet}

	{#snippet aside()}
		<div class="space-y-3 rounded-lg border p-4">
			<h3 class="text-sm font-semibold">Summary</h3>
			<dl class="space-y-2 text-sm">
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Project</dt>
					<dd class="font-medium">{projectName || '(unnamed)'}</dd>
				</div>
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Workspace</dt>
					<dd class="font-medium">{workspaceName || '(unnamed)'}</dd>
				</div>
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Billing email</dt>
					<dd class="font-medium">{billingEmail || '(none)'}</dd>
				</div>
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Step</dt>
					<dd class="font-medium">{currentStep + 1} of {steps.length}</dd>
				</div>
			</dl>
		</div>
	{/snippet}

	{#if finished}
		<div class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Project created</h3>
			<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
			<p class="text-sm text-muted-foreground">Use the stepper to revisit a completed step.</p>
		</div>
	{:else if currentStep === 0}
		<div class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Project details</h3>
			<div class="space-y-1.5">
				<Label for="demo-wizard-project">Project name</Label>
				<Input id="demo-wizard-project" bind:value={projectName} placeholder="Project name" />
			</div>
		</div>
	{:else if currentStep === 1}
		<div class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Team members</h3>
			<div class="space-y-1.5">
				<Label for="demo-wizard-workspace">Workspace name</Label>
				<Input id="demo-wizard-workspace" bind:value={workspaceName} placeholder="Workspace name" />
			</div>
			<p class="text-sm text-muted-foreground">Invitations are sent after the project is created.</p>
		</div>
	{:else if currentStep === 2}
		<div class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Billing</h3>
			<div class="space-y-1.5">
				<Label for="demo-wizard-billing">Billing email</Label>
				<Input id="demo-wizard-billing" type="email" bind:value={billingEmail} placeholder="finance@example.com" />
			</div>
		</div>
	{:else}
		<div class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Review</h3>
			<p class="text-sm text-muted-foreground">
				Project {projectName || '(unnamed)'} in {workspaceName || '(unnamed)'}, billed to {billingEmail || '(none)'}.
			</p>
			{#if status !== ''}
				<p class="text-sm" aria-live="polite">{status}</p>
			{/if}
		</div>
	{/if}
</WizardPageLayout>
