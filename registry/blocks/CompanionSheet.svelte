<script lang="ts" module>
	import type { StatusTone } from './StatusBadge.svelte';

	export type CompanionMessageStatus = 'pending' | 'streaming' | 'done' | 'error';

	export interface CompanionMessageSource {
		label: string;
		href?: string;
		asOf?: string;
	}

	export interface CompanionMessageAction {
		label: string;
		href: string;
	}

	export interface CompanionMessage {
		id: string;
		role: 'user' | 'assistant';
		text: string;
		status?: CompanionMessageStatus;
		details?: readonly { label: string; value: string }[];
		badge?: { label: string; tone: StatusTone };
		sources?: readonly CompanionMessageSource[];
		actions?: readonly CompanionMessageAction[];
		error?: { message: string; onRetry?: () => void };
	}

	export interface CompanionStarterPrompt {
		id: string;
		label: string;
		prompt: string;
	}

	export interface CompanionSheetLabels {
		conversationLabel: string;
		closeLabel: string;
		inputLabel: string;
		placeholder: string;
		sendLabel: string;
		stopLabel: string;
		retryLabel: string;
		resetLabel: string;
		starterPromptsLabel: string;
		sourcesLabel: string;
		assistantLabel: string;
		pendingLabel: string;
		streamingLabel: string;
		emptyText: string;
		hintText: string;
		asOfLabel: (asOf: string) => string;
	}
</script>

<script lang="ts">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Kbd } from '#lib/components/ui/kbd/index.js';
	import * as Sheet from '#lib/components/ui/sheet/index.js';
	import { Spinner } from '#lib/components/ui/spinner/index.js';
	import { Textarea } from '#lib/components/ui/textarea/index.js';
	import ArrowUpRightIcon from '@lucide/svelte/icons/arrow-up-right';
	import RefreshCwIcon from '@lucide/svelte/icons/refresh-cw';
	import RotateCcwIcon from '@lucide/svelte/icons/rotate-ccw';
	import SendHorizontalIcon from '@lucide/svelte/icons/send-horizontal';
	import SparklesIcon from '@lucide/svelte/icons/sparkles';
	import SquareIcon from '@lucide/svelte/icons/square';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import XIcon from '@lucide/svelte/icons/x';
	import { untrack, type Snippet } from 'svelte';
	import StatusBadge from './StatusBadge.svelte';
	import { cn } from '#lib/utils.js';

	const defaultLabels: CompanionSheetLabels = {
		conversationLabel: 'Conversation',
		closeLabel: 'Close',
		inputLabel: 'Ask a question',
		placeholder: 'Ask a question...',
		sendLabel: 'Send question',
		stopLabel: 'Stop',
		retryLabel: 'Try again',
		resetLabel: 'Reset conversation',
		starterPromptsLabel: 'Starter prompts',
		sourcesLabel: 'Sources',
		assistantLabel: 'Assistant',
		pendingLabel: 'Waiting for a response',
		streamingLabel: 'Responding',
		emptyText: 'No messages yet.',
		hintText: 'Answers use current records.',
		asOfLabel: (asOf: string) => `As of ${asOf}`
	};

	let {
		open = $bindable(false),
		title,
		subtitle = undefined,
		scopeId = undefined,
		shortcutHint = undefined,
		messages,
		starterPrompts = undefined,
		pending = false,
		allowFreeText = true,
		onAsk = undefined,
		onSelectPrompt = undefined,
		onStop = undefined,
		onReset = undefined,
		labels = undefined,
		footer = undefined,
		class: className = undefined
	}: {
		open?: boolean;
		title: string;
		subtitle?: string;
		scopeId?: string;
		shortcutHint?: string;
		messages: readonly CompanionMessage[];
		starterPrompts?: readonly CompanionStarterPrompt[];
		pending?: boolean;
		allowFreeText?: boolean;
		onAsk?: (question: string, options: { signal: AbortSignal }) => void | Promise<void>;
		onSelectPrompt?: (prompt: string) => void;
		onStop?: () => void;
		onReset?: () => void;
		labels?: Partial<CompanionSheetLabels>;
		footer?: Snippet;
		class?: string;
	} = $props();

	const resolvedLabels = $derived<CompanionSheetLabels>({ ...defaultLabels, ...labels });

	let draft = $state('');
	let textareaEl = $state<HTMLTextAreaElement | null>(null);
	let listEl = $state<HTMLDivElement | null>(null);
	let activeController = $state<AbortController | undefined>(undefined);
	let stickToBottom = $state(true);
	let lastScopeId = untrack(() => scopeId);

	const isMac =
		typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform ?? '');

	const shortcutKeys = $derived.by((): string[] => {
		if (shortcutHint === undefined || shortcutHint.trim() === '') {
			return [];
		}
		return shortcutHint
			.split('+')
			.map((token) => token.trim())
			.filter((token) => token !== '')
			.map((token) => (token.toLowerCase() === 'mod' ? (isMac ? 'Cmd' : 'Ctrl') : token));
	});

	const hasActiveAssistantStatus = $derived(
		messages.some(
			(message) =>
				message.role === 'assistant' &&
				(message.status === 'pending' || message.status === 'streaming')
		)
	);

	const busy = $derived(pending || activeController !== undefined || hasActiveAssistantStatus);
	const showBusyBar = $derived(busy && (!pending || hasActiveAssistantStatus));

	const showComposer = $derived(allowFreeText && onAsk !== undefined);

	const showStarterPrompts = $derived(
		starterPrompts !== undefined && starterPrompts.length > 0 && messages.length === 0
	);

	// A scope change is a conversation boundary: abort the in-flight question
	// and clear the draft so nothing carries into the new conversation. The
	// parent owns the message list and supplies the new scope's messages.
	$effect(() => {
		const currentScopeId = scopeId;
		if (currentScopeId !== lastScopeId) {
			lastScopeId = currentScopeId;
			activeController?.abort();
			activeController = undefined;
			draft = '';
			stickToBottom = true;
		}
	});

	$effect(() => {
		const count = messages.length;
		const lastMessage = messages.at(-1);
		const signature = lastMessage === undefined ? '' : `${lastMessage.id}:${lastMessage.text}:${lastMessage.status ?? ''}`;
		void count;
		void signature;
		if (listEl !== null && stickToBottom) {
			listEl.scrollTop = listEl.scrollHeight;
		}
	});

	$effect(() => {
		if (open && showComposer) {
			const element = textareaEl;
			queueMicrotask(() => {
				if (window.matchMedia('(pointer: fine)').matches) element?.focus();
			});
		}
	});

	async function askQuestion(question: string): Promise<void> {
		const trimmed = question.trim();
		if (trimmed === '' || onAsk === undefined) {
			return;
		}
		const controller = new AbortController();
		activeController = controller;
		try {
			await onAsk(trimmed, { signal: controller.signal });
		} catch {
			// The parent surfaces failures through the message list. Abort
			// errors from the stop control land here as well.
		} finally {
			if (activeController === controller) {
				activeController = undefined;
			}
		}
	}

	async function submitDraft(): Promise<void> {
		const question = draft.trim();
		if (question === '' || busy) {
			return;
		}
		draft = '';
		stickToBottom = true;
		await askQuestion(question);
	}

	function selectPrompt(prompt: string): void {
		if (onSelectPrompt !== undefined) {
			onSelectPrompt(prompt);
			return;
		}
		void askQuestion(prompt);
	}

	function handleStop(): void {
		activeController?.abort();
		activeController = undefined;
		onStop?.();
	}

	function handleReset(): void {
		activeController?.abort();
		activeController = undefined;
		draft = '';
		stickToBottom = true;
		onReset?.();
	}

	function handleSubmit(event: Event): void {
		event.preventDefault();
		void submitDraft();
	}

	function handleTextareaKeydown(event: KeyboardEvent): void {
		if (event.key === 'Enter' && !event.shiftKey) {
			event.preventDefault();
			void submitDraft();
		}
	}

	function handleListScroll(): void {
		if (listEl === null) {
			return;
		}
		const distanceFromBottom = listEl.scrollHeight - listEl.scrollTop - listEl.clientHeight;
		stickToBottom = distanceFromBottom <= 80;
	}
</script>

<Sheet.Root bind:open>
	<Sheet.Content
		side="right"
		showCloseButton={false}
		class={cn('flex w-[calc(100vw-1.5rem)] flex-col gap-0 p-0 sm:max-w-md', className)}
	>
		<div class="@container flex min-h-0 flex-1 flex-col" data-scope-id={scopeId}>
			<Sheet.Header class="px-4 pt-4">
				<div class="flex items-center gap-2.5 pr-1">
					<span
						class="flex size-8 shrink-0 items-center justify-center rounded-lg border border-border bg-muted/40"
						aria-hidden="true"
					>
						<SparklesIcon class="size-4" aria-hidden="true" />
					</span>
					<Sheet.Title class="min-w-0 truncate">{title}</Sheet.Title>
					{#if shortcutKeys.length > 0}
						<span class="ml-auto flex shrink-0 items-center gap-1">
							{#each shortcutKeys as key, index (key + index)}
								{#if index > 0}
									<span class="text-muted-foreground text-xs">+</span>
								{/if}
								<Kbd>{key}</Kbd>
							{/each}
						</span>
					{/if}
					<Sheet.Close>
						{#snippet child({ props })}
							<Button
								{...props}
								variant="ghost"
								size="icon-sm"
								class={cn('shrink-0', shortcutKeys.length === 0 && 'ml-auto')}
								aria-label={resolvedLabels.closeLabel}
							>
								<XIcon aria-hidden="true" />
								<span class="sr-only">{resolvedLabels.closeLabel}</span>
							</Button>
						{/snippet}
					</Sheet.Close>
				</div>
				{#if subtitle !== undefined}<Sheet.Description class="break-words">{subtitle}</Sheet.Description>{/if}
			</Sheet.Header>

			{#if showStarterPrompts || onReset !== undefined}
				<div class="space-y-2 px-4 pt-3">
					<div class="flex items-center justify-between gap-2">
						{#if showStarterPrompts}
							<p class="text-xs font-medium text-muted-foreground">
								{resolvedLabels.starterPromptsLabel}
							</p>
						{:else}
							<span></span>
						{/if}
						{#if onReset !== undefined}
							<Button
								variant="ghost"
								size="sm"
								class="min-h-10 @md:min-h-8"
								onclick={handleReset}
								aria-label={resolvedLabels.resetLabel}
							>
								<RotateCcwIcon class="size-3.5" aria-hidden="true" />
								<span>{resolvedLabels.resetLabel}</span>
							</Button>
						{/if}
					</div>
					{#if showStarterPrompts}
						<div class="flex flex-wrap gap-1.5">
							{#each starterPrompts ?? [] as prompt (prompt.id)}
								<Button
									variant="outline"
									size="sm"
									class="h-auto max-w-full py-1.5 min-h-9"
									onclick={() => selectPrompt(prompt.prompt)} title={prompt.label}
								>
									<span class="min-w-0 truncate">{prompt.label}</span>
								</Button>
							{/each}
						</div>
					{/if}
				</div>
			{/if}

			<!-- Keyboard-scrollable transcript region required by WCAG scrollable-region-focusable -->
			<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
			<div
				bind:this={listEl}
				role="region"
				tabindex="0"
				aria-label={resolvedLabels.conversationLabel}
				onscroll={handleListScroll}
				class="min-h-0 flex-1 overflow-y-auto focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset"
			>
				<div
					role="log"
					aria-live="polite"
					aria-relevant="additions"
					aria-label={resolvedLabels.conversationLabel}
					aria-busy={busy}
					class="flex flex-col gap-3 px-4 py-3"
				>
				{#if messages.length === 0}
					<p class="text-sm text-muted-foreground">{resolvedLabels.emptyText}</p>
				{/if}
				{#each messages as message (message.id)}
					{#if message.role === 'user'}
						<div class="flex flex-col items-end gap-1">
							{#if message.badge !== undefined}
								<StatusBadge label={message.badge.label} tone={message.badge.tone} />
							{/if}
							<p
								class="max-w-[85%] rounded-lg rounded-br-sm bg-primary px-3 py-2 text-sm whitespace-pre-wrap break-words text-primary-foreground [overflow-wrap:anywhere] @md:max-w-[75%]"
							>
								{message.text}
							</p>
						</div>
					{:else}
						<div
							class="flex max-w-[94%] gap-2.5"
							aria-busy={message.status === 'pending' || message.status === 'streaming'}
						>
							<span
								class="mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full border border-border bg-muted/40"
								aria-hidden="true"
							>
								<SparklesIcon class="size-3.5" aria-hidden="true" />
							</span>
							<div
								class="min-w-0 flex-1 rounded-lg rounded-tl-sm border border-border bg-card px-3 py-2.5 text-foreground"
							>
								<div class="flex flex-wrap items-center gap-2">
									<p class="text-xs font-semibold">{resolvedLabels.assistantLabel}</p>
									{#if message.badge !== undefined}
										<StatusBadge label={message.badge.label} tone={message.badge.tone} />
									{/if}
									{#if message.status === 'pending'}
										<span class="inline-flex items-center gap-1.5 text-xs text-muted-foreground">
											<Spinner class="size-3.5" aria-hidden="true" />
											{resolvedLabels.pendingLabel}
										</span>
									{:else if message.status === 'streaming'}
										<span class="inline-flex items-center gap-1.5 text-xs text-muted-foreground">
											<Spinner class="size-3.5" aria-hidden="true" />
											<span class="sr-only">{resolvedLabels.streamingLabel}</span>
										</span>
									{/if}
								</div>
								{#if message.text !== ''}
									<p class="mt-1.5 text-sm whitespace-pre-wrap break-words [overflow-wrap:anywhere]">{message.text}</p>
								{/if}
								{#if message.details !== undefined && message.details.length > 0}
									<dl class="mt-2.5 border-t border-border">
										{#each message.details as detail, index (detail.label + detail.value + index)}
											<div
												class="flex items-baseline justify-between gap-4 border-b border-border py-1.5 last:border-b-0"
											>
												<dt
													class="min-w-0 text-xs text-muted-foreground [overflow-wrap:anywhere]"
												>
													{detail.label}
												</dt>
												<dd
													class="min-w-0 text-right text-xs font-medium tabular-nums [overflow-wrap:anywhere]"
												>
													{detail.value}
												</dd>
											</div>
										{/each}
									</dl>
								{/if}
								{#if message.sources !== undefined && message.sources.length > 0}
									<div class="mt-2.5 border-t border-border pt-2.5">
										<p class="text-xs font-medium text-muted-foreground">
											{resolvedLabels.sourcesLabel}
										</p>
										<ul class="mt-1.5 flex flex-wrap gap-1.5">
											{#each message.sources as source, index (source.label + index)}
												<li class="max-w-full">
													{#if source.href !== undefined}
														<a
															href={source.href}
															class="inline-flex max-w-full min-h-9 items-center gap-1 rounded-full border border-border bg-card px-2.5 py-1 text-xs font-medium transition-colors hover:bg-muted/40 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
														>
															<span class="min-w-0 truncate">{source.label}</span>
															{#if source.asOf !== undefined}
																<span class="shrink-0 text-muted-foreground">
																	{resolvedLabels.asOfLabel(source.asOf)}
																</span>
															{/if}
															<ArrowUpRightIcon class="size-3.5 shrink-0" aria-hidden="true" />
														</a>
													{:else}
														<span
															class="inline-flex max-w-full min-h-9 items-center gap-1 rounded-full border border-border bg-card px-2.5 py-1 text-xs font-medium"
														>
															<span class="min-w-0 truncate">{source.label}</span>
															{#if source.asOf !== undefined}
																<span class="shrink-0 text-muted-foreground">
																	{resolvedLabels.asOfLabel(source.asOf)}
																</span>
															{/if}
														</span>
													{/if}
												</li>
											{/each}
										</ul>
									</div>
								{/if}
								{#if message.actions !== undefined && message.actions.length > 0}
									<div class="mt-2.5 flex flex-wrap gap-1.5 border-t border-border pt-2.5">
										{#each message.actions as action, index (action.href + action.label + index)}
											<a
												href={action.href}
												class="inline-flex max-w-full min-h-9 items-center gap-1 rounded-full border border-border bg-card px-2.5 py-1 text-xs font-medium transition-colors hover:bg-muted/40 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
											>
												<span class="min-w-0 truncate">{action.label}</span>
												<ArrowUpRightIcon class="size-3.5 shrink-0" aria-hidden="true" />
											</a>
										{/each}
									</div>
								{/if}
								{#if message.error !== undefined}
									<div class="mt-2.5 space-y-2 border-t border-border pt-2.5">
										<Alert.Root variant="destructive">
											<TriangleAlertIcon class="size-4" aria-hidden="true" />
											<Alert.Description>{message.error.message}</Alert.Description>
										</Alert.Root>
										{#if message.error.onRetry !== undefined}
											<Button
												variant="outline"
												size="sm"
												class="min-h-10 @md:min-h-8"
												onclick={() => message.error?.onRetry?.()}
											>
												<RefreshCwIcon class="size-3.5" aria-hidden="true" />
												<span>{resolvedLabels.retryLabel}</span>
											</Button>
										{/if}
									</div>
								{/if}
							</div>
						</div>
					{/if}
				{/each}
				{#if pending && !hasActiveAssistantStatus}
					<div class="flex items-center gap-2 text-sm text-muted-foreground">
						<Spinner class="size-4" aria-hidden="true" />
						<span>{resolvedLabels.pendingLabel}</span>
					</div>
				{/if}
				</div>
			</div>

			{#if showBusyBar}
				<div class="flex items-center justify-between gap-2 border-t border-border px-4 py-2">
					<span class="inline-flex min-w-0 items-center gap-1.5 text-xs text-muted-foreground">
						<Spinner class="size-3.5 shrink-0" aria-hidden="true" />
						<span class="truncate">{resolvedLabels.pendingLabel}</span>
					</span>
					{#if onStop !== undefined || activeController !== undefined}
						<Button variant="outline" size="sm" class="min-h-10 @md:min-h-8" onclick={handleStop}>
							<SquareIcon class="size-3.5" aria-hidden="true" />
							<span>{resolvedLabels.stopLabel}</span>
						</Button>
					{/if}
				</div>
			{/if}

			{#if showComposer}
				<div class="border-t border-border px-4 py-3">
					<form onsubmit={handleSubmit} class="flex items-end gap-2">
						<Textarea
							bind:value={draft}
							bind:ref={textareaEl}
							rows={1}
							autocomplete="off"
							placeholder={resolvedLabels.placeholder}
							aria-label={resolvedLabels.inputLabel}
							onkeydown={handleTextareaKeydown}
							class="field-sizing-content max-h-40 min-h-10 flex-1 resize-none"
						/>
						<Button
							type="submit"
							size="icon"
							class="size-10 shrink-0"
							aria-label={resolvedLabels.sendLabel}
							disabled={draft.trim() === '' || busy}
						>
							<SendHorizontalIcon class="size-4" aria-hidden="true" />
							<span class="sr-only">{resolvedLabels.sendLabel}</span>
						</Button>
					</form>
					{#if resolvedLabels.hintText !== ''}
						<p class="mt-2 text-xs text-muted-foreground">{resolvedLabels.hintText}</p>
					{/if}
				</div>
			{/if}

			{#if footer !== undefined}
				<div class={cn('border-border px-4 py-3', !showComposer && 'border-t')}>
					{@render footer()}
				</div>
			{/if}
		</div>
	</Sheet.Content>
</Sheet.Root>
