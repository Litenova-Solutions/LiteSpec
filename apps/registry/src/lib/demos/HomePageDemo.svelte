<script lang="ts">
	import HomePage, {
		type HomeContract,
		type HomeEntryFormats,
		type HomeFigure,
		type HomePageLabels
	} from '#blocks/HomePage.svelte';
	import ActionBannerStrip from '#blocks/ActionBannerStrip.svelte';
	import type { AttentionChipAction, AttentionChipItem } from '#blocks/AttentionChips.svelte';
	import type { QueueListSection } from '#blocks/QueueList.svelte';
	import type { TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// Demo data: expenses in USD, one currency and one zone, so each fact is stated once.
	const contract: HomeContract = { states: ['loading', 'empty', 'error', 'forbidden'] };
	const entryFormats: HomeEntryFormats = {
		money: 'code-and-the-currency-s-own-decimals',
		moment: 'one-form-per-table-with-the-zone-stated-once'
	};

	const demoStates: readonly TemplateState[] = ['ready', 'loading', 'empty', 'error', 'forbidden'];
	let chosen = $state<TemplateState>('ready');
	let status = $state('');
	let period = $state('month');

	const periods = [
		{ value: 'month', label: 'This month' },
		{ value: 'quarter', label: 'This quarter' }
	];

	const labels = $derived<HomePageLabels>({
		title: stress ? 'Expense overview for the complete reporting period across every team' : 'Expense overview',
		description: 'A home page: attention first, then the summary figures, then the content.',
		attention: 'Items needing attention',
		queues: 'Waiting for you',
		retry: 'Try again',
		states: {
			empty: {
				title: 'Nothing is open for you',
				description: 'Expenses you submit appear here while they wait for a decision.'
			},
			error: {
				title: 'The overview could not be loaded',
				description: 'Reload the page to try again.'
			},
			forbidden: {
				title: 'Not available',
				description: 'You cannot see the expenses of this account.',
				action: 'Back to home'
			}
		}
	});

	const attention = $derived<AttentionChipItem[]>(
		stress
			? [
					{
						id: 'waiting',
						label: 'Expenses from every team waiting for a decision before the end of the reporting period',
						countText: '12',
						href: '#expenses',
						tone: 'caution'
					},
					{ id: 'returned', label: 'Returned to you', countText: '3', href: '#expenses', tone: 'destructive' }
				]
			: [
					{ id: 'waiting', label: 'Expenses waiting for a decision', countText: '2', href: '#expenses', tone: 'caution' },
					{ id: 'returned', label: 'Returned to you', countText: '1', href: '#expenses', tone: 'destructive' }
				]
	);

	const attentionAction: AttentionChipAction = { label: 'View all', href: '#expenses' };

	const figures = $derived<HomeFigure[]>([
		{
			label: stress ? 'Amount waiting for a decision in USD across every open claim this period' : 'Waiting for a decision',
			value: { amount: '451.90', currency: 'USD' },
			kind: 'money',
			hint: 'Submitted and not yet decided'
		},
		{ label: 'Open expenses', value: '4', kind: 'quantity', hint: 'Drafts and submitted expenses' },
		{ label: 'Refused this month', value: '1', kind: 'quantity' }
	]);

	const queues = $derived<QueueListSection[]>([
		{
			id: 'waiting',
			label: 'Oldest first',
			items: [
				{
					id: 'exp-002',
					kindLabel: 'Expense',
					title: stress ? 'Train tickets to the regional office for the audit visit and the return journey' : 'Train to Porto',
					subtitle: 'Travel',
					meta: '5 Nov 2026',
					amountText: 'USD 39.90',
					status: { label: 'Submitted', tone: 'info' },
					actions: [{ label: 'Open', href: '#exp-002' }]
				},
				{
					id: 'exp-003',
					kindLabel: 'Expense',
					title: 'Hotel, Porto (two nights)',
					subtitle: 'Travel',
					meta: '6 Nov 2026',
					amountText: 'USD 412.00',
					status: { label: 'Submitted', tone: 'info' },
					actions: [{ label: 'Open', href: '#exp-003' }]
				}
			]
		}
	]);

	const commands: TemplateCommand[] = [{ id: 'new-expense', label: 'New expense', href: '#new-expense', primary: true }];
</script>

<HomePage
	{contract}
	{entryFormats}
	{labels}
	state={chosen}
	{commands}
	{attention}
	{attentionAction}
	{figures}
	{queues}
	onRetry={() => (status = 'Retried the overview from the error state.')}
	guardActionHref="#home"
>
	{#snippet controls()}
		<div class="flex flex-wrap items-center gap-2" role="group" aria-label="Reporting period">
			{#each periods as option (option.value)}
				<Button
					size="sm"
					variant={period === option.value ? 'default' : 'outline'}
					aria-pressed={period === option.value}
					onclick={() => (period = option.value)}>{option.label}</Button
				>
			{/each}
		</div>
	{/snippet}

	{#snippet banner()}
		<ActionBannerStrip
			variant="inline-alert"
			tone="caution"
			title="One report is due this week"
			description="Three expenses must be attached before it closes."
		/>
	{/snippet}

	{#snippet primary()}
		<Card.Root class="h-full">
			<Card.Header>
				<Card.Title>Spending this month</Card.Title>
			</Card.Header>
			<Card.Content>
				<p class="text-sm text-muted-foreground">Travel and meals make up most of the claims this month.</p>
			</Card.Content>
		</Card.Root>
	{/snippet}

	{#snippet secondary()}
		<Card.Root class="h-full">
			<Card.Header>
				<Card.Title>Recent decisions</Card.Title>
			</Card.Header>
			<Card.Content>
				<p class="text-sm text-muted-foreground">Your last approved expense was confirmed on 12 Nov 2026.</p>
			</Card.Content>
		</Card.Root>
	{/snippet}
</HomePage>

<div class="mt-3 flex flex-wrap items-center gap-2" aria-label="Demo state">
	{#each demoStates as token (token)}
		<Button
			size="sm"
			variant={chosen === token ? 'default' : 'outline'}
			aria-pressed={chosen === token}
			onclick={() => (chosen = token)}>{token}</Button
		>
	{/each}
</div>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
