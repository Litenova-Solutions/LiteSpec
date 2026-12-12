<script lang="ts">
	import ReadinessChecklist from '#blocks/ReadinessChecklist.svelte';
	import type { ReadinessStep } from '#blocks/ReadinessChecklist.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let dismissed = $state(false);
	let loading = $state(false);
	let domain = $state('');
	let domainStatus = $state('');

	const steps: ReadinessStep[] = $derived(
		stress
			? [
					{ id: 'profile', label: 'Complete your profile with a photo and biography', state: 'done' },
					{ id: 'workspace', label: 'Create your first workspace and invite the team', state: 'done' },
					{ id: 'billing', label: 'Add billing information for the subscription', state: 'blocked', detail: 'A payment method is required.' },
					{ id: 'domain', label: 'Connect a custom domain name to the workspace', state: 'todo', actionLabel: 'Connect domain', href: '#demo-domain' },
					{ id: 'import', label: 'Import existing documents from another service', state: 'todo', actionLabel: 'Start import', href: '#demo-import' },
					{ id: 'review', label: 'Review the default permissions for new members', state: 'todo', href: '#demo-review' },
					{ id: 'notify', label: 'Configure notification preferences for the team', state: 'todo', href: '#demo-notify' },
					{ id: 'publish', label: 'Publish the workspace when everything is ready', state: 'todo', href: '#demo-publish' }
				]
			: [
					{ id: 'profile', label: 'Complete your profile', state: 'done' },
					{ id: 'workspace', label: 'Create your first workspace', state: 'done' },
					{ id: 'billing', label: 'Add billing information', state: 'blocked', detail: 'A payment method is required.' },
					{ id: 'domain', label: 'Connect a custom domain', state: 'todo', actionLabel: 'Connect domain', href: '#demo-domain' },
					{ id: 'publish', label: 'Publish your workspace', state: 'todo', href: '#demo-publish' }
				]
	);

	const completedCount = $derived(steps.filter((step) => step.state === 'done').length);

	const customSteps: ReadinessStep[] = [
		{ id: 'profile', label: 'Complete your profile', state: 'done' },
		{ id: 'publish', label: 'Publish your workspace', state: 'todo', href: '#demo-publish' },
		{ id: 'billing', label: 'Add billing information', state: 'blocked', detail: 'A payment method is required.' }
	];
</script>

<div class="space-y-6">
	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Checklist with dismiss and loading</h3>
		<div class="flex flex-wrap items-center gap-2">
			<Button
				variant="outline"
				size="sm"
				aria-pressed={loading}
				onclick={() => (loading = !loading)}
			>
				{loading ? 'Hide loading state' : 'Show loading state'}
			</Button>
		</div>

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
				{loading}
				onDismiss={() => (dismissed = true)}
			/>
		{/if}
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Custom state words</h3>
		<ReadinessChecklist
			title="Workspace setup"
			progressLabel="1 of 3 steps complete"
			completedCount={1}
			totalCount={3}
			steps={customSteps}
			doneLabel="Complete"
			todoLabel="Not started"
			blockedLabel="On hold"
			loadingLabel="Checking setup"
		/>
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Empty checklist</h3>
		<ReadinessChecklist
			title="Import readiness"
			progressLabel="0 of 0 steps complete"
			completedCount={0}
			totalCount={0}
			steps={[]}
			emptyText="No import steps are set for this workspace."
		/>
	</section>

	<section id="demo-domain" class="space-y-2 rounded-lg border p-4">
		<h3 class="text-sm font-semibold">Connect domain</h3>
		<div class="flex flex-wrap items-end gap-2">
			<div class="space-y-1.5">
				<Label for="demo-domain-input">Domain name</Label>
				<Input id="demo-domain-input" placeholder="example.com" bind:value={domain} />
			</div>
			<Button
				size="sm"
				onclick={() =>
					(domainStatus =
						domain.trim() === ''
							? 'Enter a domain name first.'
							: `Domain ${domain.trim()} connected in this demo.`)}
			>
				Connect domain
			</Button>
		</div>
		{#if domainStatus !== ''}
			<p class="text-sm text-muted-foreground" aria-live="polite">{domainStatus}</p>
		{/if}
	</section>

	<section id="demo-import" class="space-y-1 rounded-lg border p-4">
		<h3 class="text-sm font-semibold">Import documents</h3>
		<p class="text-sm text-muted-foreground">Imports from another service start here in this demo.</p>
	</section>

	<section id="demo-review" class="space-y-1 rounded-lg border p-4">
		<h3 class="text-sm font-semibold">Review permissions</h3>
		<p class="text-sm text-muted-foreground">Default permissions for new members are reviewed here.</p>
	</section>

	<section id="demo-notify" class="space-y-1 rounded-lg border p-4">
		<h3 class="text-sm font-semibold">Notification preferences</h3>
		<p class="text-sm text-muted-foreground">Team notification preferences are set here.</p>
	</section>

	<section id="demo-publish" class="space-y-1 rounded-lg border p-4">
		<h3 class="text-sm font-semibold">Publish workspace</h3>
		<p class="text-sm text-muted-foreground">The workspace goes live from here once every step is done.</p>
	</section>
</div>
