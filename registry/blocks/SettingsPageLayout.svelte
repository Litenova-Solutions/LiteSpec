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
	import { Button } from '#lib/components/ui/button/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import * as Select from '#lib/components/ui/select/index.js';
	import { Spinner } from '#lib/components/ui/spinner/index.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		title,
		description = undefined,
		backHref = undefined,
		backLabel = 'Back',
		state = 'ready',
		width = 'default',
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
		mobileNav = 'pills',
		dirty = false,
		saving = false,
		unsavedLabel = 'You have unsaved changes.',
		saveLabel = 'Save changes',
		discardLabel = 'Discard',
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
		width?: 'default' | 'narrow' | 'wide' | undefined;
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
		mobileNav?: 'pills' | 'select' | undefined;
		dirty?: boolean | undefined;
		saving?: boolean | undefined;
		unsavedLabel?: string | undefined;
		saveLabel?: string | undefined;
		discardLabel?: string | undefined;
		onSave?: (() => void) | undefined;
		onDiscard?: (() => void) | undefined;
		children?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const sectionSelectId = `${uid}-settings-section`;

	const selectValue = $derived(
		navItems.some((item) => item.id === activeId) ? (activeId ?? '') : (navItems[0]?.id ?? '')
	);

	$effect(() => {
		const firstItem = navItems[0];
		if (firstItem !== undefined && !navItems.some((item) => item.id === activeId)) {
			activeId = firstItem.id;
		}
	});

	function selectSection(id: string): void {
		activeId = id;
		onSelect?.(id);
	}

	function handleSelectChange(value: string): void {
		selectSection(value);
	}

	const navItemClass = (isActive: boolean): string =>
		cn(
			'flex w-full min-w-0 items-center justify-between gap-2 rounded-lg px-3 py-2 text-left text-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
			isActive
				? 'bg-muted font-medium text-foreground'
				: 'text-muted-foreground hover:bg-muted hover:text-foreground'
		);

	const pillItemClass = (isActive: boolean): string =>
		cn(
			'inline-flex h-8 shrink-0 items-center gap-1.5 rounded-md px-3 text-xs font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
			isActive
				? 'bg-secondary text-secondary-foreground'
				: 'text-muted-foreground hover:bg-muted hover:text-foreground'
		);
</script>

{#snippet navItemContent(item: SettingsNavItem)}
	<span class="flex min-w-0 flex-1 flex-col">
		<span title={item.label} class="truncate">{item.label}</span>
		{#if item.description !== undefined}
			<span class="text-muted-foreground text-xs [overflow-wrap:anywhere]">{item.description}</span>
		{/if}
	</span>
	{#if item.badge !== undefined}
		<span
			class="bg-muted text-muted-foreground shrink-0 rounded-full border px-1.5 py-0.5 text-xs font-medium tabular-nums"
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
		{state}
		{width}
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
			<div class="min-w-0">
				{#if mobileNav === 'select'}
					<div class="flex flex-col gap-1.5 @2xl:hidden">
						<Label for={sectionSelectId}>{navLabel}</Label>
						<Select.Root type="single" value={selectValue} onValueChange={handleSelectChange}>
							<Select.Trigger id={sectionSelectId} class="w-full">
								<Select.Value />
							</Select.Trigger>
							<Select.Content>
								{#each navItems as item (item.id)}
									<Select.Item value={item.id} label={item.label} />
								{/each}
							</Select.Content>
						</Select.Root>
					</div>
				{:else}
					<nav aria-label={navLabel} class="@2xl:hidden">
						<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
						<div
							class="flex gap-1 overflow-x-auto overflow-y-hidden pb-1"
							role="region"
							aria-label={navLabel}
							tabindex="0"
						>
							{#each navItems as item (item.id)}
								{#if item.href !== undefined}
									<a
										href={item.href}
										aria-current={item.id === activeId ? 'page' : undefined}
										class={pillItemClass(item.id === activeId)}
										onclick={() => selectSection(item.id)}
									>
										<span title={item.label} class="whitespace-nowrap">{item.label}</span>
										{#if item.badge !== undefined}
											<span
												class="bg-muted text-muted-foreground shrink-0 rounded-full border px-1.5 py-0.5 text-xs font-medium tabular-nums"
												>{item.badge}</span
											>
										{/if}
									</a>
								{:else}
									<button
										type="button"
										aria-current={item.id === activeId ? 'page' : undefined}
										class={pillItemClass(item.id === activeId)}
										onclick={() => selectSection(item.id)}
									>
										<span title={item.label} class="whitespace-nowrap">{item.label}</span>
										{#if item.badge !== undefined}
											<span
												class="bg-muted text-muted-foreground shrink-0 rounded-full border px-1.5 py-0.5 text-xs font-medium tabular-nums"
												>{item.badge}</span
											>
										{/if}
									</button>
								{/if}
							{/each}
						</div>
					</nav>
				{/if}
				<nav aria-label={navLabel} class="hidden @2xl:sticky @2xl:top-16 @2xl:block">
					<ul class="space-y-1">
						{#each navItems as item (item.id)}
							<li>
								{#if item.href !== undefined}
									<a
										href={item.href}
										aria-current={item.id === activeId ? 'page' : undefined}
										class={navItemClass(item.id === activeId)}
										onclick={() => selectSection(item.id)}
									>
										{@render navItemContent(item)}
									</a>
								{:else}
									<button
										type="button"
										aria-current={item.id === activeId ? 'page' : undefined}
										class={navItemClass(item.id === activeId)}
										onclick={() => selectSection(item.id)}
									>
										{@render navItemContent(item)}
									</button>
								{/if}
							</li>
						{/each}
					</ul>
				</nav>
			</div>
			<div class="min-w-0 max-w-3xl space-y-6">
				{@render children?.()}
			</div>
		</div>
		{#if dirty}
			<div
				class="sticky bottom-0 flex flex-wrap items-center justify-between gap-3 rounded-lg border bg-background/95 px-4 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] shadow-sm mt-4"
				aria-busy={saving || undefined}
			>
				<p class="text-muted-foreground min-w-0 text-sm">{unsavedLabel}</p>
				<div class="ml-auto flex flex-wrap items-center gap-2">
					<Button variant="outline" disabled={saving} onclick={() => onDiscard?.()}>
						{discardLabel}
					</Button>
					<Button disabled={saving} onclick={() => onSave?.()}>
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
