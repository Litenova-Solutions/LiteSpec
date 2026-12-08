<script lang="ts">
	import ReadinessChecklist from '#blocks/ReadinessChecklist.svelte';
	import type { ReadinessStep } from '#blocks/ReadinessChecklist.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let dismissed = $state(false);

	const steps: ReadinessStep[] = $derived(
		stress
			? [
					{ id: 'profile', label: 'Complete your profile with a photo and biography', state: 'done' },
					{ id: 'workspace', label: 'Create your first workspace and invite the team', state: 'done' },
					{ id: 'billing', label: 'Add billing information for the subscription', state: 'blocked', detail: 'A payment method is required.' },
					{ id: 'domain', label: 'Connect a custom domain name to the workspace', state: 'todo', actionLabel: 'Connect domain', href: '#demo' },
					{ id: 'import', label: 'Import existing documents from another service', state: 'todo', actionLabel: 'Start import', href: '#demo' },
					{ id: 'review', label: 'Review the default permissions for new members', state: 'todo', href: '#demo' },
					{ id: 'notify', label: 'Configure notification preferences for the team', state: 'todo', href: '#demo' },
					{ id: 'publish', label: 'Publish the workspace when everything is ready', state: 'todo', href: '#demo' }
				]
			: [
					{ id: 'profile', label: 'Complete your profile', state: 'done' },
					{ id: 'workspace', label: 'Create your first workspace', state: 'done' },
					{ id: 'billing', label: 'Add billing information', state: 'blocked', detail: 'A payment method is required.' },
					{ id: 'domain', label: 'Connect a custom domain', state: 'todo', actionLabel: 'Connect domain', href: '#demo' },
					{ id: 'publish', label: 'Publish your workspace', state: 'todo', href: '#demo' }
				]
	);

	const completedCount = $derived(steps.filter((step) => step.state === 'done').length);
</script>

{#if dismissed}
	<div class="flex items-center gap-3">
		<p class="text-sm text-muted-foreground">Checklist dismissed.</p>
		<Button variant="outline" size="sm" onclick={() => (dismissed = false)}>Show checklist</Button>
	</div>
{:else}
	<ReadinessChecklist
		title="Workspace readiness"
		progressLabel={`${completedCount} of ${steps.length} steps complete`}
		{completedCount}
		totalCount={steps.length}
		{steps}
		onDismiss={() => (dismissed = true)}
	/>
{/if}
