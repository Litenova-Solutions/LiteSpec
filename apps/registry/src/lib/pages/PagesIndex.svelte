<script lang="ts">
	import { resolve } from '$app/paths';
	import PageFrame from '#blocks/PageFrame.svelte';
	import Stack from '#blocks/Stack.svelte';
	import { GALLERY_ENTRIES } from './gallery.js';
</script>

<svelte:head>
	<title>Pages gallery</title>
</svelte:head>

<main class="min-h-screen bg-background p-page text-foreground">
	<PageFrame title="Pages gallery" description="Golden pages drawn inside the real shell, one per archetype, in each state.">
		<Stack gap="group" as="ul">
			{#each GALLERY_ENTRIES as entry (entry.slug)}
				<li>
					<a href={resolve('/pages/[slug]', { slug: entry.slug })}>{entry.title}</a>
					<span> Archetype: {entry.archetype}. States: {entry.states.join(', ')}.</span>
				</li>
			{/each}
		</Stack>
	</PageFrame>
</main>
