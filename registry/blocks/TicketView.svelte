<script lang="ts" module>
	import type { Snippet } from 'svelte';
	import type { FactListEntryFormats } from './fact-list-helpers.js';
	import type { TemplateValue } from './value-format.js';
	import type { StatusTone } from './status-tone.js';

	/** The state drawn. ready: the thing is valid; void: it was cancelled; used: it was already used. */
	export type TicketViewState = 'ready' | 'void' | 'used';

	/** One fact of the ticket. kind is money, moment or text; a moment is an ISO instant. */
	export interface TicketViewFact {
		label: string;
		value: TemplateValue;
		kind?: 'money' | 'moment' | 'text' | undefined;
	}

	/** The status word of the ticket, drawn through StatusBadge. */
	export interface TicketViewStatus {
		label: string;
		tone: StatusTone;
	}

	/** The human-readable reference, always drawn as text so it can be typed or copied. */
	export interface TicketViewCode {
		value: string;
		label: string;
	}

	/** Every visible word the item draws itself. The consumer supplies them localized. */
	export interface TicketViewLabels {
		/** Banner text of the void state, which says the ticket is not valid. */
		voidBanner: string;
	}

	export type { FactListEntryFormats };
</script>

<script lang="ts">
	import FactList, { type FactListItem } from './FactList.svelte';
	import StatusBadge from './StatusBadge.svelte';
	import { cn } from '#lib/utils.js';

	let {
		title,
		status,
		facts,
		code,
		codeGraphic = undefined,
		notice = undefined,
		actions = undefined,
		labels,
		entryFormats,
		state = 'ready',
		class: className = ''
	}: {
		title: string;
		status: TicketViewStatus;
		facts: readonly TicketViewFact[];
		code: TicketViewCode;
		// A code graphic the consumer supplies, such as a drawn QR code. The item draws none itself.
		codeGraphic?: Snippet | undefined;
		// Terms or instructions under the code.
		notice?: Snippet | undefined;
		// Print and Download, in the consumer's own buttons. Hidden when printed.
		actions?: Snippet | undefined;
		labels: TicketViewLabels;
		entryFormats: FactListEntryFormats;
		state?: TicketViewState | undefined;
		class?: string | undefined;
	} = $props();

	// The facts as FactList draws them: a moment is a date-time column, and each fact has its own name.
	const factItems = $derived<FactListItem[]>(
		facts.map((fact, index) => ({
			name: `fact-${index}`,
			kind: fact.kind === 'moment' ? 'date-time' : (fact.kind ?? 'text'),
			label: fact.label,
			value: fact.value
		}))
	);

	// A void or used ticket draws no code graphic: the status and, for a void one, the banner say it.
	const graphicShown = $derived(state === 'ready' && codeGraphic !== undefined);
</script>

<article
	class={cn(
		'@container w-full min-w-0 max-w-[40rem] overflow-hidden rounded-xl border border-border bg-card print:break-inside-avoid print:border-0 print:bg-transparent print:shadow-none',
		className
	)}
>
	<!-- A div, not a header: the app stylesheet hides every header element when printing. -->
	<div class="flex min-w-0 flex-wrap items-center justify-between gap-2 border-b p-4">
		<h2 class="min-w-0 break-words text-lg font-semibold tracking-tight">{title}</h2>
		<StatusBadge label={status.label} tone={status.tone} />
	</div>

	{#if state === 'void'}
		<p
			role="status"
			class="border-b border-status-destructive-border bg-status-destructive-bg p-4 text-sm font-medium text-status-destructive-fg"
		>
			{labels.voidBanner}
		</p>
	{/if}

	<div class="grid gap-4 p-4 @[40rem]:grid-cols-[minmax(0,1fr)_auto] @[40rem]:items-start">
		<div class="min-w-0">
			<FactList facts={factItems} {entryFormats} />
		</div>
		{#if graphicShown}
			<div class="flex justify-center">{@render codeGraphic?.()}</div>
		{/if}
	</div>

	<div class="grid gap-1 border-t p-4">
		<p class="text-sm text-muted-foreground">{code.label}</p>
		<p class="min-w-0 text-base font-semibold break-all tabular-nums">
			<code class="select-all font-mono">{code.value}</code>
		</p>
	</div>

	{#if notice !== undefined}
		<div class="border-t p-4 text-sm text-muted-foreground">{@render notice()}</div>
	{/if}

	{#if actions !== undefined}
		<div data-region="actions" class="flex flex-wrap items-center gap-2 border-t p-4 print:hidden">
			{@render actions()}
		</div>
	{/if}
</article>
