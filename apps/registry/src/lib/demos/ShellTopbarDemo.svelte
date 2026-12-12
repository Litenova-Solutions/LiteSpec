<script lang="ts">
	import ShellTopbar from '#blocks/ShellTopbar.svelte';
	import type { TopbarNavItem } from '#blocks/ShellTopbar.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import { Switch } from '#lib/components/ui/switch/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let status = $state('');
	let withItems = $state(true);
	let withActions = $state(true);
	let showThemeToggle = $state(true);
	let currentPage = $state<'overview' | 'projects' | 'none'>('overview');

	const items: TopbarNavItem[] = $derived(
		withItems
			? [
					{
						href: '#overview',
						label: stress ? 'Overview of the complete workspace' : 'Overview',
						active: currentPage === 'overview'
					},
					{
						href: '#projects',
						label: stress ? 'Projects with long names' : 'Projects',
						active: currentPage === 'projects'
					},
					{ href: '#reports', label: 'Reports' },
					{ href: '#team', label: stress ? 'Team members' : 'Team' },
					{ href: '#settings', label: 'Settings' }
				]
			: []
	);
</script>

{#snippet topbarActions()}
	<Button size="sm" class="min-h-11 @md:min-h-8" onclick={() => (status = 'New report started in this demo.')}>New report</Button>
{/snippet}

<ShellTopbar
	brandName={stress ? 'Registry App: Complete Workspace and Library Services' : 'Registry App'}
	brandHref="#overview"
	{items}
	showThemeToggle={showThemeToggle}
	actions={withActions ? topbarActions : undefined}
>
	<div class="space-y-6 p-6">
		<section class="space-y-3 border-b pb-4" aria-label="Topbar options">
			<div class="grid gap-2 sm:grid-cols-2 xl:grid-cols-4">
				<div class="flex items-center gap-2">
					<Switch id="topbar-demo-items" bind:checked={withItems} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="topbar-demo-items" class="cursor-pointer text-sm">Navigation</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="topbar-demo-actions" bind:checked={withActions} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="topbar-demo-actions" class="cursor-pointer text-sm">Page action</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="topbar-demo-theme" bind:checked={showThemeToggle} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="topbar-demo-theme" class="cursor-pointer text-sm">Theme toggle</Label>
				</div>
			</div>
			<div class="flex flex-wrap items-center gap-2">
				<span class="text-sm font-medium">Current page</span>
				<Button
					size="sm"
					class="min-h-11 @md:min-h-8"
					variant={currentPage === 'overview' ? 'default' : 'outline'}
					aria-pressed={currentPage === 'overview'}
					onclick={() => (currentPage = 'overview')}
				>
					Overview
				</Button>
				<Button
					size="sm"
					class="min-h-11 @md:min-h-8"
					variant={currentPage === 'projects' ? 'default' : 'outline'}
					aria-pressed={currentPage === 'projects'}
					onclick={() => (currentPage = 'projects')}
				>
					Projects
				</Button>
				<Button
					size="sm"
					class="min-h-11 @md:min-h-8"
					variant={currentPage === 'none' ? 'default' : 'outline'}
					aria-pressed={currentPage === 'none'}
					onclick={() => (currentPage = 'none')}
				>
					None
				</Button>
			</div>
			{#if status !== ''}
				<p class="text-sm" aria-live="polite">{status}</p>
			{/if}
		</section>
		<section id="overview" class="space-y-2">
			<h2 class="text-lg font-semibold tracking-tight">Overview</h2>
			<p class="max-w-prose text-sm text-muted-foreground">
				At narrow width the navigation takes its own row and scrolls sideways, and the page action stays on the first row.
			</p>
		</section>
		<section id="projects" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Projects</h3>
			<p class="max-w-prose text-sm text-muted-foreground">Active projects across every workspace.</p>
		</section>
		<section id="reports" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Reports</h3>
			<p class="max-w-prose text-sm text-muted-foreground">Saved reports and scheduled summaries.</p>
		</section>
		<section id="team" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Team</h3>
			<p class="max-w-prose text-sm text-muted-foreground">Workspace members and their roles.</p>
		</section>
		<section id="settings" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Settings</h3>
			<p class="max-w-prose text-sm text-muted-foreground">Workspace settings and preferences.</p>
		</section>
	</div>
</ShellTopbar>
