<script lang="ts">
	import PageFrame from '#blocks/PageFrame.svelte';
	import type { PageFrameState } from '#blocks/PageFrame.svelte';
	import StatusBadge from '#blocks/StatusBadge.svelte';
	import UnderlineTabs from '#blocks/UnderlineTabs.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// Every frame state is reachable from the buttons below. Stress only
	// lengthens the title text and descriptions; it does not pick a state.
	let frameState = $state<PageFrameState>('ready');
	let frameWidth = $state<'default' | 'narrow' | 'wide'>('default');
	let activeTab = $state('overview');
	let status = $state('');

	const stateButtons: { value: PageFrameState; label: string }[] = [
		{ value: 'ready', label: 'Ready' },
		{ value: 'loading', label: 'Loading' },
		{ value: 'empty', label: 'Empty' },
		{ value: 'error', label: 'Error' },
		{ value: 'signedOut', label: 'Signed out' },
		{ value: 'noBusiness', label: 'No business' },
		{ value: 'forbidden', label: 'Forbidden' }
	];

	const widthButtons: { value: 'default' | 'narrow' | 'wide'; label: string }[] = [
		{ value: 'default', label: 'Default width' },
		{ value: 'narrow', label: 'Narrow width' },
		{ value: 'wide', label: 'Wide width' }
	];

	function toggleClass(active: boolean): string {
		return [
			'inline-flex h-8 items-center rounded-md border px-2.5 text-xs font-medium',
			active
				? 'border-border bg-secondary text-secondary-foreground'
				: 'border-input bg-background text-muted-foreground hover:text-foreground'
		].join(' ');
	}
</script>

<div class="space-y-3">
	<div class="flex flex-wrap items-center gap-2 p-4 pb-0" role="group" aria-label="Page frame state">
		{#each stateButtons as button (button.value)}
			<button
				type="button"
				aria-pressed={frameState === button.value}
				class={toggleClass(frameState === button.value)}
				onclick={() => {
					frameState = button.value;
					status = '';
				}}
			>
				{button.label}
			</button>
		{/each}
		<span class="flex flex-wrap items-center gap-2" role="group" aria-label="Page frame width">
			{#each widthButtons as button (button.value)}
				<button
					type="button"
					aria-pressed={frameWidth === button.value}
					class={toggleClass(frameWidth === button.value)}
					onclick={() => (frameWidth = button.value)}
				>
					{button.label}
				</button>
			{/each}
		</span>
		{#if status !== ''}
			<span class="text-sm text-muted-foreground" aria-live="polite">{status}</span>
		{/if}
	</div>

	<PageFrame
		title={stress ? 'Project Overview for the Complete Workspace Portfolio' : 'Project Overview'}
		description={stress
			? 'Progress and recent activity for this project, including every workspace and team involved in delivery.'
			: 'Progress and recent activity for this project.'}
		state={frameState}
		width={frameWidth}
		backHref="#overview"
		backLabel="Back to overview"
		errorMessage="The project list could not be loaded. Check your connection and try again."
		errorTraceId="trace-demo-123"
		emptyTitle="No projects yet"
		emptyDescription="Projects you create will appear here."
		onRetry={() => {
			frameState = 'ready';
			status = 'Reloaded after the error state.';
		}}
	>
		{#snippet badge()}
			<StatusBadge label="Draft" tone="info" />
		{/snippet}
		{#snippet actions()}
			<Button size="sm" onclick={() => (status = 'New item started in this demo.')}>New item</Button>
		{/snippet}
		{#snippet tabs()}
			<UnderlineTabs
				bind:value={activeTab}
				ariaLabel="Project sections"
				items={[
					{ id: 'overview', label: 'Overview' },
					{ id: 'activity', label: 'Activity' },
					{ id: 'members', label: 'Members' }
				]}
			/>
		{/snippet}
		<div class="space-y-3" id="overview">
			<p class="max-w-prose text-sm text-muted-foreground">
				This preview renders the real page frame. Switch the state above to see the loading, empty, and error layouts; the
				badge, tabs, back link, and actions belong to the ready state.
			</p>
			<p class="text-sm" aria-live="polite">
				Selected tab: <span class="font-medium">{activeTab}</span>
			</p>
			<ul class="list-disc space-y-1 pl-5 text-sm">
				<li>Draft the quarterly plan</li>
				<li>Review the open tasks</li>
				<li>Publish the summary</li>
			</ul>
		</div>
	</PageFrame>
</div>
