<script lang="ts" module>
	export type PageFrameState =
		| 'ready'
		| 'loading'
		| 'empty'
		| 'error'
		| 'signedOut'
		| 'noBusiness'
		| 'forbidden';
</script>

<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import * as Empty from '#lib/components/ui/empty/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import ArrowLeftIcon from '@lucide/svelte/icons/arrow-left';
	import InboxIcon from '@lucide/svelte/icons/inbox';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import RefreshCwIcon from '@lucide/svelte/icons/refresh-cw';
	import ShieldAlertIcon from '@lucide/svelte/icons/shield-alert';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		title,
		documentTitle,
		description,
		backHref,
		backLabel = 'Back',
		state: frameState = 'ready',
		hideHeader = false,
		actions,
		badge,
		tabs,
		emptyTitle = 'Nothing here yet',
		emptyDescription,
		emptyAction,
		errorTitle = 'Something went wrong',
		errorMessage = null,
		errorTraceId = null,
		onRetry,
		retryLabel = 'Try again',
		guardTitle = 'Not available',
		guardDescription = 'This page is not available right now.',
		guardActionHref,
		guardActionLabel = 'Back to home',
		class: className,
		children
	}: {
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string;
		backHref?: string;
		backLabel?: string;
		state?: PageFrameState;
		hideHeader?: boolean;
		actions?: Snippet;
		badge?: Snippet;
		tabs?: Snippet;
		emptyTitle?: string;
		emptyDescription?: string;
		emptyAction?: Snippet;
		errorTitle?: string;
		errorMessage?: string | null;
		errorTraceId?: string | null;
		onRetry?: () => void;
		retryLabel?: string;
		guardTitle?: string;
		guardDescription?: string;
		guardActionHref?: string;
		guardActionLabel?: string;
		class?: string;
		children?: Snippet;
	} = $props();

	function checkTitle(): void {
		if (title.trim() === '') {
			throw new Error('PageFrame needs a non-empty title: the title is the page h1.');
		}
	}

	checkTitle();

	const commandCap = 4;
	let actionsRegion: HTMLElement | undefined = $state();

	// The frame holds at most commandCap header commands. The count runs when
	// the actions region mounts and when the state changes, and reads data-command
	// markers so one command drawn as several elements counts once. An excess
	// warns in development instead of crashing the page.
	$effect(() => {
		if (frameState !== 'ready' || actionsRegion === undefined) return;
		const commands = actionsRegion.querySelectorAll('[data-command]').length;
		if (commands > commandCap && import.meta.env?.DEV) {
			console.warn(`PageFrame offers ${commands} header commands; the cap is ${commandCap}.`);
		}
	});

	const isGuard = $derived(
		frameState === 'signedOut' || frameState === 'noBusiness' || frameState === 'forbidden'
	);
	const hasErrorDetails = $derived(
		(errorMessage != null && errorMessage !== '') ||
			(errorTraceId != null && errorTraceId !== '')
	);
</script>

<svelte:head>
	<title>{documentTitle ?? title}</title>
</svelte:head>

<div class={cn('@container w-full min-w-0 print:max-w-none', className)}>
	{#if hideHeader}
		<h1 class="sr-only">{title}</h1>
	{:else}
		<div
			data-region="header"
			class="mb-6 flex flex-col gap-3 @md:flex-row @md:flex-wrap @md:items-start @md:justify-between"
		>
			<div class="min-w-0 flex-1">
				{#if backHref}
					<Button variant="ghost" size="sm" href={backHref} class="mb-1 -ms-2 min-h-11 print:hidden @md:min-h-8">
						<ArrowLeftIcon class="size-4" aria-hidden="true" />
						{backLabel}
					</Button>
				{/if}
				<div class="flex flex-wrap items-center gap-2.5">
					<h1 class="min-w-0 break-words text-xl font-semibold tracking-tight">{title}</h1>
					{@render badge?.()}
				</div>
				{#if description}
					<p class="text-muted-foreground mt-1 max-w-2xl text-sm">{description}</p>
				{/if}
			</div>
			{#if frameState === 'ready' && actions}
				<div
					bind:this={actionsRegion}
					data-region="actions"
					class="flex max-w-full min-w-0 flex-wrap items-center gap-2 print:hidden [&_button]:min-h-11 [&_a]:min-h-11 @md:[&_button]:min-h-8 @md:[&_a]:min-h-8"
				>
					{@render actions()}
				</div>
			{/if}
		</div>
	{/if}

	<div data-region="body" class="w-full min-w-0 print:[&_*]:shadow-none">
		{#if frameState === 'loading'}
			<div class="grid gap-3" role="status" aria-busy="true">
				<Skeleton class="h-24 w-full" />
				<Skeleton class="h-24 w-full" />
				<Skeleton class="h-12 w-2/3" />
			</div>
		{:else if frameState === 'empty'}
			<Empty.Root>
				<Empty.Header>
					<Empty.Media variant="icon">
						<InboxIcon class="size-4" aria-hidden="true" />
					</Empty.Media>
					<Empty.Title>{emptyTitle}</Empty.Title>
					{#if emptyDescription}
						<Empty.Description>{emptyDescription}</Empty.Description>
					{/if}
				</Empty.Header>
				{#if emptyAction}
					<Empty.Content>
						{@render emptyAction()}
					</Empty.Content>
				{/if}
			</Empty.Root>
		{:else if frameState === 'error'}
			<div class="grid gap-3">
				<Alert.Root variant="destructive">
					<TriangleAlertIcon class="size-4" aria-hidden="true" />
					<Alert.Title>{errorTitle}</Alert.Title>
					{#if hasErrorDetails}
						<Alert.Description>
							{#if errorMessage != null && errorMessage !== ''}{errorMessage}{/if}
							{#if errorTraceId != null && errorTraceId !== ''}
								<span class="mt-1 block break-all font-mono text-xs">Trace ID: {errorTraceId}</span>
							{/if}
						</Alert.Description>
					{/if}
				</Alert.Root>
				{#if onRetry}
					<div class="print:hidden">
						<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={() => onRetry?.()}>
							<RefreshCwIcon class="size-4" aria-hidden="true" />
							{retryLabel}
						</Button>
					</div>
				{/if}
			</div>
		{:else if isGuard}
			<Empty.Root>
				<Empty.Header>
					<Empty.Media variant="icon">
						<ShieldAlertIcon class="size-4" aria-hidden="true" />
					</Empty.Media>
					<Empty.Title>{guardTitle}</Empty.Title>
					{#if guardDescription}
						<Empty.Description>{guardDescription}</Empty.Description>
					{/if}
				</Empty.Header>
				{#if guardActionHref}
					<Empty.Content>
						<Button variant="outline" size="sm" href={guardActionHref} class="min-h-11 @md:min-h-8">
							{guardActionLabel}
						</Button>
					</Empty.Content>
				{/if}
			</Empty.Root>
		{:else}
			{#if tabs}
				<div class="mb-4 min-w-0">
					{@render tabs()}
				</div>
			{/if}
			{@render children?.()}
		{/if}
	</div>
</div>
