<script lang="ts" module>
	import type { StatusTone } from './StatusBadge.svelte';

	export interface DetailDrawerStatus {
		label: string;
		tone?: StatusTone;
	}
</script>

<script lang="ts">
	import { Button, buttonVariants } from '#lib/components/ui/button/index.js';
	import * as Sheet from '#lib/components/ui/sheet/index.js';
	import ChevronLeftIcon from '@lucide/svelte/icons/chevron-left';
	import ChevronRightIcon from '@lucide/svelte/icons/chevron-right';
	import XIcon from '@lucide/svelte/icons/x';
	import type { Snippet } from 'svelte';
	import StatusBadge from './StatusBadge.svelte';
	import { detailDrawerSizeClass, type DetailDrawerSize } from './overlay-helpers.js';
	import { cn } from '#lib/utils.js';

	let {
		open = $bindable(false),
		title,
		description = undefined,
		status = undefined,
		closeLabel = 'Close',
		size = 'md',
		detailHref = undefined,
		detailLabel = 'Open full page',
		headerActions = undefined,
		footer = undefined,
		children = undefined,
		onOpenChange = undefined,
		onPrevious = undefined,
		onNext = undefined,
		previousLabel = 'Previous',
		nextLabel = 'Next',
		positionLabel = undefined,
		preventClose = false,
		summary = undefined,
		class: className = undefined
	}: {
		open?: boolean;
		title: string;
		description?: string;
		status?: DetailDrawerStatus;
		closeLabel?: string;
		size?: DetailDrawerSize;
		detailHref?: string;
		detailLabel?: string;
		headerActions?: Snippet;
		footer?: Snippet;
		children?: Snippet;
		onOpenChange?: (open: boolean) => void;
		// Queue navigation: draws a Previous button when given.
		onPrevious?: (() => void) | undefined;
		// Queue navigation: draws a Next button when given.
		onNext?: (() => void) | undefined;
		previousLabel?: string;
		nextLabel?: string;
		// Position text of the queue, drawn between the navigation buttons.
		positionLabel?: string | undefined;
		// Blocks Escape and outside dismissal while the drawer holds unsaved or submitting work. The close button still closes.
		preventClose?: boolean;
		// A summary strip under the header, above the record.
		summary?: Snippet | undefined;
		class?: string;
	} = $props();

	const showQueueNav = $derived(onPrevious !== undefined || onNext !== undefined || positionLabel !== undefined);
</script>

<Sheet.Root bind:open onOpenChange={(nextOpen) => onOpenChange?.(nextOpen)}>
	<Sheet.Content
		side="right"
		showCloseButton={false}
		onEscapeKeydown={(event) => {
			if (preventClose) event.preventDefault();
		}}
		onInteractOutside={(event) => {
			if (preventClose) event.preventDefault();
		}}
		class={cn(
			'gap-0 p-0',
			'data-[side=right]:w-[calc(100vw-2rem)]',
			detailDrawerSizeClass(size),
			className
		)}
	>
		<div class="@container flex h-full min-h-0 flex-col">
			<Sheet.Header class="border-b px-5 py-4">
				<div class="flex flex-wrap items-center gap-2.5">
					<Sheet.Title class="min-w-0 basis-40 flex-1 truncate" title={title}>{title}</Sheet.Title>
					{#if status !== undefined}
						<StatusBadge label={status.label} tone={status.tone ?? 'neutral'} />
					{/if}
					{#if headerActions !== undefined || detailHref !== undefined}
						<div class="ms-auto flex shrink-0 items-center gap-1.5">
							{#if detailHref !== undefined}
								<a href={detailHref} class={buttonVariants({ variant: 'outline', size: 'sm' })}>
									{detailLabel}
								</a>
							{/if}
							{@render headerActions?.()}
						</div>
					{/if}
					<Sheet.Close>
						{#snippet child({ props })}
							<Button
								{...props}
								variant="ghost"
								size="icon-sm"
								class={cn('shrink-0', headerActions === undefined && detailHref === undefined && 'ms-auto')}
								aria-label={closeLabel}
							>
								<XIcon aria-hidden="true" />
								<span class="sr-only">{closeLabel}</span>
							</Button>
						{/snippet}
					</Sheet.Close>
				</div>
				{#if description !== undefined}
					<Sheet.Description class="mt-1.5 break-words">{description}</Sheet.Description>
				{/if}
			</Sheet.Header>

			{#if summary !== undefined}
				<div class="border-b px-5 py-3 text-sm">
					{@render summary()}
				</div>
			{/if}

			{#if showQueueNav}
				<div class="flex flex-wrap items-center justify-between gap-2 border-b px-5 py-2.5">
					{#if onPrevious !== undefined}
						<Button variant="outline" size="sm" onclick={() => onPrevious?.()} aria-label={previousLabel}>
							<ChevronLeftIcon class="size-4 rtl:rotate-180" aria-hidden="true" />
							<span>{previousLabel}</span>
						</Button>
					{:else}
						<span></span>
					{/if}
					{#if positionLabel !== undefined}
						<span class="min-w-0 flex-1 truncate text-center text-sm text-muted-foreground">{positionLabel}</span>
					{/if}
					{#if onNext !== undefined}
						<Button variant="outline" size="sm" onclick={() => onNext?.()} aria-label={nextLabel}>
							<span>{nextLabel}</span>
							<ChevronRightIcon class="size-4 rtl:rotate-180" aria-hidden="true" />
						</Button>
					{/if}
				</div>
			{/if}

			<div class="flex-1 min-h-0 overflow-y-auto px-5 py-4">
				{@render children?.()}
			</div>

			{#if footer !== undefined}
				<div class="border-t bg-background px-5 py-3.5">
					{@render footer()}
				</div>
			{/if}
		</div>
	</Sheet.Content>
</Sheet.Root>
