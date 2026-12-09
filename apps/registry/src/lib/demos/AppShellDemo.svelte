<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let paletteStatus = $state('');

	const navigation: AppNavigation = $derived({
		groups: [
			{
				label: 'Main',
				items: stress
					? [
							{ href: '#overview', label: 'Overview of the complete workspace', icon: 'house', active: true, badgeCount: 3 },
							{ href: '#inbox', label: 'Inbox with twelve unread messages that need a reply today', icon: 'inbox', badgeCount: 128, attention: true },
							{ href: '#projects', label: 'Projects', icon: 'list-tree' }
						]
					: [
							{ href: '#overview', label: 'Overview', icon: 'house', active: true, badgeCount: 3 },
							{ href: '#inbox', label: 'Inbox', icon: 'inbox', badgeCount: 12, attention: true },
							{ href: '#projects', label: 'Projects', icon: 'list-tree' }
						]
			},
			{
				label: 'Workspace',
				items: [
					{ href: '#reports', label: 'Reports', icon: 'chart-bar' },
					{ href: '#documents', label: 'Documents', icon: 'book-open' },
					{ href: '#team', label: 'Team', icon: 'users' }
				]
			}
		],
		footerItems: [{ href: '#settings', label: 'Settings', icon: 'settings' }]
	});
</script>

<AppShell
	{navigation}
	breadcrumbs={stress
		? [
				{ label: 'Home', href: '#overview' },
				{ label: 'Projects', href: '#projects' },
				{ label: 'Overview of the complete workspace with a very long name' }
			]
		: [{ label: 'Home', href: '#overview' }, { label: 'Overview' }]}
	brandName="Registry App"
	brandHref="#overview"
	onOpenPalette={() => (paletteStatus = 'Palette opened from the shell button.')}
>
	<div class="space-y-6 p-6">
		<section id="overview" class="space-y-2">
			<h2 class="text-lg font-semibold tracking-tight">Overview</h2>
			<p class="max-w-prose text-sm text-muted-foreground">
				This preview renders the real sidebar application shell inside the showcase frame. Resize the frame to the tablet or
				phone width to see the sidebar collapse and the breadcrumb trail shorten.
			</p>
			{#if paletteStatus !== ''}
				<p class="text-sm" aria-live="polite">{paletteStatus}</p>
			{/if}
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
