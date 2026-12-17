<script lang="ts" module>
	import type { LedgerEntry, Match, MatchSuggestion, StatementLine } from './reconciliation-helpers.js';
	import type { MoneyPattern } from './value-format.js';

	export type { LedgerEntry, Match, MatchSuggestion, StatementLine };

	// Words the item draws. The consumer supplies them localized.
	export type ReconciliationMatcherLabels = {
		// Names the whole matcher region.
		caption: string;
		// Heading of the statement lines list and of the ledger entries list.
		lines: string;
		entries: string;
		// Segmented switch on a phone, which shows one list at a time.
		showLines: string;
		showEntries: string;
		// Heading of the pinned selected line, and its text when no line is selected.
		selectedLine: string;
		noSelectedLine: string;
		// Badge on the ledger entry that the selected line suggests, and the text when it suggests none.
		suggested: string;
		noSuggestion: string;
		// Badge on a line or an entry that a match holds.
		matched: string;
		// Actions. Match draws the reason it is disabled from matchNeedsEntries, matchMixedCurrency or matchBlocked.
		actions: string;
		accept: string;
		match: string;
		matchNeedsEntries: string;
		matchMixedCurrency: string;
		matchBlocked: (difference: string) => string;
		create: string;
		unmatch: string;
		// Summary: matched and unmatched counts, and the exact difference of the unmatched amounts.
		matchedCount: (count: number) => string;
		unmatchedCount: (count: number) => string;
		difference: string;
		// Drawn in place of the difference when the unmatched items have more than one currency.
		differenceMixed: string;
		// Polite announcements of each change.
		accepted: (reference: string) => string;
		matchedAnnouncement: (reference: string, count: number) => string;
		unmatchedAnnouncement: (reference: string) => string;
		// States and the empty list text.
		loading: string;
		empty: string;
		error: string;
		// Text of a missing amount, read by a screen reader as a dash.
		none: string;
	};
</script>

<script lang="ts">
	import { tick } from 'svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import Money from './Money.svelte';
	import StatusBadge from './StatusBadge.svelte';
	import {
		applyMatch,
		canSplit,
		differenceOf,
		removeMatch,
		suggestMatches,
		unmatchedOf
	} from './reconciliation-helpers.js';
	import { formatDay, formatMoney, sharedCurrencyOf, type Money as MoneyValue } from './value-format.js';

	let {
		lines,
		entries,
		matches = $bindable([]),
		labels,
		moneyPattern,
		locale = 'en-GB',
		state: matcherState = 'ready',
		onCreate,
		onChange,
		class: className = ''
	}: {
		// The statement lines, in the order they draw.
		lines: readonly StatementLine[];
		// The ledger entries, in the order they draw.
		entries: readonly LedgerEntry[];
		// The accepted matches. The item reads them and writes them back as the reader accepts, unmatches or matches.
		matches?: Match[] | undefined;
		labels: ReconciliationMatcherLabels;
		// The entry point's money pattern, which every amount draws by.
		moneyPattern: MoneyPattern;
		// The locale of the dates and the money separators. Defaults to en-GB.
		locale?: string | undefined;
		// The state of the matcher. The frame keeps its height in every state.
		state?: 'ready' | 'loading' | 'empty' | 'error' | undefined;
		// Called with the statement line when the reader asks to create its entry. The item creates nothing.
		onCreate?: ((line: StatementLine) => void) | undefined;
		// Called with the matches after each accept, match or unmatch.
		onChange?: ((matches: Match[]) => void) | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	let selectedLineId = $state<string | null>(null);
	let selectedEntryIds = $state<string[]>([]);
	let phoneView = $state<'lines' | 'entries'>('lines');
	let announced = $state('');

	const unmatched = $derived(unmatchedOf(lines, entries, matches));
	const matchedLineIds = $derived(new Set(matches.flatMap((match) => match.lineIds)));
	const matchedEntryIds = $derived(new Set(matches.flatMap((match) => match.entryIds)));
	const suggestions = $derived(suggestMatches(unmatched.lines, unmatched.entries));
	const selectedLine = $derived(lines.find((line) => line.id === selectedLineId));
	const selectedSuggestion = $derived(suggestions.find((suggestion) => suggestion.lineId === selectedLineId));
	const suggestedEntry = $derived(entries.find((entry) => entry.id === selectedSuggestion?.entryId));
	const selectedEntries = $derived(entries.filter((entry) => selectedEntryIds.includes(entry.id)));
	const lineIsMatched = $derived(selectedLine !== undefined && matchedLineIds.has(selectedLine.id));

	// The reason the match action is off, or null when it can run or no line is selected.
	const matchReason = $derived.by((): string | null => {
		const line = selectedLine;
		if (line === undefined || lineIsMatched) return null;
		if (selectedEntries.length === 0) return labels.matchNeedsEntries;
		if (selectedEntries.some((entry) => entry.currency !== line.currency)) return labels.matchMixedCurrency;
		if (!canSplit(line, selectedEntries)) {
			const difference = differenceOf([line], selectedEntries);
			return labels.matchBlocked(formatMoney(difference, line.currency, moneyPattern, locale));
		}
		return null;
	});
	const canMatch = $derived(selectedLine !== undefined && !lineIsMatched && matchReason === null);
	const canAccept = $derived(selectedLine !== undefined && !lineIsMatched && selectedSuggestion !== undefined);

	// The difference of the unmatched amounts, exact. Mixed currencies have no single difference.
	const difference = $derived.by((): MoneyValue | string | null => {
		const items = [...unmatched.lines, ...unmatched.entries];
		if (items.length === 0) {
			const currency = lines[0]?.currency ?? entries[0]?.currency;
			return currency === undefined ? null : { amount: '0', currency };
		}
		const currency = sharedCurrencyOf(items.map((item) => ({ amount: item.amount, currency: item.currency })));
		if (currency === null) return labels.differenceMixed;
		return { amount: differenceOf(unmatched.lines, unmatched.entries), currency };
	});

	function rowId(kind: 'line' | 'entry', id: string): string {
		return `${uid}-${kind}-${id}`;
	}

	function selectLine(id: string): void {
		selectedLineId = id;
		selectedEntryIds = [];
	}

	function toggleEntry(id: string): void {
		if (matchedEntryIds.has(id)) return;
		selectedEntryIds = selectedEntryIds.includes(id)
			? selectedEntryIds.filter((entryId) => entryId !== id)
			: [...selectedEntryIds, id];
	}

	// Selects the next unmatched line after the given one, wrapping, and moves focus to it.
	async function focusNextUnmatched(afterId: string, nextMatches: Match[]): Promise<void> {
		const open = unmatchedOf(lines, entries, nextMatches).lines;
		const start = lines.findIndex((line) => line.id === afterId);
		const next = open.find((line) => lines.indexOf(line) > start) ?? open[0];
		selectedLineId = next?.id ?? null;
		selectedEntryIds = [];
		phoneView = 'lines';
		if (next === undefined) return;
		await tick();
		document.getElementById(rowId('line', next.id))?.focus();
	}

	function commit(line: StatementLine, suggestion: { entryIds: string[] }, announcement: string): void {
		matches = applyMatch(matches, { lineIds: [line.id], entryIds: suggestion.entryIds }, lines, entries);
		onChange?.(matches);
		announced = announcement;
		void focusNextUnmatched(line.id, matches);
	}

	function accept(): void {
		const line = selectedLine;
		const suggestion = selectedSuggestion;
		if (line === undefined || suggestion === undefined) return;
		commit(line, { entryIds: [suggestion.entryId] }, labels.accepted(line.reference));
	}

	function matchSelected(): void {
		const line = selectedLine;
		if (line === undefined || !canMatch) return;
		const count = selectedEntryIds.length;
		commit(line, { entryIds: selectedEntryIds }, labels.matchedAnnouncement(line.reference, count));
	}

	function unmatch(): void {
		const line = selectedLine;
		if (line === undefined || !lineIsMatched) return;
		matches = removeMatch(matches, line.id);
		onChange?.(matches);
		announced = labels.unmatchedAnnouncement(line.reference);
	}

	function create(): void {
		if (selectedLine !== undefined && !lineIsMatched) onCreate?.(selectedLine);
	}
</script>

{#snippet amount(value: { amount: string; currency: string })}
	<Money value={{ amount: value.amount, currency: value.currency }} pattern={moneyPattern} {locale} labels={{ none: labels.none }} />
{/snippet}

<div role="group" aria-label={labels.caption} class={cn('@container grid gap-4', className)}>
	{#if matcherState === 'loading'}
		<p role="status" aria-busy="true" class="text-sm">{labels.loading}</p>
	{:else if matcherState === 'error'}
		<p role="alert" class="text-sm">{labels.error}</p>
	{:else if matcherState === 'empty'}
		<p class="text-sm text-muted-foreground">{labels.empty}</p>
	{:else}
		<div class="flex flex-wrap items-baseline gap-x-6 gap-y-2 text-sm">
			<p>{labels.matchedCount(matchedLineIds.size)}</p>
			<p>{labels.unmatchedCount(unmatched.lines.length)}</p>
			<p>
				<span class="text-muted-foreground">{labels.difference}</span>
				{#if typeof difference === 'string'}
					<span>{difference}</span>
				{:else if difference !== null}
					{@render amount(difference)}
				{/if}
			</p>
		</div>

		<section aria-labelledby={`${uid}-pinned`} class="grid gap-2 rounded-md border p-3">
			<p id={`${uid}-pinned`} class="text-sm font-medium text-muted-foreground">{labels.selectedLine}</p>
			{#if selectedLine === undefined}
				<p class="text-sm">{labels.noSelectedLine}</p>
			{:else}
				<div class="flex flex-wrap items-baseline justify-between gap-2">
					<span class="min-w-0 font-medium break-words">{selectedLine.reference}</span>
					{@render amount(selectedLine)}
				</div>
				{#if suggestedEntry !== undefined}
					<p class="text-sm">{labels.suggested}: {suggestedEntry.reference}</p>
				{:else}
					<p class="text-sm">{labels.noSuggestion}</p>
				{/if}
			{/if}
		</section>

		<div class="flex flex-wrap gap-2 @md:hidden">
			<Button
				variant={phoneView === 'lines' ? 'default' : 'outline'}
				aria-pressed={phoneView === 'lines'}
				onclick={() => (phoneView = 'lines')}>{labels.showLines}</Button
			>
			<Button
				variant={phoneView === 'entries' ? 'default' : 'outline'}
				aria-pressed={phoneView === 'entries'}
				onclick={() => (phoneView = 'entries')}>{labels.showEntries}</Button
			>
		</div>

		<div class="grid gap-4 @md:grid-cols-2">
			<section class={cn('grid min-w-0 gap-2', phoneView !== 'lines' && 'hidden @md:grid')}>
				<p id={`${uid}-lines-title`} class="font-medium">{labels.lines}</p>
				<!-- svelte-ignore a11y_no_noninteractive_tabindex -- scrollable region is focusable so keyboard users can scroll it -->
				<div role="region" tabindex="0" aria-labelledby={`${uid}-lines-title`} class="max-h-[28rem] overflow-y-auto rounded-md border p-1">
					{#if lines.length === 0}
						<p class="p-2 text-sm text-muted-foreground">{labels.empty}</p>
					{:else}
						<ul class="grid gap-1">
							{#each lines as line (line.id)}
								<li>
									<button
										type="button"
										id={rowId('line', line.id)}
										aria-pressed={selectedLineId === line.id}
										onclick={() => selectLine(line.id)}
										class={cn(
											'flex min-h-11 w-full min-w-0 items-center gap-3 rounded-md border px-2 py-1 text-start',
											selectedLineId === line.id ? 'border-primary bg-accent' : 'border-transparent hover:bg-muted'
										)}
									>
										<span class="min-w-0 flex-1">
											<span class="block text-sm text-muted-foreground">{formatDay(line.date, locale)}</span>
											<span class="block font-medium break-words">{line.reference}</span>
										</span>
										{@render amount(line)}
										{#if matchedLineIds.has(line.id)}
											<StatusBadge label={labels.matched} tone="positive" />
										{/if}
									</button>
								</li>
							{/each}
						</ul>
					{/if}
				</div>
			</section>

			<section class={cn('grid min-w-0 gap-2', phoneView !== 'entries' && 'hidden @md:grid')}>
				<p id={`${uid}-entries-title`} class="font-medium">{labels.entries}</p>
				<!-- svelte-ignore a11y_no_noninteractive_tabindex -- scrollable region is focusable so keyboard users can scroll it -->
				<div role="region" tabindex="0" aria-labelledby={`${uid}-entries-title`} class="max-h-[28rem] overflow-y-auto rounded-md border p-1">
					{#if entries.length === 0}
						<p class="p-2 text-sm text-muted-foreground">{labels.empty}</p>
					{:else}
						<ul class="grid gap-1">
							{#each entries as entry (entry.id)}
								<li>
									<button
										type="button"
										id={rowId('entry', entry.id)}
										aria-pressed={selectedEntryIds.includes(entry.id)}
										disabled={matchedEntryIds.has(entry.id)}
										onclick={() => toggleEntry(entry.id)}
										class={cn(
											'flex min-h-11 w-full min-w-0 items-center gap-3 rounded-md border px-2 py-1 text-start disabled:opacity-60',
											selectedEntryIds.includes(entry.id) ? 'border-primary bg-accent' : 'border-transparent hover:bg-muted',
											suggestedEntry?.id === entry.id && 'ring-2 ring-ring'
										)}
									>
										<span class="min-w-0 flex-1">
											<span class="block text-sm text-muted-foreground">
												{formatDay(entry.date, locale)}{entry.account !== undefined ? `, ${entry.account}` : ''}
											</span>
											<span class="block font-medium break-words">{entry.reference}</span>
										</span>
										{@render amount(entry)}
										{#if matchedEntryIds.has(entry.id)}
											<StatusBadge label={labels.matched} tone="positive" />
										{:else if suggestedEntry?.id === entry.id}
											<StatusBadge label={labels.suggested} tone="info" />
										{/if}
									</button>
								</li>
							{/each}
						</ul>
					{/if}
				</div>
			</section>
		</div>

		<div role="group" aria-label={labels.actions} class="grid gap-2">
			<div class="flex flex-wrap gap-2">
				<Button variant="default" disabled={!canAccept} onclick={accept}>{labels.accept}</Button>
				<Button variant="outline" disabled={!canMatch} aria-describedby={`${uid}-match-reason`} onclick={matchSelected}>{labels.match}</Button>
				<Button variant="outline" disabled={selectedLine === undefined || lineIsMatched} onclick={create}>{labels.create}</Button>
				<Button variant="outline" disabled={!lineIsMatched} onclick={unmatch}>{labels.unmatch}</Button>
			</div>
			{#if matchReason !== null}
				<p id={`${uid}-match-reason`} class="text-sm text-muted-foreground">{matchReason}</p>
			{/if}
		</div>
	{/if}
	<p class="sr-only" aria-live="polite">{announced}</p>
</div>
