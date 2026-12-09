<script lang="ts">
	import * as AlertDialog from '#lib/components/ui/alert-dialog/index.js';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Spinner } from '#lib/components/ui/spinner/index.js';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import type { Snippet } from 'svelte';
	import { cn } from '#lib/utils.js';

	let {
		open = $bindable(false),
		title,
		description,
		confirmLabel,
		cancelLabel = 'Cancel',
		variant = 'default',
		pending = false,
		error = null,
		errorLabel = 'Something went wrong. Please try again.',
		onConfirm,
		children,
		class: className = undefined
	}: {
		open?: boolean;
		title: string;
		description: string;
		confirmLabel: string;
		cancelLabel?: string;
		variant?: 'default' | 'destructive';
		pending?: boolean;
		error?: string | null;
		errorLabel?: string;
		onConfirm: () => void | Promise<void>;
		children?: Snippet;
		class?: string;
	} = $props();

	let internalPending = $state(false);
	const isPending = $derived(pending || internalPending);

	let attempts = $state(0);
	let attemptsAtOpen = $state(0);
	let errorAtOpen = $state<string | null>(null);
	let wasOpen = $state(false);
	let internalError = $state<string | null>(null);

	$effect(() => {
		if (open && !wasOpen) {
			attemptsAtOpen = attempts;
			errorAtOpen = error;
			internalError = null;
		}
		wasOpen = open;
	});

	const shownError = $derived(
		error != null && error !== '' && (attempts > attemptsAtOpen || error !== errorAtOpen)
			? error
			: internalError != null && internalError !== ''
				? internalError
				: null
	);

	async function handleConfirm(event: MouseEvent): Promise<void> {
		event.preventDefault();
		if (isPending) return;
		attempts += 1;
		internalError = null;
		internalPending = true;
		try {
			await onConfirm();
			open = false;
		} catch (err) {
			internalError = err instanceof Error && err.message ? err.message : errorLabel;
		} finally {
			internalPending = false;
		}
	}
</script>

<AlertDialog.Root bind:open>
	<AlertDialog.Content
		class={cn(className)}
		escapeKeydownBehavior={isPending ? 'ignore' : 'close'}
		interactOutsideBehavior={isPending ? 'ignore' : 'close'}
		onEscapeKeydown={(event) => {
			if (isPending) event.preventDefault();
		}}
	>
		<AlertDialog.Header>
			<AlertDialog.Title>{title}</AlertDialog.Title>
			<AlertDialog.Description>{description}</AlertDialog.Description>
		</AlertDialog.Header>
		{#if children}<div class="max-h-[60vh] overflow-y-auto">{@render children()}</div>{/if}
		{#if shownError != null}
			<Alert.Root variant="destructive">
				<TriangleAlertIcon class="size-4" aria-hidden="true" />
				<Alert.Description>{shownError}</Alert.Description>
			</Alert.Root>
		{/if}
		<AlertDialog.Footer>
			<AlertDialog.Cancel variant="outline" disabled={isPending}>{cancelLabel}</AlertDialog.Cancel>
			<AlertDialog.Action
				variant={variant === 'destructive' ? 'destructive' : 'default'}
				disabled={isPending}
				onclick={(event) => void handleConfirm(event)}
			>
				{#if isPending}
					<Spinner class="size-4 motion-reduce:animate-none" aria-hidden="true" />
				{/if}
				{confirmLabel}
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
