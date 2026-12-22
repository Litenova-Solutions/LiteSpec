<script lang="ts">
	import {
		WCAG_THRESHOLDS,
		checkThemePairs,
		suggestAdjustedForeground,
		type ThemePair
	} from '#blocks/theme-contrast-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import type { DemoProps } from './types.js';

	let { locale = 'en' }: DemoProps = $props();

	const english = {
		primary: 'Primary',
		primaryForeground: 'Primary foreground',
		background: 'Background',
		foreground: 'Foreground',
		mutedForeground: 'Muted foreground',
		pass: 'Passes',
		fail: 'Fails',
		needs: 'needs',
		suggest: 'Suggest a passing color',
		none: 'No black or white reaches this ratio.',
		legend: 'Each pair is checked against the WCAG 2.2 minimum of its role.'
	};

	const dutch = {
		primary: 'Primair',
		primaryForeground: 'Primaire voorgrond',
		background: 'Achtergrond',
		foreground: 'Voorgrond',
		mutedForeground: 'Gedempte voorgrond',
		pass: 'Voldoet',
		fail: 'Voldoet niet',
		needs: 'vereist',
		suggest: 'Stel een voldoende kleur voor',
		none: 'Geen zwart of wit haalt deze verhouding.',
		legend: 'Elk paar wordt gecontroleerd op het WCAG 2.2-minimum van zijn rol.'
	};

	const copy = $derived(locale.startsWith('nl') ? dutch : english);

	// The sample colors are data that the guard checks, not styles.
	/* eslint-disable @litespec/no-raw-color */
	// The five colors a tenant theme sets. The foreground starts at #777777, which fails 4.5:1 on white, so the demo shows a failing pair.
	let primary = $state('#1d4ed8');
	let primaryForeground = $state('#ffffff');
	let background = $state('#ffffff');
	let foreground = $state('#777777');
	let mutedForeground = $state('#767676');
	/* eslint-enable @litespec/no-raw-color */

	// One row per pair: the color that a suggestion replaces, the pair the guard checks and its name.
	const rows = $derived([
		{ id: 'primary-foreground-on-primary', name: copy.primaryForeground + ' on ' + copy.primary.toLowerCase(), replaces: 'primaryForeground', foreground: primaryForeground, background: primary, role: 'text' as const },
		{ id: 'foreground-on-background', name: copy.foreground + ' on ' + copy.background.toLowerCase(), replaces: 'foreground', foreground, background, role: 'text' as const },
		{ id: 'muted-foreground-on-background', name: copy.mutedForeground + ' on ' + copy.background.toLowerCase(), replaces: 'mutedForeground', foreground: mutedForeground, background, role: 'text' as const },
		{ id: 'primary-on-background', name: copy.primary + ' on ' + copy.background.toLowerCase(), replaces: 'primary', foreground: primary, background, role: 'component' as const }
	]);

	const pairs = $derived<ThemePair[]>(rows.map((row) => ({ id: row.id, foreground: row.foreground, background: row.background, role: row.role })));
	const check = $derived(checkThemePairs(pairs, WCAG_THRESHOLDS));

	function suggest(replaces: string, foregroundText: string, backgroundText: string, role: ThemePair['role']): void {
		const suggestion = suggestAdjustedForeground(foregroundText, backgroundText, WCAG_THRESHOLDS[role]);
		if (suggestion === null) return;
		if (replaces === 'primaryForeground') primaryForeground = suggestion;
		else if (replaces === 'foreground') foreground = suggestion;
		else if (replaces === 'mutedForeground') mutedForeground = suggestion;
		else primary = suggestion;
	}
</script>

<div class="grid gap-6">
	<form class="grid gap-3 sm:grid-cols-2" onsubmit={(event) => event.preventDefault()}>
		<label class="grid gap-1 text-sm font-medium">
			{copy.primary}
			<Input bind:value={primary} class="font-mono" />
		</label>
		<label class="grid gap-1 text-sm font-medium">
			{copy.primaryForeground}
			<Input bind:value={primaryForeground} class="font-mono" />
		</label>
		<label class="grid gap-1 text-sm font-medium">
			{copy.background}
			<Input bind:value={background} class="font-mono" />
		</label>
		<label class="grid gap-1 text-sm font-medium">
			{copy.foreground}
			<Input bind:value={foreground} class="font-mono" />
		</label>
		<label class="grid gap-1 text-sm font-medium">
			{copy.mutedForeground}
			<Input bind:value={mutedForeground} class="font-mono" />
		</label>
	</form>

	<p class="text-sm text-muted-foreground">{copy.legend}</p>

	<ul class="grid gap-3">
		{#each rows as row (row.id)}
			{@const result = check.pairs.find((pair) => pair.id === row.id)}
			{#if result !== undefined}
			<li class="grid gap-2 rounded-lg border p-3 text-sm">
				<div class="flex flex-wrap items-baseline justify-between gap-2">
					<span class="min-w-0 break-words font-medium">{row.name}</span>
					<span class="tabular-nums">{result.ratio.toFixed(2)}:1</span>
				</div>
				<div class="flex flex-wrap items-center justify-between gap-2">
					<span>
						{result.passes ? copy.pass : copy.fail}, {copy.needs} {result.required}:1
					</span>
					{#if !result.passes}
						<Button
							variant="outline"
							size="sm"
							class="min-h-11 @md:min-h-8"
							aria-label={copy.suggest + ': ' + row.name}
							onclick={() => suggest(row.replaces, row.foreground, row.background, row.role)}
						>
							{copy.suggest}
						</Button>
					{/if}
				</div>
				{#if !result.passes && suggestAdjustedForeground(row.foreground, row.background, result.required) === null}
					<p class="text-muted-foreground">{copy.none}</p>
				{/if}
			</li>
			{/if}
		{/each}
	</ul>
</div>
