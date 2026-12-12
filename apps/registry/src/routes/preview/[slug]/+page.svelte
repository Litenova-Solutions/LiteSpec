<script lang="ts">
	import { page } from '$app/state';
	import { resolve } from '$app/paths';
	import { mode, setMode } from 'mode-watcher';
	import { onMount, untrack, type Component } from 'svelte';
	import { hasDemo, loadDemo, type DemoProps } from '#lib/demos/index.js';
	import type { PageProps } from './$types';

	type DemoComponent = Component<DemoProps>;

	let { data }: PageProps = $props();

	let overrideTheme = $state<'light' | 'dark' | null>(null);
	let overrideStress = $state<boolean | null>(null);
	let overrideLocale = $state<'en' | 'nl' | null>(null);
	const theme = $derived(overrideTheme ?? (page.url.searchParams.get('theme') === 'dark' ? 'dark' : 'light'));
	const stress = $derived(overrideStress ?? (page.url.searchParams.get('stress') === '1'));
	const locale = $derived(overrideLocale ?? (page.url.searchParams.get('locale') === 'nl' ? 'nl' : 'en'));
	// Read on the client only: reading search params during prerendering
	// throws, and the width only narrows the standalone page anyway.
	let widthParam = $state<string | null>(null);

	$effect(() => {
		const target = theme;
		const activeLocale = locale;
		untrack(() => {
			if (mode.current !== target) {
				setMode(target);
			}
			document.documentElement.classList.toggle('dark', target === 'dark');
			document.documentElement.lang = activeLocale;
		});
	});

	let Demo = $state<DemoComponent | undefined>(undefined);
	let loadFailed = $state(false);
	let isStandalone = $state(false);
	let rootEl = $state<HTMLDivElement | null>(null);

	// Shells and overlay blocks are viewport-shaped: they fill the frame
	// instead of sizing to a short content column. The catalog gives these
	// slugs a fixed frame height and the preview reports the same fixed
	// height, so both sides agree without a shared height list here.
	const viewportShapedSlugs = new Set([
		'litespec-shell-sidebar',
		'litespec-shell-topbar',
		'litespec-shell-auth',
		'litespec-companion-sheet',
		'litespec-detail-drawer',
		'litespec-command-palette'
	]);
	const VIEWPORT_SHAPED_HEIGHT = 640;
	const MIN_HEIGHT = 140;
	const MAX_HEIGHT = 920;

	function reportHeight(): void {
		if (typeof window === 'undefined' || window.parent === window) return;
		let height: number;
		if (viewportShapedSlugs.has(data.slug)) {
			height = VIEWPORT_SHAPED_HEIGHT;
		} else if (rootEl !== null) {
			height = rootEl.getBoundingClientRect().height;
		} else {
			return;
		}
		const clamped = Math.min(MAX_HEIGHT, Math.max(MIN_HEIGHT, Math.round(height)));
		window.parent.postMessage(
			{ type: 'litespec-preview-height', slug: data.slug, height: clamped },
			'*'
		);
	}

	onMount(() => {
		isStandalone = window.parent === window;
		widthParam = new URLSearchParams(window.location.search).get('width');
		function handleMessage(event: MessageEvent): void {
			if (window.location.origin !== 'null' && event.origin !== window.location.origin) return;
			const payload: unknown = event.data;
			if (typeof payload !== 'object' || payload === null) return;
			const message: {
				type?: unknown;
				theme?: unknown;
				stress?: unknown;
				locale?: unknown;
			} = payload;
			if (message.type !== 'litespec-preview-state') return;
			if (message.theme === 'light' || message.theme === 'dark') {
				overrideTheme = message.theme;
			}
			if (typeof message.stress === 'boolean') {
				overrideStress = message.stress;
			}
			if (message.locale === 'en' || message.locale === 'nl') {
				overrideLocale = message.locale;
			}
		}
		window.addEventListener('message', handleMessage);
		if (window.parent !== window) {
			window.parent.postMessage({ type: 'litespec-preview-ready', slug: data.slug }, '*');
		}
		if (!hasDemo(data.slug)) {
			loadFailed = true;
			return () => {
				window.removeEventListener('message', handleMessage);
			};
		}
		let cancelled = false;
		loadDemo(data.slug)
			.then((component) => {
				if (cancelled) return;
				if (component === undefined) {
					loadFailed = true;
				} else {
					Demo = component;
				}
			})
			.catch(() => {
				if (!cancelled) loadFailed = true;
			});
		return () => {
			cancelled = true;
			window.removeEventListener('message', handleMessage);
		};
	});

	$effect(() => {
		if (rootEl === null) return;
		const el = rootEl;
		const observer = new ResizeObserver(() => reportHeight());
		observer.observe(el);
		reportHeight();
		return () => observer.disconnect();
	});

	$effect(() => {
		// Re-report after the demo mounts or the theme/stress/locale inputs
		// change the rendered height without resizing the observed root.
		void Demo;
		void theme;
		void stress;
		void locale;
		reportHeight();
	});

	const fullBleedSlugs = new Set([
		'litespec-shell-sidebar',
		'litespec-shell-topbar',
		'litespec-shell-auth',
		'litespec-page-frame',
		'litespec-rich-list-layout',
		'litespec-master-detail-layout',
		'litespec-dashboard-layout',
		'litespec-wizard-page-layout',
		'litespec-detail-page-layout',
		'litespec-settings-page-layout'
	]);
	const isFullBleed = $derived(fullBleedSlugs.has(data.slug));
	const widthStyle = $derived(
		widthParam === 'phone'
			? 'width: 390px;'
			: widthParam === 'tablet'
				? 'width: 768px;'
				: undefined
	);
	const wrapperClass = $derived(
		(isFullBleed
			? 'min-h-screen bg-background text-foreground'
			: 'min-h-screen bg-background p-4 text-foreground sm:p-6') +
			(widthStyle !== undefined ? ' mx-auto' : '')
	);
</script>

<svelte:head>
	<title>{data.title} Preview</title>
</svelte:head>

{#if isStandalone}
	<div class="flex items-center justify-between gap-3 border-b bg-background px-4 py-2 text-foreground">
		<p class="min-w-0 truncate text-sm font-medium">{data.title}</p>
		<a
			href={resolve('/')}
			class="inline-flex min-h-11 shrink-0 items-center text-sm font-medium text-muted-foreground underline-offset-4 hover:text-foreground hover:underline sm:min-h-8"
		>
			Back to catalog
		</a>
	</div>
{/if}

<div bind:this={rootEl} class={wrapperClass} style={widthStyle}>
	{#if Demo}
		<Demo {stress} {locale} />
	{:else if loadFailed}
		<div class="space-y-2" role="alert">
			<p class="text-sm font-medium">No preview is available for this block.</p>
			<p class="text-sm text-muted-foreground">
				The registry entry <span class="font-mono">{data.slug}</span> has no demo in the showcase yet.
			</p>
		</div>
	{:else}
		<p class="text-sm text-muted-foreground">Loading preview...</p>
	{/if}
</div>
