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
	let activeTab = $state('overview');
	let status = $state('');
	// Phone width narrows the frame's container, so its container queries use
	// the phone sizes for the back link, actions and retry.
	let phoneWidth = $state(false);
	// Sets documentTitle, so the browser tab differs from the h1.
	let ownTabTitle = $state(false);

	const stateButtons: { value: PageFrameState; label: string }[] = [
		{ value: 'ready', label: 'Ready' },
		{ value: 'loading', label: 'Loading' },
		{ value: 'empty', label: 'Empty' },
		{ value: 'error', label: 'Error' },
		{ value: 'signedOut', label: 'Signed out' },
		{ value: 'noBusiness', label: 'No business' },
		{ value: 'forbidden', label: 'Forbidden' }
	];

	function toggleClass(active: boolean): string {
		return [
			'inline-flex min-h-11 items-center rounded-md border px-2.5 text-xs font-medium md:min-h-8',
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
		<button
			type="button"
			aria-pressed={phoneWidth}
			class={toggleClass(phoneWidth)}
			onclick={() => (phoneWidth = !phoneWidth)}
		>
			Phone width
		</button>
		<button
			type="button"
			aria-pressed={ownTabTitle}
			class={toggleClass(ownTabTitle)}
			onclick={() => (ownTabTitle = !ownTabTitle)}
		>
			Own tab title
		</button>
		{#if status !== ''}
			<span class="text-sm text-muted-foreground" aria-live="polite">{status}</span>
		{/if}
	</div>

	<div class={phoneWidth ? 'w-[390px] max-w-full' : 'w-full'}>
	<PageFrame
		documentTitle={ownTabTitle ? 'Projects - Workspace' : undefined}
		title={stress ? 'Project Overview for the Complete Workspace Portfolio' : 'Project Overview'}
		description={stress
			? 'Progress and recent activity for this project, including every workspace and team involved in delivery.'
			: 'Progress and recent activity for this project.'}
		state={frameState}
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
				tabs and actions belong to the ready state.
			</p>
			<p class="text-sm" aria-live="polite">
				Selected tab: <span class="font-medium">{activeTab}</span>
			</p>
			<ul class="list-disc space-y-1 ps-5 text-sm">
				<li>Draft the quarterly plan</li>
				<li>Review the open tasks</li>
				<li>Publish the summary</li>
			</ul>
		</div>
	</PageFrame>
	</div>
</div>
