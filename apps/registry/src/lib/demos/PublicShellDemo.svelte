<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import PublicShell, { type PublicShellLabels, type PublicShellNavItem } from '#blocks/PublicShell.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	// One shell at a time keeps one main landmark on the page. The controls change its width and its navigation.
	let withNav = $state(true);
	let maxWidth = $state<'frame' | 'form-body'>('frame');
	let embedded = $state(false);

	const english = {
		labels: { skip: 'Skip to main content', nav: 'Catalog sections', footer: 'Legal' } satisfies PublicShellLabels,
		nav: ['Catalog', 'Opening hours', 'My loans', 'Events'],
		search: 'Search the catalog',
		footer: ['Privacy', 'Accessibility', 'Terms of use'],
		withNav: 'With navigation',
		withoutNav: 'Without navigation',
		frame: 'Frame width',
		formBody: 'Form width',
		body: 'Search the regional archive, reserve a copy and see your loans.',
		banner: 'Sandbox preview: changes are not saved.',
		embedded: 'Embedded',
		fullShell: 'Full shell'
	};

	const dutch = {
		labels: { skip: 'Naar de hoofdinhoud', nav: 'Catalogusonderdelen', footer: 'Juridisch' } satisfies PublicShellLabels,
		nav: ['Catalogus', 'Openingstijden', 'Mijn leningen', 'Evenementen'],
		search: 'Zoek in de catalogus',
		footer: ['Privacy', 'Toegankelijkheid', 'Gebruiksvoorwaarden'],
		withNav: 'Met navigatie',
		withoutNav: 'Zonder navigatie',
		frame: 'Breedte kader',
		formBody: 'Breedte formulier',
		body: 'Zoek in het regionaal archief, reserveer een exemplaar en bekijk uw leningen.',
		banner: 'Testomgeving: wijzigingen worden niet bewaard.',
		embedded: 'Ingesloten',
		fullShell: 'Volledige schaal'
	};

	const text = $derived(locale === 'nl' ? dutch : english);

	const nav = $derived<PublicShellNavItem[]>(
		text.nav.map((label, index) => ({
			href: ['/catalog', '/hours', '/loans', '/events'][index] ?? '/',
			label,
			current: index === 0
		}))
	);

	const brandName = $derived(
		stress
			? 'Regional Archive and Local History Library Network of the Eastern Districts'
			: 'Central Library'
	);
</script>

<div class="space-y-4">
	<div class="flex flex-wrap gap-2">
		<Button variant={withNav ? 'default' : 'outline'} size="sm" class="min-h-11 @md:min-h-8" onclick={() => (withNav = true)}>{text.withNav}</Button>
		<Button variant={withNav ? 'outline' : 'default'} size="sm" class="min-h-11 @md:min-h-8" onclick={() => (withNav = false)}>{text.withoutNav}</Button>
		<Button variant={maxWidth === 'frame' ? 'default' : 'outline'} size="sm" class="min-h-11 @md:min-h-8" onclick={() => (maxWidth = 'frame')}>{text.frame}</Button>
		<Button variant={maxWidth === 'form-body' ? 'default' : 'outline'} size="sm" class="min-h-11 @md:min-h-8" onclick={() => (maxWidth = 'form-body')}>{text.formBody}</Button>
		<Button variant={embedded ? 'default' : 'outline'} size="sm" class="min-h-11 @md:min-h-8" onclick={() => (embedded = true)}>{text.embedded}</Button>
		<Button variant={embedded ? 'outline' : 'default'} size="sm" class="min-h-11 @md:min-h-8" onclick={() => (embedded = false)}>{text.fullShell}</Button>
	</div>

	<PublicShell labels={text.labels} nav={withNav ? nav : []} {maxWidth} {embedded}>
		{#snippet brand()}
			<span class="truncate">{brandName}</span>
		{/snippet}
		{#snippet actions()}
			<Button variant="ghost" size="sm" class="min-h-11 @md:min-h-8">{text.search}</Button>
		{/snippet}
		{#snippet banner()}
			<span>{text.banner}</span>
		{/snippet}
		{#snippet locale()}
			<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- the demo has no routes -->
			<a href="#en" hreflang="en" class="underline-offset-4 hover:underline">English</a>
			<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- the demo has no routes -->
			<a href="#nl" hreflang="nl" class="underline-offset-4 hover:underline">Nederlands</a>
		{/snippet}
		{#snippet footer()}
			<ul class="flex flex-wrap gap-x-4 gap-y-2">
				{#each text.footer as link (link)}
					<li>
						<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- the demo has no routes -->
						<a href="#legal" class="underline-offset-4 hover:underline">{link}</a>
					</li>
				{/each}
			</ul>
		{/snippet}
		<p class="text-base">{text.body}</p>
	</PublicShell>
</div>
