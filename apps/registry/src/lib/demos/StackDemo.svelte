<script lang="ts">
	import Stack from '#blocks/Stack.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const longLine = $derived(
		stress
			? 'A long status line that keeps going so the wrap, the gap and the start edge are all checked at once in every theme and width.'
			: 'A status line for the stack.'
	);
	const roles = ['tight', 'group', 'section', 'page'] as const;
</script>

<div class="space-y-6 text-start">
	{#each roles as role (role)}
		<div class="space-y-2">
			<p class="text-meta text-muted-foreground">gap: {role}</p>
			<Stack gap={role} class="rounded-md border p-3">
				<p class="text-body">First item in the {role} stack.</p>
				<p class="text-body">Second item in the {role} stack.</p>
			</Stack>
		</div>
	{/each}

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">as: ul, narrow container</p>
		<div class="max-w-xs">
			<Stack as="ul" gap="tight">
				<li class="rounded-md border px-3 py-2 text-body">{longLine}</li>
				<li class="rounded-md border px-3 py-2 text-body">Second row.</li>
			</Stack>
		</div>
	</div>

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">as: ol, default gap</p>
		<Stack as="ol">
			<li class="ps-5 text-body">Draft the plan.</li>
			<li class="ps-5 text-body">Review the open items.</li>
		</Stack>
	</div>

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">Empty child set</p>
		<Stack class="min-h-8 rounded-md border">{#snippet children()}{/snippet}</Stack>
	</div>
</div>
