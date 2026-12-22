<script lang="ts" module>
	export interface UnsavedChangesLabels {
		title: string;
		description: string;
		stay: string;
		leave: string;
	}
</script>

<script lang="ts">
	import ConfirmDialog from './ConfirmDialog.svelte';

	let {
		dirty,
		labels
	}: {
		// True while the draft differs from its saved value.
		dirty: boolean;
		labels: UnsavedChangesLabels;
	} = $props();

	let open = $state(false);
	let pendingLeave: (() => void) | null = null;

	/**
	 * Runs proceed when the draft is unchanged. Otherwise asks the user to stay or leave, and runs proceed only on leave.
	 * @param proceed the navigation the route wants to make.
	 */
	export function guard(proceed: () => void): void {
		if (!dirty) {
			proceed();
			return;
		}
		pendingLeave = proceed;
		open = true;
	}

	function leave(): void {
		const next = pendingLeave;
		pendingLeave = null;
		next?.();
	}

	// While the draft is changed, leaving the tab asks the browser to confirm.
	$effect(() => {
		if (!dirty) return;
		const warn = (event: BeforeUnloadEvent) => {
			event.preventDefault();
			event.returnValue = '';
		};
		window.addEventListener('beforeunload', warn);
		return () => window.removeEventListener('beforeunload', warn);
	});
</script>

<ConfirmDialog
	bind:open
	title={labels.title}
	description={labels.description}
	confirmLabel={labels.leave}
	cancelLabel={labels.stay}
	variant="destructive"
	onConfirm={leave}
/>
