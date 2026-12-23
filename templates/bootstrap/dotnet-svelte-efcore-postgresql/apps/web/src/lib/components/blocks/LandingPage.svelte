<script lang="ts" module>
	import type { TemplateState } from './template-helpers.js';

	export interface LandingStateCopy {
		title: string;
		description?: string | undefined;
	}

	export interface LandingPageLabels {
		// The product's name, the one h1.
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		// The one sentence that says what the product is for.
		lead: string;
		// The copy of the error state, drawn above the next job.
		states?: Partial<Record<'error', LandingStateCopy>> | undefined;
	}

	// A landing page draws a ready state and an error state only.
	export type LandingState = Extract<TemplateState, 'ready' | 'error'>;
</script>

<script lang="ts">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import Cluster from './Cluster.svelte';
	import Stack from './Stack.svelte';
	import type { TemplateCommand } from './template-helpers.js';

	let {
		labels,
		commands = [],
		state = 'ready',
		class: className = ''
	}: {
		labels: LandingPageLabels;
		// The next job is the primary command. A second command is drawn as a secondary control.
		commands?: readonly TemplateCommand[] | undefined;
		state?: LandingState | undefined;
		class?: string | undefined;
	} = $props();

	const primaryCount = $derived(commands.filter((command) => command.primary === true).length);
	$effect(() => {
		if (primaryCount > 1 || commands.length > 2) {
			throw new Error(
				`LandingPage offers ${commands.length} next commands with ${primaryCount} primary; the limit is one primary and two in all.`
			);
		}
	});

	const errorCopy = $derived(labels.states?.error);
</script>

<svelte:head>
	<title>{labels.documentTitle ?? labels.title}</title>
</svelte:head>

<div data-state={state} class={cn('@container w-full min-w-0 max-w-form-body', className)}>
	<Stack gap="section">
		<div data-region="lead" class="min-w-0">
			<Stack gap="group" class="min-w-0">
				<h1 class="break-words text-2xl font-semibold tracking-tight [overflow-wrap:anywhere]">{labels.title}</h1>
				<p class="max-w-prose text-base break-words text-muted-foreground [overflow-wrap:anywhere]">{labels.lead}</p>
				{#if state === 'error' && errorCopy !== undefined}
					<Alert.Root variant="destructive">
						<Alert.Title>{errorCopy.title}</Alert.Title>
						{#if errorCopy.description !== undefined}
							<Alert.Description>{errorCopy.description}</Alert.Description>
						{/if}
					</Alert.Root>
				{/if}
			</Stack>
		</div>

		{#if commands.length > 0}
			<div data-region="next">
				<Cluster gap="group">
					{#each commands as command (command.id)}
						{#if command.primary}
							<Button
								href={command.href}
								type={command.href === undefined ? 'button' : undefined}
								onclick={command.onclick}
								disabled={command.disabled}
								data-command={command.id}
								data-primary=""
								class="min-h-11 @md:min-h-8">{command.label}</Button
							>
						{:else}
							<Button
								variant="link"
								href={command.href}
								type={command.href === undefined ? 'button' : undefined}
								onclick={command.onclick}
								disabled={command.disabled}
								class="min-h-11 px-0 @md:min-h-8">{command.label}</Button
							>
						{/if}
					{/each}
				</Cluster>
			</div>
		{/if}
	</Stack>
</div>
