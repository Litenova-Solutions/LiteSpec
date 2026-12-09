<script lang="ts">
	import ShellTopbar from '#blocks/ShellTopbar.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let status = $state('');
</script>

<ShellTopbar
	brandName="Registry App"
	brandHref="#overview"
	items={stress
		? [
				{ href: '#overview', label: 'Overview of the complete workspace', active: true },
				{ href: '#projects', label: 'Projects with long names', active: false },
				{ href: '#reports', label: 'Reports', active: false },
				{ href: '#team', label: 'Team members', active: false },
				{ href: '#settings', label: 'Settings', active: false }
			]
		: [
				{ href: '#overview', label: 'Overview', active: true },
				{ href: '#projects', label: 'Projects', active: false },
				{ href: '#reports', label: 'Reports', active: false },
				{ href: '#settings', label: 'Settings', active: false }
			]}
>
	{#snippet actions()}
		<Button size="sm" onclick={() => (status = 'New report started in this demo.')}>New report</Button>
	{/snippet}
	<div class="space-y-6 p-6">
		<section id="overview" class="space-y-2">
			<h2 class="text-lg font-semibold tracking-tight">Overview</h2>
			<p class="max-w-prose text-sm text-muted-foreground">
				This preview renders the real topbar application shell. The navigation wraps onto a second row when the frame is narrow,
				and the actions at the end of the topbar stay reachable.
			</p>
			{#if status !== ''}
				<p class="text-sm" aria-live="polite">{status}</p>
			{/if}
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
