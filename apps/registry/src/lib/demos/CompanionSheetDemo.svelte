<script lang="ts">
	import CompanionSheet from '#blocks/CompanionSheet.svelte';
	import type { CompanionMessage } from '#blocks/CompanionSheet.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { untrack } from 'svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let open = $state(true);
	let pending = $state(false);
	let sequence = 2;

	const initialMessages: CompanionMessage[] = untrack(() => stress)
		? [
				{ id: 'm1', role: 'user', text: 'How many tasks are open right now?' },
				{
					id: 'm2',
					role: 'assistant',
					text: 'There are 42 open tasks across 4 workspaces. Three of them are blocked and need attention first.',
					status: 'done',
					details: [
						{ label: 'Open tasks', value: '42' },
						{ label: 'Blocked', value: '3' }
					],
					badge: { label: 'Verified', tone: 'positive' },
					sources: [{ label: 'Workspace report', href: '#demo', asOf: 'Jan 15, 2026' }],
					actions: [{ label: 'Open report', href: '#demo' }]
				},
				{ id: 'm3', role: 'assistant', text: 'Preparing the summary', status: 'streaming' },
				{
					id: 'm4',
					role: 'assistant',
					text: 'This answer failed to load.',
					status: 'error',
					error: { message: 'The request could not be completed.', onRetry: () => {} }
				}
			]
		: [
				{ id: 'm1', role: 'user', text: 'How many tasks are open right now?' },
				{
					id: 'm2',
					role: 'assistant',
					text: 'There are 42 open tasks across 4 workspaces. Three of them are blocked and need attention first.',
					status: 'done',
					details: [
						{ label: 'Open tasks', value: '42' },
						{ label: 'Blocked', value: '3' }
					],
					badge: { label: 'Verified', tone: 'positive' },
					sources: [{ label: 'Workspace report', href: '#demo', asOf: 'Jan 15, 2026' }],
					actions: [{ label: 'Open report', href: '#demo' }]
				}
			];

	let messages = $state<CompanionMessage[]>(initialMessages);

	async function handleAsk(question: string, options: { signal: AbortSignal }): Promise<void> {
		const userId = `m${++sequence}`;
		const assistantId = `m${++sequence}`;
		messages = [...messages, { id: userId, role: 'user', text: question }];
		pending = true;
		await new Promise((resolve) => setTimeout(resolve, 700));
		if (options.signal.aborted) {
			pending = false;
			return;
		}
		messages = [
			...messages,
			{
				id: assistantId,
				role: 'assistant',
				text: `You asked: ${question} — the answer is computed from the sample records in this preview.`,
				status: 'done'
			}
		];
		pending = false;
	}
</script>

{#if !open}
	<div class="flex items-center gap-3 p-4">
		<p class="text-sm text-muted-foreground">The companion panel is closed.</p>
		<Button size="sm" onclick={() => (open = true)}>Open companion</Button>
	</div>
{/if}

<CompanionSheet
	bind:open
	title="Workspace companion"
	subtitle="Answers from current workspace records"
	shortcutHint="Mod+J"
	{messages}
	{pending}
	starterPrompts={[
		{ id: 's1', label: 'Open tasks', prompt: 'How many tasks are open?' },
		{ id: 's2', label: 'Blocked work', prompt: 'Which tasks are blocked?' }
	]}
	onAsk={handleAsk}
	onStop={() => (pending = false)}
	onReset={() => {
		messages = [];
		pending = false;
	}}
/>
