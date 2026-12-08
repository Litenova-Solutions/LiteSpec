<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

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
		? [{ label: 'Home', href: '#' }, { label: 'Projects', href: '#' }, { label: 'Overview of the complete workspace with a very long name' }]
		: [{ label: 'Home', href: '#' }, { label: 'Overview' }]}
	brandName="Registry App"
	brandHref="#"
>
	<div class="space-y-3 p-6">
		<h2 class="text-lg font-semibold tracking-tight">Overview</h2>
		<p class="max-w-prose text-sm text-muted-foreground">
			This preview renders the real sidebar application shell inside the showcase frame. Resize the frame to the tablet or phone width to
			see the sidebar collapse and the breadcrumb trail shorten.
		</p>
		<p class="max-w-prose text-sm text-muted-foreground">
			Navigation badges, the palette trigger, and the theme toggle are part of the block itself.
		</p>
	</div>
</AppShell>
