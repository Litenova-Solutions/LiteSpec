<script lang="ts" module>
	// The key is one module-level symbol, so every nested Section reads the
	// same context entry and sees its parent's depth.
	export const sectionDepthKey = Symbol('litespec-section-depth');
</script>

<script lang="ts">
	import { getContext, setContext } from 'svelte';
	import { cn } from '#lib/utils.js';
	import { headingLevelForDepth, measureClass, type MeasureRole } from './layout-roles.js';
	import type { Snippet } from 'svelte';

	let {
		title,
		description,
		actions,
		measure,
		class: className,
		children
	}: {
		title: string;
		description?: string;
		actions?: Snippet;
		measure?: MeasureRole;
		class?: string;
		children?: Snippet;
	} = $props();

	const heading = $derived.by(() => {
		if (title.trim() === '') {
			throw new Error('Section needs a non-empty title: the title is the section heading.');
		}
		return title;
	});

	const headingId = $props.id();
	const parentDepth = getContext<number | undefined>(sectionDepthKey) ?? 0;
	const depth = parentDepth + 1;
	setContext(sectionDepthKey, depth);
	const headingTag = `h${headingLevelForDepth(depth)}`;
</script>

<section
	data-region="section"
	aria-labelledby={headingId}
	class={cn('flex min-w-0 flex-col gap-group', measure !== undefined && measureClass[measure], className)}
>
	<div data-region="section-heading" class="flex min-w-0 flex-col gap-tight">
		<div class="flex min-w-0 flex-wrap items-center justify-between gap-tight">
			<svelte:element this={headingTag} id={headingId} class="min-w-0 break-words text-section-title">
				{heading}
			</svelte:element>
			{#if actions}
				<div class="flex max-w-full min-w-0 flex-wrap items-center gap-tight">
					{@render actions()}
				</div>
			{/if}
		</div>
		{#if description}
			<p class="text-body text-muted-foreground">{description}</p>
		{/if}
	</div>
	{@render children?.()}
</section>
