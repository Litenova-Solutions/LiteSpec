<script lang="ts">
	import * as AlertDialog from '#lib/components/ui/alert-dialog/index.js';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Spinner } from '#lib/components/ui/spinner/index.js';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import type { Snippet } from 'svelte';

	let {
		open = $bindable(false),
		title,
		description,
		confirmLabel,
		cancelLabel = 'Cancel',
		variant = 'default',
		pending = false,
		error = null,
		onConfirm,
		children
	}: {
		open?: boolean;
		title: string;
		description: string;
		confirmLabel: string;
		cancelLabel?: string;
		variant?: 'default' | 'destructive';
		pending?: boolean;
		error?: string | null;
		onConfirm: () => void | Promise<void>;
		children?: Snippet;
	} = $props();

	let internalPending = $state(false);
	const isPending = $derived(pending || internalPending);

	let staleError = $state<string | null>(null);
	let wasOpen = $state(false);

	$effect(() => {
		if (open && !wasOpen) {
			staleError = error;
		}
		wasOpen = open;
	});

	const shownError = $derived(
		error != null && error !== '' && error !== staleError ? error : null
	);

	async function handleConfirm(event: MouseEvent): Promise<void> {
		event.preventDefault();
		if (isPending) return;
		internalPending = true;
		try {
			await onConfirm();
			open = false;
		} catch {
			// Keep the dialog open. The caller surfaces the refusal through the error prop.
		} finally {
			internalPending = false;
		}
	}
</script>

<AlertDialog.Root bind:open>
	<AlertDialog.Content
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
		{@render children?.()}
		{#if shownError != null}
			<Alert.Root variant="destructive">
				<TriangleAlertIcon class="size-4" aria-hidden="true" />
				<Alert.Description>{shownError}</Alert.Description>
			</Alert.Root>
		{/if}
		<AlertDialog.Footer>
			<AlertDialog.Cancel disabled={isPending}>
				{#snippet child({ props })}
					<Button {...props} variant="outline" disabled={isPending}>
						{cancelLabel}
					</Button>
				{/snippet}
			</AlertDialog.Cancel>
			<AlertDialog.Action
				variant={variant === 'destructive' ? 'destructive' : 'default'}
				disabled={isPending}
			>
				{#snippet child({ props })}
					<Button
						{...props}
						variant={variant === 'destructive' ? 'destructive' : 'default'}
						disabled={isPending}
						onclick={(event) => void handleConfirm(event)}
					>
						{#if isPending}
							<Spinner class="size-4" aria-hidden="true" />
						{/if}
						{confirmLabel}
					</Button>
				{/snippet}
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
