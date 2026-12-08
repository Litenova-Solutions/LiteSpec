<script lang="ts">
	import ShellTopbar from '#blocks/ShellTopbar.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();
</script>

<ShellTopbar
	brandName="Registry App"
	brandHref="#"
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
	<div class="space-y-3">
		<h2 class="text-lg font-semibold tracking-tight">Overview</h2>
		<p class="max-w-prose text-sm text-muted-foreground">
			This preview renders the real topbar application shell. The navigation wraps onto a second row when the frame is narrow.
		</p>
	</div>
</ShellTopbar>
