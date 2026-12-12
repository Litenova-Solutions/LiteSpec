<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import type { DemoProps } from './types.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import { Switch } from '#lib/components/ui/switch/index.js';
	import Building2Icon from '@lucide/svelte/icons/building-2';
	import ChevronsUpDownIcon from '@lucide/svelte/icons/chevrons-up-down';
	import CircleHelpIcon from '@lucide/svelte/icons/circle-help';

	let { stress = false }: DemoProps = $props();

	let paletteStatus = $state('');
	let shellVariant = $state<'inset' | 'sidebar'>('inset');
	let paletteVariant = $state<'outline' | 'ghost'>('outline');
	let showBrandRow = $state(true);
	let withSidebarHeader = $state(true);
	let withSidebarFooter = $state(true);
	let withHeaderActions = $state(true);
	let withDevBanner = $state(false);
	let withBreadcrumbs = $state(true);
	let withPalette = $state(true);
	let showThemeToggle = $state(true);
	let withIcons = $state(true);
	let emptyNavigation = $state(false);
	let currentPage = $state<'overview' | 'summary' | 'none'>('overview');
	// The shell marks the item whose href matches this path. '#missing' matches no item.
	const currentPath = $derived(
		currentPage === 'overview' ? '#overview' : currentPage === 'summary' ? '#reports' : '#missing'
	);
	let compactFooter = $state(false);
	let workspaceIndex = $state(0);

	const workspaceNames = $derived(
		stress
			? [
					'Registry App: Complete Workspace and Library Services',
					'Claimwick Expenses: Quarterly Submissions',
					'Library: Members and Loans'
				]
			: ['Registry App', 'Claimwick Expenses', 'Library']
	);

	const currentWorkspace = $derived(workspaceNames[workspaceIndex] ?? workspaceNames[0]);

	function cycleWorkspace(): void {
		workspaceIndex = (workspaceIndex + 1) % workspaceNames.length;
		paletteStatus = `Workspace switched to ${workspaceNames[workspaceIndex]}.`;
	}

	const groups = $derived([
		{
			label: 'Main',
			items: stress
				? [
						{ href: '#overview', label: 'Overview of the complete workspace', icon: 'house', badgeCount: 3, attention: true },
						{ href: '#inbox', label: 'Inbox with twelve unread messages that need a reply today', icon: 'inbox', badgeCount: 128, attention: true },
						{ href: '#projects', label: 'Projects', icon: 'list-tree' }
					]
				: [
						{ href: '#overview', label: 'Overview', icon: 'house', badgeCount: 3, attention: true },
						{ href: '#inbox', label: 'Inbox', icon: 'inbox', badgeCount: 12, attention: true },
						{ href: '#projects', label: 'Projects', icon: 'list-tree' }
					]
		},
		{
			label: 'Workspace',
			items: [
				{
					label: 'Reports',
					icon: 'chart-bar',
					badgeCount: 2,
					attention: true,
					defaultOpen: true,
					children: [
						{ href: '#reports', label: 'Summary' },
						{ href: '#reports-monthly', label: 'Monthly summary', badgeCount: stress ? 128 : 5 },
						{ href: '#reports-annual', label: 'Annual archive' }
					]
				},
				{ href: '#documents', label: 'Documents', icon: 'book-open' },
				{ href: '#team', label: 'Team', icon: 'users' }
			]
		}
	]);

	const navigation: AppNavigation = $derived({
		groups: emptyNavigation ? [] : groups,
		footerItems: [{ href: '#settings', label: 'Settings', icon: 'settings' }]
	});

	function noIcon(): undefined {
		return undefined;
	}
</script>

{#snippet workspaceSwitcher()}
	<button
		type="button"
		class="hover:bg-sidebar-accent focus-visible:ring-ring flex h-12 w-full min-w-0 items-center gap-2 rounded-md px-2 text-start focus-visible:ring-2 focus-visible:outline-none"
		onclick={cycleWorkspace}
		aria-label="Switch workspace"
		title={currentWorkspace}
	>
		<span
			class="bg-sidebar-primary text-sidebar-primary-foreground flex aspect-square size-8 shrink-0 items-center justify-center rounded-lg"
		>
			<Building2Icon class="size-4" aria-hidden="true" />
		</span>
		<span class="grid min-w-0 flex-1 text-start text-sm leading-tight group-data-[collapsible=icon]:hidden">
			<span class="truncate font-semibold">{currentWorkspace}</span>
			<span class="text-muted-foreground truncate text-xs">Workspace</span>
		</span>
		<ChevronsUpDownIcon class="ms-auto size-4 shrink-0 group-data-[collapsible=icon]:hidden" aria-hidden="true" />
	</button>
{/snippet}

{#snippet footerToggle()}
	<div class="flex items-center justify-between gap-2 px-2 py-1 group-data-[collapsible=icon]:hidden">
		<Label for="app-shell-demo-compact" class="cursor-pointer text-xs font-medium">Compact footer</Label>
		<Switch id="app-shell-demo-compact" bind:checked={compactFooter} aria-label="Compact footer" class="bg-clip-content py-[3px] !h-auto" />
	</div>
{/snippet}

{#snippet headerActionHelp()}
	<Button
		variant="ghost"
		size="icon-sm"
		class="min-h-11 min-w-11 @md:min-h-8 @md:min-w-8"
		aria-label="Help"
		title="Help"
		onclick={() => (paletteStatus = 'Help opened from the header.')}
	>
		<CircleHelpIcon class="size-4" aria-hidden="true" />
	</Button>
{/snippet}

{#snippet devBannerNote()}
	<p class="px-4 py-2 text-xs text-muted-foreground">Preview data only.</p>
{/snippet}

<AppShell
	{navigation}
	variant={shellVariant}
	currentPath={currentPath}
	paletteVariant={paletteVariant}
	showBrandRow={showBrandRow}
	showThemeToggle={showThemeToggle}
	sidebarHeader={withSidebarHeader ? workspaceSwitcher : undefined}
	sidebarFooter={withSidebarFooter ? footerToggle : undefined}
	headerActions={withHeaderActions ? headerActionHelp : undefined}
	devBanner={withDevBanner ? devBannerNote : undefined}
	iconResolver={withIcons ? undefined : noIcon}
	breadcrumbs={withBreadcrumbs
		? stress
			? [
					{ label: 'Home', href: '#overview' },
					{ label: 'Projects', href: '#projects' },
					{ label: 'Overview of the complete workspace with a very long name' }
				]
			: [{ label: 'Home', href: '#overview' }, { label: 'Overview' }]
		: []}
	brandName={stress ? 'Registry App: Complete Workspace and Library Services' : 'Registry App'}
	brandHref="#overview"
	onOpenPalette={withPalette ? () => (paletteStatus = 'Palette opened from the shell button.') : undefined}
>
	<div class="space-y-6">
		<section class="space-y-3 border-b pb-4" aria-label="Shell options">
			<div class="flex flex-wrap items-center gap-2">
				<span class="text-sm font-medium">Layout</span>
				<Button
					size="sm"
					class="min-h-11 @md:min-h-8"
					variant={shellVariant === 'inset' ? 'default' : 'outline'}
					aria-pressed={shellVariant === 'inset'}
					onclick={() => (shellVariant = 'inset')}
				>
					Inset
				</Button>
				<Button
					size="sm"
					class="min-h-11 @md:min-h-8"
					variant={shellVariant === 'sidebar' ? 'default' : 'outline'}
					aria-pressed={shellVariant === 'sidebar'}
					onclick={() => (shellVariant = 'sidebar')}
				>
					Sidebar
				</Button>
				<span class="text-sm font-medium">Palette style</span>
				<Button
					size="sm"
					class="min-h-11 @md:min-h-8"
					variant={paletteVariant === 'outline' ? 'default' : 'outline'}
					aria-pressed={paletteVariant === 'outline'}
					onclick={() => (paletteVariant = 'outline')}
				>
					Outline
				</Button>
				<Button
					size="sm"
					class="min-h-11 @md:min-h-8"
					variant={paletteVariant === 'ghost' ? 'default' : 'outline'}
					aria-pressed={paletteVariant === 'ghost'}
					onclick={() => (paletteVariant = 'ghost')}
				>
					Ghost
				</Button>
			</div>
			<div class="grid gap-2 sm:grid-cols-2 xl:grid-cols-3">
			<div class="grid gap-2 sm:grid-cols-2 xl:grid-cols-3">
				<div class="flex items-center gap-2">
					<Switch id="demo-brand-row" bind:checked={showBrandRow} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-brand-row" class="cursor-pointer text-sm">Brand row</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-sidebar-header" bind:checked={withSidebarHeader} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-sidebar-header" class="cursor-pointer text-sm">Sidebar header</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-sidebar-footer" bind:checked={withSidebarFooter} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-sidebar-footer" class="cursor-pointer text-sm">Sidebar footer</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-header-actions" bind:checked={withHeaderActions} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-header-actions" class="cursor-pointer text-sm">Header action</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-dev-banner" bind:checked={withDevBanner} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-dev-banner" class="cursor-pointer text-sm">Dev banner</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-breadcrumbs" bind:checked={withBreadcrumbs} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-breadcrumbs" class="cursor-pointer text-sm">Breadcrumbs</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-palette" bind:checked={withPalette} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-palette" class="cursor-pointer text-sm">Palette button</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-theme" bind:checked={showThemeToggle} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-theme" class="cursor-pointer text-sm">Theme toggle</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-icons" bind:checked={withIcons} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-icons" class="cursor-pointer text-sm">Icons</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="demo-empty-nav" bind:checked={emptyNavigation} class="bg-clip-content py-[3px] !h-auto" />
					<Label for="demo-empty-nav" class="cursor-pointer text-sm">Empty navigation</Label>
				</div>
			</div>
			<div class="flex flex-wrap items-center gap-2">
				<span class="text-sm font-medium">Current item</span>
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
					variant={currentPage === 'summary' ? 'default' : 'outline'}
					aria-pressed={currentPage === 'summary'}
					onclick={() => (currentPage = 'summary')}
				>
					Summary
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
			<p class="text-sm" aria-live="polite">
				Compact footer: {compactFooter ? 'on' : 'off'}.
			</p>
			{#if paletteStatus !== ''}
				<p class="text-sm" aria-live="polite">{paletteStatus}</p>
			{/if}
		</section>
		<section id="overview" class="space-y-2">
			<h2 class="text-lg font-semibold tracking-tight">Overview</h2>
			<p class="max-w-prose text-sm text-muted-foreground">
				This preview renders the sidebar application shell with its own frame. Resize the frame to the tablet or phone width to see
				the sidebar collapse to its icon rail.
			</p>
			<ul class="list-disc space-y-1 ps-5 text-sm">
				<li>Draft the quarterly plan</li>
				<li>Review the open tasks</li>
				<li>Publish the summary</li>
			</ul>
		</section>
		<section id="inbox" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Inbox</h3>
			<p class="max-w-prose text-sm text-muted-foreground">
				Unread messages that need a reply today appear here.
			</p>
		</section>
		<section id="projects" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Projects</h3>
			<p class="max-w-prose text-sm text-muted-foreground">
				Active projects across every workspace, with their latest activity.
			</p>
		</section>
		<section id="reports" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Reports</h3>
			<p class="max-w-prose text-sm text-muted-foreground">Saved reports and scheduled summaries.</p>
		</section>
		<section id="reports-monthly" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Monthly summary</h3>
			<p class="max-w-prose text-sm text-muted-foreground">The monthly summary for the current period.</p>
		</section>
		<section id="reports-annual" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Annual archive</h3>
			<p class="max-w-prose text-sm text-muted-foreground">Archived annual reports.</p>
		</section>
		<section id="documents" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Documents</h3>
			<p class="max-w-prose text-sm text-muted-foreground">Documents shared with the workspace.</p>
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
</AppShell>
