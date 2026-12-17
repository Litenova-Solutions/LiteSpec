<script lang="ts">
	import { resolve } from '$app/paths';
	import { buttonVariants } from '#lib/components/ui/button/index.js';
	import { GALLERY_THEMES, type GalleryState, type GalleryTheme } from './gallery.js';

	// The controls sit outside the shell and the composition. A golden run
	// hides them with ?controls=0.
	let { state, states, theme }: { state: GalleryState; states: readonly GalleryState[]; theme: GalleryTheme } = $props();

	const stateLabel = (value: GalleryState): string => {
		const words = value.replace('-', ' ');
		return words.charAt(0).toUpperCase() + words.slice(1);
	};
	const themeLabels: Record<GalleryTheme, string> = { light: 'Light', dark: 'Dark' };
</script>

<nav aria-label="Gallery controls" class="flex flex-wrap items-center gap-tight border-b p-tight">
	<a class={buttonVariants({ variant: 'ghost', size: 'sm' })} href={resolve('/pages')}>All pages</a>
	<span class="text-sm font-medium">State</span>
	{#each states as value (value)}
		<a
			class={buttonVariants({ variant: value === state ? 'default' : 'outline', size: 'sm' })}
			href={`?state=${value}&theme=${theme}`}
			aria-current={value === state ? 'true' : undefined}
		>
			{stateLabel(value)}
		</a>
	{/each}
	<span class="text-sm font-medium">Theme</span>
	{#each GALLERY_THEMES as value (value)}
		<a
			class={buttonVariants({ variant: value === theme ? 'default' : 'outline', size: 'sm' })}
			href={`?state=${state}&theme=${value}`}
			aria-current={value === theme ? 'true' : undefined}
		>
			{themeLabels[value]}
		</a>
	{/each}
</nav>
