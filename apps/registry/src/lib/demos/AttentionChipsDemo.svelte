<script lang="ts">
	import AttentionChips from '#blocks/AttentionChips.svelte';
	import type { AttentionChipItem } from '#blocks/AttentionChips.svelte';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const items: AttentionChipItem[] = $derived(
		stress
			? [
					{ id: 'syncs', label: 'Failed synchronisations that need a retry', countText: formatCountText(locale, 1204), href: '#demo', tone: 'destructive' },
					{ id: 'approvals', label: 'Pending approvals', countText: formatCountText(locale, 12), href: '#demo', tone: 'caution' },
					{ id: 'mentions', label: 'New mentions', countText: formatCountText(locale, 5), href: '#demo', tone: 'info' },
					{ id: 'invites', label: 'Open invitations', countText: formatCountText(locale, 3), href: '#demo', tone: 'neutral' }
				]
			: [
					{ id: 'syncs', label: 'Failed syncs', countText: formatCountText(locale, 3), href: '#demo', tone: 'destructive' },
					{ id: 'approvals', label: 'Pending approvals', countText: formatCountText(locale, 12), href: '#demo', tone: 'caution' },
					{ id: 'mentions', label: 'New mentions', countText: formatCountText(locale, 5), href: '#demo', tone: 'info' }
				]
	);
</script>

<AttentionChips {items} action={{ label: 'View all', href: '#demo' }} />
