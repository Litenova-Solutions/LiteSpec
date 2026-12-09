<script lang="ts">
	import CompanionSheet from '#blocks/CompanionSheet.svelte';
	import type { CompanionMessage } from '#blocks/CompanionSheet.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// The conversation starts empty in both modes, so the starter prompts
	// are visible before the first exchange. Resetting the conversation
	// returns to this state. Stress adds more starter prompts, one of them
	// long, instead of preloading a streaming or failed answer.
	let open = $state(true);
	let pending = $state(false);
	let sequence = 0;
	let messages = $state<CompanionMessage[]>([]);

	const starterPrompts = $derived(
		stress
			? [
					{ id: 's1', label: 'Open tasks', prompt: 'How many tasks are open?' },
					{ id: 's2', label: 'Blocked work', prompt: 'Which tasks are blocked?' },
					{ id: 's3', label: 'This week', prompt: 'What is due this week?' },
					{
						id: 's4',
						label: 'Summary for the workspace owner with a long name',
						prompt: 'Summarize this week for the workspace owner, including blocked work and upcoming deadlines.'
					}
				]
			: [
					{ id: 's1', label: 'Open tasks', prompt: 'How many tasks are open?' },
					{ id: 's2', label: 'Blocked work', prompt: 'Which tasks are blocked?' }
				]
	);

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
				text: `You asked: ${question} - the answer is computed from the sample records in this preview.`,
				status: 'done',
				details: [
					{ label: 'Open tasks', value: '42' },
					{ label: 'Blocked', value: '3' }
				],
				badge: { label: 'Verified', tone: 'positive' }
			}
		];
		pending = false;
	}
</script>

<div class="space-y-3 p-4">
	<h2 class="text-lg font-semibold tracking-tight">Workspace</h2>
	<p class="max-w-prose text-sm text-muted-foreground">
		The companion panel answers from current workspace records. It starts open in this preview with starter
		prompts; close it here or ask a question to see the conversation.
	</p>
	{#if !open}
		<Button size="sm" onclick={() => (open = true)}>Open companion</Button>
	{/if}
	<ul class="list-disc space-y-1 pl-5 text-sm">
		<li>Draft the quarterly plan</li>
		<li>Review the open tasks</li>
		<li>Publish the summary</li>
	</ul>
</div>

<CompanionSheet
	bind:open
	title="Workspace companion"
	subtitle={stress
		? 'Answers from current workspace records across all projects and teams'
		: 'Answers from current workspace records'}
	shortcutHint="Mod+J"
	{messages}
	{pending}
	{starterPrompts}
	onAsk={handleAsk}
	onSelectPrompt={(question) => {
		void handleAsk(question, { signal: new AbortController().signal });
	}}
	onStop={() => (pending = false)}
	onReset={() => {
		messages = [];
		pending = false;
	}}
/>
