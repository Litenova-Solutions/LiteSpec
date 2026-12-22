<script lang="ts">
	import { page } from '$app/state';
	import { formatCountText, itemOfSlug, propsFor } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	// One demo serves every helper module. The preview route passes the slug
	// as a route parameter, so the item and its export list come from the catalog.
	let { locale = 'en' }: DemoProps = $props();

	const slug = $derived(page.params.slug ?? '');
	const item = $derived(itemOfSlug(slug));
	const exportsList = $derived(propsFor(slug));
</script>

<div class="space-y-4">
	<div>
		<h2 class="text-base font-semibold tracking-tight">{item?.title ?? slug}</h2>
		{#if item !== undefined}
			<p class="mt-1 max-w-prose text-sm text-muted-foreground">{item.description}</p>
		{/if}
	</div>

	<p class="text-xs font-medium text-muted-foreground">
		{formatCountText(locale, exportsList.length)} exports
	</p>

	<ul class="divide-y overflow-x-auto overflow-y-hidden rounded-lg border">
		{#each exportsList as entry (entry.name)}
			<li class="grid gap-1 px-3 py-2 text-start">
				<div class="flex flex-wrap items-center gap-2">
					<span class="min-w-0 break-all font-mono text-sm font-medium">{entry.name}</span>
					<span class="rounded-md bg-secondary px-1.5 py-0.5 text-xs font-medium text-secondary-foreground">
						{entry.type.includes('=>') ? 'Function' : 'Type or value'}
					</span>
				</div>
				<p class="min-w-0 break-all font-mono text-xs text-muted-foreground">{entry.type}</p>
				<p class="text-sm">{entry.description}</p>
			</li>
		{/each}
	</ul>
</div>
