<script lang="ts" module>
	export interface SettingsNavItem {
		id: string;
		label: string;
		description?: string;
		href?: string;
		badge?: string;
	}
</script>

<script lang="ts">
	import PageFrame from './PageFrame.svelte';
	import type { PageFrameState } from './PageFrame.svelte';
	import {
		navigationNeedsGuard,
		settingsActiveId,
		unloadNeedsWarning
	} from './layout-flow-helpers.js';
	import * as AlertDialog from '#lib/components/ui/alert-dialog/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Spinner } from '#lib/components/ui/spinner/index.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		title,
		description = undefined,
		backHref = undefined,
		backLabel = 'Back',
		state: frameState = 'ready',
		actions = undefined,
		badge = undefined,
		tabs = undefined,
		emptyTitle = 'Nothing here yet',
		emptyDescription = undefined,
		emptyAction = undefined,
		errorTitle = 'Something went wrong',
		errorMessage = null,
		errorTraceId = null,
		onRetry = undefined,
		retryLabel = 'Try again',
		guardTitle = 'Not available',
		guardDescription = 'This page is not available right now.',
		guardActionHref = undefined,
		guardActionLabel = 'Back to home',
		navItems,
		activeId = $bindable(''),
		onSelect = undefined,
		navLabel = 'Settings sections',
		dirty = false,
		saving = false,
		unsavedLabel = 'You have unsaved changes.',
		saveLabel = 'Save changes',
		discardLabel = 'Discard',
		leaveTitle = 'Leave without saving?',
		leaveDescription = 'Your unsaved changes will be lost.',
		leaveLabel = 'Leave',
		stayLabel = 'Stay',
		onLeave = undefined,
		onSave = undefined,
		onDiscard = undefined,
		children = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string | undefined;
		backHref?: string | undefined;
		backLabel?: string | undefined;
		state?: PageFrameState | undefined;
		actions?: Snippet | undefined;
		badge?: Snippet | undefined;
		tabs?: Snippet | undefined;
		emptyTitle?: string | undefined;
		emptyDescription?: string | undefined;
		emptyAction?: Snippet | undefined;
		errorTitle?: string | undefined;
		errorMessage?: string | null | undefined;
		errorTraceId?: string | null | undefined;
		onRetry?: (() => void) | undefined;
		retryLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		navItems: readonly SettingsNavItem[];
		activeId?: string | undefined;
		onSelect?: ((id: string) => void) | undefined;
		navLabel?: string | undefined;
		dirty?: boolean | undefined;
		saving?: boolean | undefined;
		unsavedLabel?: string | undefined;
		saveLabel?: string | undefined;
		discardLabel?: string | undefined;
		leaveTitle?: string | undefined;
		leaveDescription?: string | undefined;
		leaveLabel?: string | undefined;
		stayLabel?: string | undefined;
		onLeave?: ((href: string) => void) | undefined;
		onSave?: (() => void) | undefined;
		onDiscard?: (() => void) | undefined;
		children?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const sectionIds = $derived(navItems.map((item) => item.id));
	const shownId = $derived(settingsActiveId(sectionIds, activeId));

	// A removed or unknown section id falls back to the first section, so the
	// bound id always names a section that is shown.
	$effect(() => {
		if (shownId !== activeId) {
			activeId = shownId;
		}
	});

	let leaveOpen = $state(false);
	let pendingItem = $state<SettingsNavItem | undefined>(undefined);
	let leaving = $state(false);

	function selectSection(id: string): void {
		activeId = id;
		onSelect?.(id);
	}

	function handleLinkClick(event: MouseEvent, item: SettingsNavItem): void {
		if (!navigationNeedsGuard(dirty, item.href)) {
			selectSection(item.id);
			return;
		}
		event.preventDefault();
		pendingItem = item;
		leaveOpen = true;
	}

	function confirmLeave(): void {
		const item = pendingItem;
		if (item?.href === undefined) return;
		leaving = true;
		selectSection(item.id);
		if (onLeave !== undefined) {
			onLeave(item.href);
		} else {
			window.location.assign(item.href);
		}
	}

	function handleBeforeUnload(event: BeforeUnloadEvent): void {
		if (!unloadNeedsWarning(dirty, leaving)) return;
		event.preventDefault();
		event.returnValue = '';
	}

	const itemClass = (isActive: boolean): string =>
		cn(
			'inline-flex h-11 shrink-0 items-center gap-1.5 rounded-md px-3 text-sm font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring @2xl:flex @2xl:h-auto @2xl:w-full @2xl:min-w-0 @2xl:justify-between @2xl:gap-2 @2xl:rounded-lg @2xl:px-3 @2xl:py-2 @2xl:text-start',
			isActive
				? 'bg-muted font-medium text-foreground'
				: 'text-muted-foreground hover:bg-muted hover:text-foreground'
		);
</script>

<svelte:window onbeforeunload={handleBeforeUnload} />

{#snippet itemContent(item: SettingsNavItem)}
	<span class="flex min-w-0 flex-col @2xl:flex-1">
		<span title={item.label} class="truncate whitespace-nowrap @2xl:whitespace-normal">{item.label}</span>
		{#if item.description !== undefined}
			<span class="hidden text-xs text-muted-foreground [overflow-wrap:anywhere] @2xl:block"
				>{item.description}</span
			>
		{/if}
	</span>
	{#if item.badge !== undefined}
		<span
			class="shrink-0 rounded-full border bg-muted px-1.5 py-0.5 text-xs font-medium text-muted-foreground tabular-nums"
			>{item.badge}</span
		>
	{/if}
{/snippet}

<div class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		{title}
		{description}
		{backHref}
		{backLabel}
		state={frameState}
		{actions}
		{badge}
		{tabs}
		{emptyTitle}
		{emptyDescription}
		{emptyAction}
		{errorTitle}
		{errorMessage}
		{errorTraceId}
		{onRetry}
		{retryLabel}
		{guardTitle}
		{guardDescription}
		{guardActionHref}
		{guardActionLabel}
	>
		<div class="grid items-start gap-6 @2xl:grid-cols-[13rem_minmax(0,1fr)]">
			<nav aria-label={navLabel} class="min-w-0 @2xl:sticky @2xl:top-16">
				<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
				<div
					class="overflow-x-auto overflow-y-hidden pb-1 @2xl:overflow-visible @2xl:pb-0"
					role="region"
					aria-label={navLabel}
					tabindex="0"
				>
					<ul class="flex gap-1 @2xl:flex-col">
						{#each navItems as item (item.id)}
							<li class="shrink-0 @2xl:w-full">
								{#if item.href !== undefined}
									<a
										href={item.href}
										aria-current={item.id === shownId ? 'page' : undefined}
										class={itemClass(item.id === shownId)}
										onclick={(event) => handleLinkClick(event, item)}
									>
										{@render itemContent(item)}
									</a>
								{:else}
									<button
										type="button"
										aria-current={item.id === shownId ? 'page' : undefined}
										class={itemClass(item.id === shownId)}
										onclick={() => selectSection(item.id)}
									>
										{@render itemContent(item)}
									</button>
								{/if}
							</li>
						{/each}
					</ul>
				</div>
			</nav>
			<div class="min-w-0 max-w-3xl space-y-6">
				{@render children?.()}
			</div>
		</div>
		{#if dirty}
			<div
				class="sticky bottom-0 mt-4 flex flex-wrap items-center justify-between gap-3 rounded-lg border bg-background/95 px-4 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] shadow-sm"
				aria-busy={saving || undefined}
			>
				<p class="min-w-0 text-sm text-muted-foreground">{unsavedLabel}</p>
				<div class="ms-auto flex flex-wrap items-center gap-2">
					<Button
						variant="outline"
						class="min-h-11 @md:min-h-8"
						disabled={saving}
						onclick={() => onDiscard?.()}
					>
						{discardLabel}
					</Button>
					<Button class="min-h-11 @md:min-h-8" disabled={saving} onclick={() => onSave?.()}>
						{#if saving}
							<Spinner class="size-4 motion-reduce:animate-none" aria-hidden="true" />
						{/if}
						{saveLabel}
					</Button>
				</div>
			</div>
		{/if}
	</PageFrame>
</div>

<AlertDialog.Root bind:open={leaveOpen}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>{leaveTitle}</AlertDialog.Title>
			<AlertDialog.Description>{leaveDescription}</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel variant="outline">{stayLabel}</AlertDialog.Cancel>
			<AlertDialog.Action variant="destructive" onclick={confirmLeave}>{leaveLabel}</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
