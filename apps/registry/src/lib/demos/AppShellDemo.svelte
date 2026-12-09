<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import type { DemoProps } from './types.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Kbd } from '#lib/components/ui/kbd/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import { Switch } from '#lib/components/ui/switch/index.js';
	import Building2Icon from '@lucide/svelte/icons/building-2';
	import ChevronsUpDownIcon from '@lucide/svelte/icons/chevrons-up-down';
	import PlusIcon from '@lucide/svelte/icons/plus';

	let { stress = false }: DemoProps = $props();

	let paletteStatus = $state('');
	let shellVariant = $state<'inset' | 'sidebar'>('inset');
	let contentWidth = $state<'default' | 'wide'>('default');
	let paletteVariant = $state<'outline' | 'ghost'>('outline');
	let compactFooter = $state(false);
	let workspaceIndex = $state(0);

	const workspaceNames = $derived(stress
		? [
				'Registry App — Complete Workspace and Library Services',
				'Claimwick Expenses — Quarterly Submissions',
				'Library — Members and Loans'
			]
		: ['Registry App', 'Claimwick Expenses', 'Library']);

	const currentWorkspace = $derived(workspaceNames[workspaceIndex] ?? workspaceNames[0]);

	function cycleWorkspace(): void {
		workspaceIndex = (workspaceIndex + 1) % workspaceNames.length;
		paletteStatus = `Workspace switched to ${workspaceNames[workspaceIndex]}.`;
	}

	const navigation: AppNavigation = $derived({
		groups: [
			{
				label: 'Main',
				items: stress
					? [
							{ href: '#overview', label: 'Overview of the complete workspace', icon: 'house', active: true, badgeCount: 3, attention: true },
							{ href: '#inbox', label: 'Inbox with twelve unread messages that need a reply today', icon: 'inbox', badgeCount: 128, attention: true },
							{ href: '#projects', label: 'Projects', icon: 'list-tree' }
						]
					: [
							{ href: '#overview', label: 'Overview', icon: 'house', active: true, badgeCount: 3, attention: true },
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
						children: [
							{ href: '#reports', label: 'Summary', active: true },
							{ href: '#reports-monthly', label: 'Monthly summary', badgeCount: stress ? 128 : 5 },
							{ href: '#reports-annual', label: 'Annual archive' }
						]
					},
					{ href: '#documents', label: 'Documents', icon: 'book-open' },
					{ href: '#team', label: 'Team', icon: 'users' }
				]
			}
		],
		footerItems: [{ href: '#settings', label: 'Settings', icon: 'settings' }]
	});
</script>

{#snippet workspaceSwitcher()}
	<button
		type="button"
		class="hover:bg-sidebar-accent focus-visible:ring-ring flex h-12 w-full min-w-0 items-center gap-2 rounded-md px-2 text-left focus-visible:ring-2 focus-visible:outline-none"
		onclick={cycleWorkspace}
		aria-label="Switch workspace"
		title={currentWorkspace}
	>
		<span
			class="bg-sidebar-primary text-sidebar-primary-foreground flex aspect-square size-8 shrink-0 items-center justify-center rounded-lg"
		>
			<Building2Icon class="size-4" aria-hidden="true" />
		</span>
		<span class="grid min-w-0 flex-1 text-left text-sm leading-tight group-data-[collapsible=icon]:hidden">
			<span class="truncate font-semibold">{currentWorkspace}</span>
			<span class="text-muted-foreground truncate text-xs">Workspace</span>
		</span>
		<ChevronsUpDownIcon class="ml-auto size-4 shrink-0 group-data-[collapsible=icon]:hidden" aria-hidden="true" />
	</button>
{/snippet}

{#snippet footerToggle()}
	<div class="flex items-center justify-between gap-2 px-2 py-1 group-data-[collapsible=icon]:hidden">
		<Label for="app-shell-demo-compact" class="cursor-pointer text-xs font-medium">Compact footer</Label>
		<Switch id="app-shell-demo-compact" bind:checked={compactFooter} aria-label="Compact footer" />
	</div>
{/snippet}

{#snippet headerActionPill()}
	<Button
		variant="outline"
		size="sm"
		class="h-9 gap-1.5 px-2.5 text-xs font-medium @md:h-8"
		aria-label="New item"
		onclick={() => (paletteStatus = 'New item action started from the header.')}
	>
		<PlusIcon class="size-3.5" aria-hidden="true" />
		<span class="hidden @md:inline">New item</span>
		<Kbd class="hidden @lg:inline-flex">N</Kbd>
	</Button>
{/snippet}

<AppShell
	{navigation}
	variant={shellVariant}
	contentWidth={contentWidth}
	paletteVariant={paletteVariant}
	showBrandRow={true}
	sidebarHeader={workspaceSwitcher}
	sidebarFooter={footerToggle}
	headerActions={headerActionPill}
	breadcrumbs={stress
		? [
				{ label: 'Home', href: '#overview' },
				{ label: 'Projects', href: '#projects' },
				{ label: 'Overview of the complete workspace with a very long name' }
			]
		: [{ label: 'Home', href: '#overview' }, { label: 'Overview' }]}
	brandName={stress ? 'Registry App — Complete Workspace and Library Services' : 'Registry App'}
	brandHref="#overview"
	onOpenPalette={() => (paletteStatus = 'Palette opened from the shell button.')}
>
	<div class="space-y-6">
		<section class="space-y-3 border-b pb-4" aria-label="Shell options">
			<div class="flex flex-wrap items-center gap-2">
				<span class="text-sm font-medium">Layout</span>
				<Button
					size="sm"
					variant={shellVariant === 'inset' ? 'default' : 'outline'}
					aria-pressed={shellVariant === 'inset'}
					onclick={() => (shellVariant = 'inset')}
				>
					Inset
				</Button>
				<Button
					size="sm"
					variant={shellVariant === 'sidebar' ? 'default' : 'outline'}
					aria-pressed={shellVariant === 'sidebar'}
					onclick={() => (shellVariant = 'sidebar')}
				>
					Sidebar
				</Button>
				<span class="text-sm font-medium">Width</span>
				<Button
					size="sm"
					variant={contentWidth === 'default' ? 'default' : 'outline'}
					aria-pressed={contentWidth === 'default'}
					onclick={() => (contentWidth = 'default')}
				>
					Default
				</Button>
				<Button
					size="sm"
					variant={contentWidth === 'wide' ? 'default' : 'outline'}
					aria-pressed={contentWidth === 'wide'}
					onclick={() => (contentWidth = 'wide')}
				>
					Wide
				</Button>
				<span class="text-sm font-medium">Palette button</span>
				<Button
					size="sm"
					variant={paletteVariant === 'outline' ? 'default' : 'outline'}
					aria-pressed={paletteVariant === 'outline'}
					onclick={() => (paletteVariant = 'outline')}
				>
					Outline
				</Button>
				<Button
					size="sm"
					variant={paletteVariant === 'ghost' ? 'default' : 'outline'}
					aria-pressed={paletteVariant === 'ghost'}
					onclick={() => (paletteVariant = 'ghost')}
				>
					Ghost
				</Button>
			</div>
			<p class="max-w-prose text-sm text-muted-foreground">
				Switch the layout, content width, and palette button style. The Reports entry expands to its summary pages, the
				workspace switcher sits above the navigation, and the footer toggle reports its state here.
			</p>
			<p class="text-sm" aria-live="polite">
				Compact footer toggle: {compactFooter ? 'on' : 'off'}. Current workspace: {currentWorkspace}.
			</p>
			{#if paletteStatus !== ''}
				<p class="text-sm" aria-live="polite">{paletteStatus}</p>
			{/if}
		</section>
		<section id="overview" class="space-y-2">
			<h2 class="text-lg font-semibold tracking-tight">Overview</h2>
			<p class="max-w-prose text-sm text-muted-foreground">
				This preview renders the real sidebar application shell inside the showcase frame. Resize the frame to the tablet or
				phone width to see the sidebar collapse and the breadcrumb trail shorten.
			</p>
			<ul class="list-disc space-y-1 pl-5 text-sm">
				<li>Draft the quarterly plan</li>
				<li>Review the open tasks</li>
				<li>Publish the summary</li>
			</ul>
		</section>
		<section id="inbox" class="space-y-2">
			<h3 class="text-base font-semibold tracking-tight">Inbox</h3>
			<p class="max-w-prose text-sm text-muted-foreground">
				Unread messages that need a reply today appear here. The attention badge in the sidebar counts them.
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
