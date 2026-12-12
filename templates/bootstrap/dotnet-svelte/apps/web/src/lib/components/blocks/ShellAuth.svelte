<script lang="ts" module>
	// Counts the error ids so two shells on one page never share one.
	let nextErrorId = 0;
</script>

<script lang="ts">
	import * as Card from '#lib/components/ui/card/index.js';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import { hasContext } from 'svelte';
	import type { Snippet } from 'svelte';
	import { appShellContextKey } from './shell-helpers.js';

	// AppShell owns the one main element and sets this context. Inside it, the auth
	// shell draws a div, so the page keeps a single main.
	const insideAppShell = hasContext(appShellContextKey);

	const errorId = `shell-auth-error-${++nextErrorId}`;

	let {
		title,
		description,
		error = null,
		recoveryHref,
		recoveryLabel = 'Forgot your password?',
		footer,
		children,
		class: className = ''
	}: {
		title: string;
		description?: string;
		error?: string | null;
		recoveryHref?: string;
		recoveryLabel?: string;
		footer?: Snippet;
		children: Snippet<[{ errorId: string | undefined }]>;
		class?: string;
	} = $props();

	const hasError = $derived(error != null && error !== '');
</script>

{#snippet authCard()}
	<Card.Root class="w-full max-w-md">
		<Card.Header class="space-y-1">
			<h1 class="break-words text-xl font-semibold tracking-tight text-foreground [overflow-wrap:anywhere]">{title}</h1>
			{#if description}
				<Card.Description>{description}</Card.Description>
			{/if}
		</Card.Header>
		<Card.Content class="grid gap-4">
			{#if hasError}
				<Alert.Root variant="destructive" id={errorId}>
					<Alert.Description>{error}</Alert.Description>
				</Alert.Root>
			{/if}
			{@render children({ errorId: hasError ? errorId : undefined })}
		</Card.Content>
		{#if recoveryHref || footer}
			<Card.Footer class="flex-col items-stretch gap-3">
				{#if recoveryHref}
					<Button variant="link" class="min-h-11 justify-start px-0 @md:min-h-8" href={recoveryHref}>
						{recoveryLabel}
					</Button>
				{/if}
				{#if footer}
					<div class="min-w-0 break-words [overflow-wrap:anywhere]">
						{@render footer()}
					</div>
				{/if}
			</Card.Footer>
		{/if}
	</Card.Root>
{/snippet}

{#if insideAppShell}
	<div class={cn('flex w-full min-w-0 justify-center p-4', className)}>
		{@render authCard()}
	</div>
{:else}
	<main
		id="main-content"
		class={cn('flex min-h-screen w-full items-center justify-center bg-background p-4', className)}
	>
		{@render authCard()}
	</main>
{/if}
