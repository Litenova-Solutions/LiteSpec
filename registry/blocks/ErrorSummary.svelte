<script lang="ts" module>
	// One entry of the summary. A target is the id of the field the message is about;
	// null when the message names no field, and then the entry is plain text.
	export interface ErrorSummaryItem {
		target: string | null;
		text: string;
	}
</script>

<script lang="ts">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { cn } from '#lib/utils.js';
	import { onMount } from 'svelte';

	let {
		title = 'There is a problem',
		items,
		class: className = ''
	}: {
		title?: string;
		items: readonly ErrorSummaryItem[];
		class?: string;
	} = $props();

	const uid = $props.id();
	const headingId = `${uid}-title`;
	let root = $state<HTMLElement | null>(null);

	// Mounting is the moment the summary appears, so focus moves here once per appearance.
	// The region is labelled and focus announces it; it carries no live region, so the
	// messages are not read a second time.
	onMount(() => {
		root?.focus();
	});

	function focusField(event: MouseEvent, target: string): void {
		const field = document.getElementById(target);
		if (field === null) return;
		event.preventDefault();
		field.focus();
	}
</script>

<Alert.Root
	bind:ref={root}
	variant="destructive"
	role="region"
	tabindex={-1}
	aria-labelledby={headingId}
	data-slot="error-summary"
	class={cn('@container w-full min-w-0 outline-none focus-visible:ring-3 focus-visible:ring-ring/50', className)}
>
	<Alert.Title id={headingId}>{title}</Alert.Title>
	<Alert.Description>
		<ul class="flex list-disc flex-col gap-1 ps-5">
			{#each items as item, index (index)}
				<li>
					{#if item.target === null}
						{item.text}
					{:else}
						{@const target = item.target}
						<a
							href={`#${target}`}
							class="underline underline-offset-4"
							onclick={(event) => focusField(event, target)}>{item.text}</a
						>
					{/if}
				</li>
			{/each}
		</ul>
	</Alert.Description>
</Alert.Root>
