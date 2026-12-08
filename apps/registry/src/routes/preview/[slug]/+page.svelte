<script lang="ts">
	import { page } from '$app/state';
	import { mode, setMode } from 'mode-watcher';
	import { onMount, untrack, type Component } from 'svelte';
	import type { PageProps } from './$types';

	type DemoComponent = Component<{ stress?: boolean; locale?: string }>;

	let { data }: PageProps = $props();

	const theme = $derived(page.url.searchParams.get('theme') === 'dark' ? 'dark' : 'light');
	const stress = $derived(page.url.searchParams.get('stress') === '1');
	const locale = $derived(page.url.searchParams.get('locale') === 'nl' ? 'nl' : 'en');

	$effect(() => {
		const target = theme;
		untrack(() => {
			if (mode.current !== target) {
				setMode(target);
			}
			document.documentElement.classList.toggle('dark', target === 'dark');
			document.documentElement.lang = locale;
		});
	});

	let Demo = $state<DemoComponent | undefined>(undefined);

	onMount(async () => {
		const { demoBySlug } = await import('#lib/demos/index.js');
		Demo = demoBySlug[data.slug];
	});

	const fullBleedSlugs = new Set([
		'litespec-shell-sidebar',
		'litespec-shell-topbar',
		'litespec-shell-auth',
		'litespec-page-frame'
	]);
	const isFullBleed = $derived(fullBleedSlugs.has(data.slug));
	const wrapperClass = $derived(
		isFullBleed
			? 'min-h-screen bg-background text-foreground'
			: 'min-h-screen bg-background p-4 text-foreground sm:p-6'
	);
</script>

<svelte:head>
	<title>{data.title} Preview</title>
</svelte:head>

<div class={wrapperClass}>
	{#if Demo}
		<Demo {stress} {locale} />
	{:else}
		<p class="text-sm text-muted-foreground">Loading preview...</p>
	{/if}
</div>
