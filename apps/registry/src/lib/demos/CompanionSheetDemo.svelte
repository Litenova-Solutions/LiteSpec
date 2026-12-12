<script lang="ts">
	import CompanionSheet from '#blocks/CompanionSheet.svelte';
	import type { CompanionMessage } from '#blocks/CompanionSheet.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// The conversation starts empty in both modes, so the starter prompts
	// are visible before the first exchange. Resetting the conversation
	// returns to this state. The footer loads sample answers that show every
	// answer state. Stress adds more starter prompts, one of them long.
	let open = $state(true);
	let pending = $state(false);
	let readOnly = $state(false);
	let scopeId = $state('workspace');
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

	function nextId(): string {
		sequence += 1;
		return `m${sequence}`;
	}

	// Resolves after the delay, or at once when the question is stopped.
	function waitUnlessAborted(delay: number, signal: AbortSignal): Promise<void> {
		return new Promise((resolve) => {
			const timer = setTimeout(resolve, delay);
			signal.addEventListener(
				'abort',
				() => {
					clearTimeout(timer);
					resolve();
				},
				{ once: true }
			);
		});
	}

	async function handleAsk(question: string, options: { signal: AbortSignal }): Promise<void> {
		const userId = nextId();
		const assistantId = nextId();
		messages = [...messages, { id: userId, role: 'user', text: question }];
		pending = true;
		await waitUnlessAborted(700, options.signal);
		pending = false;
		if (options.signal.aborted) {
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
	}

	function retryLastQuestion(): void {
		void handleAsk('What is the status of the budget request?', {
			signal: new AbortController().signal
		});
	}

	function loadSample(): void {
		messages = [
			{
				id: nextId(),
				role: 'user',
				text: 'What is the status of the budget request?',
				badge: { label: 'Scoped', tone: 'info' }
			},
			{
				id: nextId(),
				role: 'assistant',
				text: 'The budget request is waiting for approval.',
				status: 'done',
				details: [
					{ label: 'Amount', value: '860.00' },
					{ label: 'Waiting since', value: 'Jan 18, 2026' }
				],
				sources: [
					{ label: 'Budget request', href: '#budget-request', asOf: 'Jan 18, 2026' },
					{ label: 'Approval policy' }
				],
				actions: [{ label: 'Open the request', href: '#budget-request' }]
			},
			{
				id: nextId(),
				role: 'assistant',
				text: 'The answer could not be loaded.',
				status: 'error',
				error: { message: 'The records service did not respond.', onRetry: retryLastQuestion }
			},
			{
				id: nextId(),
				role: 'assistant',
				text: 'Three tasks are open and',
				status: 'streaming'
			}
		];
	}

	function switchScope(): void {
		scopeId = scopeId === 'workspace' ? 'projects' : 'workspace';
		messages = [];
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
	<ul class="list-disc space-y-1 ps-5 text-sm">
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
	shortcutHint="Mod+Shift+Y"
	{scopeId}
	{messages}
	{pending}
	{starterPrompts}
	allowFreeText={!readOnly}
	labels={stress ? { emptyText: 'Ask a starter question to begin.' } : undefined}
	onAsk={handleAsk}
	onSelectPrompt={(question) => {
		void handleAsk(question, { signal: new AbortController().signal });
	}}
	onStop={() => (pending = false)}
	onReset={() => {
		messages = [];
		pending = false;
	}}
>
	{#snippet footer()}
		<div class="flex flex-wrap items-center gap-2">
			<Button size="sm" variant="outline" onclick={loadSample}>Load sample answers</Button>
			<Button size="sm" variant="outline" onclick={switchScope}>Switch scope</Button>
			<Button size="sm" variant="ghost" onclick={() => (readOnly = !readOnly)}>
				{readOnly ? 'Show question box' : 'Hide question box'}
			</Button>
		</div>
	{/snippet}
</CompanionSheet>
