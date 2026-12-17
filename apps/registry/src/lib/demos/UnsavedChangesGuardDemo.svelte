<script lang="ts">
	import UnsavedChangesGuard, { type UnsavedChangesLabels } from '#blocks/UnsavedChangesGuard.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let dirty = $state(false);
	let status = $state('');
	let guard: { guard: (proceed: () => void) => void } | undefined = $state(undefined);

	const labels = $derived<UnsavedChangesLabels>({
		title: 'Leave without saving?',
		description: stress
			? 'The entries on this page are not saved. They are lost when you leave, and the request you started cannot be picked up again from the list.'
			: 'The entries on this page are not saved, and they are lost when you leave.',
		stay: 'Stay on the page',
		leave: 'Leave the page'
	});
</script>

<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
	<Button
		size="sm"
		variant={dirty ? 'default' : 'outline'}
		aria-pressed={dirty}
		onclick={() => (dirty = !dirty)}>{dirty ? 'Changed' : 'Unchanged'}</Button
	>
	<Button size="sm" variant="outline" onclick={() => guard?.guard(() => (status = 'Left the page.'))}>Leave the page</Button>
</div>

<UnsavedChangesGuard bind:this={guard} {dirty} {labels} />

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
