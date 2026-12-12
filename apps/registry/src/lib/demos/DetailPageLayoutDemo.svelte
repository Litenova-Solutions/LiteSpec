<script lang="ts">
	import DetailPageLayout from '#blocks/DetailPageLayout.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let status = $state('');
</script>

<DetailPageLayout
	title={stress ? 'Website redesign project for the complete workspace' : 'Website redesign project'}
	description={stress
		? 'New public website for the workspace, including content migration, design review, and launch planning for every team.'
		: 'New public website for the workspace, including content migration and launch.'}
	status={{ label: 'Active', tone: 'positive' }}
	factsLabel="Project details"
>
	{#snippet actions()}
		<Button size="sm" onclick={() => (status = 'Approved the website redesign project.')}>Approve</Button>
		<Button size="sm" variant="outline" onclick={() => (status = 'Archived the website redesign project.')}>
			Archive
		</Button>
		<Button size="sm" variant="outline" onclick={() => (status = 'Share link copied in this demo.')}>Share</Button>
	{/snippet}

	{#snippet facts()}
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

	{#snippet documentBody()}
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
			<ul class="list-disc space-y-1 ps-5 text-sm">
				<li>Migrate the public pages</li>
				<li>Review designs with each team</li>
				<li>Launch and verify redirects</li>
			</ul>
		</div>
	{/snippet}

	{#snippet activity()}
		<h3 class="mb-3 text-base font-semibold tracking-tight">Activity</h3>
		<ol class="space-y-3 text-sm">
			<li class="flex justify-between gap-3">
				<span>Design review approved for the home page</span>
				<span class="shrink-0 text-muted-foreground">Jan 20, 2026</span>
			</li>
			<li class="flex justify-between gap-3">
				<span>Content migration started</span>
				<span class="shrink-0 text-muted-foreground">Jan 14, 2026</span>
			</li>
			<li class="flex justify-between gap-3">
				<span>Project created</span>
				<span class="shrink-0 text-muted-foreground">Jan 2, 2026</span>
			</li>
		</ol>
	{/snippet}
</DetailPageLayout>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
