<script lang="ts">
	import AppShell from '#blocks/AppShell.svelte';
	import type { AppNavigation } from '#blocks/AppShell.svelte';
	import type { ShellCrumb } from '#blocks/AppShell.svelte';
	import { page } from '$app/state';
	import { mode, setMode } from 'mode-watcher';
	import { untrack } from 'svelte';
	import CustomExpenseOverview from './CustomExpenseOverview.svelte';
	import DetailExpense from './DetailExpense.svelte';
	import ClaimwickSettings from './ClaimwickSettings.svelte';
	import ExpenseSubmitted from './ExpenseSubmitted.svelte';
	import LibrarySignIn from './LibrarySignIn.svelte';
	import LibraryStart from './LibraryStart.svelte';
	import ExpenseDecision from './ExpenseDecision.svelte';
	import NewExpense from './NewExpense.svelte';
	import PlaceHold from './PlaceHold.svelte';
	import HomeExpenses from './HomeExpenses.svelte';
	import ListExpenses from './ListExpenses.svelte';
	import ClaimwickImport from './ClaimwickImport.svelte';
	import ClaimwickReconciliation from './ClaimwickReconciliation.svelte';
	import ClaimwickReport from './ClaimwickReport.svelte';
	import ClaimwickSpendReport from './ClaimwickSpendReport.svelte';
	import GalleryControls from './GalleryControls.svelte';
	import { galleryEntryOf, galleryStateOf, galleryThemeOf, type GalleryArchetype, type GalleryEntry, type GalleryState } from './gallery.js';
	import type { Component } from 'svelte';

	// The page an archetype draws unless its entry names another by slug. A page template adds its page here with its entry in gallery.ts.
	const pages: Record<GalleryArchetype, Component<{ state?: GalleryState }>> = {
		auth: LibrarySignIn,
		landing: LibraryStart,
		outcome: ExpenseSubmitted,
		settings: ClaimwickSettings,
		custom: CustomExpenseOverview,
		detail: DetailExpense,
		form: NewExpense,
		workbench: ExpenseDecision,
		home: HomeExpenses,
		list: ListExpenses,
		report: ClaimwickReport,
		wizard: PlaceHold
	};

	// A second page of an archetype, by the slug of its entry.
	const pageBySlug: Record<string, Component<{ state?: GalleryState }>> = {
		'claimwick-import': ClaimwickImport,
		'claimwick-reconciliation': ClaimwickReconciliation,
		'claimwick-spend-report': ClaimwickSpendReport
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

	// Each product's navigation, with hash links so the static gallery never
	// navigates away from its own page.
	const claimwickNavigation: AppNavigation = {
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
				items: [
					{ href: '#report', label: 'Report' },
					{ href: '#statements', label: 'Statements' }
				]
			}
		],
		footerItems: [{ href: '#settings', label: 'Settings' }]
	};

	const libraryNavigation: AppNavigation = {
		groups: [
			{
				label: 'Reading',
				items: [
					{ href: '#loans', label: 'Loans' },
					{ href: '#place-hold', label: 'Place a hold' }
				]
			},
			{
				label: 'Librarian',
				items: [{ href: '#shelf-check', label: 'Shelf check' }]
			}
		]
	};

	const products = {
		claimwick: { navigation: claimwickNavigation, brandName: 'Claimwick', homeHref: '#home', homeLabel: 'Home' },
		library: { navigation: libraryNavigation, brandName: 'Library', homeHref: '#loans', homeLabel: 'Loans' }
	} as const;

	// The home crumb, then the page's own trail; the last crumb is the current page and links nowhere.
	function crumbsOf(entry: GalleryEntry): ShellCrumb[] {
		const product = products[entry.product];
		const labels = [product.homeLabel, ...entry.trail];
		return labels.map((label, index) =>
			index === labels.length - 1 ? { label } : { label, href: index === 0 ? product.homeHref : undefined }
		);
	}
</script>

<svelte:head>
	<title>{entry?.title ?? 'Pages'} - Pages gallery</title>
</svelte:head>

{#if showControls}
	<GalleryControls state={pageState} states={entry?.states ?? []} {theme} />
{/if}

{#if entry !== undefined}
	{@const product = products[entry.product]}
	<AppShell
		navigation={product.navigation}
		breadcrumbs={crumbsOf(entry)}
		brandName={product.brandName}
		brandHref={product.homeHref}
		currentPath={entry.current}
	>
		{@const Page = pageBySlug[entry.slug] ?? pages[entry.archetype]}
		<!-- A fixture that starts from its state (a wizard at its review step) is drawn again when the state changes. -->
		{#key pageState}
			<Page state={pageState} />
		{/key}
	</AppShell>
{/if}
