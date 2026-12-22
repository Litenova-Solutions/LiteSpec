<script lang="ts">
	import ActionBannerStrip from '#blocks/ActionBannerStrip.svelte';
	import type { ActionBannerPill, StatusTone } from '#blocks/ActionBannerStrip.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let visible = $state(true);
	let status = $state('');
	let compact = $state(false);

	interface ToneExample {
		tone: StatusTone;
		title: string;
		description: string;
		pillId: string;
		pillLabel: string;
		pillStatus: string;
	}

	const toneExamples: ToneExample[] = [
		{
			tone: 'neutral',
			title: '2 expense drafts are waiting',
			description: 'Drafts are saved but not submitted yet.',
			pillId: 'drafts',
			pillLabel: 'View drafts',
			pillStatus: 'Opened the expense drafts from the neutral banner pill.'
		},
		{
			tone: 'positive',
			title: 'All February expenses are approved',
			description: 'Approved expenses are ready for payment.',
			pillId: 'approvals',
			pillLabel: 'View approvals',
			pillStatus: 'Opened the approved expenses from the positive banner pill.'
		},
		{
			tone: 'caution',
			title: '3 expenses need receipts',
			description: 'Receipts are due before these expenses can be approved.',
			pillId: 'receipts',
			pillLabel: 'Add receipts',
			pillStatus: 'Opened the expenses that need receipts from the caution banner pill.'
		},
		{
			tone: 'destructive',
			title: '1 expense was rejected',
			description: 'The rejected expense needs correction before resubmission.',
			pillId: 'rejected',
			pillLabel: 'View rejected expense',
			pillStatus: 'Opened the rejected expense from the destructive banner pill.'
		},
		{
			tone: 'info',
			title: 'Travel expense policy was updated',
			description: 'The travel limit changed this month for all departments.',
			pillId: 'policy',
			pillLabel: 'Read the policy update',
			pillStatus: 'Opened the travel policy update from the info banner pill.'
		}
	];

	const pills: ActionBannerPill[] = $derived(
		stress
			? [
					{
						id: 'blocked',
						label: 'Blocked tasks that need a decision from the workspace owner',
						count: 3,
						tone: 'destructive',
						onSelect: () => (status = 'Opened the blocked tasks from the banner pill.')
					},
					{
						id: 'reviews',
						label: 'Pending reviews',
						count: 12,
						tone: 'caution',
						onSelect: () => (status = 'Opened the pending reviews from the banner pill.')
					},
					{
						id: 'syncs',
						label: 'Failed syncs',
						count: 128,
						tone: 'info',
						onSelect: () => (status = 'Opened the failed syncs from the banner pill.')
					},
					{
						id: 'receipts',
						label: 'Expenses missing receipts that are waiting for a manager decision',
						count: 7,
						tone: 'caution',
						onSelect: () => (status = 'Opened the expenses missing receipts from the banner pill.')
					},
					{
						id: 'period',
						label: 'View the February expense period',
						href: '#expense-period'
					}
				]
			: [
					{
						id: 'blocked',
						label: 'Blocked tasks',
						count: 3,
						tone: 'destructive',
						onSelect: () => (status = 'Opened the blocked tasks from the banner pill.')
					},
					{
						id: 'reviews',
						label: 'Pending reviews',
						count: 12,
						tone: 'caution',
						onSelect: () => (status = 'Opened the pending reviews from the banner pill.')
					},
					{
						id: 'period',
						label: 'February period',
						href: '#expense-period'
					}
				]
	);
</script>

<div class="space-y-6">
	<div class="flex flex-wrap items-center gap-2">
		<Button
			size="sm"
			class="min-h-8"
			variant={compact ? 'secondary' : 'outline'}
			aria-pressed={compact}
			onclick={() => (compact = !compact)}
		>
			Compact
		</Button>
		<span class="text-xs text-muted-foreground">Applies to every banner below.</span>
	</div>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Call to action bar</h3>
		{#if visible}
			<ActionBannerStrip
				variant="cta-bar"
				tone="caution"
				{compact}
				title={stress
					? 'Quarterly expense report needs review before it can be sent to the whole workspace'
					: 'Quarterly expense report needs review'}
				description={stress
					? 'The report deadline is this week, and every open item must be settled before it is sent.'
					: 'The report deadline is this week.'}
				{pills}
			>
				{#snippet actions()}
					<Button
						size="sm"
						variant="outline"
						onclick={() => (status = 'Opened the quarterly expense report from the banner action.')}
					>
						Review report
					</Button>
					<Button size="sm" variant="outline" onclick={() => (visible = false)}>Dismiss</Button>
				{/snippet}
			</ActionBannerStrip>
		{:else}
			<div class="flex items-center gap-3">
				<p class="text-sm text-muted-foreground">Banner dismissed.</p>
				<Button variant="outline" size="sm" class="min-h-8" onclick={() => (visible = true)}>
					Show banner again
				</Button>
			</div>
		{/if}

		{#if status !== ''}
			<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
		{/if}

		<ActionBannerStrip variant="cta-bar" tone="info" {compact} title="Title only, with no description, pills or actions" />
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Inline alert</h3>
		<ActionBannerStrip
			variant="inline-alert"
			tone="positive"
			{compact}
			title={stress
				? 'All bank syncs completed for every workspace account this morning'
				: 'All syncs completed'}
			description={`${formatCountText(locale, 42)} items synced successfully.`}
			pills={[
				{
					id: 'done',
					label: 'View sync log',
					onSelect: () => (status = 'Opened the sync log from the inline alert pill.')
				}
			]}
		>
			{#snippet actions()}
				<Button
					size="sm"
					variant="outline"
					onclick={() => (status = 'Opened the sync settings from the inline alert action.')}
				>
					Sync settings
				</Button>
			{/snippet}
		</ActionBannerStrip>

		<ActionBannerStrip variant="inline-alert" tone="neutral" {compact} title="Title only, with no description, pills or actions" />
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">All tones in call to action bar and inline alert</h3>
		<div class="space-y-3">
			{#each toneExamples as example (example.tone)}
				<div class="grid gap-3 @lg:grid-cols-2">
					<ActionBannerStrip
						variant="cta-bar"
						tone={example.tone}
						{compact}
						title={stress
							? `${example.title} and the matching action is waiting for the workspace owner`
							: example.title}
						description={example.description}
						pills={[
							{
								id: example.pillId,
								label: example.pillLabel,
								onSelect: () => (status = example.pillStatus)
							}
						]}
					/>
					<ActionBannerStrip
						variant="inline-alert"
						tone={example.tone}
						{compact}
						title={example.title}
						description={example.description}
						pills={[
							{
								id: example.pillId,
								label: example.pillLabel,
								onSelect: () => (status = example.pillStatus)
							}
						]}
					>
						{#snippet actions()}
							<Button size="sm" variant="outline" onclick={() => (status = example.pillStatus)}>
								Open
							</Button>
						{/snippet}
					</ActionBannerStrip>
				</div>
			{/each}
		</div>
	</section>
</div>
