<script lang="ts">
	import { resolve } from '$app/paths';
	import { resetMode } from 'mode-watcher';
	import { onMount, tick } from 'svelte';
	import ArrowUpRight from '@lucide/svelte/icons/arrow-up-right';
	import Check from '@lucide/svelte/icons/check';
	import Copy from '@lucide/svelte/icons/copy';
	import Monitor from '@lucide/svelte/icons/monitor';
	import Moon from '@lucide/svelte/icons/moon';
	import Search from '@lucide/svelte/icons/search';
	import Smartphone from '@lucide/svelte/icons/smartphone';
	import Sun from '@lucide/svelte/icons/sun';
	import Tablet from '@lucide/svelte/icons/tablet';
	import { Input } from '#lib/components/ui/input/index.js';
	import type { PreviewLocale, PreviewTheme, PreviewViewport } from '#lib/catalog.js';
	import type { PageProps } from './$types';

	let { data }: PageProps = $props();

	function joinClasses(...parts: (string | false | undefined)[]): string {
		return parts.filter(Boolean).join(' ');
	}

	// Preview frames set an explicit theme through the mode watcher. Restoring
	// the system preference here keeps the catalog from inheriting the last
	// preview theme stored for this origin.
	onMount(() => {
		resetMode();
	});

	let viewport = $state<PreviewViewport>('full');
	let theme = $state<PreviewTheme>('light');
	let locale = $state<PreviewLocale>('en');
	let stress = $state(false);

	let query = $state('');
	let category = $state<string>('all');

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

	// Items shown in the sidebar for one category, narrowed by the search text.
	function sidebarItems(categoryId: string) {
		const needle = query.trim().toLowerCase();
		return data.items.filter((item) => {
			if (item.category !== categoryId) return false;
			if (needle === '') return true;
			return `${item.name} ${item.title} ${item.description}`.toLowerCase().includes(needle);
		});
	}

	async function jumpToBlock(slug: string): Promise<void> {
		category = 'all';
		query = '';
		await tick();
		document.getElementById(`block-${slug}`)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
	}

	function previewSrcOf(slug: string): string {
		const params = new URLSearchParams({
			theme,
			stress: stress ? '1' : '0',
			locale
		});
		if (viewport !== 'full') params.set('width', viewport);
		return `${resolve('/preview/[slug]', { slug })}?${params.toString()}`;
	}

	function viewportWidth(): string {
		if (viewport === 'tablet') return '768px';
		if (viewport === 'phone') return '390px';
		return '100%';
	}

	// Viewport-shaped blocks fill their frame; the preview page reports the
	// same fixed height for them. Every other frame starts at a short
	// placeholder height and grows or shrinks to the height the preview
	// reports through postMessage.
	const viewportShapedSlugs = new Set([
		'litespec-shell-sidebar',
		'litespec-shell-topbar',
		'litespec-shell-auth',
		'litespec-companion-sheet',
		'litespec-detail-drawer',
		'litespec-command-palette'
	]);

	let frameHeights = $state<Record<string, number>>({});

	function frameHeight(slug: string): number {
		return frameHeights[slug] ?? (viewportShapedSlugs.has(slug) ? 640 : 300);
	}

	onMount(() => {
		function onMessage(event: MessageEvent): void {
			const message: { type?: unknown; slug?: unknown; height?: unknown } | null = event.data;
			if (message === null || typeof message !== 'object') return;
			if (message.type !== 'litespec-preview-height') return;
			if (typeof message.slug !== 'string' || typeof message.height !== 'number') return;
			if (!data.items.some((item) => item.name === message.slug)) return;
			const height = Math.min(920, Math.max(140, Math.round(message.height)));
			if (frameHeights[message.slug] !== height) {
				frameHeights[message.slug] = height;
			}
		}
		window.addEventListener('message', onMessage);
		return () => window.removeEventListener('message', onMessage);
	});

	interface CopyFeedback {
		key: string;
		text: string;
		isError: boolean;
	}

	let copiedKey = $state<string | null>(null);
	let copyFeedback = $state<CopyFeedback | null>(null);
	let copyTimer: ReturnType<typeof setTimeout> | undefined = undefined;

	async function copyText(key: string, text: string): Promise<void> {
		let copied = false;
		try {
			await navigator.clipboard.writeText(text);
			copied = true;
		} catch {
			copied = false;
		}
		if (!copied) {
			// Fallback for contexts without the clipboard API: copy through a
			// temporary textarea before reporting a failure.
			try {
				const textarea = document.createElement('textarea');
				textarea.value = text;
				textarea.setAttribute('readonly', '');
				textarea.style.position = 'fixed';
				textarea.style.opacity = '0';
				document.body.appendChild(textarea);
				textarea.select();
				copied = document.execCommand('copy');
				document.body.removeChild(textarea);
			} catch {
				copied = false;
			}
		}
		clearTimeout(copyTimer);
		if (copied) {
			copiedKey = key;
			copyFeedback = { key, text: 'Command copied to the clipboard.', isError: false };
			copyTimer = setTimeout(() => {
				if (copiedKey === key) copiedKey = null;
				if (copyFeedback?.key === key) copyFeedback = null;
			}, 3000);
		} else {
			copiedKey = null;
			copyFeedback = {
				key,
				text: 'Copying failed. Select the command text and copy it manually.',
				isError: true
			};
		}
	}

	function toggleClass(active: boolean): string {
		return joinClasses(
			'inline-flex h-8 items-center gap-1.5 rounded-md border border-transparent px-2.5 text-xs font-medium text-muted-foreground hover:text-foreground',
			active && 'border-border bg-secondary text-secondary-foreground hover:text-secondary-foreground'
		);
	}
</script>

<svelte:head>
	<title>LiteSpec UI Registry Preview</title>
</svelte:head>

<p class="sr-only" aria-live="polite">{copyFeedback?.text ?? ''}</p>

<div class="lg:grid lg:grid-cols-[16rem_minmax(0,1fr)] lg:items-start">
	<aside
		class="border-b bg-background px-4 py-4 sm:px-6 lg:sticky lg:top-0 lg:max-h-screen lg:overflow-y-auto lg:border-e lg:border-b-0"
		aria-label="Catalog navigation"
	>
		<div class="space-y-4">
			<div>
				<h1 class="text-base font-semibold tracking-tight">LiteSpec UI Registry Preview</h1>
				<p class="mt-1 text-xs text-muted-foreground">
					Showing {filtered.length} of {data.total} blocks.
				</p>
			</div>
			<div class="relative">
				<Search
					class="pointer-events-none absolute top-1/2 start-2.5 size-4 -translate-y-1/2 text-muted-foreground"
					aria-hidden="true"
				/>
				<Input
					type="search"
					bind:value={query}
					placeholder="Search blocks"
					aria-label="Search blocks"
					class="ps-9"
				/>
			</div>
			<nav aria-label="Blocks by category" class="space-y-4">
				<div>
					<button
						type="button"
						aria-pressed={category === 'all'}
						class={joinClasses(
							'flex w-full items-center justify-between rounded-md px-2 py-1.5 text-start text-sm font-medium',
							category === 'all' ? 'bg-secondary text-secondary-foreground' : 'hover:bg-muted'
						)}
						onclick={() => (category = 'all')}
					>
						<span>All blocks</span>
						<span class="text-xs text-muted-foreground">{categoryCounts.get('all') ?? 0}</span>
					</button>
				</div>
				{#each data.categories as cat (cat.id)}
					<div>
						<button
							type="button"
							aria-pressed={category === cat.id}
							class={joinClasses(
								'flex w-full items-center justify-between rounded-md px-2 py-1.5 text-start text-sm font-medium',
								category === cat.id ? 'bg-secondary text-secondary-foreground' : 'hover:bg-muted'
							)}
							onclick={() => (category = category === cat.id ? 'all' : cat.id)}
						>
							<span>{cat.label}</span>
							<span class="text-xs text-muted-foreground">{categoryCounts.get(cat.id) ?? 0}</span>
						</button>
						<ul class="mt-1 flex gap-1 overflow-x-auto pb-1 lg:flex-col lg:overflow-visible lg:pb-0">
							{#each sidebarItems(cat.id) as item (item.name)}
								<li class="shrink-0">
									<a
										href={`#block-${item.name}`}
										class="block rounded-md px-2 py-1 text-sm whitespace-nowrap text-muted-foreground hover:bg-muted hover:text-foreground lg:whitespace-normal"
										onclick={(event) => {
											event.preventDefault();
											void jumpToBlock(item.name);
										}}
									>
										{item.title.replace(/^LiteSpec /, '')}
									</a>
								</li>
							{/each}
						</ul>
					</div>
				{/each}
			</nav>
		</div>
	</aside>

	<main class="min-w-0 px-4 py-4 sm:px-6 sm:py-6">
		<div class="space-y-6">
			<header class="space-y-1 border-b pb-4">
				<p class="max-w-3xl text-sm text-muted-foreground">
					Live showcase for every registered block. Use the sidebar to jump to a block, set the preview
					width, theme, content, and language once for the whole page, then open any preview on its own
					page.
				</p>
			</header>

			<div
				class="sticky top-0 z-20 flex flex-wrap items-center gap-x-4 gap-y-2 rounded-lg border bg-background/95 px-3 py-2 backdrop-blur"
				aria-label="Preview controls for all blocks"
			>
				<div class="flex items-center gap-1.5" role="group" aria-label="Viewport width">
					<span class="text-xs font-medium text-muted-foreground">Viewport</span>
					<button
						type="button"
						aria-pressed={viewport === 'full'}
						class={toggleClass(viewport === 'full')}
						onclick={() => (viewport = 'full')}
					>
						<Monitor class="size-3.5" aria-hidden="true" /> Desktop (Full)
					</button>
					<button
						type="button"
						aria-pressed={viewport === 'tablet'}
						class={toggleClass(viewport === 'tablet')}
						onclick={() => (viewport = 'tablet')}
					>
						<Tablet class="size-3.5" aria-hidden="true" /> Tablet (768px)
					</button>
					<button
						type="button"
						aria-pressed={viewport === 'phone'}
						class={toggleClass(viewport === 'phone')}
						onclick={() => (viewport = 'phone')}
					>
						<Smartphone class="size-3.5" aria-hidden="true" /> Phone (390px)
					</button>
				</div>
				<div class="flex items-center gap-1.5" role="group" aria-label="Theme">
					<span class="text-xs font-medium text-muted-foreground">Theme</span>
					<button
						type="button"
						aria-pressed={theme === 'light'}
						class={toggleClass(theme === 'light')}
						onclick={() => (theme = 'light')}
					>
						<Sun class="size-3.5" aria-hidden="true" /> Light
					</button>
					<button
						type="button"
						aria-pressed={theme === 'dark'}
						class={toggleClass(theme === 'dark')}
						onclick={() => (theme = 'dark')}
					>
						<Moon class="size-3.5" aria-hidden="true" /> Dark
					</button>
				</div>
				<div class="flex items-center gap-1.5" role="group" aria-label="Content amount">
					<span class="text-xs font-medium text-muted-foreground">Content</span>
					<button
						type="button"
						aria-pressed={!stress}
						class={toggleClass(!stress)}
						onclick={() => (stress = false)}
					>
						Normal
					</button>
					<button
						type="button"
						aria-pressed={stress}
						class={toggleClass(stress)}
						onclick={() => (stress = true)}
					>
						Stress
					</button>
				</div>
				<div class="flex items-center gap-1.5" role="group" aria-label="Language">
					<span class="text-xs font-medium text-muted-foreground">Language</span>
					<button
						type="button"
						aria-pressed={locale === 'en'}
						class={toggleClass(locale === 'en')}
						onclick={() => (locale = 'en')}
					>
						EN
					</button>
					<button
						type="button"
						aria-pressed={locale === 'nl'}
						class={toggleClass(locale === 'nl')}
						onclick={() => (locale = 'nl')}
					>
						NL
					</button>
				</div>
			</div>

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
				{@const previewSrc = previewSrcOf(item.name)}
				{@const props = item.props}
				<section
					id={`block-${item.name}`}
					aria-labelledby={`title-${item.name}`}
					class="scroll-mt-40 space-y-4 rounded-xl border bg-card p-4 text-card-foreground sm:p-5 lg:scroll-mt-24"
				>
					<header class="flex flex-wrap items-start justify-between gap-3">
						<div class="min-w-0 space-y-1">
							<h2 id={`title-${item.name}`} class="text-base font-semibold tracking-tight">{item.title}</h2>
							<p class="font-mono text-xs text-muted-foreground">{item.name}</p>
						</div>
						<span class="rounded-full bg-secondary px-2 py-0.5 text-xs font-medium text-secondary-foreground">
							{item.categoryLabel}
						</span>
					</header>

					<p class="max-w-3xl text-sm text-muted-foreground">{item.description}</p>

					{#if (item.dependencies?.length ?? 0) > 0 || (item.registryDependencies?.length ?? 0) > 0}
						<p class="text-xs text-muted-foreground">
							{#if (item.dependencies?.length ?? 0) > 0}
								<span class="font-medium text-foreground">Packages:</span>
								{item.dependencies?.join(', ')}
							{/if}
							{#if (item.dependencies?.length ?? 0) > 0 && (item.registryDependencies?.length ?? 0) > 0}
								<span aria-hidden="true">, </span>
							{/if}
							{#if (item.registryDependencies?.length ?? 0) > 0}
								<span class="font-medium text-foreground">Registry dependencies:</span>
								{item.registryDependencies?.join(', ')}
							{/if}
						</p>
					{/if}

					<div class="overflow-x-auto rounded-lg border bg-background">
						<div
							class={joinClasses('overflow-hidden', viewport === 'full' ? 'w-full' : 'mx-auto')}
							style={`width: ${viewportWidth()}`}
						>
							<iframe
								title={`${item.title} preview`}
								src={previewSrc}
								loading="lazy"
								class="block w-full border-0"
								style={`height: ${frameHeight(item.name)}px`}
							></iframe>
						</div>
					</div>

					<div class="flex flex-wrap items-center gap-2">
						<a
							href={previewSrc}
							target="_blank"
							rel="noreferrer"
							class="inline-flex h-8 items-center gap-1.5 rounded-md border border-input bg-background px-2.5 text-xs font-medium hover:bg-muted"
						>
							Open preview <ArrowUpRight class="size-3.5" aria-hidden="true" />
						</a>
						<span class="text-xs text-muted-foreground">
							{viewport === 'full' ? 'Desktop (Full)' : viewport === 'tablet' ? 'Tablet (768px)' : 'Phone (390px)'}
							, {theme === 'light' ? 'Light' : 'Dark'}, {stress ? 'Stress' : 'Normal'}, {locale.toUpperCase()}
						</span>
					</div>

					<details class="rounded-lg border">
						<summary class="cursor-pointer px-3 py-2 text-sm font-medium">Install</summary>
						<div class="space-y-2 border-t px-3 py-3">
							<div class="flex flex-wrap items-center gap-2">
								<span class="w-28 shrink-0 text-xs font-medium text-muted-foreground">LiteSpec CLI</span>
								<code class="min-w-0 flex-1 rounded-md bg-muted px-2.5 py-1.5 font-mono text-xs break-all">{item.litespecCommand}</code>
								<button
									type="button"
									class="inline-flex h-8 shrink-0 items-center gap-1.5 rounded-md border border-input bg-background px-2.5 text-xs font-medium"
									onclick={() => void copyText(`${item.name}-litespec`, item.litespecCommand)}
								>
									{#if copiedKey === `${item.name}-litespec`}
										<Check class="size-3.5" aria-hidden="true" /> Copied
									{:else}
										<Copy class="size-3.5" aria-hidden="true" /> Copy
									{/if}
								</button>
							</div>
							<div class="flex flex-wrap items-center gap-2">
								<span class="w-28 shrink-0 text-xs font-medium text-muted-foreground">shadcn-svelte</span>
								<code class="min-w-0 flex-1 rounded-md bg-muted px-2.5 py-1.5 font-mono text-xs break-all">{item.shadcnCommand}</code>
								<button
									type="button"
									class="inline-flex h-8 shrink-0 items-center gap-1.5 rounded-md border border-input bg-background px-2.5 text-xs font-medium"
									onclick={() => void copyText(`${item.name}-shadcn`, item.shadcnCommand)}
								>
									{#if copiedKey === `${item.name}-shadcn`}
										<Check class="size-3.5" aria-hidden="true" /> Copied
									{:else}
										<Copy class="size-3.5" aria-hidden="true" /> Copy
									{/if}
								</button>
							</div>
							{#if copyFeedback !== null && copyFeedback.key.startsWith(`${item.name}-`)}
								<p class="text-xs" role={copyFeedback.isError ? 'alert' : 'status'}>
									{copyFeedback.text}
								</p>
							{/if}
						</div>
					</details>

					<details class="rounded-lg border">
						<summary class="cursor-pointer px-3 py-2 text-sm font-medium">
							Props ({props.length})
						</summary>
						<div class="overflow-x-auto border-t">
							<table class="w-full table-fixed text-sm">
								<caption class="sr-only">Props of {item.title}</caption>
								<colgroup>
									<col class="w-[26%]" />
									<col class="w-[24%]" />
									<col class="w-[14%]" />
									<col class="w-[36%]" />
								</colgroup>
								<thead>
									<tr class="border-b bg-muted/50 text-start">
										<th scope="col" class="px-3 py-2 font-medium">Name</th>
										<th scope="col" class="px-3 py-2 font-medium">Type</th>
										<th scope="col" class="px-3 py-2 font-medium">Required</th>
										<th scope="col" class="px-3 py-2 font-medium">Description</th>
									</tr>
								</thead>
								<tbody>
									{#each props as propRow (propRow.name)}
										<tr class="border-b last:border-b-0">
											<td class="px-3 py-2 font-mono text-xs font-medium break-all">{propRow.name}</td>
											<td class="px-3 py-2 font-mono text-xs break-all text-muted-foreground">{propRow.type}</td>
											<td class="px-3 py-2">{propRow.required ? 'Required' : 'Optional'}</td>
											<td class="px-3 py-2 text-muted-foreground">{propRow.description}</td>
										</tr>
									{:else}
										<tr>
											<td colspan="4" class="px-3 py-2 text-muted-foreground">No props.</td>
										</tr>
									{/each}
								</tbody>
							</table>
						</div>
					</details>
				</section>
			{/each}
		</div>
	</main>
</div>
