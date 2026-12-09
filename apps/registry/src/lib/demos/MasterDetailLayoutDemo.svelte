<script lang="ts">
	import MasterDetailLayout from '#blocks/MasterDetailLayout.svelte';
	import MetricStrip from '#blocks/MetricStrip.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface DemoProject {
		id: string;
		name: string;
		summary: string;
		owner: string;
		amount: number;
		status: string;
		updated: string;
	}

	const projects: DemoProject[] = $derived(
		stress
			? [
					{ id: 'p1', name: 'Website redesign with a very long project name', summary: 'New public website for the workspace, including content migration.', owner: 'Design team', amount: 18400, status: 'Active', updated: 'Jan 20, 2026' },
					{ id: 'p2', name: 'Office relocation', summary: 'Move to the new office and set up workspaces.', owner: 'Operations', amount: 9200, status: 'Active', updated: 'Jan 18, 2026' },
					{ id: 'p3', name: 'Annual planning', summary: 'Goals and budgets for the coming year.', owner: 'Leadership', amount: 4800, status: 'Draft', updated: 'Jan 15, 2026' },
					{ id: 'p4', name: 'Customer onboarding', summary: 'Shorten the first-week experience for new customers.', owner: 'Support team', amount: 6400, status: 'Active', updated: 'Jan 12, 2026' },
					{ id: 'p5', name: 'Data quality review', summary: 'Review unmatched and incomplete records.', owner: 'Finance team', amount: 3100, status: 'Waiting', updated: 'Jan 9, 2026' },
					{ id: 'p6', name: 'Security review', summary: 'Quarterly review of access and permissions.', owner: 'IT team', amount: 2750, status: 'Done', updated: 'Jan 5, 2026' },
					{ id: 'p7', name: 'Training programme', summary: 'Onboarding training for new team members.', owner: 'People team', amount: 1900, status: 'Active', updated: 'Jan 2, 2026' }
				]
			: [
					{ id: 'p1', name: 'Website redesign', summary: 'New public website for the workspace, including content migration.', owner: 'Design team', amount: 18400, status: 'Active', updated: 'Jan 20, 2026' },
					{ id: 'p2', name: 'Office relocation', summary: 'Move to the new office and set up workspaces.', owner: 'Operations', amount: 9200, status: 'Active', updated: 'Jan 18, 2026' },
					{ id: 'p3', name: 'Annual planning', summary: 'Goals and budgets for the coming year.', owner: 'Leadership', amount: 4800, status: 'Draft', updated: 'Jan 15, 2026' },
					{ id: 'p4', name: 'Customer onboarding', summary: 'Shorten the first-week experience for new customers.', owner: 'Support team', amount: 6400, status: 'Active', updated: 'Jan 12, 2026' }
				]
	);

	let selectedId = $state('p1');
	let narrowView = $state<'list' | 'detail'>('list');
	let layoutRatio = $state<'split-5-7' | 'split-4-8'>('split-5-7');
	let stickyDetail = $state(true);
	let status = $state('');

	const selected = $derived(projects.find((project) => project.id === selectedId) ?? null);
	const totalAmount = $derived(projects.reduce((sum, project) => sum + project.amount, 0));

	function selectProject(id: string): void {
		selectedId = id;
		narrowView = 'detail';
	}
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-center gap-2 px-4 pt-4 sm:px-6 sm:pt-6" role="group" aria-label="Master detail options">
		<span class="text-sm font-medium">Ratio</span>
		<Button
			size="sm"
			variant={layoutRatio === 'split-5-7' ? 'secondary' : 'outline'}
			aria-pressed={layoutRatio === 'split-5-7'}
			onclick={() => (layoutRatio = 'split-5-7')}
		>
			Split 5-7
		</Button>
		<Button
			size="sm"
			variant={layoutRatio === 'split-4-8' ? 'secondary' : 'outline'}
			aria-pressed={layoutRatio === 'split-4-8'}
			onclick={() => (layoutRatio = 'split-4-8')}
		>
			Split 4-8
		</Button>
		<span class="text-sm font-medium">Detail</span>
		<Button
			size="sm"
			variant={stickyDetail ? 'secondary' : 'outline'}
			aria-pressed={stickyDetail}
			onclick={() => (stickyDetail = !stickyDetail)}
		>
			Sticky detail
		</Button>
	</div>
	<p class="px-4 text-sm text-muted-foreground sm:px-6" aria-live="polite">
		Ratio: {layoutRatio}. Sticky detail: {stickyDetail ? 'on' : 'off'}.
	</p>

<MasterDetailLayout
	title="Projects"
	description="Select a project to see its details. On a narrow container the detail replaces the list, with a back button."
	listLabel="Project list"
	detailLabel="Project details"
	ratio={layoutRatio}
	{stickyDetail}
	bind:narrowView
>
	{#snippet summary()}
		<MetricStrip
			density="meta"
			items={[
				{ id: 'count', label: 'Projects', value: formatCountText(locale, projects.length) },
				{ id: 'total', label: 'Total budget', value: formatAmountText(locale, totalAmount), mono: true },
				{
					id: 'active',
					label: 'Active',
					value: formatCountText(locale, projects.filter((project) => project.status === 'Active').length)
				}
			]}
		/>
	{/snippet}

	{#snippet list()}
		<ul class="space-y-1">
			{#each projects as project (project.id)}
				<li>
					<button
						type="button"
						aria-current={project.id === selectedId ? 'true' : undefined}
						class={[
							'flex w-full items-center justify-between gap-3 rounded-lg px-3 py-2 text-left',
							project.id === selectedId ? 'bg-muted font-medium' : 'hover:bg-muted'
						].join(' ')}
						onclick={() => selectProject(project.id)}
					>
						<span class="min-w-0">
							<span class="block truncate text-sm">{project.name}</span>
							<span class="block text-xs text-muted-foreground">{project.owner}, {project.status}</span>
						</span>
						<span class="shrink-0 text-sm tabular-nums">{formatAmountText(locale, project.amount)}</span>
					</button>
				</li>
			{/each}
		</ul>
	{/snippet}

	{#snippet detail()}
		{#if selected !== null}
			<div class="space-y-3">
				<h3 class="text-base font-semibold tracking-tight">{selected.name}</h3>
				<p class="max-w-prose text-sm text-muted-foreground">{selected.summary}</p>
				<dl class="space-y-2">
					<div class="flex items-baseline justify-between gap-4">
						<dt class="text-sm text-muted-foreground">Owner</dt>
						<dd class="text-sm font-medium">{selected.owner}</dd>
					</div>
					<div class="flex items-baseline justify-between gap-4">
						<dt class="text-sm text-muted-foreground">Budget</dt>
						<dd class="text-sm font-medium tabular-nums">{formatAmountText(locale, selected.amount)}</dd>
					</div>
					<div class="flex items-baseline justify-between gap-4">
						<dt class="text-sm text-muted-foreground">Status</dt>
						<dd class="text-sm font-medium">{selected.status}</dd>
					</div>
					<div class="flex items-baseline justify-between gap-4">
						<dt class="text-sm text-muted-foreground">Updated</dt>
						<dd class="text-sm font-medium">{selected.updated}</dd>
					</div>
				</dl>
				{#if status !== ''}
					<p class="text-sm" aria-live="polite">{status}</p>
				{/if}
			</div>
		{/if}
	{/snippet}

	{#snippet detailFooter()}
		{#if selected !== null}
			<div class="flex flex-wrap items-center gap-2">
				<Button size="sm" onclick={() => (status = `Approved ${selected.name}.`)}>Approve project</Button>
				<Button size="sm" variant="outline" onclick={() => (status = `Archived ${selected.name}.`)}>Archive</Button>
			</div>
		{/if}
	{/snippet}
</MasterDetailLayout>
</div>
