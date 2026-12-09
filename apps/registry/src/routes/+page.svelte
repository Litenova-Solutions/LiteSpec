<script lang="ts">
	import { resolve } from '$app/paths';
	import { resetMode } from 'mode-watcher';
	import { onMount, untrack } from 'svelte';
	import ArrowUpRight from '@lucide/svelte/icons/arrow-up-right';
	import Check from '@lucide/svelte/icons/check';
	import Copy from '@lucide/svelte/icons/copy';
	import Monitor from '@lucide/svelte/icons/monitor';
	import Moon from '@lucide/svelte/icons/moon';
	import Search from '@lucide/svelte/icons/search';
	import Smartphone from '@lucide/svelte/icons/smartphone';
	import Sun from '@lucide/svelte/icons/sun';
	import Tablet from '@lucide/svelte/icons/tablet';
	import Zap from '@lucide/svelte/icons/zap';
	import { Input } from '#lib/components/ui/input/index.js';
	import type { PageProps } from './$types';

	let { data }: PageProps = $props();

	type PreviewViewport = 'full' | 'tablet' | 'phone';
	type PreviewTheme = 'light' | 'dark';

	function joinClasses(...parts: (string | false | undefined)[]): string {
		return parts.filter(Boolean).join(' ');
	}

	function previewSrcOf(slug: string, theme: PreviewTheme, stress: boolean): string {
		const params = new URLSearchParams({ theme, stress: stress ? '1' : '0', locale: 'en' });
		return `${resolve('/preview/[slug]', { slug })}?${params.toString()}`;
	}

	// Preview frames set an explicit theme through the mode watcher. Restoring
	// the system preference here keeps the catalog from inheriting the last
	// preview theme stored for this origin.
	onMount(() => {
		resetMode();
	});

	interface PreviewState {
		viewport: PreviewViewport;
		theme: PreviewTheme;
		stress: boolean;
	}

	const previewState = $state<Record<string, PreviewState>>(
		untrack(() =>
			Object.fromEntries(
				data.items.map((item) => [item.name, { viewport: 'full', theme: 'light', stress: false }])
			)
		)
	);

	let query = $state('');
	let category = $state('all');
	let copiedKey = $state<string | null>(null);
	let copyTimer: ReturnType<typeof setTimeout> | undefined = undefined;

	const filtered = $derived.by(() => {
		const needle = query.trim().toLowerCase();
		return data.items.filter((item) => {
			if (category !== 'all' && item.category !== category) return false;
			if (needle === '') return true;
			const haystack = [
				item.name,
				item.title,
				item.description,
				item.categoryLabel,
				...(item.dependencies ?? []),
				...(item.registryDependencies ?? []),
				item.props.map((prop) => prop.name).join(' ')
			]
				.join(' ')
				.toLowerCase();
			return needle.split(/\s+/).every((token) => haystack.includes(token));
		});
	});

	const categoryCounts = $derived.by(() => {
		const counts = new Map<string, number>([['all', data.items.length]]);
		for (const item of data.items) {
			counts.set(item.category, (counts.get(item.category) ?? 0) + 1);
		}
		return counts;
	});

	const tallSlugs = new Set([
		'litespec-shell-sidebar',
		'litespec-shell-topbar',
		'litespec-shell-auth',
		'litespec-page-frame',
		'litespec-companion-sheet'
	]);

	function viewportWidth(viewport: PreviewViewport): string {
		if (viewport === 'tablet') return '768px';
		if (viewport === 'phone') return '390px';
		return '100%';
	}

	function viewportFrameClass(viewport: PreviewViewport): string {
		return viewport === 'full' ? 'w-full' : 'mx-auto w-full border-x border-border';
	}

	async function copyText(key: string, text: string): Promise<void> {
		try {
			await navigator.clipboard.writeText(text);
			copiedKey = key;
			clearTimeout(copyTimer);
			copyTimer = setTimeout(() => {
				if (copiedKey === key) copiedKey = null;
			}, 2000);
		} catch {
			copiedKey = null;
		}
	}

	function toggleClass(active: boolean): string {
		return joinClasses(
			'inline-flex h-8 items-center gap-1.5 rounded-md border border-input bg-background px-2.5 text-xs font-medium',
			active && 'border-primary bg-primary text-primary-foreground'
		);
	}
</script>

<svelte:head>
	<title>LiteSpec Component Registry</title>
</svelte:head>

<main class="mx-auto w-full max-w-7xl space-y-6 p-4 sm:p-6">
	<header class="space-y-2 border-b pb-4">
		<h1 class="text-2xl font-semibold tracking-tight">LiteSpec Component Registry</h1>
		<p class="max-w-3xl text-sm text-muted-foreground">
			Live showcase for every registered block. Each preview is a real isolated frame render. Switch the frame width, theme, and stress
			content per block, or open the preview on its own page.
		</p>
		<p class="text-xs text-muted-foreground">
			Showing {filtered.length} of {data.total} registered items.
		</p>
	</header>

	<section aria-label="Catalog controls" class="space-y-3">
		<div class="relative max-w-md">
			<Search class="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
			<Input
				type="search"
				bind:value={query}
				placeholder="Search blocks, props, and dependencies"
				aria-label="Search blocks"
				class="pl-9"
			/>
		</div>
		<div class="flex flex-wrap gap-2" role="group" aria-label="Filter by category">
			<button
				type="button"
				aria-pressed={category === 'all'}
				class={toggleClass(category === 'all')}
				onclick={() => (category = 'all')}
			>
				All categories ({categoryCounts.get('all') ?? 0})
			</button>
			{#each data.categories as cat (cat.id)}
				<button
					type="button"
					aria-pressed={category === cat.id}
					class={toggleClass(category === cat.id)}
					onclick={() => (category = cat.id)}
				>
					{cat.label} ({categoryCounts.get(cat.id) ?? 0})
				</button>
			{/each}
		</div>
	</section>

	{#if filtered.length === 0}
		<section class="space-y-3 rounded-lg border border-dashed p-8 text-center">
			<p class="text-sm font-medium">No blocks match the current search and category.</p>
			<p class="text-sm text-muted-foreground">Try a different search term or category.</p>
			<button
				type="button"
				class="inline-flex h-9 items-center rounded-md border border-input bg-background px-3 text-sm font-medium"
				onclick={() => {
					query = '';
					category = 'all';
				}}
			>
				Clear search and filters
			</button>
		</section>
	{/if}

	{#each filtered as item (item.name)}
		{@const state = previewState[item.name]}
		{@const shadcnCommand = item.shadcnCommand}
		{@const litespecCommand = item.litespecCommand}
		{@const previewSrc = previewSrcOf(item.name, state.theme, state.stress)}
		{@const props = item.props}
		<section aria-labelledby={`title-${item.name}`} class="space-y-4 rounded-xl border bg-card p-4 text-card-foreground sm:p-5">
			<header class="flex flex-wrap items-start justify-between gap-3">
				<div class="min-w-0 space-y-1">
					<h2 id={`title-${item.name}`} class="text-base font-semibold tracking-tight">{item.title}</h2>
					<p class="font-mono text-xs text-muted-foreground">{item.name}</p>
				</div>
				<div class="flex flex-wrap gap-1.5">
					<span class="rounded-full bg-secondary px-2 py-0.5 text-xs font-medium text-secondary-foreground">
						{item.categoryLabel}
					</span>
					<span class="rounded-full border px-2 py-0.5 font-mono text-xs text-muted-foreground">{item.type}</span>
				</div>
			</header>

			<p class="max-w-3xl text-sm text-muted-foreground">{item.description}</p>

			{#if (item.dependencies?.length ?? 0) > 0 || (item.registryDependencies?.length ?? 0) > 0}
				<p class="text-xs text-muted-foreground">
					{#if (item.dependencies?.length ?? 0) > 0}
						<span class="font-medium text-foreground">Packages:</span>
						{item.dependencies?.join(', ')}
					{/if}
					{#if (item.dependencies?.length ?? 0) > 0 && (item.registryDependencies?.length ?? 0) > 0}
						<span aria-hidden="true"> · </span>
					{/if}
					{#if (item.registryDependencies?.length ?? 0) > 0}
						<span class="font-medium text-foreground">Registry dependencies:</span>
						{item.registryDependencies?.join(', ')}
					{/if}
				</p>
			{/if}

			<div class="space-y-2">
				<div class="flex flex-wrap items-center gap-2">
					<span class="w-28 shrink-0 text-xs font-medium text-muted-foreground">shadcn-svelte</span>
					<code class="min-w-0 flex-1 rounded-md bg-muted px-2.5 py-1.5 font-mono text-xs break-all">{shadcnCommand}</code>
					<button
						type="button"
						class="inline-flex h-8 shrink-0 items-center gap-1.5 rounded-md border border-input bg-background px-2.5 text-xs font-medium"
						onclick={() => copyText(`${item.name}-shadcn`, shadcnCommand)}
					>
						{#if copiedKey === `${item.name}-shadcn`}
							<Check class="size-3.5" aria-hidden="true" /> Copied
						{:else}
							<Copy class="size-3.5" aria-hidden="true" /> Copy
						{/if}
					</button>
				</div>
				<div class="flex flex-wrap items-center gap-2">
					<span class="w-28 shrink-0 text-xs font-medium text-muted-foreground">LiteSpec CLI</span>
					<code class="min-w-0 flex-1 rounded-md bg-muted px-2.5 py-1.5 font-mono text-xs break-all">{litespecCommand}</code>
					<button
						type="button"
						class="inline-flex h-8 shrink-0 items-center gap-1.5 rounded-md border border-input bg-background px-2.5 text-xs font-medium"
						onclick={() => copyText(`${item.name}-litespec`, litespecCommand)}
					>
						{#if copiedKey === `${item.name}-litespec`}
							<Check class="size-3.5" aria-hidden="true" /> Copied
						{:else}
							<Copy class="size-3.5" aria-hidden="true" /> Copy
						{/if}
					</button>
				</div>
			</div>

			<div class="flex flex-wrap items-center gap-2" role="group" aria-label={`Preview controls for ${item.title}`}>
				<button
					type="button"
					aria-pressed={state.viewport === 'full'}
					class={toggleClass(state.viewport === 'full')}
					onclick={() => (state.viewport = 'full')}
				>
					<Monitor class="size-3.5" aria-hidden="true" /> Desktop (Full)
				</button>
				<button
					type="button"
					aria-pressed={state.viewport === 'tablet'}
					class={toggleClass(state.viewport === 'tablet')}
					onclick={() => (state.viewport = 'tablet')}
				>
					<Tablet class="size-3.5" aria-hidden="true" /> Tablet (768px)
				</button>
				<button
					type="button"
					aria-pressed={state.viewport === 'phone'}
					class={toggleClass(state.viewport === 'phone')}
					onclick={() => (state.viewport = 'phone')}
				>
					<Smartphone class="size-3.5" aria-hidden="true" /> Phone (390px)
				</button>
				<button
					type="button"
					aria-pressed={state.theme === 'light'}
					class={toggleClass(state.theme === 'light')}
					onclick={() => (state.theme = 'light')}
				>
					<Sun class="size-3.5" aria-hidden="true" /> Light
				</button>
				<button
					type="button"
					aria-pressed={state.theme === 'dark'}
					class={toggleClass(state.theme === 'dark')}
					onclick={() => (state.theme = 'dark')}
				>
					<Moon class="size-3.5" aria-hidden="true" /> Dark
				</button>
				<button
					type="button"
					aria-pressed={state.stress}
					class={toggleClass(state.stress)}
					onclick={() => (state.stress = !state.stress)}
				>
					<Zap class="size-3.5" aria-hidden="true" /> Stress
				</button>
				<a
					href={previewSrc}
					target="_blank"
					rel="noreferrer"
					class="ml-auto inline-flex h-8 items-center gap-1.5 rounded-md px-2.5 text-xs font-medium text-muted-foreground hover:text-foreground"
				>
					Open preview <ArrowUpRight class="size-3.5" aria-hidden="true" />
				</a>
			</div>

			<div class="rounded-lg border bg-background">
				<div
					class={joinClasses('overflow-hidden', viewportFrameClass(state.viewport))}
					style={`width: ${viewportWidth(state.viewport)}`}
				>
					<iframe
						title={`${item.title} preview`}
						src={previewSrc}
						loading="lazy"
						class={joinClasses('block w-full border-0', tallSlugs.has(item.name) ? 'h-[640px]' : 'h-[520px]')}
					></iframe>
				</div>
			</div>

			<details class="group">
				<summary class="cursor-pointer text-sm font-medium">
					Props ({props.length})
				</summary>
				<div class="mt-3 overflow-x-auto overflow-y-hidden rounded-lg border">
					<table class="w-full min-w-[560px] text-sm">
						<caption class="sr-only">Props of {item.title}</caption>
						<thead>
							<tr class="border-b bg-muted/50 text-left">
								<th scope="col" class="px-3 py-2 font-medium">Name</th>
								<th scope="col" class="px-3 py-2 font-medium">Type</th>
								<th scope="col" class="px-3 py-2 font-medium">Required</th>
								<th scope="col" class="px-3 py-2 font-medium">Description</th>
							</tr>
						</thead>
						<tbody>
							{#each props as propRow (propRow.name)}
								<tr class="border-b last:border-b-0">
									<td class="px-3 py-2 font-mono text-xs font-medium">{propRow.name}</td>
									<td class="px-3 py-2 font-mono text-xs text-muted-foreground">{propRow.type}</td>
									<td class="px-3 py-2">{propRow.required ? 'Required' : 'Optional'}</td>
									<td class="px-3 py-2 text-muted-foreground">{propRow.description}</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>
			</details>
		</section>
	{/each}
</main>
