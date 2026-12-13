<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import type { ShellCrumb } from '#blocks/AppShell.svelte';
	import { page } from '$app/state';
	import { mode, setMode } from 'mode-watcher';
	import { untrack } from 'svelte';
	import CustomExpenseOverview from './CustomExpenseOverview.svelte';
	import DetailExpense from './DetailExpense.svelte';
	import NewExpense from './NewExpense.svelte';
	import HomeExpenses from './HomeExpenses.svelte';
	import ListExpenses from './ListExpenses.svelte';
	import GalleryControls from './GalleryControls.svelte';
	import { galleryEntryOf, galleryStateOf, galleryThemeOf, type GalleryArchetype, type GalleryState } from './gallery.js';
	import type { Component } from 'svelte';

	// One page per archetype. A page template adds its page here with its entry in gallery.ts.
	const pages: Record<GalleryArchetype, Component<{ state?: GalleryState }>> = {
		custom: CustomExpenseOverview,
		detail: DetailExpense,
		form: NewExpense,
		home: HomeExpenses,
		list: ListExpenses
	};

	const entry = $derived(galleryEntryOf(page.params.slug ?? ''));
	// Prerendering forbids reading the query, so the page draws its defaults on the server
	// and takes state, theme and controls from the address once it runs in the browser.
	let query = $state<URLSearchParams>(new URLSearchParams());
	$effect(() => {
		query = new URLSearchParams(page.url.search);
	});

	const pageState = $derived(entry === undefined ? 'ready' : galleryStateOf(query.get('state'), entry));
	const theme = $derived(galleryThemeOf(query.get('theme')));
	const showControls = $derived(query.get('controls') !== '0');

	// Writing the mode inside the effect would re-run it, so the write is untracked.
	$effect(() => {
		const target = theme;
		untrack(() => {
			if (mode.current !== target) setMode(target);
		});
	});

	// The Claimwick navigation, with hash links so the static gallery never
	// navigates away from its own page.
	const navigation: AppNavigation = {
		groups: [
			{
				label: 'Expenses',
				items: [
					{ href: '#home', label: 'Home' },
					{ href: '#expenses', label: 'Expenses' },
					{ href: '#new-expense', label: 'New expense' }
				]
			},
			{
				label: 'Finance audit',
				items: [{ href: '#report', label: 'Report' }]
			}
		],
		footerItems: [{ href: '#settings', label: 'Settings' }]
	};

	const breadcrumbs: ShellCrumb[] = [{ label: 'Home', href: '#home' }, { label: 'Expenses' }];
</script>

<svelte:head>
	<title>{entry?.title ?? 'Pages'} - Pages gallery</title>
</svelte:head>

{#if showControls}
	<GalleryControls state={pageState} states={entry?.states ?? []} {theme} />
{/if}

{#if entry !== undefined}
	<AppShell
		{navigation}
		{breadcrumbs}
		brandName="Claimwick"
		brandHref="#home"
		currentPath="#expenses"
	>
		{@const Page = pages[entry.archetype]}
		<Page state={pageState} />
	</AppShell>
{/if}
