<script lang="ts">
	import DetailPageLayout from '#blocks/DetailPageLayout.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let asideWidth = $state<'default' | 'wide'>('default');
	let stickyAside = $state(true);
	let status = $state('');

	const asideWidthOptions: { value: 'default' | 'wide'; label: string }[] = [
		{ value: 'default', label: 'Default aside' },
		{ value: 'wide', label: 'Wide aside' }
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
	<div class="flex flex-wrap items-center gap-2" role="group" aria-label="Detail layout options">
		{#each asideWidthOptions as option (option.value)}
			<button
				type="button"
				aria-pressed={asideWidth === option.value}
				class={toggleClass(asideWidth === option.value)}
				onclick={() => (asideWidth = option.value)}
			>
				{option.label}
			</button>
		{/each}
		<button
			type="button"
			aria-pressed={stickyAside}
			class={toggleClass(stickyAside)}
			onclick={() => (stickyAside = !stickyAside)}
		>
			Sticky aside
		</button>
	</div>

	<DetailPageLayout
		title={stress ? 'Website redesign project for the complete workspace' : 'Website redesign project'}
	description={stress
		? 'New public website for the workspace, including content migration, design review, and launch planning for every team.'
		: 'New public website for the workspace, including content migration and launch.'}
	status={{ label: 'Active', tone: 'positive' }}
	asideLabel="Project details"
	asideWidth={asideWidth}
	stickyAside={stickyAside}
>
	{#snippet actions()}
		<Button size="sm" variant="outline" onclick={() => (status = 'Share link copied in this demo.')}>Share</Button>
	{/snippet}

	<div class="space-y-3">
		<h3 class="text-base font-semibold tracking-tight">About this project</h3>
		<p class="max-w-prose text-sm text-muted-foreground">
			The redesign replaces the current public pages with a faster set of pages built from the shared
			components. Content migration runs alongside the design work, and each team reviews its own pages
			before launch.
		</p>
		{#if stress}
			<p class="max-w-prose text-sm text-muted-foreground">
				Accessibility checks, search indexing, and redirect mapping are tracked here as well, because
				the launch moves every public page at once and each moved page needs a verified destination.
			</p>
		{/if}
		<ul class="list-disc space-y-1 pl-5 text-sm">
			<li>Migrate the public pages</li>
			<li>Review designs with each team</li>
			<li>Launch and verify redirects</li>
		</ul>
		{#if status !== ''}
			<p class="text-sm" aria-live="polite">{status}</p>
		{/if}
	</div>

	{#snippet aside()}
		<div class="space-y-3 rounded-lg border p-4">
			<h3 class="text-sm font-semibold">Details</h3>
			<dl class="space-y-2 text-sm">
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Owner</dt>
					<dd class="font-medium">Design team</dd>
				</div>
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Budget</dt>
					<dd class="font-medium tabular-nums">{formatAmountText(locale, 18400)}</dd>
				</div>
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Members</dt>
					<dd class="font-medium">{formatCountText(locale, stress ? 58 : 12)}</dd>
				</div>
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Created</dt>
					<dd class="font-medium">Jan 2, 2026</dd>
				</div>
				<div class="flex justify-between gap-3">
					<dt class="text-muted-foreground">Updated</dt>
					<dd class="font-medium">Jan 20, 2026</dd>
				</div>
				{#if stress}
					<div class="flex justify-between gap-3">
						<dt class="text-muted-foreground">Workspace</dt>
						<dd class="font-medium">Registry workspace</dd>
					</div>
					<div class="flex justify-between gap-3">
						<dt class="text-muted-foreground">Reviewers</dt>
						<dd class="font-medium">{formatCountText(locale, 3)}</dd>
					</div>
				{/if}
			</dl>
		</div>
	{/snippet}

	{#snippet footer()}
		<div class="flex flex-wrap items-center gap-2">
			<Button size="sm" onclick={() => (status = 'Approved the website redesign project.')}>Approve</Button>
			<Button size="sm" variant="outline" onclick={() => (status = 'Archived the website redesign project.')}>
				Archive
			</Button>
		</div>
	{/snippet}
</DetailPageLayout>
</div>
