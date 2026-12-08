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

	async function handleConfirm(): Promise<void> {
		if (pending) return;
		await onConfirm();
	}
</script>

<AlertDialog.Root bind:open>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>{title}</AlertDialog.Title>
			<AlertDialog.Description>{description}</AlertDialog.Description>
		</AlertDialog.Header>
		{@render children?.()}
		{#if error != null && error !== ''}
			<Alert.Root variant="destructive">
				<TriangleAlertIcon class="size-4" aria-hidden="true" />
				<Alert.Description>{error}</Alert.Description>
			</Alert.Root>
		{/if}
		<AlertDialog.Footer>
			<AlertDialog.Cancel disabled={pending}>
				{#snippet child({ props })}
					<Button {...props} variant="outline" disabled={pending}>
						{cancelLabel}
					</Button>
				{/snippet}
			</AlertDialog.Cancel>
			<AlertDialog.Action
				variant={variant === 'destructive' ? 'destructive' : 'default'}
				disabled={pending}
			>
				{#snippet child({ props })}
					<Button
						{...props}
						variant={variant === 'destructive' ? 'destructive' : 'default'}
						disabled={pending}
						onclick={() => void handleConfirm()}
					>
						{#if pending}
							<Spinner class="size-4" aria-hidden="true" />
						{/if}
						{confirmLabel}
					</Button>
				{/snippet}
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
