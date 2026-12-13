<script lang="ts">
	import LandingPage, { type LandingPageLabels, type LandingState } from '#blocks/LandingPage.svelte';
	import type { TemplateCommand } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const labels = $derived<LandingPageLabels>({
		title: stress ? 'Riverside Community Library and Reading Rooms, Branch Network' : 'Library',
		lead: stress
			? 'Borrow books, reserve copies at any branch, and see your loans and holds in one place once you sign in to your account.'
			: 'Borrow books, and see your loans and holds in one place once you sign in.',
		states: {
			error: { title: 'The library could not be loaded', description: 'Reload the page to try again.' }
		}
	});

	let status = $state('');
	const commands = $derived<TemplateCommand[]>([
		{ id: 'library-app.sign-in', label: 'Sign in to your loans', primary: true, onclick: () => (status = 'Opened sign in.') },
		{ id: 'library-app.catalogue', label: 'Browse the catalogue', onclick: () => (status = 'Opened the catalogue.') }
	]);

	const states: readonly LandingState[] = ['ready', 'error'];
	let chosen = $state<LandingState>('ready');
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
		{#each states as token (token)}
			<Button size="sm" variant={chosen === token ? 'default' : 'outline'} aria-pressed={chosen === token} onclick={() => (chosen = token)}>{token}</Button>
		{/each}
	</div>
	<LandingPage {labels} {commands} state={chosen} />
	{#if status !== ''}
		<p class="text-sm" role="status">{status}</p>
	{/if}
</div>
