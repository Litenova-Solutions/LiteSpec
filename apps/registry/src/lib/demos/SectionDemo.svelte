<script lang="ts">
	import Section from '#blocks/Section.svelte';
	import Stack from '#blocks/Stack.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const description = $derived(
		stress
			? 'Progress and recent activity for every workspace and team involved in delivery, including the items that are waiting on another person.'
			: 'Progress for this project.'
	);
	const title = $derived(
		stress ? 'Project overview for the complete workspace portfolio and its delivery teams' : 'Project overview'
	);
	const measures = ['prose', 'form'] as const;
</script>

<div class="space-y-6 text-start">
	<Section title={title} description={description}>
		{#snippet actions()}
			<Button size="sm">New item</Button>
		{/snippet}
		<p class="text-body">The section holds the body text of the page.</p>

		<Section title="Activity" description="Changes from the last week.">
			<p class="text-body">Nested one level: the heading is one level below its parent.</p>
			<Section title="Owners">
				<p class="text-body">Nested two levels deep.</p>
				<Section title="Reviewers and approvers" description={description}>
					<p class="text-body">Nested three levels deep, the heading sits at h5.</p>
				</Section>
			</Section>
		</Section>
	</Section>

	{#each measures as measure (measure)}
		<Section title={`Measure: ${measure}`} measure={measure}>
			<p class="text-body">{description}</p>
		</Section>
	{/each}

	<Section title="Empty section">
		<Stack class="min-h-8">{#snippet children()}{/snippet}</Stack>
	</Section>

	<div class="max-w-xs">
		<Section title="Narrow container" description={description}>
			<p class="text-body">Text wraps inside the container width.</p>
		</Section>
	</div>
</div>
