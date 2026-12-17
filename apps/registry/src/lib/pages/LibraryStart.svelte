<script lang="ts">
	import LandingPage, { type LandingPageLabels, type LandingState } from '#blocks/LandingPage.svelte';
	import type { TemplateCommand } from '#blocks/template-helpers.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The landing page of the library app: one next job, which is signing in to reach the loans.
	const labels: LandingPageLabels = {
		title: 'Library',
		lead: 'Borrow books, and see your loans and holds in one place once you sign in.',
		states: {
			error: {
				title: 'The library could not be loaded',
				description: 'Reload the page to try again.'
			}
		}
	};

	const commands: TemplateCommand[] = [
		{ id: 'library-app.sign-in', label: 'Sign in to your loans', href: '#sign-in', primary: true },
		{ id: 'library-app.catalogue', label: 'Browse the catalogue', href: '#catalogue' }
	];

	const state: LandingState = $derived(stateProp === 'error' ? 'error' : 'ready');
</script>

<LandingPage {labels} {commands} {state} />
